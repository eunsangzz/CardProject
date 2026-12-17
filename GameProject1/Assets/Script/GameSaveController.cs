using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

[DefaultExecutionOrder(10000)]
public sealed class GameSaveController : MonoBehaviour
{
    public static GameSaveController Instance { get; private set; }
    public static bool IsRestoring { get; private set; }
    public static GameSaveData Pending { get; private set; }
    public static string FilePathOverride; // Tests use an isolated directory.
    public static GameSaveStore Store => new GameSaveStore(FilePathOverride ?? Path.Combine(Application.persistentDataPath, "GameProgress.v2.json"));
    public static string Status { get; private set; } = "";
    private static bool _explicitEntry;
    private bool _ready, _requested, _dirty;
    private float _nextSave;
    private string _runId;
    private string _campaignId;
    public static FinalCheckpointStore Checkpoints => new FinalCheckpointStore(FilePathOverride != null ? FilePathOverride + ".checkpoint" : Path.Combine(Application.persistentDataPath, "FinalBattleCheckpoint.v2.json"));
    private double _elapsed;
    private Action _afterSave;
    private GameData _data;
    private DayNightManager _day;
    private TutorialController _tutorial;

    public static void PrepareNew()
    { Pending = null; IsRestoring = false; _explicitEntry = true; Status = ""; DataController.instance.ReplaceData(new GameData()); }
    public static bool PrepareContinue()
    {
        if (!ReadContinueInfo(out var save, out var message)) { Status = message; return false; }
        Pending = save; IsRestoring = true; _explicitEntry = true;
        DataController.instance.ReplaceData(save.economy.ToRuntime());
        Status = message;
        return true;
    }
    // Menu inspection must not initialize a run or modify the saved file.
    public static bool ReadContinueInfo(out GameSaveData save, out string message)
    {
        if (!Store.Exists && FilePathOverride == null) {
            var legacy = new GameSaveStore(Path.Combine(Application.persistentDataPath, "GameProgress.v1.json"));
            if (legacy.Exists) {
                if (!legacy.TryRead(out save, out message)) return false;
                Upgrade(save); // Preview migration without modifying either file.
            } else if (!Store.TryRead(out save, out message)) return false;
        } else if (!Store.TryRead(out save, out message)) return false;
        Upgrade(save);
        var scenario = Resources.Load<TutorialScenario>("Tutorial/FirstPlay");
        if (save.hasTutorial && (scenario == null || save.tutorial.version != scenario.Version || save.tutorial.purchaseIndex > scenario.GuidedPurchases.Length))
        { message = "튜토리얼 버전이 달라 이어갈 수 없습니다. 원본을 보존합니다."; return false; }
        return true;
    }
    public static bool HasAnySave => Store.Exists || (FilePathOverride == null && new GameSaveStore(Path.Combine(Application.persistentDataPath, "GameProgress.v1.json")).Exists);
    private static void Upgrade(GameSaveData save)
    {
        if (save.version == 2) return;
        save.version = 2; save.campaignId = save.runId;
        save.ending = new SavedEnding { firstBattleWon = save.hasTutorial && save.tutorial.history.wonBattle };
    }
    public bool CreateFinalCheckpoint(out string message)
    {
        message = "";
        if (!_ready || IsRestoring) { message = "저장 준비 중입니다."; return false; }
        try { Checkpoints.Write(CaptureState()); return true; }
        catch (Exception e) { message = "전투 전 저장 실패: " + e.Message; return false; }
    }
    public static bool CanRetryFinal(out string message)
    {
        GameSaveData current;
        if (Instance != null) current = Instance.CaptureState();
        else if (!Store.TryReadSnapshot(out current, out message)) return false;
        return Checkpoints.TryBranch(current, out _, out message);
    }
    public static bool PrepareFinalRetry()
    {
        GameSaveData current;
        if (Instance != null) current = Instance.CaptureState();
        else if (!Store.TryReadSnapshot(out current, out var error)) { Status = error; return false; }
        if (!Checkpoints.TryBranch(current, out var save, out var message)) { Status = message; return false; }
        // Persist the branch before leaving a defeat screen, so process exit cannot lose the retry.
        try { Store.Write(save); }
        catch (Exception e) { Status = "재도전 저장 실패: " + e.Message; return false; }
        Pending = save; IsRestoring = true; _explicitEntry = true; Status = "전투 전 저장에서 다시 시작합니다.";
        DataController.instance.ReplaceData(save.economy.ToRuntime()); return true;
    }
    public static void PrepareSceneEntry()
    {
        if (_explicitEntry || FindObjectOfType<CardFactory>() == null) return;
        if (HasAnySave) PrepareContinue();
    }
    public static void RequestSave()
    { if (Instance != null && Instance._ready && !IsRestoring) { Instance._requested = true; Instance._dirty = true; } }
    public void SaveThen(Action action)
    {
        if (!_ready) { Status = "아직 저장할 수 없습니다."; SaveMenuOverlay.ShowMessage(Status); return; }
        _afterSave = action;
        _requested = true;
        _dirty = true;
    }
    public IEnumerator Initialize()
    {
        Instance = this;
        _data = DataController.instance.gameData;
        _day = DayNightManager.Instance;
        _tutorial = FindObjectOfType<TutorialController>();
        // All scene Start callbacks finish before reconstruction starts.
        yield return null;
        if (Pending != null)
        {
            var save = Pending;
            try
            {
                using (GameTimeController.AcquirePause()) Restore(save);
                _runId = save.runId; _campaignId = save.campaignId; _elapsed = save.elapsedSeconds;
                GameTimeController.RestorePaused(save.speed);
            }
            catch (Exception e)
            {
                Status = "불러오기 실패: " + e.Message + "\n저장 파일은 보존되었습니다.";
                Pending = null; IsRestoring = false; _explicitEntry = false;
                UnityEngine.SceneManagement.SceneManager.LoadScene(GameSessionLauncher.StartScene);
                yield break;
            }
        }
        else
        {
            _runId = Guid.NewGuid().ToString("N"); _campaignId = _runId;
            GameplayRandom.State = unchecked((uint)Guid.NewGuid().GetHashCode()) | 1;
        }
        Pending = null; IsRestoring = false;
        // An invalid save is never silently replaced by opening a scene in the editor.
        _ready = _explicitEntry || !Store.Exists;
        _explicitEntry = false;
        _nextSave = Time.realtimeSinceStartup + 10;
        if (_ready)
        {
            GameEvents.OnInventoryChanged += RequestSave;
            GameEvents.OnGoldChanged += GoldChanged;
            _day.OnPhaseChanged += PhaseChanged;
            RequestSave();
        }
        _data.RaiseAllEvents();
        if (!string.IsNullOrEmpty(Status)) SaveMenuOverlay.UpdateStatus(Status);
    }
    private void GoldChanged(int _) => RequestSave();
    private void PhaseChanged(GamePhase _) => RequestSave();
    private void Update()
    {
        if (_ready && !IsRestoring && !GameplayAccess.IsGameOver && !GameTimeController.IsSimulationPaused)
        {
            _elapsed += Time.deltaTime;
            _dirty = true;
        }
    }
    private void LateUpdate()
    {
        if (!_ready || IsRestoring) return;
        if (!_requested && (!_dirty || Time.realtimeSinceStartup < _nextSave)) return;
        _requested = false; _nextSave = Time.realtimeSinceStartup + 10;
        var after = _afterSave; _afterSave = null;
        if (SaveNow()) after?.Invoke();
    }
    public bool SaveNow()
    {
        if (!_ready || IsRestoring) return false;
        try
        {
            var snapshot = CaptureState();
            Store.Write(snapshot);
            if (snapshot.ending.phase == FinalBattlePhase.Completed) Checkpoints.Invalidate();
            _dirty = false;
            Status = "저장 완료 · " + DateTime.Now.ToString("HH:mm:ss");
            SaveMenuOverlay.UpdateStatus(Status);
            return true;
        }
        catch (Exception e)
        { Status = "저장 실패: " + e.Message; SaveMenuOverlay.ShowMessage(Status); return false; }
    }
    public GameSaveData CaptureState()
    {
        var save = new GameSaveData { version = 2, campaignId = _campaignId, ending = FinalBattleController.Ensure().CaptureState(), runId = _runId, savedUtcTicks = DateTime.UtcNow.Ticks,
            economy = SavedEconomy.Capture(_data), elapsedSeconds = _elapsed, speed = GameTimeController.SelectedSpeed,
            randomState = GameplayRandom.State, day = _day.CaptureState(), defeated = GameplayAccess.IsGameOver,
            hasTutorial = _tutorial != null, tutorial = _tutorial != null ? _tutorial.CaptureState() : null };
        var work = FindObjectOfType<WorkExecution>();
        if (work != null && !save.defeated) save.works = work.CaptureState();
        var visited = new HashSet<string>();
        foreach (var card in _data.Card)
        {
            if (card == null || !card.activeInHierarchy || !card.TryGetComponent<CardIdentity>(out var identity)) continue;
            save.cards.Add(new SavedCard { id = identity.UniqueId, kind = identity.cardId, combat = identity.Data.combat?.Clone() });
            if (visited.Contains(identity.UniqueId)) continue;
            var stack = new SavedStack();
            foreach (var member in CardStackService.GetCards(card))
                if (member != null && member.activeInHierarchy && member.TryGetComponent<CardIdentity>(out var id) && visited.Add(id.UniqueId))
                    stack.cards.Add(id.UniqueId);
            save.stacks.Add(stack);
        }
        foreach (var enemy in FindObjectsOfType<EnemyCombatStats>())
            if (!enemy.IsDead) save.enemies.Add(enemy.CaptureState());
        var battle = FindObjectOfType<TurnBattleManager>();
        if (battle != null && !save.defeated) save.battle = battle.CaptureState();
        return save;
    }
    private void Restore(GameSaveData save)
    {
        GameSaveStore.Validate(save);
        var factory = FindObjectOfType<CardFactory>(); var spawner = FindObjectOfType<CardSpawner>();
        foreach (var card in save.cards)
            if (factory.GetPrefab((int)card.kind) == null) throw new InvalidDataException("카드 프리팹 누락: " + card.kind);
        foreach (var enemy in save.enemies)
            if (!_day.CanRestoreEnemy(enemy.kind)) throw new InvalidDataException("적 종류 불일치");
        GameplayEvents.BeginSession();
        CardWorkService.ResetSession(); TurnBattleManager.ResetSession(); CardStackService.ResetSession();
        _data.Card.Clear();
        var cards = new Dictionary<string, GameObject>();
        foreach (var card in save.cards)
        {
            var obj = spawner.Spawn(new CardInstanceData { uniqueId = card.id, cardId = card.kind, combat = card.combat?.Clone() });
            if (obj == null) throw new InvalidDataException("카드 복원 실패");
            obj.name = card.kind.ToString();
            cards.Add(card.id, obj); _data.Card.Add(obj);
        }
        // Restore the board before laying out stacks, using the actual saved cards.
        GameManager.Instance.RefreshWarehouseEffects();
        float boardScale = GameManager.Instance.BoardScale;
        float left = -5 * boardScale;
        if (MerchantStall.Instance) left = Mathf.Max(left, MerchantStall.Instance.LeftEdge);
        int groupIndex = 0;
        int columns = Mathf.Max(1, Mathf.CeilToInt(Mathf.Sqrt(save.stacks.Count * 1.6f)));
        int rows = Mathf.Max(1, Mathf.CeilToInt(save.stacks.Count / (float)columns));
        foreach (var stack in save.stacks)
        {
            var members = stack.cards.Select(id => cards[id]).ToList();
            if (members.Count == 0) continue;
            var position = new Vector3(columns == 1 ? 0 : Mathf.Lerp(left, 5 * boardScale, groupIndex % columns / (float)(columns - 1)),
                rows == 1 ? 0 : Mathf.Lerp(2, -3, groupIndex / columns / (float)(rows - 1)) * boardScale, 0);
            groupIndex++;
            foreach (var member in members) member.transform.position = position;
            CardStackService.RestoreStack(members);
        }
        for (int i = 0; i < save.enemies.Count; i++)
            _day.RestoreEnemy(save.enemies[i], new Vector3(-7.5f, 2.5f - i * 1.5f, 0));
        RebuildCounts(save.cards);
        WorkExecution.Instance.RestoreState(save.works, cards);
        WorkExecution.RefreshWorkers();
        _day.RestoreState(save.day);
        FinalBattleController.Ensure().Restore(save.ending);
        TurnBattleManager.Instance.RestoreState(save.battle);
        if (save.hasTutorial && _tutorial != null) _tutorial.RestoreState(save.tutorial);
        foreach (var commands in FindObjectsOfType<CommandManager>()) commands.Clear();
        GameplayRandom.State = save.randomState;
        GameManager.Instance.RecalculateTotals();
    }
    private void RebuildCounts(List<SavedCard> cards)
    {
        foreach (var field in typeof(GameData).GetFields())
            if (field.FieldType == typeof(int) && field.Name.EndsWith("Card")) field.SetValue(_data, 0);
        _data.PlayerCount = 0;
        foreach (var card in cards)
        {
            if (card.kind == CardId.Player) { _data.PlayerCount++; continue; }
            var field = typeof(GameData).GetField(card.kind + "Card");
            if (field != null) field.SetValue(_data, (int)field.GetValue(_data) + 1);
        }
        _data.EnemyCount = FindObjectsOfType<EnemyCombatStats>().Count(e => !e.IsDead);
    }
    private void OnApplicationPause(bool paused) { if (paused) SaveNow(); }
    private void OnApplicationQuit() { SaveNow(); }
    private void OnDestroy()
    {
        if (Instance != this) return;
        GameEvents.OnInventoryChanged -= RequestSave; GameEvents.OnGoldChanged -= GoldChanged;
        if (_day != null) _day.OnPhaseChanged -= PhaseChanged;
        Instance = null;
    }
}

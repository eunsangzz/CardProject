using System;
using System.Linq;
using UnityEngine;

public enum FinalBattlePhase { Preparation, Guards, Intermission, Boss, Defeated, Completed }

[Serializable] public sealed class SavedEnding
{
    public FinalBattlePhase phase;
    public bool firstBattleWon, endingSeen;
    public int enemiesDefeated, clearDay, clearResidents, clearKills;
}

// Campaign state is separate from the day/night state and survives every encounter transition.
public sealed class FinalBattleController : MonoBehaviour
{
    public static FinalBattleController Instance { get; private set; }
    public SavedEnding State { get; private set; } = new SavedEnding();
    private IDisposable _pause;
    public static bool IsIntermission => Instance != null && Instance.State.phase == FinalBattlePhase.Intermission;
    public static bool FreezesVillage => Instance != null && Instance.State.phase != FinalBattlePhase.Preparation && Instance.State.phase != FinalBattlePhase.Completed;
    public static bool IsEncounter => Instance != null && (Instance.State.phase == FinalBattlePhase.Guards || Instance.State.phase == FinalBattlePhase.Boss || IsIntermission);
    public static string GoalText
    {
        get
        {
            if (Instance == null) return "목표: 마을을 키우고 봉화대 건설";
            switch (Instance.State.phase)
            {
                case FinalBattlePhase.Guards: return "최종전 1/2 · 호위병 처치";
                case FinalBattlePhase.Intermission: return "출전 전 정비 · 치료와 장비 확인";
                case FinalBattlePhase.Boss: return "최종전 2/2 · 우두머리 처치";
                case FinalBattlePhase.Defeated: return "전투 전 저장에서 재도전할 수 있습니다";
                case FinalBattlePhase.Completed: return "마을을 지켰습니다 · 일반 습격 대비";
                default: return !Instance.State.firstBattleWon ? "목표: 첫 습격에서 살아남기" : "목표: 봉화대 건설 · 우두머리 처치";
            }
        }
    }
    public static FinalBattleController Ensure()
    {
        if (Instance == null) Instance = FindObjectOfType<FinalBattleController>();
        if (Instance == null) Instance = new GameObject("FinalBattle").AddComponent<FinalBattleController>();
        return Instance;
    }
    public static void ResetSession()
    {
        if (Instance == null) return;
        Instance._pause?.Dispose(); Instance._pause = null; Instance.State = new SavedEnding();
    }
    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this; GameplayEvents.BattleFinished += BattleFinished;
    }
    private void OnDestroy()
    {
        GameplayEvents.BattleFinished -= BattleFinished; _pause?.Dispose();
        if (Instance == this) Instance = null;
    }
    public SavedEnding CaptureState()
    {
        if (IsEncounter && GameplayAccess.IsGameOver) Defeat();
        return SaveCopy.Of(State);
    }
    public void Restore(SavedEnding state)
    {
        _pause?.Dispose(); _pause = null;
        State = state == null ? new SavedEnding() : SaveCopy.Of(state);
        if (IsIntermission || (State.phase == FinalBattlePhase.Completed && !State.endingSeen)) _pause = GameTimeController.AcquirePause();
    }
    public bool CanStart(out string reason)
    {
        reason = "";
        if (State.phase != FinalBattlePhase.Preparation) reason = "이미 진행 중이거나 완료한 최종전입니다.";
        else if (GameSaveController.Instance == null || GameSaveController.IsRestoring) reason = "진행을 불러오는 중입니다.";
        else if (!State.firstBattleWon || EndingInventory.Count(CardId.Beacon) == 0) reason = "첫 전투 승리 후 봉화대를 건설하세요.";
        else if (!GameplayAccess.CanStartDayAction || GameTimeController.IsSimulationPaused) reason = "낮에 게임을 재개한 뒤 시작하세요.";
        else if (EndingInventory.Count(CardId.Player) == 0) reason = "주민이 필요합니다.";
        else if (TurnBattleManager.IsBattleRunning || FindObjectsOfType<EnemyCombatStats>().Any(e => !e.IsDead)) reason = "일반 전투를 먼저 마무리하세요.";
        else if (WorkExecution.Instance.CaptureState().Count != 0) reason = "진행 중인 작업을 완료하거나 취소하세요.";
        return reason.Length == 0;
    }
    public bool TryStart(out string reason)
    {
        if (!CanStart(out reason)) return false;
        if (!GameSaveController.Instance.CreateFinalCheckpoint(out reason)) return false;
        State.phase = FinalBattlePhase.Guards;
        for (int i = 0; i < 3; i++) Spawn(FinalEnemyView.GuardKind, new Vector3(-2 + i * 2, 2, 0));
        TurnBattleManager.Instance.StartBattle();
        GameSaveController.RequestSave(); return true;
    }
    public bool StartBoss()
    {
        if (!IsIntermission || GameSaveController.IsRestoring) return false;
        State.phase = FinalBattlePhase.Boss;
        _pause?.Dispose(); _pause = null;
        GameTimeController.ResumeSelectedSpeed();
        Spawn(FinalEnemyView.BossKind, new Vector3(0, 2, 0));
        TurnBattleManager.Instance.StartBattle();
        GameSaveController.RequestSave(); return true;
    }
    private void Update()
    {
        if (IsEncounter && GameplayAccess.IsGameOver) Defeat();
    }
    private void Defeat()
    {
        State.phase = FinalBattlePhase.Defeated;
        _pause?.Dispose(); _pause = null; GameSaveController.RequestSave();
    }
    private void BattleFinished(BattleResult result)
    {
        if (GameSaveController.IsRestoring) return;
        if (!result.Won) { if (IsEncounter) Defeat(); return; }
        if (State.phase == FinalBattlePhase.Preparation || State.phase == FinalBattlePhase.Completed) State.firstBattleWon = true;
        else if (State.phase == FinalBattlePhase.Guards) {
            State.phase = FinalBattlePhase.Intermission; _pause = GameTimeController.AcquirePause();
        } else if (State.phase == FinalBattlePhase.Boss) {
            State.phase = FinalBattlePhase.Completed; State.endingSeen = false;
            State.clearDay = DataController.instance.gameData.Day;
            State.clearResidents = result.ResidentsAlive; State.clearKills = State.enemiesDefeated;
            _pause = GameTimeController.AcquirePause();
        }
        GameSaveController.RequestSave();
    }
    public bool FinishEnding(bool returnToMenu)
    {
        if (State.phase != FinalBattlePhase.Completed || GameSaveController.Instance == null) return false;
        bool previous = State.endingSeen; State.endingSeen = true;
        if (!GameSaveController.Instance.SaveNow()) { State.endingSeen = previous; return false; }
        _pause?.Dispose(); _pause = null;
        if (returnToMenu) GameSessionLauncher.ReturnToMenu();
        return true;
    }
    public void ShowEnding()
    {
        if (State.phase != FinalBattlePhase.Completed) return;
        State.endingSeen = false; _pause ??= GameTimeController.AcquirePause();
    }
    public static EnemyCombatStats Spawn(string kind, Vector3 position, SavedEnemy saved = null)
    {
        var go = Instantiate(Resources.Load<GameObject>("EnemyFaces/" + kind), position, Quaternion.identity);
        go.name = kind;
        var stats = go.GetComponent<EnemyCombatStats>();
        stats.SaveKind = kind;
        if (saved == null) stats.Configure(kind == FinalEnemyView.BossKind ? 200 : 20, kind == FinalEnemyView.BossKind ? 12 : 4);
        else stats.RestoreState(saved);
        go.AddComponent<FinalEnemyView>();
        return stats;
    }
}

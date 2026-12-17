using System;
using System.Collections;
using System.Linq;
using UnityEngine;

public class DayNightManager : MonoBehaviour
{
    public static DayNightManager Instance { get; private set; }
    [SerializeField] private float dayDuration = 120f;
    [SerializeField] private CardManager cardManager;
    [Header("Enemy")]
    [SerializeField] private GameObject enemyPrefab;
    [Tooltip("Order of enemy introductions after the first encounter. Prefab names are also save identifiers.")]
    [SerializeField] private GameObject[] recurringEnemies = Array.Empty<GameObject>();
    [SerializeField] private Transform enemyParent;
    [SerializeField] private int firstEnemyDay = 2;
    [SerializeField] private int recurringEnemyDayInterval = 7;
    [SerializeField] private int enemyGrowthDayInterval = 14;
    [SerializeField] private int baseEnemyHealth = 5;
    [SerializeField] private int baseEnemyAttack = 1;
    [SerializeField] private int baseEnemySpawnCount = 1;

    public float TimeLeft { get; private set; }
    public float DayDuration => dayDuration;
    public GamePhase Phase { get; private set; } = GamePhase.Daytime;
    public bool IsNightRoutineRunning => Phase != GamePhase.Daytime && Phase != GamePhase.GameOver;
    public bool IsSelling => Phase == GamePhase.AwaitingSale ||
        (Phase == GamePhase.Daytime && _manualSaleEnabled);
    public event Action<GamePhase> OnPhaseChanged;
    public event Action<bool> OnSellingChanged;
    public event Action OnNightStarted;
    public event Action OnNightFinished;
    public event Action OnNeedSellToLimit;
    public event Action OnAfterFeed;

    private bool _manualSaleEnabled;
    private bool _initialized;
    private int _cycleVersion;
    private GameData _gameData;
    private SavedDay _settlement = new SavedDay();
    private NightPresentation _night;
    public string EnemySaveKind => enemyPrefab != null ? enemyPrefab.name : "DefaultEnemy";
    public SavedDay CaptureState()
    {
        var state = SaveCopy.Of(_settlement);
        state.phase = Phase; state.remaining = TimeLeft; state.manualSale = _manualSaleEnabled;
        return state;
    }
    public void RestoreState(SavedDay state)
    {
        CancelCycle();
        _gameData = DataController.instance.gameData;
        _settlement = SaveCopy.Of(state);
        // Older saves can have click-to-sell enabled. Only the forced sale phase survives.
        Phase = state.phase; TimeLeft = state.remaining; _manualSaleEnabled = false;
        Notify(OnPhaseChanged, Phase); Notify(OnSellingChanged, IsSelling);
        if (IsNightRoutineRunning) StartCoroutine(NightRoutine(_cycleVersion));
    }
    public GameObject RestoreEnemy(SavedEnemy state, Vector3 position)
    {
        if (FinalEnemyView.IsFinalKind(state.kind)) return FinalBattleController.Spawn(state.kind, position, state).gameObject;
        var prefab = FindEnemyPrefab(state.kind);
        if (!prefab) throw new System.IO.InvalidDataException("알 수 없는 적 종류: " + state.kind);
        var stats = CreateEnemy(prefab, position);
        stats.RestoreState(state);
        return stats.gameObject;
    }

    public bool CanRestoreEnemy(string kind) => FinalEnemyView.IsFinalKind(kind) || FindEnemyPrefab(kind) != null;

    private GameObject FindEnemyPrefab(string kind)
    {
        if (enemyPrefab && enemyPrefab.name == kind) return enemyPrefab;
        foreach (var prefab in recurringEnemies)
            if (prefab && prefab.name == kind) return prefab;
        return kind == "DefaultEnemy" ? Resources.Load<GameObject>("EnemyFaces/DefaultEnemy") : null;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
        _gameData = DataController.instance.gameData;
        if (cardManager == null) cardManager = FindObjectOfType<CardManager>();
        RestDayTimer();
    }

    private void OnEnable()
    {
        GameEvents.OnPlayerChanged += HandlePlayerChanged;
        GameEvents.OnInventoryChanged += EvaluateGameOver;
    }

    private void Start()
    {
        _initialized = true;
        EvaluateGameOver();
    }

    private void OnDisable()
    {
        GameEvents.OnPlayerChanged -= HandlePlayerChanged;
        GameEvents.OnInventoryChanged -= EvaluateGameOver;
        if (Instance == this) CancelCycle();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void HandlePlayerChanged(int count) => EvaluateGameOver();

    private void EvaluateGameOver()
    {
        if (!_initialized || !isActiveAndEnabled || GameSaveController.IsRestoring ||
            (GameManager.Instance != null && GameManager.Instance.IsResetting)) return;
        if (_gameData != null && _gameData.PlayerCount <= 0) EnterGameOver();
    }

    public void EnterGameOver()
    {
        if (Phase == GamePhase.GameOver) return;
        CancelCycle();
        // Lock time before notifying views: dismissing a tutorial cannot resume play.
        GameTimeController.SetGameOverPaused(true);
        TransitionTo(GamePhase.GameOver);
    }

    private void CancelCycle()
    {
        ++_cycleVersion;
        StopAllCoroutines();
        if (_night) _night.Clear();
    }

    public void PrepareForNewGame() => CancelCycle();

    public void ResetDayCycle()
    {
        CancelCycle();
        bool wasSelling = IsSelling;
        _manualSaleEnabled = false;
        _settlement = new SavedDay();
        Phase = GamePhase.Daytime;
        _gameData = DataController.instance.gameData;
        RestDayTimer();
        int version = _cycleVersion;
        Notify(OnPhaseChanged, Phase);
        if (version == _cycleVersion && wasSelling) Notify(OnSellingChanged, false);
    }

    public bool TryToggleManualSale()
    {
        if (Phase != GamePhase.Daytime || !GameplayAccess.CanInteract || FinalBattleController.FreezesVillage) return false;
        _manualSaleEnabled = !_manualSaleEnabled;
        Notify(OnSellingChanged, IsSelling);
        GameSaveController.RequestSave();
        return true;
    }

    public void RestDayTimer() => TimeLeft = dayDuration;

    private void Update()
    {
        EvaluateGameOver();
        if (GameSaveController.IsRestoring || FinalBattleController.FreezesVillage || Phase != GamePhase.Daytime || GameTimeController.IsSimulationPaused) return;
        TimeLeft = Mathf.Max(0f, TimeLeft - Time.deltaTime);
        if (TimeLeft <= 0f) StartNight();
    }

    private bool TransitionTo(GamePhase next)
    {
        if (Phase == next) return false;
        bool valid = next == GamePhase.GameOver ||
            (Phase == GamePhase.Daytime && next == GamePhase.NightStarting) ||
            (Phase == GamePhase.NightStarting && (next == GamePhase.AwaitingSale || next == GamePhase.Feeding)) ||
            (Phase == GamePhase.AwaitingSale && next == GamePhase.Feeding) ||
            (Phase == GamePhase.Feeding && next == GamePhase.StartingNextDay) ||
            (Phase == GamePhase.StartingNextDay && next == GamePhase.Daytime);
        if (!valid || Phase == GamePhase.GameOver) return false;
        bool wasSelling = IsSelling;
        Phase = next;
        if (next != GamePhase.Daytime) _manualSaleEnabled = false;
        int version = _cycleVersion;
        Notify(OnPhaseChanged, next);
        if (version == _cycleVersion && wasSelling != IsSelling)
            Notify(OnSellingChanged, IsSelling);
        return version == _cycleVersion && Phase == next;
    }

    public void StartNight()
    {
        if (Phase != GamePhase.Daytime || !isActiveAndEnabled ||
            GameTimeController.IsSimulationPaused || !GameplayAccess.CanInteract) return;
        int version = ++_cycleVersion;
        _settlement = new SavedDay();
        if (!TransitionTo(GamePhase.NightStarting)) return;
        Notify(OnNightStarted);
        if (IsCurrent(version)) StartCoroutine(NightRoutine(version));
    }

    // A listener can restart the game. Do not deliver the old phase/night to later listeners.
    private void Notify(Action handlers)
    {
        if (handlers == null) return;
        int version = _cycleVersion;
        foreach (Action handler in handlers.GetInvocationList())
        {
            if (version != _cycleVersion) break;
            handler();
        }
    }

    private void Notify<T>(Action<T> handlers, T value)
    {
        if (handlers == null) return;
        int version = _cycleVersion;
        foreach (Action<T> handler in handlers.GetInvocationList())
        {
            if (version != _cycleVersion) break;
            handler(value);
        }
    }

    private bool IsCurrent(int version) => version == _cycleVersion &&
        isActiveAndEnabled && Phase != GamePhase.GameOver;

    private IEnumerator NightRoutine(int version)
    {
        if (!_night && Camera.main) _night = NightPresentation.Create(transform, Camera.main);
        if (_night && _settlement.step > 0) _night.RestoreSky(_settlement.step);
        while (IsCurrent(version) && _settlement.step <= 10)
        {
            while (IsCurrent(version) && GameTimeController.IsSimulationPaused) yield return null;
            if (!IsCurrent(version)) yield break;
            var gd = _gameData;
            switch (_settlement.step)
            {
                case 0:
                    if (_night) yield return _night.Sunset();
                    if (!IsCurrent(version)) yield break;
                    _settlement.step = 1;
                    if (gd.CardCount > gd.CardLimit)
                    {
                        if (!TransitionTo(GamePhase.AwaitingSale)) yield break;
                        Notify(OnNeedSellToLimit);
                    }
                    break;
                case 1:
                    if (gd.CardCount > gd.CardLimit) { yield return null; continue; }
                    _settlement.step = 2;
                    if (!TransitionTo(GamePhase.Feeding)) yield break;
                    break;
                case 2:
                    _settlement.residents = gd.PlayerCount;
                    _settlement.step = 3;
                    break;
                case 3:
                    if (cardManager == null) cardManager = FindObjectOfType<CardManager>();
                    if (cardManager == null) { CancelCycle(); yield break; }
                    if (_settlement.consumed < _settlement.residents && gd.FoodCount > 0)
                    {
                        int before = gd.FoodCount;
                        var kind = gd.BananaCard > 0 ? CardId.Banana : gd.StrawBerryCard > 0 ? CardId.StrawBerry : CardId.Bread;
                        var food = EndingInventory.Cards(kind).FirstOrDefault();
                        if (_night)
                        {
                            // Starvation removes residents from the front of the inventory.
                            var diner = EndingInventory.Cards(CardId.Player).Reverse().ElementAtOrDefault(_settlement.consumed);
                            yield return _night.Serve(food, diner, _settlement.residents);
                            if (!IsCurrent(version)) yield break;
                        }
                        if (food) EndingInventory.Remove(food);
                        else if (kind != CardId.Bread) cardManager.removeCard(kind == CardId.Banana ? 5 : 6);
                        GameManager.Instance?.RecalculateTotals();
                        if (!IsCurrent(version)) yield break;
                        if (gd.FoodCount < before) _settlement.consumed++;
                        else _settlement.step = 4;
                    }
                    else _settlement.step = 4;
                    break;
                case 4:
                    if (_night && _night.Serving) { yield return null; continue; }
                    if (_settlement.consumed + _settlement.deaths < _settlement.residents && gd.PlayerCount > 0)
                    {
                        if (_night)
                        {
                            yield return _night.Hunger(EndingInventory.Cards(CardId.Player).FirstOrDefault(),
                                _settlement.residents - _settlement.consumed);
                            if (!IsCurrent(version)) yield break;
                        }
                        _settlement.deaths++;
                        cardManager.removeCard(20);
                    }
                    else _settlement.step = 5;
                    break;
                case 5:
                    _settlement.step = 6;
                    gd.SetWorker(Mathf.Min(gd.Woker, gd.PlayerCount));
                    GameManager.Instance?.RecalculateTotals();
                    if (IsCurrent(version)) GameplayEvents.RaiseFeedingCompleted(new FeedingResult(_settlement.residents, _settlement.consumed, gd.FoodCount));
                    break;
                case 6:
                    if (_night) yield return _night.Summary(gd.Day + 1, _settlement, gd.FoodCount);
                    if (!IsCurrent(version)) yield break;
                    _settlement.step = 7;
                    Notify(OnAfterFeed);
                    break;
                case 7:
                    _settlement.step = 8;
                    if (!TransitionTo(GamePhase.StartingNextDay)) yield break;
                    break;
                case 8:
                    _settlement.step = 9;
                    gd.NextDay();
                    break;
                case 9:
                    if (_night)
                    {
                        yield return _night.Morning(gd.Day + 1, gd.Card, IsRaidDay(gd));
                        if (!IsCurrent(version)) yield break;
                        _night.Clear(interrupted: false);
                    }
                    _settlement.step = 10;
                    SpawnEnemiesForDay(gd);
                    break;
                case 10:
                    RestDayTimer();
                    GameManager.Instance?.RecalculateTotals();
                    if (!IsCurrent(version)) yield break;
                    if (TransitionTo(GamePhase.Daytime) && IsCurrent(version)) Notify(OnNightFinished);
                    GameSaveController.RequestSave();
                    yield break;
            }
            GameSaveController.RequestSave();
            yield return null;
        }
    }

    private bool IsRaidDay(GameData gd)
    {
        return gd != null && !FinalBattleController.FreezesVillage &&
            ((!gd.FirstNightEnemySpawned && gd.Day == firstEnemyDay) ||
             (recurringEnemyDayInterval > 0 && gd.Day > firstEnemyDay && gd.Day % recurringEnemyDayInterval == 0));
    }

    private void SpawnEnemiesForDay(GameData gd)
    {
        if (!IsRaidDay(gd)) return;
        bool isFirstEnemyDay = gd.Day == firstEnemyDay;

        int growthStep = enemyGrowthDayInterval > 0
            ? Mathf.Max(0, gd.Day / enemyGrowthDayInterval)
            : 0;

        int spawnCount = baseEnemySpawnCount + growthStep;

        int wave = isFirstEnemyDay ? 0 : gd.Day / recurringEnemyDayInterval - firstEnemyDay / recurringEnemyDayInterval;
        for (int i = 0; i < spawnCount; i++)
        {
            SpawnEnemy(SelectEnemy(wave, i), growthStep, i);
            gd.EnemyCount += 1;
        }

        if (isFirstEnemyDay)
            gd.FirstNightEnemySpawned = true;
        GameplayEvents.RaiseEnemiesSpawned(spawnCount);
    }

    private GameObject SelectEnemy(int wave, int slot)
    {
        if (wave == 0 || recurringEnemies.Length == 0) return enemyPrefab;
        // Introduce bat, snake/boar and wolf/raider, then rotate through the roster.
        int first = wave == 1 ? 0 : wave == 2 ? 1 : wave == 3 ? 3 : wave + 1;
        var selected = recurringEnemies[(first + slot) % recurringEnemies.Length];
        return selected ? selected : enemyPrefab;
    }

    private void SpawnEnemy(GameObject prefab, int healthGrowth, int spawnIndex)
    {
        var gd = DataController.instance.gameData;
        gd.EnsureRuntimeDefaults();

        Vector3 spawnPosition =
            CardSpawnPositionFinder.FindAvailablePosition(gd.Card) +
            new Vector3(spawnIndex * 0.85f, 1.25f, 0f);

        var stats = CreateEnemy(prefab ? prefab : FindEnemyPrefab("DefaultEnemy"), spawnPosition);
        if (prefab) stats.AddSpawnGrowth(healthGrowth);
        else stats.Configure(baseEnemyHealth + healthGrowth, baseEnemyAttack);
    }

    private EnemyCombatStats CreateEnemy(GameObject prefab, Vector3 position)
    {
        var enemy = Instantiate(prefab, position, Quaternion.identity, enemyParent);
        enemy.name = "Enemy";
        var stats = enemy.GetComponent<EnemyCombatStats>() ?? enemy.AddComponent<EnemyCombatStats>();
        stats.SaveKind = prefab.name;
        if (!enemy.GetComponent<EnemyAI>()) enemy.AddComponent<EnemyAI>();
        return stats;
    }
}

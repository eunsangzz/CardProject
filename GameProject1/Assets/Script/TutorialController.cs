using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class TutorialController : MonoBehaviour
{
    [SerializeField] private TutorialScenario scenario;
    public bool IsRunning { get; private set; }
    public TutorialStep CurrentStep => _progress?.Current(scenario)?.Step ?? TutorialStep.Complete;
    private TutorialProgress _progress;
    private GuidedPurchaseSequence _purchases;
    private DayNightManager _dayNight;
    private TutorialView _view;
    private UImanager _ui;
    private HUDManager _hud;
    private IDisposable _noticePause;
    private bool _started, _forceThisSession, _nightShown, _enemyShown, _saleShown, _completedMessage;
    private float _nextRefresh;
    private string _settlement = "";
    private readonly Queue<SavedNotice> _notices = new Queue<SavedNotice>();
    private SavedNotice _notice;

    public SavedTutorial CaptureState() => new SavedTutorial
    {
        version = scenario.Version, running = IsRunning, forced = _forceThisSession,
        history = _progress?.CaptureState() ?? new TutorialHistory(), purchaseIndex = _purchases?.Index ?? 0,
        nightShown = _nightShown, enemyShown = _enemyShown, saleShown = _saleShown,
        completedMessage = _completedMessage, settlement = _settlement,
        hasNotice = _notice != null, notice = _notice == null ? null : SaveCopy.Of(_notice), queued = new List<SavedNotice>(_notices)
    };
    public void RestoreState(SavedTutorial state)
    {
        if (state.version != scenario.Version) throw new System.IO.InvalidDataException("튜토리얼 버전이 달라 이어갈 수 없습니다.");
        ReleaseGuidance();
        _progress = new TutorialProgress(); _progress.RestoreState(state.history);
        _purchases = new GuidedPurchaseSequence(scenario.GuidedPurchases); _purchases.RestoreIndex(state.purchaseIndex);
        IsRunning = state.running; _forceThisSession = state.forced;
        _nightShown = state.nightShown; _enemyShown = state.enemyShown; _saleShown = state.saleShown;
        _completedMessage = state.completedMessage; _settlement = state.settlement;
        _notice = state.hasNotice ? state.notice : null; _notices.Clear();
        foreach (var notice in state.queued) _notices.Enqueue(notice);
        if (!IsRunning) { if (_completedMessage) _view.ShowCompleted(); else _view.HideGuide(); return; }
        CardPurchasePolicy.Guidance = _purchases;
        if ((_notice != null && _notice.Pauses) || CurrentStep == TutorialStep.Welcome)
            _noticePause = GameTimeController.AcquirePause();
        Refresh();
    }

    private void Start()
    {
        if (scenario == null) scenario = Resources.Load<TutorialScenario>("Tutorial/FirstPlay");
        if (scenario == null || scenario.Lessons.Length == 0)
        {
            Debug.LogError("First-play tutorial scenario is missing.", this);
            enabled = false;
            return;
        }
        _dayNight = DayNightManager.Instance;
        _ui = FindObjectOfType<UImanager>();
        _hud = FindObjectOfType<HUDManager>();
        _view = TutorialView.Create();
        _view.Confirmed += Confirm;
        _view.Skipped += Skip;
        _forceThisSession = GameSessionLauncher.ConsumeTutorialRequest();
        _started = true;
        Subscribe();
        if (!GameSaveController.IsRestoring) BeginSession();
    }

    private void OnEnable()
    {
        if (!_started) return;
        Subscribe();
        if (IsRunning)
        {
            CardPurchasePolicy.Guidance = _purchases;
            if ((_notice != null && _notice.Pauses) || CurrentStep == TutorialStep.Welcome)
                _noticePause = GameTimeController.AcquirePause();
            Refresh();
        }
    }

    private void Subscribe()
    {
        GameplayEvents.PackOpened += PackOpened;
        GameplayEvents.Sold += Sold;
        GameplayEvents.WorkCompleted += Worked;
        GameplayEvents.FeedingCompleted += Fed;
        GameplayEvents.EnemiesSpawned += EnemiesSpawned;
        GameplayEvents.BattleFinished += BattleFinished;
        GameplayEvents.SessionReset += BeginSession;
        if (_dayNight == null) return;
        _dayNight.OnNightStarted += NightStarted;
        _dayNight.OnNightFinished += NightFinished;
        _dayNight.OnNeedSellToLimit += NeedSale;
        _dayNight.OnPhaseChanged += PhaseChanged;
    }

    private void OnDisable()
    {
        if (!_started) return;
        GameplayEvents.PackOpened -= PackOpened;
        GameplayEvents.Sold -= Sold;
        GameplayEvents.WorkCompleted -= Worked;
        GameplayEvents.FeedingCompleted -= Fed;
        GameplayEvents.EnemiesSpawned -= EnemiesSpawned;
        GameplayEvents.BattleFinished -= BattleFinished;
        GameplayEvents.SessionReset -= BeginSession;
        if (_dayNight != null)
        {
            _dayNight.OnNightStarted -= NightStarted;
            _dayNight.OnNightFinished -= NightFinished;
            _dayNight.OnNeedSellToLimit -= NeedSale;
            _dayNight.OnPhaseChanged -= PhaseChanged;
        }
        ReleaseGuidance();
        _view?.HideGuide();
    }

    private void OnDestroy()
    {
        if (_view != null) Destroy(_view.gameObject);
    }

    private void BeginSession()
    {
        ReleaseGuidance();
        _notices.Clear();
        _notice = null;
        _nightShown = _enemyShown = _saleShown = _completedMessage = false;
        _settlement = "";
        _progress = new TutorialProgress();
        _purchases = new GuidedPurchaseSequence(scenario.GuidedPurchases);
        IsRunning = _forceThisSession || TutorialPreferences.ShouldAutoStart(scenario.Version);
        if (!IsRunning) { _view.HideGuide(); return; }
        CardPurchasePolicy.Guidance = _purchases;
        _noticePause = GameTimeController.AcquirePause();
        Refresh();
    }

    public void Confirm()
    {
        GameSaveController.RequestSave();
        if (_completedMessage) { _completedMessage = false; _view.HideGuide(); return; }
        if (!IsRunning) return;
        _noticePause?.Dispose();
        _noticePause = null;
        if (_notice != null) _notice = null;
        else if (CurrentStep == TutorialStep.Welcome) _progress.ConfirmWelcome();
        ShowNextNotice();
        Refresh();
    }

    public void Skip()
    {
        GameSaveController.RequestSave();
        if (!IsRunning) return;
        TutorialPreferences.Finish(scenario.Version, true);
        StopGuidance();
    }

    private void StopGuidance()
    {
        IsRunning = false;
        _notices.Clear();
        _notice = null;
        ReleaseGuidance();
        _view.HideGuide();
    }

    private void ReleaseGuidance()
    {
        _noticePause?.Dispose();
        _noticePause = null;
        if (ReferenceEquals(CardPurchasePolicy.Guidance, _purchases))
            CardPurchasePolicy.Guidance = null;
    }

    private void PackOpened(PackResult result)
    { if (IsRunning) { _progress.RecordPack(result); Refresh(); } }
    private void Sold(TradeResult result)
    { if (IsRunning) { _progress.RecordSale(result); Refresh(); } }
    private void Worked(WorkResult result)
    { if (IsRunning) { _progress.RecordWork(result, DataController.instance.gameData); Refresh(); } }
    private void BattleFinished(BattleResult result)
    { if (IsRunning) { _progress.RecordBattle(result); Refresh(); } }
    private void NightFinished()
    { if (IsRunning) { _progress.RecordNight(); Refresh(); } }
    private void Fed(FeedingResult result)
    {
        if (!IsRunning) return;
        _settlement = $"밤 정산: 주민 {result.ResidentsBefore}명 / 소비 {result.FoodConsumed}개 / 남은 음식 {result.FoodRemaining}개";
        Refresh();
    }

    private void NightStarted()
    {
        if (!IsRunning || _nightShown) return;
        _nightShown = true;
        var gd = DataController.instance.gameData;
        string body = scenario.FirstNightBody.Replace("{players}", gd.PlayerCount.ToString())
            .Replace("{food}", gd.FoodCount.ToString())
            .Replace("{remaining}", Mathf.Max(0, gd.FoodCount - gd.PlayerCount).ToString())
            .Replace("{shortage}", Mathf.Max(0, gd.PlayerCount - gd.FoodCount).ToString());
        QueueNotice(scenario.FirstNightTitle, body, TutorialTarget.Food, true);
    }

    private void NeedSale()
    {
        if (!IsRunning || _saleShown) return;
        _saleShown = true;
        QueueNotice("카드 보유 제한", scenario.SaleBody, TutorialTarget.CardLimit, false);
    }

    private void EnemiesSpawned(int count)
    {
        if (!IsRunning || _enemyShown || count <= 0 || GameplayAccess.IsGameOver) return;
        _enemyShown = true;
        string body = scenario.FirstEnemyBody;
        EnemyCombatStats enemy = FindObjectOfType<EnemyCombatStats>();
        ResidentCombatStats resident = null;
        foreach (var candidate in FindObjectsOfType<ResidentCombatStats>())
        {
            if (!candidate.IsInitialized || candidate.IsDead) continue;
            if (resident == null) resident = candidate;
            int before = candidate.AttackPower;
            if (!candidate.TryEquipWeapon(scenario.FirstBattleWeapon)) continue;
            resident = candidate;
            body += "\n\n" + scenario.FirstBattleGiftBody
                .Replace("{weapon}", ResidentCombatStats.GetWeaponName(candidate.WeaponType))
                .Replace("{before}", before.ToString())
                .Replace("{after}", candidate.AttackPower.ToString())
                .Replace("{bonus}", (candidate.AttackPower - before).ToString());
            break;
        }
        if (resident != null)
            body += $"\n주민: 공격 {resident.AttackPower} / 체력 {resident.CurrentHealth}";
        if (enemy != null)
            body += $"\n적: 공격 {enemy.AttackPower} / 체력 {enemy.CurrentHealth}";
        body += "\n" + scenario.FirstBattleContinueBody;
        QueueNotice(scenario.FirstEnemyTitle, body, TutorialTarget.Enemies, true);
    }

    private void PhaseChanged(GamePhase phase)
    {
        if (phase == GamePhase.GameOver)
        {
            // A failed run does not mark the profile tutorial as complete.
            if (IsRunning) StopGuidance();
            _completedMessage = false;
            _view?.HideGuide();
            return;
        }
        if (IsRunning && _notice != null && _notice.Target == TutorialTarget.CardLimit &&
            phase != GamePhase.AwaitingSale) Confirm();
    }

    private void QueueNotice(string title, string body, TutorialTarget target, bool pauses)
    {
        // Urgent night/enemy information takes priority over ordinary objectives.
        _notices.Enqueue(new SavedNotice { Title = title, Body = body, Target = target, Pauses = pauses });
        ShowNextNotice();
        Refresh();
    }

    private void ShowNextNotice()
    {
        if (_notice != null || _notices.Count == 0) return;
        _noticePause?.Dispose();
        _noticePause = null;
        _notice = _notices.Dequeue();
        if (_notice.Pauses) _noticePause = GameTimeController.AcquirePause();
    }

    private void Update()
    {
        if (!IsRunning || Time.unscaledTime < _nextRefresh) return;
        _nextRefresh = Time.unscaledTime + 0.25f;
        Refresh();
    }

    private void Refresh()
    {
        if (!IsRunning || _view == null) return;
        if (_notice != null)
        {
            _view.Show(_notice.Title, _notice.Body, "상황 안내", true, _notice.Pauses);
            _view.SetHighlights(FindTargets(_notice.Target));
            return;
        }
        TutorialLesson lesson = _progress.Current(scenario);
        if (lesson == null)
        {
            TutorialPreferences.Finish(scenario.Version, false);
            StopGuidance();
            _completedMessage = true;
            _view.ShowCompleted();
            return;
        }
        bool welcome = lesson.Step == TutorialStep.Welcome;
        if (welcome && _noticePause == null) _noticePause = GameTimeController.AcquirePause();
        string body = lesson.Body;
        var gd = DataController.instance.gameData;
        if (!welcome && _purchases.TryPeek(out CardId next))
            body += $"\n다음 숲속 팩 개봉 시 {CardName(next)} 보장 ({CardPurchasePolicy.Price}골드)";
        if (lesson.Step == TutorialStep.GatherMaterials || lesson.Step == TutorialStep.CraftTimber)
            body += $"\n제재소 재료: 목재 {gd.WoodCard}/3 · 석재 {gd.StoneCard}/1\n부족한 재료는 나무·바위를 주민과 겹쳐 얻으세요.";
        if (lesson.Step == TutorialStep.GatherWood)
            body += "\n작업 중에는 주민을 쓸 수 없습니다. 스페이스로 정지·재개하거나 우측 위에서 배속을 바꿔보세요.";
        if (!welcome && gd.FoodCount < gd.PlayerCount)
            body += $"\n밤까지 음식 {gd.PlayerCount - gd.FoodCount}개가 더 필요합니다.";
        if (lesson.Step == TutorialStep.SurviveNight || lesson.Step == TutorialStep.WinBattle)
        {
            body += $"\n현재 생존일: {gd.Day}";
            body += string.IsNullOrEmpty(_settlement) ? "" : "\n" + _settlement;
        }
        int completed = 0;
        foreach (var entry in scenario.Lessons) if (_progress.IsComplete(entry)) completed++;
        _view.Show(lesson.Title, body, $"첫 플레이 · {completed}/{scenario.Lessons.Length}", welcome, welcome);
        _view.SetHighlights(FindTargets(lesson.Target));
    }

    private List<Transform> FindTargets(TutorialTarget target)
    {
        var targets = new List<Transform>();
        var merchant = MerchantStall.Instance;
        if (merchant)
        {
            if (target == TutorialTarget.Buy)
            {
                foreach (var pack in EndingInventory.Cards(CardId.ForestPack)) targets.Add(pack.transform);
                if (targets.Count == 0) targets.Add(merchant.Deck);
            }
            if (target == TutorialTarget.Sell || target == TutorialTarget.CardLimit) targets.Add(merchant.Basket);
        }
        if (target == TutorialTarget.Craft && _ui && _ui.craftUiBtn) targets.Add(_ui.craftUiBtn.transform);
        if (_hud != null)
        {
            if (target == TutorialTarget.Resident)
            {
                if (_hud.FoodAnchor != null) targets.Add(_hud.FoodAnchor);
                if (_hud.TimerAnchor != null) targets.Add(_hud.TimerAnchor);
            }
            Transform hud = target == TutorialTarget.Food ? _hud.FoodAnchor :
                target == TutorialTarget.Timer ? _hud.TimerAnchor :
                target == TutorialTarget.CardLimit ? _hud.CardCountAnchor : null;
            if (hud != null) targets.Add(hud);
        }
        if (target == TutorialTarget.Enemies)
        {
            foreach (var enemy in FindObjectsOfType<EnemyCombatStats>()) targets.Add(enemy.transform);
            foreach (var resident in FindObjectsOfType<ResidentCombatStats>()) targets.Add(resident.transform);
        }
        else
        {
            foreach (var identity in FindObjectsOfType<CardIdentity>())
            {
                CardId id = identity.cardId;
                bool match = (target == TutorialTarget.Resident && id == CardId.Player) ||
                    (target == TutorialTarget.Tree && (id == CardId.Tree || id == CardId.Player)) ||
                    ((target == TutorialTarget.Wood || target == TutorialTarget.Sell) && id == CardId.Wood) ||
                    (target == TutorialTarget.BananaTree && (id == CardId.BananaTree || id == CardId.Player)) ||
                    (target == TutorialTarget.Materials && (id == CardId.Tree || id == CardId.Rock || id == CardId.Wood || id == CardId.Stone)) ||
                    (target == TutorialTarget.Craft && (id == CardId.Player || id == CardId.Wood || id == CardId.Stone));
                if (match) targets.Add(identity.transform);
            }
        }
        if (targets.Count == 0 && merchant &&
            (target == TutorialTarget.Tree || target == TutorialTarget.BananaTree || target == TutorialTarget.Materials))
            targets.Add(merchant.Deck);
        return targets;
    }

    private static string CardName(CardId id)
    {
        switch (id)
        {
            case CardId.Tree: return "나무";
            case CardId.BananaTree: return "바나나나무";
            case CardId.Rock: return "바위";
            default: return id.ToString();
        }
    }
}

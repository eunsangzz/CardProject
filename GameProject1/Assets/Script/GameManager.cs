using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    [Header("Dev")]
    [SerializeField] private bool resetOnStart = true; //세이브 적용시 fasle

    [Header("Board")]
    [SerializeField] private Camera boardCamera;
    [SerializeField] private SpriteRenderer ground;
    private float _baseCameraSize;
    private Vector3 _baseGroundScale;
    private const float BaseBoardScale = 1.08f;
    public float BoardScale { get; private set; } = BaseBoardScale;

    private GameData _gd;
    private float _nextStackCheck;
    public bool IsResetting { get; private set; }

    private void Awake()
    {
        if (Instance != null && Instance != this) //싱글톤
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        if (boardCamera) _baseCameraSize = boardCamera.orthographicSize;
        if (ground) _baseGroundScale = ground.transform.localScale;
        GameSaveController.PrepareSceneEntry();
        // This object also owns scene UI and card references.

        _gd = DataController.instance.gameData;
        _gd.EnsureRuntimeDefaults();

        if (resetOnStart && !GameSaveController.IsRestoring)
            resetForNewGame();
    }

    // Start is called before the first frame update
    private void Start()
    {
        FinalBattleController.Ensure();
        gameObject.AddComponent<EndingUI>();
        if (!GameSaveController.IsRestoring) RecalculateTotals();
        var factory = FindObjectOfType<CardFactory>();
        if (factory != null && factory.HasPrefab(CardId.Player))
        {
            MerchantStall.Create(FindObjectOfType<CardManager>(), RuntimeStackUiLayout.ResolveScreenUiCanvas());
            StartCoroutine(gameObject.AddComponent<GameSaveController>().Initialize());
        }
    }

    private void LateUpdate()
    {
        // Newly produced cards and cards returning from work can also land next to a match.
        if (Time.unscaledTime < _nextStackCheck) return;
        _nextStackCheck = Time.unscaledTime + .15f;
        CardStackService.TryStackNearby(_gd.Card);
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            GameplayEvents.BeginSession();
            Instance = null;
        }
    }

    private void LoadMainSecne()
    {
        SceneManager.LoadScene(GameSessionLauncher.StartScene);
    }

    public void resetForNewGame()
    {
        IsResetting = true;
        GameplayEvents.BeginSession();
        DayNightManager.Instance?.PrepareForNewGame();
        foreach (var manager in FindObjectsOfType<CardManager>()) manager.StopAllCoroutines();
        foreach (var manager in FindObjectsOfType<CraftManager>()) manager.StopAllCoroutines();
        CardWorkService.ResetSession();
        CardStackService.ResetSession();
        TurnBattleManager.ResetSession();

        _gd.storeUpgrade = 0;
        _gd.merchantRequest = MerchantRequestStage.Locked;

        _gd.WoodCard = 0;
        _gd.StoneCard = 0;
        _gd.TreeCard = 0;
        _gd.RockCard = 0;

        _gd.BananaTreeCard = 0;
        _gd.BananaCard = 0;

        _gd.StrawBerryTreeCard = 0;
        _gd.StrawBerryCard = 0;

        _gd.BranchCard = 0;
        _gd.BrickCard = 0;
        _gd.PanelCard = 0;

        _gd.IronCard = 0;
        _gd.IronIngotCard = 0;

        _gd.GoldCard = 0;
        _gd.GoldIngotCard = 0;

        _gd.ForgeCard = 0;
        _gd.TimberCard = 0;
        _gd.MineCard = 0;
        _gd.KitchenCard = 0;
        _gd.ArmoryCard = 0;

        _gd.HouseCard = 0;

        // 게임 진행/경제
        _gd.SetGold(10);
        _gd.WarehouseBonus = 0;
        _gd.SetCardLimit(15);
        FinalBattleController.ResetSession();
        _gd.SetCardCount(0);

        _gd.SetPlayer(1);
        _gd.EnemyCount = 0;
        _gd.SetDay(0);
        _gd.Stage = 1;

        _gd.BossStage = false;
        _gd.Boss1Hp = 45;
        _gd.Boss2Hp = 70;

        _gd.SetWorker(1);

        // 상태 플래그
        _gd.Skill = false;
        _gd.Fight = false;
        _gd.FirstNightEnemySpawned = false;

        // 런타임 카드 리스트는 “비우기”만 하고 새 리스트로 덮어쓰지 않음
        _gd.EnsureRuntimeDefaults();
        _gd.Card.Clear();

        RecalculateTotals();
        DayNightManager.Instance?.ResetDayCycle();
        GameTimeController.ResetForNewGame();
        IsResetting = false;
        GameplayEvents.RaiseSessionReset();
    }

    private static int ComputeFoodCount(GameData gd)
    {
        return gd.BananaCard + gd.StrawBerryCard;
    }

    public void RecalculateTotals()
    {
        // Rebuilding inventory on Continue also unlocks the request for existing sawmills.
        if (_gd.TimberCard > 0 && _gd.merchantRequest == MerchantRequestStage.Locked)
            _gd.merchantRequest = MerchantRequestStage.BrokenCart;

        _gd.SetFood(_gd.BananaCard + _gd.StrawBerryCard + EndingInventory.Count(CardId.Bread));

        int total =
            _gd.WoodCard +
            _gd.StoneCard +
            _gd.TreeCard +
            _gd.RockCard +
            _gd.BananaTreeCard +
            _gd.BananaCard +
            _gd.StrawBerryTreeCard +
            _gd.StrawBerryCard +
            _gd.IronCard +
            _gd.GoldCard +
            _gd.BranchCard +
            _gd.IronIngotCard +
            _gd.GoldIngotCard +
            _gd.BrickCard +
            _gd.PanelCard +
            _gd.HouseCard +
            _gd.ForgeCard +
            _gd.TimberCard +
            _gd.MineCard +
            _gd.KitchenCard +
            _gd.ArmoryCard;

        foreach (var card in _gd.Card)
            if (card != null && card.activeInHierarchy && card.TryGetComponent<CardIdentity>(out var identity) &&
                (EndingCatalog.IsExpansion(identity.cardId) || EndingCatalog.IsEquipment(identity.cardId))) total++;
        RefreshWarehouseEffects();
        _gd.SetCardCount(total);
    }

    internal void RefreshWarehouseEffects()
    {
        int warehouses = Mathf.Min(3, EndingInventory.Count(CardId.Warehouse));
        int bonus = warehouses * 15;
        float previous = BoardScale;
        BoardScale = BaseBoardScale * (1f + warehouses * 0.12f);
        if (boardCamera)
        {
            boardCamera.orthographicSize = _baseCameraSize * BoardScale;
            if (ground && ground.sprite)
            {
                float width = 2f * boardCamera.orthographicSize * boardCamera.aspect;
                float fitWidth = width / (ground.sprite.bounds.size.x * _baseGroundScale.x);
                ground.transform.localScale = _baseGroundScale * Mathf.Max(BoardScale, fitWidth);
            }
            if (BoardScale < previous)
                CardStackService.KeepStacksInView(_gd.Card, boardCamera);
        }
        if (bonus != _gd.WarehouseBonus) {
            int limit = Mathf.Max(0, _gd.CardLimit - _gd.WarehouseBonus) + bonus;
            _gd.WarehouseBonus = bonus; _gd.SetCardLimit(limit);
        }
    }
}

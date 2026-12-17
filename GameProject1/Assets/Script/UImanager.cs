using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using TMPro;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

public class UImanager : MonoBehaviour
{
    private const string CookieRunFontResourcesPath = "Fonts/Regular SDF";
    private const string CookieRunFontAssetPath = "Assets/CookieRunFont_TTF/Regular SDF.asset";

    public GameObject Function;

    public GameObject craftUi;
    public GameObject craftListUi;
    public GameObject craftUiBtn;

    public GameObject menuUi;
    public GameObject menuUiBtn;

    public GameObject buyBtn;
    public GameObject SellUi;
    public GameObject SellBtn;

    public GameObject cardInfoUi;
    public GameObject cardSkillUi;

    // 스킬 버튼들(카드별로 1개만 켜기)
    public GameObject treeSkillBtn;
    public GameObject rockSkillBtn;
    public GameObject TimberSkillBtn;
    public GameObject ForgeSkillBtn;
    public GameObject MineSkillBtn;
    public GameObject WoodSkillBtn;
    public GameObject HouseSkillBtn;
    public GameObject bananaTreeBtn;
    public GameObject StrawBerryTreeBtn;

    public GameObject StoreUpBtn;

    // 튜토 UI 패널(텍스트는 HUDManager가 갱신)
    public GameObject tutoInfoUi;
    public GameObject tutoDayUi;
    public GameObject tutoBtnUi;
    public GameObject tutoBuy;
    public GameObject tutoSell;
    public GameObject tutoCraft;
    public GameObject tutoDay;
    public GameObject tutoStoreUp;
    public GameObject tutoStart;

    private GameObject runtimeRecipeUi;
    private TMP_FontAsset cookieRunFont;

    // 카드 정보 UI 텍스트(이건 HUD가 아니라 카드 클릭 정보라 UImanager가 유지)
    public TextMeshProUGUI CardInfoText;
    public TextMeshProUGUI CardNameText;

    public GameObject ErrorMessage;
    public TextMeshProUGUI ErrorMessageText;

    public GameObject GameOverMessage;
    [UnityEngine.Serialization.FormerlySerializedAs("tutoEndUI")]
    public GameObject GameClearMessage;


    // [CHANGED] DayNightManager 참조(밤 시작 이벤트만 UI에서 사용)
    [SerializeField] private DayNightManager dayNight;
    [SerializeField] private CardManager cardManager;

    // Card details for the selected board card.
    private readonly Dictionary<CardId, (string displayName, string desc)> _cardInfoMap
        = new Dictionary<CardId, (string, string)>();

    private bool _started;

    private void Start()
    {
        HideLegacyTutorial();
        SetActiveIfExists(SellBtn, false);
        SetActiveIfExists(buyBtn, false);
        SetActiveIfExists(StoreUpBtn, false);
        SetActiveIfExists(SellUi, false);
        LayoutCardInfo();
        SetActiveIfExists(cardInfoUi, false);
        InitCardInfoMap();
        SetActiveIfExists(cardSkillUi, false);
        if (cardManager == null) cardManager = FindObjectOfType<CardManager>();
        if (dayNight == null) dayNight = DayNightManager.Instance;
        _started = true;
        BindState();
    }

    private void OnEnable() { if (_started) BindState(); }
    private void OnDisable()
    {
        if (dayNight == null) return;
        dayNight.OnPhaseChanged -= ApplyPhase;
    }

    private void BindState()
    {
        if (dayNight == null) dayNight = DayNightManager.Instance;
        if (dayNight == null) return;
        dayNight.OnPhaseChanged -= ApplyPhase;
        dayNight.OnPhaseChanged += ApplyPhase;
        ApplyPhase(dayNight.Phase);
    }

    private void ApplyPhase(GamePhase phase)
    {
        bool daytime = phase == GamePhase.Daytime;
        SetActiveIfExists(craftUiBtn, daytime);
        SetActiveIfExists(GameOverMessage, phase == GamePhase.GameOver);
        if (!daytime)
        {
            SetActiveIfExists(craftUi, false);
            SetActiveIfExists(runtimeRecipeUi, false);
            SetActiveIfExists(cardInfoUi, false);
            SetActiveIfExists(cardSkillUi, false);
        }
        if (phase == GamePhase.GameOver) HideLegacyTutorial();
    }

    private void HideLegacyTutorial()
    {
        foreach (var panel in new[] { tutoInfoUi, tutoDayUi, tutoBtnUi, tutoBuy,
            tutoSell, tutoCraft, tutoDay, tutoStoreUp, tutoStart })
            SetActiveIfExists(panel, false);
    }

    private void Update()
    {
        if (!GameplayAccess.CanStartDayAction) return;
        var gd = DataController.instance.gameData;
        SetActiveIfExists(GameClearMessage, false);
        if (!gd.Skill) SetActiveIfExists(cardSkillUi, false);
        CardInfo();
    }

    // ===== UI 버튼들 =====
    public void CraftUiBtn()
    {
        if (!GameplayAccess.CanStartDayAction) return;
        SetActiveIfExists(craftUi, false);
        SetActiveIfExists(craftListUi, false);

        if (IsActive(runtimeRecipeUi))
        {
            SetActiveIfExists(runtimeRecipeUi, false);
            return;
        }

        ShowRuntimeRecipeUi();
        SetActiveIfExists(cardInfoUi, false);
    }

    public void CraftUiCloseBtn()
    {
        SetActiveIfExists(craftUi, false);
        SetActiveIfExists(runtimeRecipeUi, false);
        if (dayNight != null) ApplyPhase(dayNight.Phase);
    }

    public void CardSkillCloseBtn()
    {
        SetActiveIfExists(cardSkillUi, false);
    }

    public void MenuUiBtn()
    {
        TutorialView guide = FindObjectOfType<TutorialView>();
        if (guide != null) { guide.OpenMenu(); return; }
        SetActiveIfExists(menuUi, true);
        SetActiveIfExists(menuUiBtn, false);
    }

    public void MenuUiCloseBtn()
    {
        SetActiveIfExists(menuUi, false);
        SetActiveIfExists(menuUiBtn, true);
    }

    public void ErrorMessageClose()
    {
        SetActiveIfExists(ErrorMessage, false);
    }

    // ===== 공통 유틸 ==

    private bool TryRaycastCardUnderMouse(out GameObject hitObj)
    {
        hitObj = null;

        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            return false;

        Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
        if (!Physics.Raycast(ray, out RaycastHit hit)) return false;

        hitObj = hit.transform.gameObject;
        return hitObj != null;
    }

    private void LayoutCardInfo()
    {
        if (cardInfoUi == null) return;
        var panel = cardInfoUi.GetComponent<RectTransform>();
        if (panel == null) return;
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(1, 0);
        panel.anchoredPosition = new Vector2(-20, 95);
        panel.sizeDelta = new Vector2(380, 320);
        LayoutCardInfoText(CardNameText, 24, 24, 44);
        LayoutCardInfoText(CardInfoText, 24, 78, 218);
    }

    private static void LayoutCardInfoText(TextMeshProUGUI text, float x, float y, float height)
    {
        if (text == null) return;
        var rect = text.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(332, height);
        text.enableAutoSizing = true;
        text.fontSizeMin = 16;
        text.fontSizeMax = 24;
        text.alignment = TextAlignmentOptions.TopLeft;
        text.raycastTarget = false;
    }

    // ===== CardInfo 데이터/표시 =====
    private void InitCardInfoMap()
    {
        _cardInfoMap.Clear();

        _cardInfoMap[CardId.Wood] = ("목재", "가장 기본재료 나무를 벌목해 얻는다. 여러가지 제작품에 재료로 사용가능하다.");
        _cardInfoMap[CardId.Stone] = ("돌", "가장 기본재료 암석을 채광해 얻는다. 여러가지 제작품에 재료로 사용가능하다.");
        _cardInfoMap[CardId.Tree] = ("나무", "벌목하면 목재를 얻을 수 있다. 지금은 아무것도 아니지");
        _cardInfoMap[CardId.Rock] = ("바위", "주민을 올리면 돌 2개를 얻습니다.");
        _cardInfoMap[CardId.House] = ("집", $"주민 2명을 올리면 {GuideCommands["House"].GoldCost}골드를 쓰고 {CommandTime("House")} 뒤 주민 1명이 늘어납니다.");
        _cardInfoMap[CardId.Warehouse] = ("창고", "한 채마다 카드 한도가 15장 늘고 맵이 넓어집니다. 최대 3채까지 적용됩니다.");

        _cardInfoMap[CardId.BananaTree] = ("바나나나무", "채집을 하면 바나나를 얻을 수 있다.");
        _cardInfoMap[CardId.Banana] = ("바나나", "기본음식 그냥도 먹을 수 있지만 요리해서 먹으면 더욱 배부르다.");

        _cardInfoMap[CardId.StrawBerryTree] = ("딸기나무", "채집을 하면 딸기를 얻을 수 있다.");
        _cardInfoMap[CardId.StrawBerry] = ("딸기", "기본음식 그냥도 먹을 수 있지만 요리해서 먹으면 더욱 배부르다.");

        _cardInfoMap[CardId.Brick] = ("벽돌", "돌을 가공해 만든 벽돌 튼튼하다.");
        _cardInfoMap[CardId.Panel] = ("판자", "목재를 가공해 만드는 판때기 집만들때 사용한다");
        _cardInfoMap[CardId.Branch] = ("나뭇가지", "목재를 손질해 얻은 나뭇가지\n화로의 연료로 사용한다.");

        _cardInfoMap[CardId.Forge] = ("용광로", "철과 금을 제련할 수 있다.");
        _cardInfoMap[CardId.Mine] = ("벽돌공장", $"돌 2장과 주민을 올리면 {CommandTime("Mine")} 뒤 벽돌 1개를 만듭니다. 1골드 이상 보유해야 합니다.");
        _cardInfoMap[CardId.IronVein] = ("철광맥", $"주민이 {CommandTime("IronVein")} 동안 철광석 3개를 캡니다. 같은 광맥을 겹쳐 연속 채집할 수 있습니다.");
        _cardInfoMap[CardId.GoldVein] = ("금광맥", $"주민이 {CommandTime("GoldVein")} 동안 금광석 2개를 캡니다. 같은 광맥을 겹쳐 연속 채집할 수 있습니다.");
        _cardInfoMap[CardId.LoggingCamp] = ("벌목장", $"주민을 올리면 {EndingCatalog.Find("Expansion:Logging").Duration:0}초마다 목재 1장을 생산합니다. 주민을 끌어내면 멈춥니다.");
        _cardInfoMap[CardId.Quarry] = ("채석장", $"주민을 올리면 {EndingCatalog.Find("Expansion:Quarrying").Duration:0}초마다 돌 1장을 생산합니다. 주민을 끌어내면 멈춥니다.");
        _cardInfoMap[CardId.Kitchen] = ("주방", $"곡물 2장과 주민을 올리면 {EndingCatalog.Find("Expansion:Bread").Timing} 동안 빵 3개를 만듭니다.");
        _cardInfoMap[CardId.Farm] = ("농장", "주민을 올린 뒤 곡물이나 약초를 고르세요.");
        _cardInfoMap[CardId.CharcoalKiln] = ("숯가마", "목재 2장과 주민을 올리면 숯 1개를 만듭니다.");
        _cardInfoMap[CardId.Infirmary] = ("의무소", "약초 2장과 주민을 올리면 치료약 1개를 만듭니다.");
        _cardInfoMap[CardId.Timber] = ("제재소", "목재를 가공해 판자를 만드는 공장");

        _cardInfoMap[CardId.Gold] = ("금광석", "제련을 통해 빛나는 금괴로 만들 수 있다.");
        _cardInfoMap[CardId.GoldIngot] = ("금괴", "비싸게 팔리는 금괴 다른 역할은?");

        _cardInfoMap[CardId.Iron] = ("철광석", "제련을 통해 단단한 철괴를 만들 수 있다.");
        _cardInfoMap[CardId.IronIngot] = ("철괴", "많은 것을 만들 수 있는 기본이면서 최강의 제료");

        _cardInfoMap[CardId.Armory] = ("무기고", "무기와 전투 장비를 제작하고 보관하는 건물이다.");
        _cardInfoMap[CardId.Player] = ("주민", "마을에서 일하고 전투에 참여합니다.");
        foreach (var pack in CardPackCatalog.All)
            _cardInfoMap[pack.Id] = (pack.Title, $"클릭하면 카드 {pack.Count}장이 나옵니다.\n{pack.Contents}");
        foreach (var gear in EquipmentCatalog.All)
            _cardInfoMap[gear.Card] = (EndingCatalog.Name(gear.Card),
                "주민 카드 위에 놓으면 장착됩니다.\n기존 장비는 카드로 돌아옵니다.");
    }

    private void CardInfo()
    {
        if (!Input.GetMouseButtonDown(0)) return;
        if ((dayNight != null && dayNight.IsSelling)) return;

        if (!TryRaycastCardUnderMouse(out GameObject touch))
        {
            SetActiveIfExists(cardInfoUi, false);
            return;
        }

        cardManager?.SetSelectedCard(touch);
        ShowCardInfo(touch);
    }

    public void ShowCardInfo(GameObject touch)
    {
        if (!touch || !touch.TryGetComponent<CardIdentity>(out var ident))
        {
            SetActiveIfExists(cardInfoUi, false);
            return;
        }

        if (_cardInfoMap.TryGetValue(ident.cardId, out var info))
        {
            SetActiveIfExists(cardInfoUi, true);
            if (CardNameText != null) CardNameText.text = info.displayName;
            if (CardInfoText != null)
            {
                var gear = EquipmentCatalog.Find(ident.cardId);
                if (gear == null) CardInfoText.text = info.desc;
                else if (EndingInventory.TryGetArmor(touch, out var armor) && armor.Remaining == 0)
                    CardInfoText.text = $"파손 · 내구도 0/{armor.Maximum}\n마을 공방의 방어구 수리 탭에서 {armor.Cost}골드로 수리한 뒤 장착하세요.";
                else CardInfoText.text = EndingInventory.EquipmentEffect(gear, touch) + "\n" + info.desc;
            }
            if (CardInfoText != null && ident.cardId == CardId.Player &&
                touch.TryGetComponent<ResidentCombatStats>(out var stats) && stats.IsInitialized)
            {
                if (CardNameText != null) CardNameText.text = stats.RoleName;
                CardInfoText.text = $"무기  {ResidentCombatStats.GetWeaponName(stats.WeaponType)}\n" +
                    $"공격력 {stats.AttackPower} (무기 +{stats.WeaponAttackBonus})\n체력 {stats.CurrentHealth} · {EndingInventory.ArmorDescription(stats)}";
            }
        }
        else
        {
            SetActiveIfExists(cardInfoUi, false);
        }
    }

    // ===== 상점 업그레이드 =====
    public void StoreUpgrade()
    {
        if (!EndingInventory.TryUpgradeShop())
            SaveMenuOverlay.ShowMessage($"천막 상점은 {CardPurchasePolicy.UpgradeCost(0)}골드, 고급 상점은 {CardPurchasePolicy.UpgradeCost(1)}골드가 필요합니다.");
    }

    // ===== 씬/게임오버 =====
    public void GameOver()
    {
        GameSessionLauncher.ReturnToMenu();
    }

    public void MainSecne()
    {
        GameSessionLauncher.StartNewGame(false);
    }

    public void StartBtn()
    {
        GameSessionLauncher.StartNewGame(false);
    }

    public void TutoBtn()
    {
        GameSessionLauncher.StartNewGame(true);
    }

    public void Fail() => dayNight?.EnterGameOver();

    public void tutoEndBtn()
    {
        SetActiveIfExists(GameClearMessage, false);
    }

    private void ShowRuntimeRecipeUi()
    {
        if (runtimeRecipeUi == null)
            runtimeRecipeUi = BuildRuntimeRecipeUi();

        EnsureRuntimeRecipeUiCanvasParent();
        SetActiveIfExists(runtimeRecipeUi, true);
        if (runtimeRecipeUi != null)
            runtimeRecipeUi.transform.SetAsLastSibling();
    }

    private GameObject BuildRuntimeRecipeUi()
    {
        Canvas canvas = RuntimeStackUiLayout.ResolveScreenUiCanvas();
        if (canvas == null)
            return null;

        var root = new GameObject("RuntimeRecipeList", typeof(RectTransform));
        var rect = root.GetComponent<RectTransform>();
        rect.SetParent(canvas.transform, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        // The HUD scaler expands from 1920 × 1080. Leave the merchant deck visible.
        rect.anchoredPosition = new Vector2(MerchantStall.Instance ? 276 : 20, -90);
        rect.sizeDelta = new Vector2(340, 904);
        var listPanel = CreateRuntimePanel("RecipeCraftList", rect, new Vector2(340, 680), new Vector2(0, 112));
        var detailPanel = CreateRuntimePanel("RecipeDetail", rect, new Vector2(340, 212), new Vector2(0, -346));
        var title = CreateRuntimeText("RecipeTitle", listPanel.transform, "제작 레시피", 27,
            TextAlignmentOptions.MidlineLeft, PixelUITheme.Gold);
        SetStretch(title.rectTransform, 24, 64, 18, 614);

        TextMeshProUGUI detailText = CreateRuntimeText(
            "RecipeDetailText",
            detailPanel.transform,
            "",
            20f,
            TextAlignmentOptions.TopLeft,
            PixelUITheme.Ink);
        detailText.enableWordWrapping = true;
        detailText.enableAutoSizing = true;
        detailText.fontSizeMin = 16;
        detailText.fontSizeMax = 20;
        SetStretch(detailText.rectTransform, 22f, 22f, 18f, 18f);

        Button closeButton = CreateSmallCloseButton(listPanel.transform);
        closeButton.onClick.AddListener(() => SetActiveIfExists(runtimeRecipeUi, false));

        string[] categories = { "기본", "건설", "생산", "장비" };
        var recipes = new[]
        {
            RecipeEntries,
            EndingCatalog.StackRecipes.Where(r => r.IsBuilding).Select(Describe).ToArray(),
            EndingCatalog.Recipes.Where(r => !r.IsBuilding && r.Station != CardId.Armory).Select(Describe).ToArray(),
            EndingCatalog.Recipes.Where(r => r.Station == CardId.Armory).Select(Describe).ToArray()
        };
        var pages = new RectTransform[categories.Length];
        var tabs = new Button[categories.Length];
        void SelectRecipes(int selected)
        {
            for (int i = 0; i < pages.Length; i++)
            {
                pages[i].gameObject.SetActive(i == selected);
                PixelUITheme.Current.SetAccent(tabs[i], i == selected);
            }
            ShowRecipeDetail(detailText, recipes[selected][0]);
        }
        for (int i = 0; i < categories.Length; i++)
        {
            int page = i;
            pages[i] = new GameObject(categories[i] + " recipes", typeof(RectTransform)).GetComponent<RectTransform>();
            pages[i].SetParent(listPanel.transform, false);
            SetStretch(pages[i], 0, 0, 0, 0);
            tabs[i] = RecipeTab(listPanel.transform, categories[i], (i - 1.5f) * 76);
            tabs[i].onClick.AddListener(() => SelectRecipes(page));
            for (int j = 0; j < recipes[i].Length; j++)
                CreateRecipeButton(pages[i], recipes[i][j], j, recipes[i].Length, detailText);
        }
        SelectRecipes(0);

        return root;
    }

    private void EnsureRuntimeRecipeUiCanvasParent()
    {
        if (runtimeRecipeUi == null)
            return;

        Canvas canvas = RuntimeStackUiLayout.ResolveScreenUiCanvas();
        if (canvas == null)
            return;

        if (runtimeRecipeUi.transform.parent != canvas.transform)
            runtimeRecipeUi.transform.SetParent(canvas.transform, false);
    }

    private GameObject CreateRuntimePanel(
        string name,
        Transform parent,
        Vector2 size,
        Vector2 anchoredPosition,
        bool inset = false)
    {
        GameObject panel = new GameObject(name, typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(parent, false);

        RectTransform rect = panel.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = anchoredPosition;

        if (inset) PixelUITheme.Current.Inset(rect);
        else PixelUITheme.Current.Frame(rect);

        return panel;
    }

    private TextMeshProUGUI CreateRuntimeText(
        string name,
        Transform parent,
        string value,
        float fontSize,
        TextAlignmentOptions alignment,
        Color color)
    {
        GameObject textObject = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(parent, false);

        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.text = value;
        text.fontSize = fontSize;
        text.fontStyle = FontStyles.Bold;
        text.color = color;
        text.alignment = alignment;
        text.raycastTarget = false;

        TMP_FontAsset font = LoadCookieRunFont();
        if (font != null)
            text.font = font;

        return text;
    }

    private static RecipeEntry Describe(EndingRecipe recipe)
    {
        string name = EndingCatalog.Name(recipe.Output);
        string inputs = recipe.Requirements;
        if (recipe.UnlockHint.Length > 0) inputs += "\n" + recipe.UnlockHint;
        var gear = EquipmentCatalog.Find(recipe.Output);
        string title = recipe.IsContinuous ? name + " · 반복 생산" : name;
        if (recipe.IsContinuous) inputs += "\n주민을 끌어내면 생산 중단";
        return new RecipeEntry(title, inputs, gear?.Effect ?? $"{name} {recipe.Quantity}개", recipe.Timing);
    }

    private Button CreateSmallCloseButton(Transform parent)
    {
        GameObject buttonObject = new GameObject(
            "RecipeCloseButton",
            typeof(RectTransform),
            typeof(Image),
            typeof(Button));
        buttonObject.transform.SetParent(parent, false);

        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(1f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(1f, 1f);
        rect.sizeDelta = new Vector2(34f, 34f);
        rect.anchoredPosition = new Vector2(-20f, -24f);

        var button = buttonObject.GetComponent<Button>();
        PixelUITheme.Current.Style(button, icon: true);
        return button;
    }

    private Button RecipeTab(Transform parent, string title, float x)
    {
        var tab = CreateRuntimePanel(title, parent, new Vector2(70, 42), new Vector2(x, 244));
        var button = tab.AddComponent<Button>();
        button.targetGraphic = tab.GetComponent<Image>();
        var text = CreateRuntimeText("Label", tab.transform, title, 18, TextAlignmentOptions.Center, PixelUITheme.Ink);
        SetStretch(text.rectTransform, 6, 6, 0, 0);
        PixelUITheme.Current.Style(button);
        return button;
    }

    private void CreateRecipeButton(
        Transform parent,
        RecipeEntry recipe,
        int index,
        int count,
        TextMeshProUGUI detailText)
    {
        GameObject buttonObject = new GameObject(
            recipe.Title + "Button",
            typeof(RectTransform),
            typeof(Image),
            typeof(Button),
            typeof(EventTrigger));
        buttonObject.transform.SetParent(parent, false);

        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 1f);
        rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        float step = Mathf.Min(48f, Mathf.Floor(530f / count));
        rect.sizeDelta = new Vector2(300f, step - 5f);
        rect.anchoredPosition = new Vector2(0, -130 - index * step);

        Button button = buttonObject.GetComponent<Button>();
        button.onClick.AddListener(() => ShowRecipeDetail(detailText, recipe));

        EventTrigger trigger = buttonObject.GetComponent<EventTrigger>();
        AddEventTrigger(trigger, EventTriggerType.PointerEnter, () => ShowRecipeDetail(detailText, recipe));

        TextMeshProUGUI label = CreateRuntimeText(
            "Label",
            buttonObject.transform,
            "• " + recipe.Title,
            18f,
            TextAlignmentOptions.MidlineLeft,
            PixelUITheme.Ink);
        SetStretch(label.rectTransform, 12f, 12f, 0f, 0f);
        PixelUITheme.Current.Style(button);
    }

    private static void AddEventTrigger(EventTrigger trigger, EventTriggerType type, UnityEngine.Events.UnityAction action)
    {
        EventTrigger.Entry entry = new EventTrigger.Entry { eventID = type };
        entry.callback.AddListener(_ => action());
        trigger.triggers.Add(entry);
    }

    private static void ShowRecipeDetail(TextMeshProUGUI detailText, RecipeEntry recipe)
    {
        detailText.text =
            "<color=#FFCF74>" + recipe.Title + "</color>\n\n" +
            recipe.Requirements + "\n\n" +
            "결과: " + recipe.Result + "\n" +
            "시간: " + recipe.Duration;
    }

    private static void SetStretch(RectTransform rect, float left, float right, float top, float bottom)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(left, bottom);
        rect.offsetMax = new Vector2(-right, -top);
    }

    private TMP_FontAsset LoadCookieRunFont()
    {
        if (cookieRunFont != null)
            return cookieRunFont;

        cookieRunFont = Resources.Load<TMP_FontAsset>(CookieRunFontResourcesPath);

#if UNITY_EDITOR
        if (cookieRunFont == null)
            cookieRunFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(CookieRunFontAssetPath);
#endif

        return cookieRunFont;
    }

    private static void SetActiveIfExists(GameObject target, bool active)
    {
        if (target != null)
            target.SetActive(active);
    }

    private static bool IsActive(GameObject target)
    {
        return target != null && target.activeSelf;
    }

    private struct RecipeEntry
    {
        public string Title { get; }
        public string Requirements { get; }
        public string Result { get; }
        public string Duration { get; }

        public RecipeEntry(string title, string requirements, string result, string duration)
        {
            Title = title;
            Requirements = requirements;
            Result = result;
            Duration = duration;
        }
    }

    private static readonly Dictionary<string, ICardCommand> GuideCommands = CardCommandRegistry.Bulid();

    private static string CommandTime(string key) => $"{GuideCommands[key].Duration:0}초";

    private static RecipeEntry BasicRecipe(string key, string inputs)
    {
        var command = GuideCommands[key];
        string title = EndingCatalog.Name(command.Outputs[0]);
        string result = command.Outputs.Count > 1 ? $"{title} {command.Outputs.Count}개" :
            command.Outputs[0] == CardId.Player ? "주민 1명" : title;
        if (command.GoldCost > 0) inputs += $"\n{command.GoldCost}골드 소모";
        return new RecipeEntry(title, inputs, result, CommandTime(key));
    }

    private static readonly RecipeEntry[] RecipeEntries =
    {
        BasicRecipe("Tree", "주민 + 나무"),
        BasicRecipe("Rock", "주민 + 바위"),
        BasicRecipe("IronVein", "주민 + 철광맥\n천막 상점부터 광맥 획득"),
        BasicRecipe("GoldVein", "주민 + 금광맥\n천막 상점부터 광맥 획득"),
        BasicRecipe("Wood", "주민 + 목재"),
        BasicRecipe("BananaTree", "주민 + 바나나나무"),
        BasicRecipe("StrawBerryTree", "주민 + 딸기나무"),
        BasicRecipe("Timber", "주민 + 제재소 + 목재 2 + 나뭇가지 1\n골드 1 이상 필요"),
        BasicRecipe("Mine", "주민 + 벽돌공장 + 돌 2\n골드 1 이상 필요"),
        BasicRecipe("ForgeIron", "주민 + 용광로 + 목재 2 + 나뭇가지 2 + 철광석 1"),
        BasicRecipe("ForgeGold", "주민 + 용광로 + 목재 2 + 나뭇가지 1 + 금광석 1"),
        BasicRecipe("House", "주민 2 + 집")
    };
}

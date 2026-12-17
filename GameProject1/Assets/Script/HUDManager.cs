using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

public class HUDManager : MonoBehaviour
{
    private const string CookieRunFontResourcesPath = "Fonts/Regular SDF";
    private const string CookieRunFontAssetPath = "Assets/CookieRunFont_TTF/Regular SDF.asset";
    private const float HudLayoutScale = 1f;

    [Header("Timer")]
    [SerializeField] private Slider slTimer;
    [SerializeField] private DayNightManager dayNight;
    [SerializeField] private TextMeshProUGUI timerText;
    [SerializeField] private TMP_FontAsset cookieRunFont;

    [Header("Resource Texts")]
    [SerializeField] private TextMeshProUGUI WoodCountText;
    [SerializeField] private TextMeshProUGUI StoneCountText;
    [SerializeField] private TextMeshProUGUI IronCountText;
    [SerializeField] private TextMeshProUGUI GoldCountText;
    [SerializeField] private TextMeshProUGUI PanelCountText;
    [SerializeField] private TextMeshProUGUI BrickCountText;
    [SerializeField] private TextMeshProUGUI IronIngotCountText;
    [SerializeField] private TextMeshProUGUI GoldIngotCountText;
    [SerializeField] private TextMeshProUGUI BranchCountText;

    [Header("Top HUD Texts")]
    [SerializeField] private TextMeshProUGUI GoldText;
    [SerializeField] private TextMeshProUGUI FoodCountText;
    [SerializeField] private TextMeshProUGUI WokerCountText;
    [SerializeField] private TextMeshProUGUI CardCountText;
    [SerializeField] private TextMeshProUGUI DayText;
    [SerializeField] private TextMeshProUGUI GoalText;

    [Header("Quest Texts")]
    [SerializeField] private TextMeshProUGUI QuestText;
    [SerializeField] private TextMeshProUGUI QuestNumText;

    [Header("Tutorial Texts")]
    [SerializeField] private TextMeshProUGUI tutoBuyText;
    [SerializeField] private TextMeshProUGUI tutoSellText;
    [SerializeField] private TextMeshProUGUI tutoCraftText;
    [SerializeField] private TextMeshProUGUI tutoDayText;
    [SerializeField] private TextMeshProUGUI tutoStoreUpText;

    [Header("Other Static Texts")]
    [SerializeField] private TextMeshProUGUI gameOverText;
    [SerializeField] private TextMeshProUGUI startText;

    private bool _timerLayoutAdjusted;
    public RectTransform GoldAnchor => GoldText != null ? GoldText.rectTransform : null;
    public RectTransform FoodAnchor => FoodCountText != null ? FoodCountText.rectTransform : null;
    public RectTransform TimerAnchor => slTimer != null ? slTimer.GetComponent<RectTransform>() : null;
    public RectTransform CardCountAnchor => CardCountText != null ? CardCountText.rectTransform : null;
    private int _cachedPlayer;
    private int _cachedFood;

    private void Start()
    {
        if (dayNight == null)
            dayNight = DayNightManager.Instance;

        if (dayNight != null && slTimer != null)
        {
            slTimer.maxValue = dayNight.DayDuration;
            slTimer.value = dayNight.TimeLeft;
        }

        ApplyCookieRunFontToTexts();
        ConfigureTimerText();
        SetStaticTexts();
        if (GoalText == null) GoalText = QuestText;
        if (GoalText != null)
        {
            GoalText.gameObject.SetActive(true);
            GoalText.enableAutoSizing = true;
            GoalText.fontSizeMin = 14;
            GoalText.fontSizeMax = 23;
        }
        if (QuestText != null && QuestText != GoalText) QuestText.gameObject.SetActive(false);
        if (QuestNumText != null) QuestNumText.gameObject.SetActive(false);

        GameData gd = DataController.instance != null
            ? DataController.instance.gameData
            : null;
        gd?.RaiseAllEvents();
    }

    private void Update()
    {
        if (GoalText != null) GoalText.text = FinalBattleController.GoalText;
        if (dayNight != null && slTimer != null)
        {
            slTimer.value = dayNight.TimeLeft;
            UpdateTimerText();
        }
    }

    private void OnEnable()
    {
        GameEvents.OnGoldChanged += UpdateGold;
        GameEvents.OnFoodChanged += UpdateFood;
        GameEvents.OnPlayerChanged += UpdatePlayer;
        GameEvents.OnCardCountChanged += UpdateCardCount;
        GameEvents.OnDayChanged += UpdateDay;
        GameEvents.OnWorkerChanged += UpdateWorker;
        GameEvents.OnInventoryChanged += UpdateInventory;
    }

    private void OnDisable()
    {
        GameEvents.OnGoldChanged -= UpdateGold;
        GameEvents.OnFoodChanged -= UpdateFood;
        GameEvents.OnPlayerChanged -= UpdatePlayer;
        GameEvents.OnCardCountChanged -= UpdateCardCount;
        GameEvents.OnDayChanged -= UpdateDay;
        GameEvents.OnWorkerChanged -= UpdateWorker;
        GameEvents.OnInventoryChanged -= UpdateInventory;
    }

    private void UpdateGold(int value)
    {
        if (GoldText) GoldText.text = "골드 : " + value;
    }

    private void UpdateFood(int value)
    {
        _cachedFood = value;
        if (FoodCountText) FoodCountText.text = $"음식 : {_cachedFood}/{_cachedPlayer}";
    }

    private void UpdatePlayer(int value)
    {
        _cachedPlayer = value;
        if (FoodCountText) FoodCountText.text = $"음식 : {_cachedFood}/{_cachedPlayer}";

        GameData gd = DataController.instance != null
            ? DataController.instance.gameData
            : null;
        if (gd != null && WokerCountText) WokerCountText.text = $"일꾼 : {gd.Woker} / {gd.PlayerCount}";
    }

    private void UpdateWorker(int value)
    {
        GameData gd = DataController.instance != null
            ? DataController.instance.gameData
            : null;
        if (gd != null && WokerCountText) WokerCountText.text = $"일꾼 : {gd.Woker} / {gd.PlayerCount}";
    }

    private void UpdateCardCount(int limit, int count)
    {
        if (CardCountText) CardCountText.text = $"카드 : {count}/{limit}";
    }

    private void UpdateDay(int value)
    {
        if (DayText) DayText.text = $"{value + 1}일차";
    }

    private void UpdateInventory()
    {
        GameData gd = DataController.instance != null
            ? DataController.instance.gameData
            : null;
        if (gd == null) return;

        if (WoodCountText) WoodCountText.text = "목재 : " + gd.WoodCard;
        if (StoneCountText) StoneCountText.text = "석재 : " + gd.StoneCard;
        if (IronCountText) IronCountText.text = "철광석 : " + gd.IronCard;
        if (GoldCountText) GoldCountText.text = "금광석 : " + gd.GoldCard;

        if (GoldIngotCountText) GoldIngotCountText.text = "금괴 : " + gd.GoldIngotCard;
        if (IronIngotCountText) IronIngotCountText.text = "철괴 : " + gd.IronIngotCard;
        if (BrickCountText) BrickCountText.text = "벽돌 : " + gd.BrickCard;
        if (PanelCountText) PanelCountText.text = "판자 : " + gd.PanelCard;
        if (BranchCountText) BranchCountText.text = "나뭇가지 : " + gd.BranchCard;

        if (GoalText) GoalText.text = FinalBattleController.GoalText;
    }

    private void SetStaticTexts()
    {
        if (tutoBuyText) tutoBuyText.text = $"상인의 숲속 팩을 맵에 끌어 놓고 클릭해 여세요. {CardPurchasePolicy.Price}골드가 듭니다.";
        if (tutoCraftText) tutoCraftText.text = "재료를 모아 제작을 시작합니다.";
        if (tutoDayText)
        {
            tutoDayText.text =
                "밤이 되면 제한된 카드 수에 맞춰 카드 판매가 필요합니다.\n" +
                "밤마다 주민에게 음식이 필요하며\n" +
                "음식이 부족한 만큼 주민이 죽습니다.";
        }
        if (tutoSellText)
        {
            tutoSellText.text = "상인의 바구니에 카드를 끌어다 놓으면 팔 수 있습니다.";
        }
        if (tutoStoreUpText) tutoStoreUpText.text = "상인을 길게 눌러 가판대를 천막 상점과 고급 상점으로 키워 보세요.";

        if (gameOverText) gameOverText.text = "게임오버!\n모든 주민이\n모두 사라졌습니다.";
        if (startText) startText.text = "목표를 달성했습니다.\n게임 클리어!";
    }

    private void ConfigureTimerText()
    {
        if (slTimer == null)
            return;

        RectTransform sliderRect = slTimer.GetComponent<RectTransform>();
        if (sliderRect != null && !_timerLayoutAdjusted)
        {
            sliderRect.localScale = Vector3.one;
            sliderRect.sizeDelta = Scaled(new Vector2(440f, 42f));
            _timerLayoutAdjusted = true;
        }

        if (timerText == null)
        {
            Transform old = slTimer.transform.Find("RuntimeTimerText");
            if (old != null)
                timerText = old.GetComponent<TextMeshProUGUI>();
        }

        if (timerText == null)
        {
            GameObject textObject = new GameObject("RuntimeTimerText", typeof(RectTransform), typeof(TextMeshProUGUI));
            textObject.transform.SetParent(slTimer.transform, false);
            timerText = textObject.GetComponent<TextMeshProUGUI>();
        }

        RectTransform textRect = timerText.rectTransform;
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        timerText.alignment = TextAlignmentOptions.Center;
        timerText.fontSize = Scaled(18f);
        timerText.fontStyle = FontStyles.Bold;
        timerText.color = Color.white;
        timerText.raycastTarget = false;
        ApplyCookieRunFont(timerText);
        timerText.transform.SetAsLastSibling();
        UpdateTimerText();
    }

    private void UpdateTimerText()
    {
        if (timerText == null || dayNight == null)
            return;

        int seconds = Mathf.CeilToInt(dayNight.TimeLeft);
        timerText.text = $"남은 시간 {seconds}s";
    }

    private void ApplyCookieRunFontToTexts()
    {
        TextMeshProUGUI[] texts =
        {
            WoodCountText, StoneCountText, IronCountText, GoldCountText,
            PanelCountText, BrickCountText, IronIngotCountText, GoldIngotCountText,
            BranchCountText, GoldText, FoodCountText, WokerCountText, CardCountText,
            DayText, GoalText, QuestText, QuestNumText, tutoBuyText, tutoSellText,
            tutoCraftText, tutoDayText, tutoStoreUpText, gameOverText, startText,
            timerText
        };

        for (int i = 0; i < texts.Length; i++)
            ApplyCookieRunFont(texts[i]);
    }

    private void ApplyCookieRunFont(TextMeshProUGUI text)
    {
        if (text == null)
            return;

        TMP_FontAsset fontAsset = LoadCookieRunFont();
        if (fontAsset != null)
            text.font = fontAsset;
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

    private static Vector2 Scaled(Vector2 value)
    {
        return value * HudLayoutScale;
    }

    private static float Scaled(float value)
    {
        return value * HudLayoutScale;
    }
}

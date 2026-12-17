using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The stand is drawn at three reference units per pixel on the existing gameplay canvas.
public sealed class MerchantStallView : MonoBehaviour
{
    private const float StallScale = .85f;
    private static readonly Color Warning = new Color32(255, 158, 116, 255);
    private readonly Image[] _tiles = new Image[CardPackCatalog.All.Count];
    private readonly Image[] _icons = new Image[CardPackCatalog.All.Count];
    private readonly Sprite[] _covers = new Sprite[CardPackCatalog.All.Count];
    private readonly TextMeshProUGUI[] _tags = new TextMeshProUGUI[CardPackCatalog.All.Count];
    private Image _cover;
    private TextMeshProUGUI _preview;
    private CardPack _previewed;
    internal CardPack Selected { get; private set; } = CardPackCatalog.All[0];
    internal RectTransform Shelf { get; private set; }
    internal RectTransform CloseShelf { get; private set; }
    internal bool ShelfOpen => Shelf.gameObject.activeSelf;
    private RectTransform _root, _purse;
    private CanvasGroup _group;
    private Image _stand, _trader, _basket, _progress, _bubble;
    private Sprite _face, _blink, _smile, _normal, _selling, _coin, _spark;
    private TextMeshProUGUI _caption, _price, _growth, _speech, _sell;
    private TMP_FontAsset _font;
    private int _tier = -1, _excess;
    private bool _forced, _quoting;
    private string _hint;
    private float _noticeUntil, _happyUntil;

    public RectTransform Deck { get; private set; }
    public RectTransform Basket { get; private set; }
    internal RectTransform Sign { get; private set; }
    internal MerchantRequestView Request { get; private set; }

    internal static Sprite Art(string name) => Resources.Load<Sprite>("Merchant/" + name);

    private RectTransform Place(Graphic g, Transform parent, float x, float y, float width, float height)
    {
        var rect = g.rectTransform;
        rect.SetParent(parent, false);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
        g.raycastTarget = false;
        return rect;
    }

    internal Image Picture(string name, Sprite sprite, float x, float y, float width, float height, Transform parent = null)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        Place(image, parent ? parent : _root, x, y, width, height);
        image.sprite = sprite;
        return image;
    }

    internal TextMeshProUGUI Label(string name, Transform parent, float x, float y, float width, float height, int size)
    {
        var label = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        Place(label, parent, x, y, width, height);
        label.font = _font;
        label.fontSize = size;
        label.enableWordWrapping = false;
        label.alignment = TextAlignmentOptions.Center;
        label.color = PixelUITheme.Ink;
        return label;
    }

    internal void Build(RectTransform gold)
    {
        _root = (RectTransform)transform;
        _root.anchorMin = _root.anchorMax = new Vector2(0, .5f);
        _root.sizeDelta = new Vector2(288, 450);
        _root.localScale = Vector3.one * StallScale;
        _root.anchoredPosition = new Vector2(16 + _root.rect.width * StallScale / 2, 0);
        _group = GetComponent<CanvasGroup>();
        _stand = GetComponent<Image>();
        _font = Resources.Load<TutorialScenario>("Tutorial/FirstPlay").Font;
        _face = Art("Trader");
        _blink = Art("Blink");
        _smile = Art("Smile");
        _normal = Art("Basket");
        _selling = Art("Sale");
        _coin = Art("Coin");
        _spark = Art("Spark");
        if (gold) _purse = Picture("Purse", _coin, -101, 0, 32, 32, gold).rectTransform;

        _trader = Picture("Merchant", _face, 0, 90, 144, 144);
        Deck = Picture("Draw pile", null, -62, -61, 116, 161).rectTransform;
        Deck.GetComponent<Image>().color = Color.clear;
        _cover = Picture("Pack", null, 0, 2, 116, 116, Deck);
        Label("Choose", Deck, 0, 66, 116, 30, 21).text = "팩 선택";
        Basket = Picture("Sell basket", null, 62, -61, 126, 161).rectTransform;
        Basket.GetComponent<Image>().color = Color.clear;
        _basket = Picture("Basket", _normal, 0, 2, 118, 108, Basket);
        _price = Label("Price", Deck, 0, -76, 112, 35, 24);
        _price.enableAutoSizing = true;
        _price.fontSizeMin = 19;
        _price.fontSizeMax = 24;
        _sell = Label("Sale", Basket, 0, -76, 112, 35, 24);
        _sell.text = "팔기";
        _growth = Label("Shop growth", _root, 0, -193, 204, 36, 22);
        _growth.color = PixelUITheme.Gold;
        _progress = Picture("Hold", null, 0, -215, 208, 6);
        _progress.color = PixelUITheme.Gold;
        Progress(0);

        var plaque = Picture("Shop sign", null, 0, 239, 188, 46);
        Sign = plaque.rectTransform;
        PixelUITheme.Current.Inset(plaque);
        _caption = Label("Stall name", Sign, 0, 0, 170, 42, 27);
        // Keep the instructions at HUD scale even when the stall is smaller.
        _bubble = Picture("Merchant speech", null, 192 / StallScale - _root.rect.width / 2, 330, 368, 92);
        _bubble.rectTransform.localScale = Vector3.one / StallScale;
        PixelUITheme.Current.Frame(_bubble);
        _speech = Label("Message", _bubble.transform, 0, 0, 338, 78, 21);
        _speech.enableAutoSizing = true;
        _speech.fontSizeMin = 16;
        _speech.fontSizeMax = 22;
        _bubble.gameObject.SetActive(false);
        BuildShelf();
        Request = new MerchantRequestView(this);
    }

    private void BuildShelf()
    {
        var panel = Picture("Pack shelf", null, 494, 0, 656, 592);
        Shelf = panel.rectTransform;
        PixelUITheme.Current.Frame(panel);
        panel.raycastTarget = true;
        Label("Title", Shelf, -229, 248, 148, 42, 31).text = "카드팩";
        var tip = Label("Instructions", Shelf, 20, 247, 390, 40, 20);
        tip.text = "팩을 맵에 끌어 놓고 클릭해 여세요";
        tip.color = PixelUITheme.Gold;
        var close = Picture("Close shelf", null, 252, 248, 84, 44, Shelf);
        CloseShelf = close.rectTransform;
        PixelUITheme.Current.Inset(close);
        Label("Close", CloseShelf, 0, 0, 78, 38, 20).text = "닫기";

        var factory = FindObjectOfType<CardFactory>();
        for (int i = 0; i < CardPackCatalog.All.Count; i++)
        {
            var pack = CardPackCatalog.All[i];
            _covers[i] = factory.GetItemSprite(pack.Id);
            var tile = Picture(pack.Id.ToString(), null, (i % 3 - 1) * 200, 121 - (i / 3) * 204, 190, 194, Shelf);
            PixelUITheme.Current.Inset(tile);
            _tiles[i] = tile;
            _icons[i] = Picture("Cover", _covers[i], 0, 30, 106, 106, tile.transform);
            Label("Name", tile.transform, 0, -34, 174, 34, 23).text = pack.Title;
            _tags[i] = Label("Offer", tile.transform, 0, -68, 176, 32, 20);
        }
        PixelUITheme.Current.Divider(Picture("Divider", null, 0, -201, 580, 7, Shelf));
        _preview = Label("Contents", Shelf, 0, -237, 590, 48, 23);
        _preview.enableAutoSizing = true;
        _preview.fontSizeMin = 17;
        _preview.fontSizeMax = 23;
        _preview.color = PixelUITheme.Gold;
        Shelf.gameObject.SetActive(false);
    }

    internal void ToggleShelf(bool show)
    {
        if (Shelf.gameObject.activeSelf == show) return;
        Shelf.gameObject.SetActive(show);
        _hint = null;
        if (show)
        {
            Request.SetOpen(false);
            _noticeUntil = 0;
            Message(null, PixelUITheme.Ink);
            PreviewPack(Selected);
        }
    }

    internal CardPack PackAt(Vector2 point)
    {
        for (int i = 0; i < _tiles.Length; i++)
            if (RectTransformUtility.RectangleContainsScreenPoint(_tiles[i].rectTransform, point))
                return CardPackCatalog.All[i];
        return null;
    }

    internal void SelectPack(CardPack pack)
    {
        Selected = pack;
        RefreshLabels();
    }

    internal void PreviewPack(CardPack pack)
    {
        if (_previewed == pack) return;
        _previewed = pack;
        _preview.text = pack.Tier > _tier ? $"{pack.Price}골드  ·  {pack.Contents}" : pack.Contents;
        for (int i = 0; i < _tiles.Length; i++)
        {
            bool focus = CardPackCatalog.All[i] == pack;
            _tiles[i].color = focus ? Color.white : new Color(.74f, .74f, .74f);
            _icons[i].rectTransform.localScale = Vector3.one * (focus ? 1.09f : 1f);
        }
    }

    internal static string UnlockAt(CardPack pack) => pack.Tier == 1 ? "천막 상점" : "고급 상점";

    internal void SetTier(int tier)
    {
        tier = Mathf.Clamp(tier, 0, CardPurchasePolicy.MaxTier);
        if (_tier == tier) return;
        _tier = tier;
        _previewed = null;
        _stand.sprite = Art("Stand" + tier);
        _caption.text = tier == 0 ? "떠돌이 상인" : tier == 1 ? "천막 상점" : "고급 상점";
        RefreshLabels();
    }

    private void RefreshLabels()
    {
        int cost = CardPurchasePolicy.UpgradeCost(_tier);
        if (Selected.Tier > _tier) Selected = CardPackCatalog.All[0];
        _price.text = _forced ? "마감" : $"{Selected.Label.Replace(" 팩", "")} {Selected.Price}G";
        for (int i = 0; i < _tiles.Length; i++)
        {
            var pack = CardPackCatalog.All[i];
            bool locked = _tier < pack.Tier;
            _tags[i].text = locked ? UnlockAt(pack) + "부터" : $"{pack.Count}장  ·  {pack.Price}골드";
            _tags[i].color = locked ? new Color32(193, 174, 162, 255) : PixelUITheme.Gold;
            _icons[i].color = locked ? new Color(.55f, .52f, .53f) : Color.white;
            if (pack == Selected) _cover.sprite = _covers[i];
        }
        _growth.text = _forced ? $"한도 초과  ·  {_excess}장" : cost == 0 ? "최고 단계" : $"꾹 눌러 성장  {cost}G";
        _cover.color = _forced ? Color.gray : Color.white;
    }

    internal void Show(bool visible, bool forced, int excess)
    {
        _group.alpha = visible ? 1 : 0;
        _group.blocksRaycasts = visible;
        if (_forced != forced || _excess != excess)
        {
            _forced = forced;
            _excess = excess;
            RefreshLabels();
        }
        if (!visible) return;
        float t = Time.unscaledTime;
        bool happy = t < _happyUntil;
        _trader.sprite = happy ? _smile : t % 3.8f < .14f ? _blink : _face;
        float lift = happy ? Mathf.Abs(Mathf.Sin((_happyUntil - t) * 11)) * 11 : Mathf.Sin(t * 2.6f) * 2;
        _trader.rectTransform.anchoredPosition = new Vector2(0, 90 + lift);
        if (!_quoting)
        {
            _basket.sprite = forced ? _selling : _normal;
            _basket.rectTransform.localScale = Vector3.one * (forced ? 1.04f + .06f * Mathf.Sin(6 * t) : 1);
            if (t >= _noticeUntil)
            {
                if (forced) Message("한도를 맞춰야 밤이 끝납니다\n필요 없는 카드를 바구니에 놓으세요", PixelUITheme.Gold);
                else Message(_hint, PixelUITheme.Ink);
            }
        }
    }

    internal void Hint(string text) => _hint = text;

    private void Message(string text, Color color)
    {
        _bubble.gameObject.SetActive(!string.IsNullOrEmpty(text));
        _speech.text = text ?? "";
        _speech.color = color;
    }

    internal void Notify(string text, bool warning = false)
    {
        _noticeUntil = Time.unscaledTime + 1.45f;
        Message(text, warning ? Warning : PixelUITheme.Gold);
    }

    internal void Progress(float t)
    {
        t = Mathf.Clamp01(t);
        if (_quoting && t >= 1) _sell.text = "놓아 팔기";
        _progress.rectTransform.localScale = new Vector3(t, 1, 1);
        _progress.rectTransform.anchoredPosition = new Vector2((t - 1) * 104, -215);
    }

    internal void ToggleRequest()
    {
        ToggleShelf(false);
        _hint = null;
        _noticeUntil = 0;
        Message(null, PixelUITheme.Ink);
        Request.SetOpen(!Request.IsOpen);
    }

    internal void PreviewDelivery(bool valid, int count)
    {
        _quoting = true;
        _noticeUntil = 0;
        Request.Preview(valid);
        // Keep the quantity legible even when the dragged pile covers the sheet.
        string remainder = count == 1 ? "놓으면 수레를 고쳐요." : $"나머지 {count - 1}장은 돌려드려요.";
        Message(valid ? $"판자 1장 납품  ·  +{MerchantRequest.Reward}골드\n{remainder}" : "판자만 따로 올려 주세요.",
            valid ? PixelUITheme.Gold : Warning);
    }

    internal void Quote(string quote, string warning, bool valid)
    {
        _quoting = true;
        _noticeUntil = 0;
        _basket.sprite = valid ? _selling : _normal;
        _basket.rectTransform.localScale = Vector3.one * 1.13f;
        _sell.text = warning != null ? "유지" : valid ? "판매" : "불가";
        Message(warning == null ? quote : warning + "\n" + quote + "  ·  잠시 유지", !valid || warning != null ? Warning : PixelUITheme.Gold);
    }

    internal void EndQuote()
    {
        _quoting = false;
        _basket.sprite = _forced ? _selling : _normal;
        _basket.rectTransform.localScale = Vector3.one;
        _sell.text = "팔기";
        _hint = null;
        Progress(0);
    }

    internal Image Draw(float width, Camera camera)
    {
        _hint = null;
        float size = width * ((RectTransform)_root.parent).rect.height / (2 * camera.orthographicSize * StallScale);
        return Picture("Dragged pack", _cover.sprite, 0, 0, size, size);
    }

    internal void Return(Image back, bool poor)
    {
        if (poor) Notify($"{Selected.Label}은 {Selected.Price}골드가 필요합니다", true);
        StartCoroutine(ReturnToDeck(back, poor));
    }

    private IEnumerator ReturnToDeck(Image back, bool shake)
    {
        Vector3 start = back.transform.position;
        for (float t = 0; t < 1; t += Time.unscaledDeltaTime / .28f)
        {
            float p = Mathf.SmoothStep(0, 1, t);
            back.transform.position = Vector3.Lerp(start, Deck.position, p) + Vector3.right * (shake ? Mathf.Sin(t * 25) * 12 : 0);
            back.transform.localRotation = Quaternion.Euler(0, 0, (1 - t) * 8);
            back.transform.localScale = Vector3.one * Mathf.Lerp(1, _cover.rectTransform.rect.width / back.rectTransform.rect.width, p);
            yield return null;
        }
        Destroy(back.gameObject);
    }

    internal void Purchased(Image back)
    {
        Destroy(back.gameObject);
        _happyUntil = Time.unscaledTime + .6f;
        Notify($"{Selected.Title}  ·  -{Selected.Price}골드\n맵의 팩을 클릭해 {Selected.Count}장을 꺼내세요");
    }

    internal void Sold(int paid)
    {
        _happyUntil = Time.unscaledTime + .62f;
        Notify($"+{paid}골드  ·  잘 받았어요!");
        PayCoins(Basket.position, paid);
    }

    internal void CartRepaired()
    {
        _happyUntil = Time.unscaledTime + 1.2f;
        _hint = null;
        _noticeUntil = 0;
        Message(null, PixelUITheme.Ink);
        Request.Complete();
        PayCoins(Request.Sheet.position, MerchantRequest.Reward);
    }

    private void PayCoins(Vector3 origin, int paid)
    {
        if (!_purse) return;
        Vector3 start = _root.InverseTransformPoint(origin);
        for (int i = 0; i < Mathf.Clamp(paid, 1, 8); i++) StartCoroutine(Coin(start, i));
    }

    private IEnumerator Coin(Vector3 start, int index)
    {
        var image = Picture("Trade coin", _coin, 0, 0, 38, 38);
        for (float t = -.08f * index; t < 1; t += Time.unscaledDeltaTime / .55f)
        {
            float p = Mathf.Clamp01(t);
            image.rectTransform.localPosition = Vector3.Lerp(start, _root.InverseTransformPoint(_purse.position), p) +
                new Vector3(90 + 14 * index, 62, 0) * Mathf.Sin(p * Mathf.PI);
            image.transform.localScale = new Vector3(Mathf.Abs(Mathf.Cos(p * Mathf.PI * 3)), 1, 1);
            yield return null;
        }
        Destroy(image.gameObject);
    }

    internal void Celebrate()
    {
        _happyUntil = Time.unscaledTime + 1.1f;
        Notify(_tier == 1 ? "천막 상점 완성!\n광맥 팩과 정착민 팩이 열렸어요" : "고급 상점 완성!\n모험 팩과 유산 팩이 열렸어요");
        StartCoroutine(Sparkle());
    }

    private IEnumerator Sparkle()
    {
        var sparks = new Image[12];
        for (int i = 0; i < sparks.Length; i++)
            sparks[i] = Picture("Upgrade spark", _spark, 0, 0, 48, 48);
        for (float t = 0; t < 1; t += Time.unscaledDeltaTime / .72f)
        {
            for (int i = 0; i < sparks.Length; i++)
            {
                float angle = i * Mathf.PI / 6;
                sparks[i].rectTransform.anchoredPosition = new Vector2(0, 64) +
                    new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (54 + 140 * t);
                sparks[i].rectTransform.localScale = Vector3.one * Mathf.Sin(t * Mathf.PI);
            }
            yield return null;
        }
        foreach (var spark in sparks) Destroy(spark.gameObject);
    }
}

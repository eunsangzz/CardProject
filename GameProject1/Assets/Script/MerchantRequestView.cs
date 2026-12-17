using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The badge shares the merchant's existing sign space. The sheet is a temporary HUD overlay.
internal sealed class MerchantRequestView
{
    internal readonly RectTransform Badge, Sheet, Close;
    internal bool Available => Badge.gameObject.activeSelf;
    internal bool IsOpen => Sheet.gameObject.activeSelf;
    private readonly RectTransform _sign;
    private readonly Image _cart, _offer;
    private readonly Sprite _broken, _repaired;
    private readonly TextMeshProUGUI _title, _body, _tip;
    private float _receiptUntil;
    private bool _preview;

    internal MerchantRequestView(MerchantStallView view)
    {
        _sign = view.Sign;
        var badge = view.Picture("Request badge", null, 94, 239, 100, 58);
        PixelUITheme.Current.Inset(badge);
        badge.raycastTarget = true;
        Badge = badge.rectTransform;
        view.Picture("Sealed note", MerchantStallView.Art("Request"), -22, 0, 48, 48, Badge);
        view.Label("Request", Badge, 19, 0, 52, 38, 21).text = "의뢰";

        var sheet = view.Picture("Merchant request", null, 402, 34, 480, 392);
        PixelUITheme.Current.Frame(sheet);
        sheet.raycastTarget = true;
        Sheet = sheet.rectTransform;
        _title = view.Label("Title", Sheet, 0, 144, 260, 52, 32);
        _title.color = PixelUITheme.Gold;
        var close = view.Picture("Close", null, 169, 144, 80, 44, Sheet);
        PixelUITheme.Current.Inset(close);
        Close = close.rectTransform;
        view.Label("Label", Close, 0, 0, 78, 38, 20).text = "닫기";
        PixelUITheme.Current.Divider(view.Picture("Divider", null, 0, 106, 408, 7, Sheet));
        _broken = MerchantStallView.Art("BrokenCart");
        _repaired = MerchantStallView.Art("RepairedCart");
        _cart = view.Picture("Cart", _broken, -132, 36, 156, 126, Sheet);
        _body = view.Label("Request text", Sheet, 78, 36, 264, 90, 23);

        _offer = view.Picture("Delivery", null, 0, -70, 416, 78, Sheet);
        PixelUITheme.Current.Inset(_offer);
        var item = Object.FindObjectOfType<CardFactory>().GetItemSprite(MerchantRequest.Item);
        view.Picture("Plank", item, -162, 0, 55, 55, _offer.transform).preserveAspect = true;
        view.Label("Required", _offer.transform, -78, 0, 112, 42, 25).text = "판자 1장";
        view.Label("Exchange", _offer.transform, 0, 0, 44, 42, 24).text = "→";
        view.Picture("Coin", MerchantStallView.Art("Coin"), 57, 0, 38, 38, _offer.transform);
        var reward = view.Label("Reward", _offer.transform, 128, 0, 104, 42, 25);
        reward.text = $"+{MerchantRequest.Reward}골드";
        reward.color = PixelUITheme.Gold;
        _tip = view.Label("Drop hint", Sheet, 0, -143, 418, 58, 21);
        _tip.enableAutoSizing = true;
        _tip.fontSizeMin = 17;
        _tip.fontSizeMax = 22;
        Badge.gameObject.SetActive(false);
        SetOpen(false);
    }

    internal void Refresh(GameData data, bool daytime)
    {
        bool available = daytime && data.merchantRequest == MerchantRequestStage.BrokenCart;
        if (Available != available)
        {
            Badge.gameObject.SetActive(available);
            _sign.anchoredPosition = new Vector2(available ? -52 : 0, 239);
        }
        if (!IsOpen) return;
        if (!daytime || (!available && _receiptUntil <= Time.unscaledTime)) { SetOpen(false); return; }
        if (!available || _preview) return;
        _tip.text = data.PanelCard == 0 && data.TimberCard == 0 ? "제재소를 지어 판자를 만드세요" :
            data.PanelCard == 0 && data.gold < 1 ? "판자 제작에는 1골드가 필요해요.\n여분의 과일을 바구니에 팔아 보세요." :
            "판자를 의뢰서 위에 놓아 주세요";
    }

    internal void SetOpen(bool open)
    {
        _receiptUntil = 0;
        Sheet.gameObject.SetActive(open);
        EndPreview();
        if (!open) return;
        _cart.sprite = _broken;
        _title.text = MerchantRequest.Title;
        _body.text = "수레 바닥이 갈라졌어요.\n판자 한 장만 부탁해요!";
    }

    internal void Preview(bool valid)
    {
        if (!IsOpen) SetOpen(true);
        _preview = true;
        _tip.color = valid ? new Color32(178, 245, 149, 255) : new Color32(255, 161, 118, 255);
        _offer.color = valid ? new Color(.65f, 1, .68f) : new Color(1, .6f, .55f);
        _tip.text = valid ? "여기에 놓아 납품하세요" : "판자만 따로 올려 주세요";
    }

    internal void EndPreview()
    {
        _preview = false;
        _offer.color = Color.white;
        _tip.color = PixelUITheme.Gold;
    }

    internal void Complete()
    {
        SetOpen(true);
        _receiptUntil = Time.unscaledTime + 1.9f;
        _cart.sprite = _repaired;
        _title.text = "수레 수리 완료";
        _body.text = "이제 다시 길을\n떠날 수 있겠어요!";
        _tip.text = "고마워요, 다음에 또 만나요!";
    }
}

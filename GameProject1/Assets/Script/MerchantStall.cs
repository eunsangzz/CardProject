using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// A shelf click selects a pack. Only a valid drop on the board spends gold.
public sealed class MerchantStall : MonoBehaviour, IPointerDownHandler, IPointerUpHandler,
    IPointerEnterHandler, IPointerExitHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    public static MerchantStall Instance { get; private set; }
    public RectTransform Deck => _view.Deck;
    public RectTransform Basket => _view.Basket;
    private MerchantRequestView Request => _view.Request;

    private const float HoldTime = .8f;
    private CardManager _cards;
    private MerchantStallView _view;
    private Camera _camera;
    private RectTransform _area;
    private GameData _data;
    private Image _draw;
    private bool _deckPressed, _fromShelf, _hover, _upgrading;
    private float _held;
    private IReadOnlyList<GameObject> _offer;
    private readonly List<RaycastResult> _hits = new List<RaycastResult>();
    private PointerEventData _pointer;
    private bool _delivery;
    private string _warning;
    private float _warningStart;
    private int _session;
    private MerchantRequestStage _previousRequest;

    private bool Forced => DayNightManager.Instance && DayNightManager.Instance.Phase == GamePhase.AwaitingSale;
    private bool Open => (GameplayAccess.IsDaytime || Forced) && !FinalBattleController.FreezesVillage;
    private bool CanDraw => GameplayAccess.CanStartDayAction && _offer == null;

    public static void Create(CardManager cards, Canvas hud)
    {
        if (!cards || !hud || Instance) return;
        var root = new GameObject("Traveling merchant", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        root.transform.SetParent(hud.transform, false);
        var stall = root.AddComponent<MerchantStall>();
        stall._area = (RectTransform)root.transform;
        stall._camera = Camera.main;
        stall._cards = cards;
        stall._data = DataController.instance.gameData;
        stall._view = root.AddComponent<MerchantStallView>();
        stall._view.Build(FindObjectOfType<HUDManager>()?.GoldAnchor);
        stall._session = GameplayEvents.SessionVersion;
        Instance = stall;
        GameplayEvents.PackOpened += stall.OnPackOpened;
        stall.Refresh();
    }

    private void OnDestroy()
    {
        GameplayEvents.PackOpened -= OnPackOpened;
        if (Instance == this) Instance = null;
    }

    private void OnPackOpened(PackResult result)
    {
        var names = new List<string>();
        foreach (var card in result.Cards) names.Add(EndingCatalog.Name(card));
        _view.Notify($"{result.Pack.Title}  ·  {names.Count}장 획득\n" + string.Join(" · ", names));
    }

    private void Update()
    {
        if (_session != GameplayEvents.SessionVersion || !Open || !GameplayAccess.CanInteract)
        {
            CancelInput();
            _session = GameplayEvents.SessionVersion;
        }
        Refresh();
        if (!Open || !GameplayAccess.CanInteract || _offer != null) return;
        if (Request.IsOpen && Input.GetKeyDown(KeyCode.Escape)) Request.SetOpen(false);
        if (_view.ShelfOpen)
        {
            if (Forced || Input.GetKeyDown(KeyCode.Escape) ||
                (Input.GetMouseButtonDown(0) && !Contains(Input.mousePosition)))
                _view.ToggleShelf(false);
            else
            {
                _view.PreviewPack(_view.PackAt(Input.mousePosition) ?? _view.Selected);
                return;
            }
        }
        if (_upgrading)
        {
            if (!CanDraw) { CancelInput(); return; }
            _held += Time.unscaledDeltaTime;
            _view.Progress(_held / HoldTime);
            if (_held >= HoldTime)
            {
                EndUpgrade();
                if (EndingInventory.TryUpgradeShop())
                {
                    _view.SetTier(_data.storeUpgrade);
                    _view.Celebrate();
                }
                else _view.Notify("골드가 부족합니다", true);
            }
        }
        else if (_hover && !_draw && !Forced)
        {
            var p = Input.mousePosition;
            if (Request.IsOpen && Inside(Request.Sheet, p)) _view.Hint(null);
            else if (Request.Available && Inside(Request.Badge, p))
                _view.Hint(Request.IsOpen ? null : $"상인의 의뢰  ·  {MerchantRequest.Title}\n판자 1장  →  {MerchantRequest.Reward}골드");
            else if (Inside(Deck, p)) _view.Hint("클릭해서 팩 선택  ·  끌어서 구매\n맵에 놓인 팩을 클릭하면 열립니다");
            else if (Inside(Basket, p)) _view.Hint("카드를 여기로 끌어 판매하세요\nShift를 누르면 한 장만 옮깁니다");
            else _view.Hint(UpgradeHint());
        }
        else _view.Hint(null);
    }

    private void Refresh()
    {
        _view.SetTier(_data.storeUpgrade);
        if (_previousRequest == MerchantRequestStage.Locked && _data.merchantRequest == MerchantRequestStage.BrokenCart &&
            GameplayAccess.CanStartDayAction)
            _view.Notify($"새 의뢰  ·  {MerchantRequest.Title}\n간판 옆 의뢰서를 열어 보세요.");
        _previousRequest = _data.merchantRequest;
        Request.Refresh(_data, Open && !Forced);
        _view.Show(Open, Forced, Mathf.Max(0, _data.CardCount - _data.CardLimit));
    }

    private string UpgradeHint()
    {
        switch (_data.storeUpgrade)
        {
            case 0: return $"천막 상점  ·  {CardPurchasePolicy.UpgradeCost(0)}골드\n광맥 팩과 정착민 팩 해금";
            case 1: return $"고급 상점  ·  {CardPurchasePolicy.UpgradeCost(1)}골드\n모험 팩과 유산 팩 해금";
            default: return "고급 상점  ·  최고 단계\n카드팩 6종 모두 해금";
        }
    }

    private static bool Inside(RectTransform rect, Vector2 p) =>
        RectTransformUtility.RectangleContainsScreenPoint(rect, p);

    private bool OnBadge(Vector2 p) => Request.Available && Inside(Request.Badge, p);
    private bool OnSheet(Vector2 p) => Request.IsOpen && Inside(Request.Sheet, p);

    internal bool Contains(Vector2 p) => Open && (Inside(_area, p) || OnBadge(p) || OnSheet(p) ||
        (_view.ShelfOpen && Inside(_view.Shelf, p)));

    private bool IsTopHit(GameObject expected, Vector2 p)
    {
        // A recipe book, menu or other overlay must block the transaction underneath it.
        if (!EventSystem.current) return false;
        _pointer ??= new PointerEventData(EventSystem.current);
        _pointer.position = p;
        EventSystem.current.RaycastAll(_pointer, _hits);
        return _hits.Count > 0 && _hits[0].gameObject == expected;
    }

    private bool OverRequest(Vector2 p) => Open && Request.Available && GameplayAccess.CanStartDayAction &&
        ((OnBadge(p) && IsTopHit(Request.Badge.gameObject, p)) ||
         (OnSheet(p) && !Inside(Request.Close, p) && IsTopHit(Request.Sheet.gameObject, p)));

    private bool OverBasket(Vector2 p) => Open && Inside(Basket, p) && IsTopHit(gameObject, p);

    // Leave enough room for the whole card on narrow displays as well as 16:9.
    internal float LeftEdge
    {
        get
        {
            float left = _area.anchoredPosition.x + _area.rect.xMax * _area.localScale.x + 8;
            float fraction = left / ((RectTransform)_area.parent).rect.width;
            return _camera.ViewportToWorldPoint(new Vector3(fraction, 0, 0)).x + CardSpawner.CardWidth / 2;
        }
    }

    internal bool OverlapsHeight(float worldY, float halfHeight)
    {
        // Both the stall and its sign are anchored at mid-height on the HUD.
        float units = 2 * _camera.orthographicSize * _area.localScale.y / ((RectTransform)_area.parent).rect.height;
        float y = worldY - _camera.transform.position.y;
        float top = _view.Sign.anchoredPosition.y + _view.Sign.rect.yMax;
        return y + halfHeight > _area.rect.yMin * units && y - halfHeight < top * units;
    }

    public void OnPointerEnter(PointerEventData e) => _hover = true;
    public void OnPointerExit(PointerEventData e)
    {
        _hover = false;
        EndUpgrade();
    }

    public void OnPointerDown(PointerEventData e)
    {
        if (e.button != PointerEventData.InputButton.Left || !CanDraw || _draw) return;
        if (OnBadge(e.position))
        {
            _view.ToggleRequest();
            Request.Refresh(_data, true);
            return;
        }
        if (OnSheet(e.position))
        {
            if (Inside(Request.Close, e.position)) Request.SetOpen(false);
            return;
        }
        if (Request.IsOpen) Request.SetOpen(false);
        _fromShelf = _view.ShelfOpen && Inside(_view.Shelf, e.position);
        if (_fromShelf)
        {
            if (Inside(_view.CloseShelf, e.position)) { _view.ToggleShelf(false); return; }
            var pack = _view.PackAt(e.position);
            if (pack == null) return;
            if (pack.Tier > _data.storeUpgrade)
            {
                _view.Notify($"{MerchantStallView.UnlockAt(pack)}에서 열립니다\n상인을 꾹 눌러 상점을 키우세요");
                return;
            }
            _view.SelectPack(pack);
            _deckPressed = true;
            return;
        }
        if (Inside(Deck, e.position))
        {
            _deckPressed = true;
            return;
        }
        _view.ToggleShelf(false);
        if (Inside(Basket, e.position)) return;
        int cost = CardPurchasePolicy.UpgradeCost(_data.storeUpgrade);
        if (cost == 0) { _view.Notify("이미 최고 단계입니다"); return; }
        if (_data.gold < cost) { _view.Notify($"성장에 {cost - _data.gold}골드가 더 필요합니다", true); return; }
        _upgrading = true;
        _held = 0;
        _view.Hint(UpgradeHint());
    }

    public void OnPointerUp(PointerEventData e)
    {
        if (e.button != PointerEventData.InputButton.Left) return;
        EndUpgrade();
        if (_deckPressed && !_draw && CanDraw)
        {
            _view.ToggleShelf(!_fromShelf && !_view.ShelfOpen);
            if (_fromShelf) _view.Notify($"{_view.Selected.Title} 선택\n가판대에서 맵으로 끌어 놓으세요");
        }
        _deckPressed = false;
    }

    private void EndUpgrade()
    {
        if (!_upgrading) return;
        _upgrading = false;
        _view.Progress(0);
    }

    public void OnBeginDrag(PointerEventData e)
    {
        EndUpgrade();
        if (!_deckPressed || !CanDraw || e.button != PointerEventData.InputButton.Left || _draw) return;
        _view.ToggleShelf(false);
        _draw = _view.Draw(CardSpawner.CardWidth, _camera);
        OnDrag(e);
    }

    public void OnDrag(PointerEventData e)
    {
        if (!_draw) return;
        _draw.rectTransform.position = e.position;
        _draw.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Clamp(-e.delta.x * .24f, -12, 12));
    }

    public void OnEndDrag(PointerEventData e)
    {
        if (!_draw) return;
        var back = _draw;
        _draw = null;
        _deckPressed = false;
        var p = e.position;
        bool poor = _data.gold < _view.Selected.Price;
        if (!CanDraw || !_camera || !_camera.pixelRect.Contains(p) || Contains(p) ||
            e.pointerCurrentRaycast.gameObject || poor)
        {
            _view.Return(back, poor);
            return;
        }
        var world = _camera.ScreenToWorldPoint(new Vector3(p.x, p.y, -_camera.transform.position.z));
        world.z = 0;
        world = CardStackService.ClampToView(world, _camera);
        if (!_cards.TryBuyPackAt(_view.Selected.Id, world, out var card))
        {
            _view.Return(back, false);
            return;
        }
        CardStackService.TryStackNearby(_data.Card, card);
        _view.Purchased(back);
    }

    // Called only while a world-space pile is being dragged. Recheck the quote on release.
    internal void Preview(IReadOnlyList<GameObject> cards, Vector2 p)
    {
        if (OverRequest(p))
        {
            if (!_delivery || _offer != cards)
            {
                ClearOffer();
                _view.ToggleShelf(false);
                _view.Hint(null);
                _delivery = true;
                _offer = cards;
                _view.PreviewDelivery(MerchantRequest.CanDeliver(_data, cards), cards.Count);
            }
            return;
        }
        if (_delivery) ClearOffer();
        if (!OverBasket(p)) { ClearOffer(); return; }
        bool valid = _cards.TryQuote(cards, out int price, out string warning);
        if (_offer != cards || _warning != warning)
        {
            _warningStart = Time.unscaledTime;
            _warning = warning;
            _offer = cards;
            string quote = valid ? $"{cards.Count}장  ·  +{price}골드" : "팔 수 없는 카드가 있습니다";
            _view.Quote(quote, warning, valid);
        }
        if (_warning != null) _view.Progress((Time.unscaledTime - _warningStart) / HoldTime);
    }

    internal bool Drop(IReadOnlyList<GameObject> cards, Vector2 p)
    {
        Preview(cards, p);
        if (_offer == null) return false;
        if (_delivery)
        {
            ClearOffer();
            if (!MerchantRequest.TryDeliver(_cards, cards))
            {
                _view.Notify("판자 한 장만 필요해요.\n다른 카드와 분리해 주세요.", true);
                return false;
            }
            _view.CartRepaired();
            Refresh();
            return true;
        }
        bool confirmed = _warning != null && Time.unscaledTime - _warningStart >= HoldTime;
        bool early = _warning != null && !confirmed;
        ClearOffer();
        if (early) { _view.Notify("팔려면 바구니 위에 잠시 머무르세요", true); return false; }
        if (!_cards.TrySellCards(cards, confirmed, out int paid))
        {
            _view.Notify("이 묶음은 팔 수 없습니다", true);
            return false;
        }
        _view.Sold(paid);
        return true;
    }

    internal void ClearOffer()
    {
        if (_offer == null) return;
        _offer = null;
        _warning = null;
        if (_delivery) Request.EndPreview();
        _view.EndQuote();
        _delivery = false;
    }

    private void CancelInput()
    {
        EndUpgrade();
        ClearOffer();
        _deckPressed = false;
        if (Request.IsOpen) Request.SetOpen(false);
        _view.ToggleShelf(false);
        if (_draw) Destroy(_draw.gameObject);
        _draw = null;
        _view.Hint(null);
    }

    private void OnApplicationFocus(bool focus)
    {
        if (!focus && _view) CancelInput();
    }
}

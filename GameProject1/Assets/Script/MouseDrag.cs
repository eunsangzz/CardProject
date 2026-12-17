using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;

[RequireComponent(typeof(Collider))]
public class MouseDrag : MonoBehaviour
{
    [Header("Drag Settings")]
    [SerializeField] private bool blockWhenPointerOverUI = true;
    [SerializeField] private float liftZOffset = 0f;
    [SerializeField] private bool useRaycastPlane = true;
    [SerializeField] private int dragSortingOrderBoost = 1000;

    [Header("Stack Split")]
    [SerializeField] private bool allowStackSplit = true;
    [SerializeField] private bool shiftDragsSingleCard = true;
    [SerializeField, Min(1)] private int shiftSplitCount = 1;

    [Header("Selection Feedback (Shadow)")]
    [SerializeField] private GameObject shadowPrefab;
    [SerializeField] private Vector3 shadowLocalOffset =
        new Vector3(0f, -0.05f, 0f);
    [SerializeField] private bool shadowFollowWhileDragging = true;
    [SerializeField] private bool shadowHideOnRelease = true;

    [SerializeField] private CommandManager commandManager;

    private readonly List<Transform> _draggedTransforms = new List<Transform>();
    private List<GameObject> _draggedCards;
    private List<GameObject> _splitSource;
    private readonly List<Vector3> _dragStartPositions = new List<Vector3>();
    private readonly List<(SortingGroup group, int order)> _faceOrders = new();
    private readonly List<CanvasSortingState> _canvasSortingStates =
        new List<CanvasSortingState>();

    private Camera _cam;
    private bool _dragging;
    private bool _pendingWorkerRemoval, _packClick;
    private Vector2 _pressedAt;
    internal bool IsDragging => _dragging;
    private Vector3 _offsetWorld;
    private Vector3 _primaryDragStartPosition;
    private Bounds _dragBounds;
    private Plane _dragPlane;
    private float _originalZ;
    private GameObject _shadowInstance;

    private void Awake()
    {
        _cam = Camera.main;
        if (commandManager == null)
            commandManager = FindObjectOfType<CommandManager>();

        if (_cam == null)
            Debug.LogError("[MouseDrag] Main Camera was not found.");
    }

    private void OnMouseDown()
    {
        if (!GameplayAccess.CanInteract || CardOutputFlight.IsFlying(gameObject)) return;
        bool pullWorker = CardWorkService.CanPullWorker(gameObject);
        if (!_cam || (!pullWorker && CardWorkService.IsAnyLocked(CardStackService.GetCards(gameObject))))
            return;

        if (blockWhenPointerOverUI &&
            ((EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) ||
             (MerchantStall.Instance && MerchantStall.Instance.Contains(Input.mousePosition))))
        {
            return;
        }

        _pressedAt = Input.mousePosition;
        _packClick = TryGetComponent<CardIdentity>(out var identity) && CardPackCatalog.Find(identity.cardId) != null;
        _pendingWorkerRemoval = pullWorker;
        _dragging = true;
        _originalZ = transform.position.z;
        BeginStackDrag();
        ResidentCombatView.Select(gameObject);
        RaiseDraggedCardsSortingOrder();

        if (useRaycastPlane)
        {
            _dragPlane = new Plane(-_cam.transform.forward, transform.position);
            Vector3 hitPoint = RayToPlanePoint(Input.mousePosition, _dragPlane);
            _offsetWorld = transform.position - hitPoint;
        }
        else
        {
            Vector3 mouseWorld = ScreenToWorldAtZ(Input.mousePosition, _originalZ);
            _offsetWorld = transform.position - mouseWorld;
        }

        ShowShadow();
    }

    private void OnMouseDrag()
    {
        if (!GameplayAccess.CanInteract) { EndInterruptedDrag(); return; }
        if (!_dragging || _cam == null)
            return;

        if (_packClick && Vector2.Distance(_pressedAt, Input.mousePosition) > 6f) _packClick = false;
        Vector3 target;
        if (useRaycastPlane)
        {
            Vector3 hitPoint = RayToPlanePoint(Input.mousePosition, _dragPlane);
            target = hitPoint + _offsetWorld;
        }
        else
        {
            Vector3 mouseWorld = ScreenToWorldAtZ(Input.mousePosition, _originalZ);
            target = mouseWorld + _offsetWorld;
        }

        target.z = _originalZ - liftZOffset;
        Vector3 center = _dragBounds.center + (target - _primaryDragStartPosition);
        MoveStack(CardStackService.ClampToView(center, _cam, _dragBounds.extents, dragging: true) - _dragBounds.center);
        if (MerchantStall.Instance) MerchantStall.Instance.Preview(_draggedCards, Input.mousePosition);

        if (shadowFollowWhileDragging)
            UpdateShadowPosition();
    }

    private void OnMouseUp() => ReleaseAt(Input.mousePosition);

    private void ReleaseAt(Vector2 pointer)
    {
        if (!GameplayAccess.CanInteract || _pendingWorkerRemoval) { EndInterruptedDrag(); return; }
        if (!_dragging)
            return;

        _dragging = false;
        RestoreDraggedCardsSortingOrder();
        var merchant = MerchantStall.Instance;
        if (merchant)
        {
            if (merchant.Contains(pointer))
            {
                // A rejected sale must not turn into a merge, an equip or a recorded move.
                MoveStack(Vector3.zero);
                HideShadow();
                if (!merchant.Drop(_draggedCards, pointer) && _splitSource != null)
                    CardStackService.RestoreStack(_splitSource);
                return;
            }
            merchant.ClearOffer();
        }
        MoveStack(CardStackService.ClampToView(_dragBounds.center + transform.position - _primaryDragStartPosition,
            _cam, _dragBounds.extents) - _dragBounds.center);
        if (_packClick && Vector2.Distance(_pressedAt, pointer) <= 6f &&
            (transform.position - _primaryDragStartPosition).sqrMagnitude < .01f)
        {
            HideShadow();
            if ((!blockWhenPointerOverUI || !EventSystem.current || !EventSystem.current.IsPointerOverGameObject()) &&
                FindObjectOfType<CardManager>()?.TryOpenPack(gameObject) == true)
                FindObjectOfType<UImanager>()?.ShowCardInfo(null);
            return;
        }
        if (TryDropEquipment())
        {
            HideShadow();
            return;
        }
        CardStackService.TryMergeWithMatchingCard(gameObject);
        RecordStackMove();

        if (shadowHideOnRelease)
            HideShadow();
        else
            UpdateShadowPosition();
    }

    private bool TryDropEquipment()
    {
        if (((Vector2)(transform.position - _primaryDragStartPosition)).sqrMagnitude <= 0.0001f ||
            !TryGetComponent<CardIdentity>(out var identity) || !EndingCatalog.IsEquipment(identity.cardId))
            return false;

        var target = CardStackService.FindDropTarget(gameObject, true);
        if (!target || !target.TryGetComponent<ResidentCombatStats>(out var resident))
            return false;

        // Restore the pile before detaching the selected card. Rejected drops also stay here.
        MoveStack(Vector3.zero);
        if (DayNightManager.Instance?.IsSelling == true ||
            (blockWhenPointerOverUI && EventSystem.current && EventSystem.current.IsPointerOverGameObject()))
            return true;

        if (EndingInventory.TryUseCard(gameObject, resident, out _))
            FindObjectOfType<UImanager>()?.ShowCardInfo(target);
        return true;
    }

    private void Update()
    {
        if (_dragging && !GameplayAccess.CanInteract) EndInterruptedDrag();
    }

    private void EndInterruptedDrag()
    {
        if (!_dragging) return;
        if (MerchantStall.Instance) MerchantStall.Instance.ClearOffer();
        MoveStack(Vector3.zero);
        _pendingWorkerRemoval = false;
        _dragging = false;
        RestoreDraggedCardsSortingOrder();
        HideShadow();
    }

    private void BeginStackDrag()
    {
        _draggedTransforms.Clear();
        _dragStartPositions.Clear();

        List<GameObject> cards = _pendingWorkerRemoval
            ? new List<GameObject> { gameObject }
            : CardStackService.GetCards(gameObject);
        _splitSource = null;
        if (TryGetRequestedSplitCount(cards.Count, out int splitCount))
        {
            _splitSource = cards;
            cards = CardStackService.SplitForDrag(gameObject, splitCount);
        }
        _draggedCards = cards;

        _dragBounds = new Bounds(transform.position, Vector3.zero);
        for (int i = 0; i < cards.Count; i++)
        {
            GameObject card = cards[i];
            if (card == null) continue;

            _draggedTransforms.Add(card.transform);
            _dragStartPositions.Add(card.transform.position);
            _dragBounds.Encapsulate(card.transform.position);
        }

        _primaryDragStartPosition = transform.position;
    }

    private bool TryGetRequestedSplitCount(int stackCount, out int splitCount)
    {
        splitCount = stackCount;
        if (!allowStackSplit || stackCount <= 1)
            return false;

        if (TryReadNumberKey(out int numberCount))
        {
            splitCount = Mathf.Clamp(numberCount, 1, stackCount);
            return splitCount < stackCount;
        }

        if (shiftDragsSingleCard &&
            (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)))
        {
            splitCount = Mathf.Clamp(shiftSplitCount, 1, stackCount);
            return splitCount < stackCount;
        }

        return false;
    }

    private static bool TryReadNumberKey(out int count)
    {
        count = 0;

        if (Input.GetKey(KeyCode.Alpha0) || Input.GetKey(KeyCode.Keypad0))
        {
            count = 10;
            return true;
        }

        for (int i = 1; i <= 9; i++)
        {
            KeyCode alpha = (KeyCode)((int)KeyCode.Alpha0 + i);
            KeyCode keypad = (KeyCode)((int)KeyCode.Keypad0 + i);
            if (Input.GetKey(alpha) || Input.GetKey(keypad))
            {
                count = i;
                return true;
            }
        }

        return false;
    }

    private void MoveStack(Vector3 delta)
    {
        if (_pendingWorkerRemoval)
        {
            // Inspecting a resident with a click must not reset the production timer.
            if (((Vector2)delta).sqrMagnitude < .01f) return;
            if (!CardWorkService.CanPullWorker(gameObject) || !CardWorkService.TryCancelWork(gameObject))
            {
                EndInterruptedDrag();
                return;
            }
            _pendingWorkerRemoval = false;
        }
        for (int i = 0; i < _draggedTransforms.Count; i++)
        {
            Transform cardTransform = _draggedTransforms[i];
            if (cardTransform != null)
                cardTransform.position = _dragStartPositions[i] + delta;
        }
    }

    private void RecordStackMove()
    {
        if (commandManager == null || _draggedTransforms.Count == 0)
            return;

        var endPositions = new List<Vector3>(_draggedTransforms.Count);
        bool moved = false;

        for (int i = 0; i < _draggedTransforms.Count; i++)
        {
            Vector3 endPosition = _draggedTransforms[i] != null
                ? _draggedTransforms[i].position
                : _dragStartPositions[i];

            endPositions.Add(endPosition);
            moved |= (endPosition - _dragStartPositions[i]).sqrMagnitude > 0.0001f;
        }

        if (moved)
        {
            commandManager.Do(new MoveCardCommand(
                _draggedTransforms,
                _dragStartPositions,
                endPositions));
        }
    }

    private void RaiseDraggedCardsSortingOrder()
    {
        RestoreDraggedCardsSortingOrder();

        for (int i = 0; i < _draggedTransforms.Count; i++)
        {
            Transform cardTransform = _draggedTransforms[i];
            if (cardTransform == null) continue;

            var face = cardTransform.GetComponentInChildren<SortingGroup>();
            if (face)
            {
                _faceOrders.Add((face, face.sortingOrder));
                face.sortingOrder += dragSortingOrderBoost;
            }

            Canvas[] canvases = cardTransform.GetComponentsInChildren<Canvas>(true);
            for (int c = 0; c < canvases.Length; c++)
            {
                Canvas canvas = canvases[c];
                _canvasSortingStates.Add(new CanvasSortingState(
                    canvas,
                    canvas.overrideSorting,
                    canvas.sortingOrder));
                canvas.overrideSorting = true;
                canvas.sortingOrder += dragSortingOrderBoost;
            }
        }
    }

    private void RestoreDraggedCardsSortingOrder()
    {
        foreach (var (face, order) in _faceOrders)
            if (face) face.sortingOrder = order;

        for (int i = 0; i < _canvasSortingStates.Count; i++)
        {
            CanvasSortingState state = _canvasSortingStates[i];
            if (state.Canvas == null) continue;

            state.Canvas.overrideSorting = state.OverrideSorting;
            state.Canvas.sortingOrder = state.SortingOrder;
        }

        _faceOrders.Clear();
        _canvasSortingStates.Clear();
    }

    private void ShowShadow()
    {
        if (shadowPrefab == null)
            return;

        if (_shadowInstance == null)
        {
            _shadowInstance = Instantiate(shadowPrefab);
            _shadowInstance.transform.localScale *= CardSpawner.CardScale;
            _shadowInstance.name = gameObject.name + "_Shadow";
        }

        _shadowInstance.SetActive(true);
        UpdateShadowPosition();
    }

    private void HideShadow()
    {
        if (_shadowInstance != null)
            _shadowInstance.SetActive(false);
    }

    private void UpdateShadowPosition()
    {
        if (_shadowInstance != null)
            _shadowInstance.transform.position = transform.position + shadowLocalOffset;
    }

    private Vector3 RayToPlanePoint(Vector3 screenPos, Plane plane)
    {
        Ray ray = _cam.ScreenPointToRay(screenPos);
        return plane.Raycast(ray, out float enter)
            ? ray.GetPoint(enter)
            : transform.position;
    }

    private Vector3 ScreenToWorldAtZ(Vector3 screenPos, float worldZ)
    {
        float distance = Mathf.Abs(worldZ - _cam.transform.position.z);
        screenPos.z = distance;
        return _cam.ScreenToWorldPoint(screenPos);
    }

    private void OnDisable()
    {
        _pendingWorkerRemoval = false;
        if (_dragging && MerchantStall.Instance) MerchantStall.Instance.ClearOffer();
        _dragging = false;
        RestoreDraggedCardsSortingOrder();
        if (_shadowInstance != null)
            _shadowInstance.SetActive(false);
    }

    private readonly struct CanvasSortingState
    {
        public readonly Canvas Canvas;
        public readonly bool OverrideSorting;
        public readonly int SortingOrder;

        public CanvasSortingState(
            Canvas canvas,
            bool overrideSorting,
            int sortingOrder)
        {
            Canvas = canvas;
            OverrideSorting = overrideSorting;
            SortingOrder = sortingOrder;
        }
    }
}

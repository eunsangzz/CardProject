using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// A choice belongs to the dropped pile, not to the inventory. Nothing is locked until selection.
public sealed class StackRecipeChoice : MonoBehaviour
{
    private RectTransform _root, _panel;
    private List<GameObject> _cards;
    private string[] _ids;
    private TMP_FontAsset _font;
    private float _hideAt;

    private void Awake() => enabled = false;

    public void Show(IList<GameObject> cards, EndingRecipe[] recipes)
    {
        Open(cards, new Vector2(28 + 152 * recipes.Length, 244));
        Text(_panel, "무엇을 만들까요?", 22, 0, 90, _panel.rect.width - 36, 38).color = PixelUITheme.Gold;
        var factory = FindObjectOfType<CardFactory>();
        for (int i = 0; i < recipes.Length; i++)
        {
            var recipe = recipes[i];
            float x = (i - (recipes.Length - 1) / 2f) * 152;
            var tile = Box("Choose " + recipe.Key, _panel, x, -20, 142, 165);
            var image = Box("Icon", tile, 0, 33, 76, 72).GetComponent<Image>();
            image.sprite = factory ? factory.GetItemSprite(recipe.Output) : null;
            image.enabled = image.sprite != null;
            image.preserveAspect = true;
            image.raycastTarget = false;
            string count = recipe.Quantity > 1 ? " ×" + recipe.Quantity : "";
            Text(tile, EndingCatalog.Name(recipe.Output) + count, 20, 0, -19, 136, 32);
            Text(tile, $"{recipe.Duration:0}초", 17, 0, -53, 118, 25).color = PixelUITheme.Gold;
            var button = tile.gameObject.AddComponent<Button>();
            PixelUITheme.Current.Style(button);
            button.onClick.AddListener(() => Select(recipe));
        }
    }

    internal void Notify(IList<GameObject> cards, string message)
    {
        Open(cards, new Vector2(402, 66));
        Text(_panel, message, 19, 0, 0, 368, 54);
        _panel.GetComponent<Image>().raycastTarget = false;
        _hideAt = Time.unscaledTime + 2f;
    }

    private void Open(IList<GameObject> cards, Vector2 size)
    {
        Close();
        _cards = new List<GameObject>(cards);
        _ids = _cards.Select(c => c.GetComponent<CardIdentity>().UniqueId).ToArray();
        if (!_root)
        {
            var go = new GameObject("Stack recipes", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _root = go.GetComponent<RectTransform>();
            _root.SetParent(transform, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32100;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            _font = Resources.Load<TutorialScenario>("Tutorial/FirstPlay").Font;
        }
        _panel = Box("Recipe choice", _root, 0, 0, size.x, size.y);
        PixelUITheme.Current.Frame(_panel, 1);
        _hideAt = float.PositiveInfinity;
        enabled = true;
        Position();
    }

    private void Position()
    {
        var camera = Camera.main;
        if (!camera) return;
        var bounds = _root.rect;
        var top = camera.WorldToViewportPoint(_cards[0].transform.position + Vector3.up * (CardSpawner.CardHeight / 2));
        var bottom = camera.WorldToViewportPoint(_cards[_cards.Count - 1].transform.position - Vector3.up * (CardSpawner.CardHeight / 2));
        var half = _panel.sizeDelta * .5f;
        float x = (top.x - .5f) * bounds.width;
        float y = (top.y - .5f) * bounds.height + half.y + 14;
        if (y + half.y > bounds.yMax - 86)
            y = (bottom.y - .5f) * bounds.height - half.y - 14;
        _panel.anchoredPosition = new Vector2(
            Mathf.Clamp(x, bounds.xMin + half.x + 10, bounds.xMax - half.x - 10),
            Mathf.Clamp(y, bounds.yMin + half.y + 12, bounds.yMax - half.y - 86));
    }

    private bool StillValid()
    {
        if (!GameTimeController.CanStartWork || TurnBattleManager.IsBattleRunning) return false;
        for (int i = 0; i < _cards.Count; i++)
        {
            var card = _cards[i];
            if (!card || !card.activeInHierarchy || CardWorkService.IsLocked(card) ||
                card.GetComponent<CardIdentity>().UniqueId != _ids[i]) return false;
        }
        return CardStackService.IsSamePile(_cards);
    }

    private void Select(EndingRecipe recipe)
    {
        if (!enabled || !StillValid()) { Close(); return; }
        var cards = _cards;
        Close();
        if (!EndingInventory.TryStartFromStack(recipe, cards, out var reason)) Notify(cards, reason);
    }

    private void LateUpdate()
    {
        if (!StillValid() || Time.unscaledTime >= _hideAt || Input.GetKeyDown(KeyCode.Escape) ||
            Input.GetMouseButtonDown(1) || (Input.GetMouseButtonDown(0) &&
            !RectTransformUtility.RectangleContainsScreenPoint(_panel, Input.mousePosition)))
        {
            Close();
            return;
        }
        Position();
    }

    public void Close()
    {
        if (_panel)
        {
            _panel.gameObject.SetActive(false);
            Destroy(_panel.gameObject);
            _panel = null;
        }
        _cards = null;
        _ids = null;
        enabled = false;
    }

    private static RectTransform Box(string name, Transform parent, float x, float y, float w, float h)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(w, h);
        return rect;
    }

    private TextMeshProUGUI Text(Transform parent, string value, int size, float x, float y, float w, float h)
    {
        var go = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var label = go.GetComponent<TextMeshProUGUI>();
        label.rectTransform.anchoredPosition = new Vector2(x, y);
        label.rectTransform.sizeDelta = new Vector2(w, h);
        label.font = _font;
        label.fontSize = size;
        label.fontSizeMin = 14;
        label.fontSizeMax = size;
        label.enableAutoSizing = true;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        label.text = value;
        label.color = PixelUITheme.Ink;
        return label;
    }
}

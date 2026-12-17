using UnityEngine;
using UnityEngine.UI;

public sealed class CardWorkProgress : MonoBehaviour
{
    private Slider _slider;
    private float _remaining;
    private bool _running;

    // Additional space above the back card for the tool, meter and top HUD.
    internal const float Headroom = 2.05f;
    private Image _target, _tool;
    private TMPro.TextMeshProUGUI _production;
    private CardWorkEffects _effects;
    private int _lastBeat;

    internal void PositionAbove(Transform backCard)
    {
        float rise = backCard.position.y - transform.position.y;
        _slider.transform.parent.localPosition = new Vector3(0f, .80f + rise / transform.lossyScale.y, -.1f);
    }

    internal void Configure(System.Collections.Generic.List<GameObject> participants, int residents)
    {
        EnsureSlider();
        PositionAbove(participants[participants.Count - 1].transform);

        var target = participants.Count > residents ? participants[residents] : null;
        var icon = target ? target.transform.Find("Card_Alt1_Front/Item")?.GetComponent<SpriteRenderer>() : null;
        if (!icon || !target.TryGetComponent<CardIdentity>(out var id))
        {
            if (_tool) _tool.gameObject.SetActive(false);
            if (_target) _target.gameObject.SetActive(false);
            return;
        }

        if (!_target)
        {
            _target = Icon("Work target", 38);
            _target.rectTransform.anchoredPosition = new Vector2(-10, 27);
            _tool = Icon("Work tool", 42);
            _tool.rectTransform.pivot = new Vector2(.15f, .15f);
            _tool.rectTransform.localScale = new Vector3(-1, 1, 1);
            _tool.rectTransform.anchoredPosition = new Vector2(28, 14);
        }

        _effects = CardWorkEffects.Get(gameObject);
        _target.sprite = icon.sprite;
        _tool.sprite = PixelUITheme.Current.WorkTool(id.cardId);
        _target.gameObject.SetActive(true);
        _tool.gameObject.SetActive(true);
        AnimateTool(0);
        _lastBeat = -1; // The first update may resume a saved job several beats in.
    }

    internal void ShowProduct(CardId output)
    {
        if (!_target || !_tool) return;
        var factory = FindObjectOfType<CardFactory>();
        var art = factory ? factory.GetItemSprite(output) : null;
        if (!art) return;
        _target.sprite = art;
        _tool.sprite = PixelUITheme.Current.WorkTool(output == CardId.Iron || output == CardId.Gold || output == CardId.Stone
            ? CardId.Rock : output);
    }

    internal void ShowProductionState(bool full)
    {
        if (!_production)
        {
            var go = new GameObject("Production status", typeof(RectTransform), typeof(TMPro.TextMeshProUGUI));
            go.transform.SetParent(_slider.transform, false);
            _production = go.GetComponent<TMPro.TextMeshProUGUI>();
            _production.font = Resources.Load<TutorialScenario>("Tutorial/FirstPlay").Font;
            _production.fontSize = 14;
            _production.alignment = TMPro.TextAlignmentOptions.Center;
            _production.raycastTarget = false;
            _production.rectTransform.sizeDelta = new Vector2(104, 20);
            _production.rectTransform.anchoredPosition = new Vector2(0, 63);
            _production.color = new Color(.17f, .09f, .06f);
        }
        if (!_production.gameObject.activeSelf) _production.gameObject.SetActive(true);
        _production.text = full ? "한도 도달" : "반복 생산";
    }

    private Image Icon(string label, int size)
    {
        var image = CreateImage(label, _slider.transform, Color.white).GetComponent<Image>();
        image.rectTransform.sizeDelta = new Vector2(size, size);
        image.preserveAspect = true;
        image.raycastTarget = false;
        return image;
    }

    private void AnimateTool(float elapsed)
    {
        if (!_tool || !_tool.gameObject.activeSelf) return;
        int beat = Mathf.FloorToInt(elapsed);
        if (_lastBeat >= 0 && beat > _lastBeat)
            _effects.Burst(_target.transform.position, false);
        _lastBeat = beat;
        float cycle = elapsed - beat;
        float swing = Mathf.SmoothStep(0, 1, (cycle - .60f) / .235f) - Mathf.SmoothStep(0, 1, (cycle - .835f) / .165f);
        float hit = Mathf.Clamp01(1 - Mathf.Min(elapsed < .3f ? 1 : cycle, 1 - cycle) / .09f);
        _tool.rectTransform.localRotation = Quaternion.Euler(0, 0, -53 - 57 * swing + 63 * hit);
        _target.rectTransform.localRotation = Quaternion.Euler(0, 0, hit * 8f);
    }

    public void Begin(float duration)
    {
        EnsureSlider();

        float safeDuration = Mathf.Max(0.01f, duration);
        _remaining = safeDuration;
        _slider.minValue = 0f;
        _slider.maxValue = safeDuration;
        _slider.value = _remaining;
        _slider.gameObject.SetActive(true);
        _running = true;
    }

    public void Finish()
    {
        if (_production) _production.gameObject.SetActive(false);
        _running = false;
        if (_slider != null)
            _slider.gameObject.SetActive(false);
    }

    public void ShowRemaining(float duration, float remaining)
    {
        EnsureSlider();
        _running = false;
        _slider.minValue = 0;
        _slider.maxValue = duration;
        _slider.value = remaining;
        AnimateTool(Mathf.Max(0, duration - remaining));
        _slider.gameObject.SetActive(true);
    }

    private void Update()
    {
        if (!_running || _slider == null)
            return;

        _remaining = Mathf.Max(0f, _remaining - Time.deltaTime);
        _slider.value = _remaining;

        if (_remaining <= 0f)
            Finish();
    }

    private void EnsureSlider()
    {
        if (_slider != null)
            return;

        var canvasObject = new GameObject(
            "WorkProgressCanvas",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler));
        canvasObject.transform.SetParent(transform, false);
        canvasObject.transform.localPosition = new Vector3(0f, 0.72f, -0.1f);
        canvasObject.transform.localScale = Vector3.one * 0.01f;

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 100;

        RectTransform canvasRect = canvasObject.GetComponent<RectTransform>();
        canvasRect.sizeDelta = new Vector2(90f, 12f);

        GameObject sliderObject = new GameObject(
            "WorkProgressSlider",
            typeof(RectTransform),
            typeof(Slider));
        sliderObject.transform.SetParent(canvasObject.transform, false);
        Stretch(sliderObject.GetComponent<RectTransform>());

        GameObject background = CreateImage(
            "Background",
            sliderObject.transform,
            new Color(0.12f, 0.12f, 0.12f, 0.9f));
        Stretch(background.GetComponent<RectTransform>());

        GameObject fillArea = new GameObject("Fill Area", typeof(RectTransform));
        fillArea.transform.SetParent(sliderObject.transform, false);
        Stretch(fillArea.GetComponent<RectTransform>(), 2f);

        GameObject fill = CreateImage(
            "Fill",
            fillArea.transform,
            new Color(0.95f, 0.75f, 0.2f, 1f));
        Stretch(fill.GetComponent<RectTransform>());

        _slider = sliderObject.GetComponent<Slider>();
        _slider.fillRect = fill.GetComponent<RectTransform>();
        _slider.targetGraphic = fill.GetComponent<Image>();
        _slider.direction = Slider.Direction.LeftToRight;
        _slider.transition = Selectable.Transition.None;
        _slider.interactable = false;
        PixelUITheme.Current.Progress(background.GetComponent<Image>(), fill.GetComponent<Image>());
    }

    private static GameObject CreateImage(
        string name,
        Transform parent,
        Color color)
    {
        var imageObject = new GameObject(name, typeof(RectTransform), typeof(Image));
        imageObject.transform.SetParent(parent, false);
        imageObject.GetComponent<Image>().color = color;
        return imageObject;
    }

    private static void Stretch(RectTransform rect, float padding = 0f)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(padding, padding);
        rect.offsetMax = new Vector2(-padding, -padding);
    }
}

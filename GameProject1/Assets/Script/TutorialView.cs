using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class TutorialView : MonoBehaviour
{
    public event Action Confirmed;
    public event Action Skipped;
    private RectTransform _root;
    private GameObject _panel, _backdrop, _menu;
    private TextMeshProUGUI _title, _body, _progress;
    private Button _confirm, _skip;
    private TMP_FontAsset _font;
    private bool _guidePaused;
    private IDisposable _menuPause;
    private readonly List<Transform> _targets = new List<Transform>();
    private readonly List<RectTransform> _frames = new List<RectTransform>();

    public static TutorialView Create()
    {
        var host = new GameObject("FirstPlayGuide", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = host.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000;
        var scaler = host.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        return host.AddComponent<TutorialView>();
    }

    private void Awake()
    {
        _root = GetComponent<RectTransform>();
        var scenario = Resources.Load<TutorialScenario>("Tutorial/FirstPlay");
        _font = scenario != null ? scenario.Font : Resources.Load<TMP_FontAsset>("Fonts/Regular SDF");
        _backdrop = Box("PauseBackdrop", _root, new Color(0, 0, 0, 0.45f)).gameObject;
        Stretch(_backdrop.GetComponent<RectTransform>());
        _backdrop.SetActive(false);

        RectTransform panel = Box("Lesson", _root, new Color(0.09f, 0.10f, 0.12f, 0.97f));
        panel.anchorMin = panel.anchorMax = panel.pivot = Vector2.one;
        panel.anchoredPosition = new Vector2(-20, -144);
        panel.sizeDelta = new Vector2(380, 450);
        PixelUITheme.Current.Frame(panel);
        _panel = panel.gameObject;
        _progress = Text("Progress", panel, 14, new Color(1f, 0.75f, 0.30f));
        Place(_progress.rectTransform, 20, 16, 340, 22);
        _title = Text("Title", panel, 24, Color.white);
        Place(_title.rectTransform, 20, 48, 340, 60);
        _body = Text("Body", panel, 18, PixelUITheme.Ink);
        _body.enableAutoSizing = true;
        _body.fontSizeMin = 15;
        _body.fontSizeMax = 18;
        Place(_body.rectTransform, 20, 115, 340, 265);
        _confirm = Button("Confirm", panel, "확인하고 계속", () => Confirmed?.Invoke());
        Place(_confirm.GetComponent<RectTransform>(), 20, 394, 166, 38);
        _skip = Button("Skip", panel, "안내 건너뛰기", () => Skipped?.Invoke());
        Place(_skip.GetComponent<RectTransform>(), 196, 394, 164, 38);

        var menuButton = Button("Menu", _root, "메뉴", OpenMenu);
        var menuRect = menuButton.GetComponent<RectTransform>();
        menuRect.anchorMin = menuRect.anchorMax = menuRect.pivot = Vector2.zero;
        menuRect.anchoredPosition = new Vector2(20, 20);
        menuRect.sizeDelta = new Vector2(100, 40);
        BuildMenu();
        HideGuide();
    }

    public void Show(string title, string body, string progress, bool needsConfirm, bool paused)
    {
        _panel.SetActive(true);
        _title.text = title;
        _body.text = body;
        _progress.text = progress;
        _confirm.gameObject.SetActive(needsConfirm);
        _skip.gameObject.SetActive(true);
        _guidePaused = paused;
        RefreshBackdrop();
    }

    public void ShowCompleted()
    {
        Show("첫 전투까지 배웠습니다", "이제 스스로 생존을 이어가세요.\n카드와 자원, 날짜는 그대로 유지됩니다.",
            "안내 완료", true, false);
        _skip.gameObject.SetActive(false);
        SetHighlights(Array.Empty<Transform>());
    }

    public void HideGuide()
    {
        if (_panel != null) _panel.SetActive(false);
        _guidePaused = false;
        SetHighlights(Array.Empty<Transform>());
        RefreshBackdrop();
    }

    public void SetHighlights(IReadOnlyList<Transform> targets)
    {
        _targets.Clear();
        for (int i = 0; i < targets.Count && i < 12; i++)
            if (targets[i] != null) _targets.Add(targets[i]);
        while (_frames.Count < _targets.Count)
        {
            RectTransform frame = Box("TargetHighlight", _root, new Color(1, 0.7f, 0.15f, 0.06f));
            frame.GetComponent<Image>().raycastTarget = false;
            // Outline duplicates the entire Image mesh and would obscure the target.
            for (int edge = 0; edge < 4; edge++)
            {
                RectTransform border = Box("Border", frame, new Color(1f, 0.73f, 0.22f, 0.95f));
                border.GetComponent<Image>().raycastTarget = false;
                bool horizontal = edge < 2;
                float side = edge % 2;
                border.anchorMin = horizontal ? new Vector2(0, side) : new Vector2(side, 0);
                border.anchorMax = horizontal ? new Vector2(1, side) : new Vector2(side, 1);
                border.sizeDelta = horizontal ? new Vector2(0, 3) : new Vector2(3, 0);
                border.anchoredPosition = Vector2.zero;
            }
            frame.SetSiblingIndex(1);
            _frames.Add(frame);
        }
        for (int i = 0; i < _frames.Count; i++)
            if (_frames[i] != null) _frames[i].gameObject.SetActive(i < _targets.Count);
    }

    private void LateUpdate()
    {
        for (int i = 0; i < _targets.Count; i++)
        {
            Transform target = _targets[i];
            RectTransform frame = _frames[i];
            if (frame == null) continue;
            if (target == null || !target.gameObject.activeInHierarchy)
            { frame.gameObject.SetActive(false); continue; }
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
            Vector2 max = new Vector2(float.MinValue, float.MinValue);
            if (target is RectTransform ui)
            {
                var corners = new Vector3[4];
                ui.GetWorldCorners(corners);
                Canvas canvas = ui.GetComponentInParent<Canvas>();
                Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
                    ? canvas.worldCamera : null;
                foreach (Vector3 corner in corners)
                    Include(RectTransformUtility.WorldToScreenPoint(camera, corner), ref min, ref max);
            }
            else
            {
                Camera camera = Camera.main;
                SpriteRenderer sprite = null;
                foreach (var renderer in target.GetComponentsInChildren<SpriteRenderer>())
                    if (renderer.sprite != null && renderer.name != "Shadow") { sprite = renderer; break; }
                if (camera == null || sprite == null) { frame.gameObject.SetActive(false); continue; }
                Bounds b = sprite.bounds;
                Include(camera.WorldToScreenPoint(new Vector3(b.min.x, b.min.y, b.center.z)), ref min, ref max);
                Include(camera.WorldToScreenPoint(new Vector3(b.max.x, b.max.y, b.center.z)), ref min, ref max);
            }
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, min, null, out Vector2 a);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, max, null, out Vector2 b2);
            frame.anchorMin = frame.anchorMax = new Vector2(0.5f, 0.5f);
            frame.pivot = new Vector2(0.5f, 0.5f);
            frame.anchoredPosition = (a + b2) * 0.5f;
            frame.sizeDelta = b2 - a + new Vector2(12, 12);
            frame.gameObject.SetActive(true);
        }
    }

    private static void Include(Vector2 point, ref Vector2 min, ref Vector2 max)
    { min = Vector2.Min(min, point); max = Vector2.Max(max, point); }

    private void BuildMenu()
    {
        var panel = Box("GameMenu", _root, new Color(0.09f, 0.10f, 0.12f, 1));
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
        panel.sizeDelta = new Vector2(400, 362);
        PixelUITheme.Current.Frame(panel);
        _menu = panel.gameObject;
        var title = Text("Title", panel, 24, PixelUITheme.Gold);
        title.text = "게임 메뉴";
        Place(title.rectTransform, 24, 20, 352, 38);
        string[] labels = { "계속하기", "저장", "저장 후 시작 화면", "새 게임", "튜토리얼부터" };
        Action[] actions = { CloseMenu, () => GameSaveController.Instance?.SaveThen(() => SaveMenuOverlay.UpdateStatus(GameSaveController.Status)),
            GameSessionLauncher.ReturnToMenu, () => GameSessionLauncher.StartNewGame(false), () => GameSessionLauncher.StartNewGame(true) };
        for (int i = 0; i < labels.Length; i++)
        {
            var button = Button("Action" + i, panel, labels[i], actions[i]);
            Place(button.GetComponent<RectTransform>(), 24, 74 + 54 * i, 352, 44);
        }
        _menu.SetActive(false);
    }

    public void OpenMenu()
    {
        if (_menu.activeSelf) return;
        _menuPause = GameTimeController.AcquirePause();
        _menu.SetActive(true);
        _menu.transform.SetAsLastSibling();
        RefreshBackdrop();
    }
    private void CloseMenu()
    {
        _menuPause?.Dispose();
        _menuPause = null;
        _menu.SetActive(false);
        RefreshBackdrop();
    }
    private void RefreshBackdrop()
    {
        if (_backdrop != null) _backdrop.SetActive(_guidePaused || (_menu != null && _menu.activeSelf));
    }
    private void OnDestroy() { _menuPause?.Dispose(); }

    private RectTransform Box(string name, Transform parent, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        go.GetComponent<Image>().color = color;
        return go.GetComponent<RectTransform>();
    }
    private TextMeshProUGUI Text(string name, Transform parent, int size, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var text = go.GetComponent<TextMeshProUGUI>();
        if (_font != null) text.font = _font;
        text.fontSize = size;
        text.color = color;
        text.raycastTarget = false;
        text.alignment = TextAlignmentOptions.TopLeft;
        return text;
    }
    private Button Button(string name, Transform parent, string label, Action action)
    {
        RectTransform rect = Box(name, parent, new Color(0.28f, 0.24f, 0.19f, 1));
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = rect.GetComponent<Image>();
        button.onClick.AddListener(() => action());
        var text = Text("Label", rect, 17, Color.white);
        text.text = label;
        text.alignment = TextAlignmentOptions.Center;
        Stretch(text.rectTransform);
        PixelUITheme.Current.Style(button, name == "Confirm" || name == "Action0");
        return button;
    }
    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
    private static void Place(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
    }
}

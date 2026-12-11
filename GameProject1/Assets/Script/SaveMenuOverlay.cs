using System;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class SaveMenuOverlay : MonoBehaviour
{
    private static SaveMenuOverlay _instance;
    private TextMeshProUGUI _status;
    private GameObject _dialog;
    private IDisposable _pause;
    private TMP_FontAsset _font;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap() { Ensure(); _instance.SceneChanged(SceneManager.GetActiveScene(), LoadSceneMode.Single); }
    private static void Ensure()
    {
        if (_instance != null) return;
        var root = new GameObject("SaveMenus", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        DontDestroyOnLoad(root);
        var canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 32500;
        var scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080); scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        _instance = root.AddComponent<SaveMenuOverlay>();
        _instance._font = Resources.Load<TutorialScenario>("Tutorial/FirstPlay")?.Font;
        SceneManager.sceneLoaded += _instance.SceneChanged;
    }
    private void SceneChanged(Scene scene, LoadSceneMode mode)
    {
        CloseDialog();
        foreach (Transform child in transform) Destroy(child.gameObject);
        _status = null;
        if (FindObjectOfType<SceneController>() == null || FindObjectOfType<GameManager>() != null) return;
        foreach (var button in FindObjectsOfType<Button>())
            for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
                if (button.onClick.GetPersistentTarget(i) is SceneController) { button.gameObject.SetActive(false); break; }
        var panel = Panel(transform, new Vector2(470, 400));
        Label(panel, "게임 시작", 28, 25, 28, 420, 45);
        bool canContinue = GameSaveController.Store.TryRead(out var save, out var message);
        var resume = Button(panel, "이어하기", 25, 100, 420, GameSessionLauncher.ContinueGame, primary: true);
        resume.interactable = canContinue;
        Button(panel, "새 게임", 25, 160, 420, () => GameSessionLauncher.StartNewGame(false));
        Button(panel, "튜토리얼부터", 25, 220, 420, () => GameSessionLauncher.StartNewGame(true));
        Button(panel, "게임 종료", 25, 280, 420, Application.Quit);
        string summary = canContinue ? $"{save.economy.Day}일 · 골드 {save.economy.gold} · {new DateTime(save.savedUtcTicks, DateTimeKind.Utc).ToLocalTime():MM/dd HH:mm}" : message;
        Label(panel, summary, 16, 25, 345, 420, 45);
        if (!string.IsNullOrEmpty(GameSaveController.Status) && GameSaveController.Status.StartsWith("불러오기 실패")) ShowMessage(GameSaveController.Status);
    }
    public static void UpdateStatus(string message)
    {
        Ensure();
        if (_instance._status == null)
        {
            var status = new GameObject("Save Status", typeof(RectTransform), typeof(Image));
            var rect = status.GetComponent<RectTransform>();
            rect.SetParent(_instance.transform, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -80f);
            rect.sizeDelta = new Vector2(340, 28);
            PixelUITheme.Current.Inset(rect);
            status.GetComponent<Image>().raycastTarget = false;
            _instance._status = _instance.Label(rect, message, 16, 8, 0, 324, 28);
            _instance._status.alignment = TextAlignmentOptions.Center;
        }
        _instance._status.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(message));
        _instance._status.text = message;
    }
    public static void ShowMessage(string message) => Open(message, null);
    public static void Confirm(string message, Action confirmed, string confirmLabel = "새 게임 시작") => Open(message, confirmed, confirmLabel);
    private static void Open(string message, Action confirmed, string confirmLabel = "새 게임 시작")
    {
        Ensure(); _instance.CloseDialog();
        _instance._pause = GameTimeController.AcquirePause();
        var backdrop = new GameObject("SaveDialog", typeof(RectTransform), typeof(Image));
        backdrop.transform.SetParent(_instance.transform, false);
        var rect = backdrop.GetComponent<RectTransform>(); rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
        backdrop.GetComponent<Image>().color = new Color(0, 0, 0, 0.6f); _instance._dialog = backdrop;
        var panel = _instance.Panel(backdrop.transform, new Vector2(560, 260));
        _instance.Label(panel, message, 21, 25, 25, 510, 140);
        _instance.Button(panel, confirmed == null ? "확인" : confirmLabel, 25, 190, 240, () => { _instance.CloseDialog(); confirmed?.Invoke(); }, primary: true);
        if (confirmed != null) _instance.Button(panel, "취소", 295, 190, 240, _instance.CloseDialog);
    }
    private void CloseDialog()
    {
        _pause?.Dispose(); _pause = null;
        if (_dialog != null) { _dialog.SetActive(false); Destroy(_dialog); }
        _dialog = null;
    }
    private RectTransform Panel(Transform parent, Vector2 size)
    {
        var go = new GameObject("Panel", typeof(RectTransform), typeof(Image)); go.transform.SetParent(parent, false);
        var rect = go.GetComponent<RectTransform>(); rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * 0.5f;
        rect.sizeDelta = size; PixelUITheme.Current.Frame(rect);
        return rect;
    }
    private TextMeshProUGUI Label(Transform parent, string value, int size, float x, float y, float width, float height)
    {
        var go = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI)); go.transform.SetParent(parent, false);
        var text = go.GetComponent<TextMeshProUGUI>(); text.text = value; if (_font != null) text.font = _font;
        text.fontSize = size; text.color = PixelUITheme.Ink; text.raycastTarget = false;
        Place(text.rectTransform, x, y, width, height); return text;
    }
    private Button Button(Transform parent, string label, float x, float y, float width, Action action, bool primary = false)
    {
        var go = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Button)); go.transform.SetParent(parent, false);
        Place(go.GetComponent<RectTransform>(), x, y, width, 45);
        var button = go.GetComponent<Button>(); button.targetGraphic = go.GetComponent<Image>(); button.onClick.AddListener(() => action());
        Label(go.transform, label, 20, 0, 7, width, 34).alignment = TextAlignmentOptions.Center;
        PixelUITheme.Current.Style(button, primary);
        return button;
    }
    private static void Place(RectTransform rect, float x, float y, float width, float height)
    { rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1); rect.anchoredPosition = new Vector2(x, -y); rect.sizeDelta = new Vector2(width, height); }
    private void OnDestroy() { SceneManager.sceneLoaded -= SceneChanged; _pause?.Dispose(); if (_instance == this) _instance = null; }
}

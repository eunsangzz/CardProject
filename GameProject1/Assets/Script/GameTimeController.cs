using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Owns the player's simulation speed separately from modal/tutorial pauses.
/// A player pause keeps UI and card input alive, but prevents new card work.
/// </summary>
public sealed class GameTimeController : MonoBehaviour
{
    public static float SelectedSpeed => EnsureInstance()._selectedSpeed;
    private const float NormalSpeed = 1f;
    private const string UiRootName = "GameTimeControls";

    private static GameTimeController _instance;
    private readonly float[] _speeds = { 1f, 2f, 5f };
    private readonly string[] _speedLabels = { "1x", "2x", "5x" };

    private float _selectedSpeed = NormalSpeed;
    private bool _playerPaused;
    private bool _modalPaused;
    private bool _gameOverPaused;
    private readonly HashSet<int> _pauseOwners = new HashSet<int>();
    private int _nextPauseId;
    private GameObject _uiRoot;
    private Button _pauseButton;
    private Button[] _speedButtons;

    public static bool IsPlayerPaused => _instance != null && _instance._playerPaused;
    public static bool IsModalPaused => _instance != null &&
        (_instance._modalPaused || _instance._pauseOwners.Count > 0);

    public static bool IsSimulationPaused => Time.timeScale <= 0f ||
        (_instance != null && (_instance._playerPaused || IsModalPaused || _instance._gameOverPaused));

    public static bool CanStartWork => !IsSimulationPaused && GameplayAccess.CanStartDayAction;

    public static IDisposable AcquirePause()
    {
        var controller = EnsureInstance();
        int id = ++controller._nextPauseId;
        controller._pauseOwners.Add(id);
        controller.ApplyTimeScale();
        controller.RefreshButtonVisuals();
        return new PauseHandle(controller, id);
    }

    private sealed class PauseHandle : IDisposable
    {
        private GameTimeController _owner;
        private readonly int _id;
        public PauseHandle(GameTimeController owner, int id) { _owner = owner; _id = id; }
        public void Dispose()
        {
            if (_owner != null && _owner._pauseOwners.Remove(_id))
            {
                _owner.ApplyTimeScale();
                _owner.RefreshButtonVisuals();
            }
            _owner = null;
        }
    }

    public static void SetGameOverPaused(bool paused)
    {
        var controller = EnsureInstance();
        controller._gameOverPaused = paused;
        controller.ApplyTimeScale();
        controller.RefreshButtonVisuals();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        EnsureInstance();
    }

    public static void SetModalPaused(bool paused)
    {
        EnsureInstance().SetModalPauseInternal(paused);
    }

    public static void ResetForNewGame()
    {
        GameTimeController controller = EnsureInstance();
        controller._selectedSpeed = NormalSpeed;
        controller._playerPaused = false;
        controller._modalPaused = false;
        controller._gameOverPaused = false;
        controller._pauseOwners.Clear();
        controller.ApplyTimeScale();
        controller.RefreshButtonVisuals();
    }

    private static GameTimeController EnsureInstance()
    {
        if (_instance != null)
            return _instance;

        GameObject host = new GameObject(nameof(GameTimeController));
        DontDestroyOnLoad(host);
        _instance = host.AddComponent<GameTimeController>();
        return _instance;
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;
        DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded += HandleSceneLoaded;
        ApplyTimeScale();
    }

    private void Update()
    {
        HandleKeyboardInput();

        if (_uiRoot == null && FindObjectOfType<CardManager>() != null)
            CreateUi();
    }

    private void HandleKeyboardInput()
    {
        if (IsModalPaused || _gameOverPaused || !Input.GetKeyDown(KeyCode.Space))
            return;

        if (_playerPaused)
        {
            SelectSpeed(_selectedSpeed);
            return;
        }

        _playerPaused = true;
        ApplyTimeScale();
        RefreshButtonVisuals();
    }

    private void OnDestroy()
    {
        if (_instance != this)
            return;

        SceneManager.sceneLoaded -= HandleSceneLoaded;
        _instance = null;
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single)
            return;

        _uiRoot = null;
        _pauseButton = null;
        _speedButtons = null;
        ResetForNewGame();
    }

    private void TogglePause()
    {
        if (IsModalPaused || _gameOverPaused) return;
        _playerPaused = !_playerPaused;
        ApplyTimeScale();
        RefreshButtonVisuals();
    }

    public static void RestorePaused(float speed)
    {
        var controller = EnsureInstance();
        controller._selectedSpeed = speed;
        controller._playerPaused = true;
        controller.ApplyTimeScale();
        controller.RefreshButtonVisuals();
    }

    private void SelectSpeed(float speed)
    {
        if (IsModalPaused || _gameOverPaused) return;
        _selectedSpeed = speed;
        _playerPaused = false;
        ApplyTimeScale();
        RefreshButtonVisuals();
    }

    private void SetModalPauseInternal(bool paused)
    {
        _modalPaused = paused;
        ApplyTimeScale();
        RefreshButtonVisuals();
    }

    private void ApplyTimeScale()
    {
        Time.timeScale = _playerPaused || IsModalPaused || _gameOverPaused ? 0f : _selectedSpeed;
    }

    private void CreateUi()
    {
        Canvas canvas = ResolveScreenCanvas();
        if (canvas == null)
            return;

        Transform existing = canvas.transform.Find(UiRootName);
        if (existing != null)
            Destroy(existing.gameObject);

        _uiRoot = new GameObject(UiRootName, typeof(RectTransform), typeof(Image));
        _uiRoot.transform.SetParent(canvas.transform, false);

        RectTransform rootRect = _uiRoot.GetComponent<RectTransform>();
        rootRect.anchorMin = Vector2.one;
        rootRect.anchorMax = Vector2.one;
        rootRect.pivot = Vector2.one;
        rootRect.anchoredPosition = new Vector2(-20f, -64f);
        rootRect.sizeDelta = new Vector2(276f, 48f);

        _uiRoot.GetComponent<Image>().color = new Color(0.08f, 0.07f, 0.06f, 0.88f);

        _pauseButton = CreateButton(_uiRoot.transform, "Pause", "정지", 0);
        _pauseButton.onClick.AddListener(TogglePause);

        _speedButtons = new Button[_speeds.Length];
        for (int i = 0; i < _speeds.Length; i++)
        {
            float speed = _speeds[i];
            _speedButtons[i] = CreateButton(
                _uiRoot.transform,
                "Speed" + _speedLabels[i],
                _speedLabels[i],
                i + 1);
            _speedButtons[i].onClick.AddListener(() => SelectSpeed(speed));
        }

        RefreshButtonVisuals();
    }

    private static Button CreateButton(
        Transform parent,
        string objectName,
        string label,
        int index)
    {
        GameObject buttonObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(Image),
            typeof(Button));
        buttonObject.transform.SetParent(parent, false);

        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 0.5f);
        rect.anchorMax = new Vector2(0f, 0.5f);
        rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = new Vector2(6f + index * 68f, 0f);
        rect.sizeDelta = new Vector2(62f, 36f);

        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = buttonObject.GetComponent<Image>();

        GameObject textObject = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(buttonObject.transform, false);

        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.text = label;
        text.fontSize = 19f;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.white;
        text.raycastTarget = false;

        TMP_FontAsset font = Resources.Load<TMP_FontAsset>("Fonts/Regular SDF");
        if (font == null)
            font = Resources.Load<TutorialScenario>("Tutorial/FirstPlay")?.Font;
        if (font != null)
            text.font = font;

        return button;
    }

    private void RefreshButtonVisuals()
    {
        if (_pauseButton != null)
        {
            _pauseButton.interactable = !IsModalPaused && !_gameOverPaused;
            _pauseButton.GetComponentInChildren<TextMeshProUGUI>().text = _playerPaused ? "재개" : "정지";
        }
        SetButtonColor(_pauseButton, _playerPaused);

        if (_speedButtons == null)
            return;

        for (int i = 0; i < _speedButtons.Length; i++)
        {
            if (_speedButtons[i] != null)
                _speedButtons[i].interactable = !IsModalPaused && !_gameOverPaused;
            bool selected = !_playerPaused && Mathf.Approximately(_selectedSpeed, _speeds[i]);
            SetButtonColor(_speedButtons[i], selected);
        }
    }

    private static void SetButtonColor(Button button, bool selected)
    {
        if (button == null)
            return;

        Image image = button.GetComponent<Image>();
        if (image != null)
        {
            image.color = selected
                ? new Color(0.95f, 0.58f, 0.16f, 1f)
                : new Color(0.30f, 0.24f, 0.18f, 1f);
        }
    }

    private static Canvas ResolveScreenCanvas()
    {
        Canvas[] canvases = FindObjectsOfType<Canvas>(true);
        Canvas fallback = null;

        for (int i = 0; i < canvases.Length; i++)
        {
            Canvas canvas = canvases[i];
            if (canvas == null || canvas.GetComponent<TutorialView>() != null ||
                canvas.renderMode == RenderMode.WorldSpace)
                continue;

            if (fallback == null)
                fallback = canvas;

            if (canvas.renderMode == RenderMode.ScreenSpaceOverlay)
                return canvas;
        }

        return fallback;
    }
}

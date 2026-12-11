using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Creates an ordinary, editable scene asset; it does not construct the menu at runtime.
public static class StartSceneBuilder
{
    public const string ScenePath = "Assets/Scenes/StartScene.unity";
    private static TMP_FontAsset Font => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/CookieRunFont_TTF/Regular SDF.asset");
    private static readonly Color Ink = new Color(.88f, .90f, .86f);
    private static readonly Color Muted = new Color(.58f, .66f, .65f);
    private static readonly Color Gold = new Color(.90f, .72f, .40f);

    [MenuItem("Tools/Card Project/Create Start Scene If Missing")]
    public static void Create()
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null) return;
        var previous = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
        var camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
        camera.tag = "MainCamera"; camera.GetComponent<Camera>().clearFlags = CameraClearFlags.SolidColor;
        camera.GetComponent<Camera>().backgroundColor = new Color(.045f, .075f, .08f);
        var root = new GameObject("Start Menu", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(StartMenuController));
        root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600, 900); scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        var controller = root.GetComponent<StartMenuController>();
        var grass = Panel(root.transform, "Grass Background", 0, 0, 0, 0, Color.white);
        grass.anchorMin = Vector2.zero; grass.anchorMax = Vector2.one;
        grass.offsetMin = grass.offsetMax = Vector2.zero;
        var grassImage = grass.GetComponent<Image>();
        grassImage.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(AssetDatabase.GUIDToAssetPath("9a7b46632dbf94639a959eab1b6d275c"));
        grassImage.raycastTarget = false;
        var board = Panel(root.transform, "Menu Board", 0, 0, 1480, 800, new Color(.07f, .115f, .12f, .88f));
        board.anchorMin = board.anchorMax = board.pivot = new Vector2(.5f, .5f); board.anchoredPosition = Vector2.zero;
        PixelUITheme.Current.Frame(board, .65f, .86f);
        Panel(board, "Gold Accent", 60, 60, 40, 4, Gold);
        Label(board, "Eyebrow", "CARD / SURVIVAL", 16, 116, 50, 450, 35, Gold);
        Label(board, "Title", "카드로 만드는\n우리의 하루", 54, 60, 115, 630, 154, Ink);
        Label(board, "Subtitle", "모으고, 만들고, 함께 살아남으세요.\n다음 하루가 당신을 기다립니다.", 21, 64, 290, 550, 72, Muted);
        var resume = Action(board, "Continue", "이어하기", 64, 410, 510, 64, controller.ContinueGame, true);
        Action(board, "New Game", "처음부터 하기", 64, 492, 510, 64, controller.NewGame);
        Action(board, "Guided Game", "튜토리얼부터", 64, 574, 510, 58, controller.GuidedNewGame);
        Action(board, "Quit", "게임 종료", 64, 650, 245, 50, controller.Quit);
        Label(board, "Footer", "첫 플레이는 안내와 함께 시작합니다.", 16, 64, 726, 550, 30, Muted);
        var slot = Panel(board, "Saved Journey", 710, 60, 710, 690, new Color(.105f, .155f, .16f));
        PixelUITheme.Current.Frame(slot, .75f);
        Label(slot, "Slot Label", "저장된 여정  /  01", 18, 38, 32, 630, 32, Gold);
        var status = Label(slot, "Save Status", "저장된 진행 확인", 32, 38, 90, 630, 55, Ink);
        PixelUITheme.Current.Divider(Panel(slot, "Divider", 38, 160, 634, 7, Color.white).GetComponent<Image>());
        var summary = Label(slot, "Save Summary", "시작하면 저장된 여정을 확인합니다.", 21, 38, 195, 634, 354, Ink);
        summary.lineSpacing = 8;
        Action(slot, "Save Details", "저장 파일 확인", 38, 570, 390, 58, controller.ShowSaveDetails);
        Action(slot, "Refresh", "새로고침", 444, 570, 228, 58, controller.RefreshSaveInfo);
        Label(slot, "Save Hint", "새 게임으로 덮어쓰기 전에 한 번 더 확인합니다.", 16, 38, 644, 640, 30, Muted);

        var details = Panel(root.transform, "Save Details Dialog", 0, 0, 0, 0, new Color(0, 0, 0, .8f));
        details.anchorMin = Vector2.zero; details.anchorMax = Vector2.one; details.offsetMin = details.offsetMax = Vector2.zero;
        var paper = Panel(details, "Details Panel", 0, 0, 760, 740, new Color(.105f, .155f, .16f));
        paper.anchorMin = paper.anchorMax = paper.pivot = Vector2.one * .5f; paper.anchoredPosition = Vector2.zero;
        Label(paper, "Details Title", "저장 파일 확인", 32, 36, 28, 688, 56, Ink);
        var viewport = Panel(paper, "Card List", 36, 110, 688, 500, new Color(.07f, .115f, .12f));
        PixelUITheme.Current.Frame(paper, .75f);
        PixelUITheme.Current.Inset(viewport);
        viewport.gameObject.AddComponent<RectMask2D>();
        var scroll = viewport.gameObject.AddComponent<ScrollRect>();
        var cardText = Label(viewport, "Saved Cards", "저장된 카드가 여기에 표시됩니다.", 21, 16, 0, 650, 500, Ink);
        cardText.lineSpacing = 6;
        scroll.content = cardText.rectTransform; scroll.viewport = viewport;
        scroll.horizontal = false; scroll.vertical = true; scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 32;
        Label(paper, "Scroll Hint", "아래로 스크롤해 전체 목록을 확인하세요.", 16, 36, 620, 688, 28, Muted);
        Action(paper, "Close Details", "닫기", 36, 665, 688, 48, controller.CloseSaveDetails);
        details.gameObject.SetActive(false);
        var serialized = new SerializedObject(controller);
        serialized.FindProperty("continueButton").objectReferenceValue = resume;
        serialized.FindProperty("statusText").objectReferenceValue = status;
        serialized.FindProperty("summaryText").objectReferenceValue = summary;
        serialized.FindProperty("cardsText").objectReferenceValue = cardText;
        serialized.FindProperty("detailsPanel").objectReferenceValue = details.gameObject;
        serialized.FindProperty("cardScroll").objectReferenceValue = scroll;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) }
            .Concat(EditorBuildSettings.scenes.Where(s => s.path != ScenePath)).ToArray();
        EditorSceneManager.CloseScene(scene, true);
        if (previous.IsValid()) UnityEngine.SceneManagement.SceneManager.SetActiveScene(previous);
        AssetDatabase.SaveAssets();
        Debug.Log("StartScene created and registered as the first build scene.");
    }
    private static RectTransform Panel(Transform parent, string name, float x, float y, float width, float height, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image)); go.transform.SetParent(parent, false);
        var rect = go.GetComponent<RectTransform>(); Place(rect, x, y, width, height);
        go.GetComponent<Image>().color = color; return rect;
    }
    private static TextMeshProUGUI Label(Transform parent, string name, string value, float size, float x, float y, float width, float height, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)); go.transform.SetParent(parent, false);
        var text = go.GetComponent<TextMeshProUGUI>(); text.font = Font; text.text = value; text.fontSize = size;
        text.color = color; text.raycastTarget = false;
        Place(text.rectTransform, x, y, width, height); return text;
    }
    private static Button Action(Transform parent, string name, string label, float x, float y, float width, float height, UnityAction action, bool primary = false)
    {
        var rect = Panel(parent, name, x, y, width, height, primary ? Gold : new Color(.17f, .23f, .23f));
        var button = rect.gameObject.AddComponent<Button>(); button.targetGraphic = rect.GetComponent<Image>();
        UnityEventTools.AddPersistentListener(button.onClick, action);
        var text = Label(rect, "Label", label, 22, 0, 0, width, height, Ink);
        text.alignment = TextAlignmentOptions.Center;
        PixelUITheme.Current.Style(button, primary);
        return button;
    }
    private static void Place(RectTransform rect, float x, float y, float width, float height)
    { rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1); rect.anchoredPosition = new Vector2(x, -y); rect.sizeDelta = new Vector2(width, height); }
}

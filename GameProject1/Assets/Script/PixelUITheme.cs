using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Shared by scene-authored controls and panels created during play.
public sealed class PixelUITheme : ScriptableObject
{
    [SerializeField] Sprite basic, primary, boldBasic, boldPrimary, close;
    [SerializeField] Sprite frame, fineFrame, inset, bar, divider;
    [SerializeField] Sprite track, progress, health;
    [SerializeField] Sprite axe, pick, hammer;

    public Sprite WorkTool(CardId target)
    {
        switch (target)
        {
            case CardId.Tree: case CardId.BananaTree: case CardId.StrawBerryTree: case CardId.Wood: return axe;
            case CardId.Rock: case CardId.IronVein: case CardId.GoldVein: return pick;
            default: return hammer;
        }
    }

    static PixelUITheme current;
    public static PixelUITheme Current => current ? current : current = Resources.Load<PixelUITheme>("PixelUITheme");
    public static readonly Color Ink = new Color(1f, .93f, .8f);
    public static readonly Color Gold = new Color(1f, .78f, .43f);
    public Sprite FrameSprite => frame;
    public Sprite HealthSprite => health;

    static void Slice(Image image, Sprite sprite, float multiplier, float alpha = 1f)
    {
        image.sprite = sprite;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = multiplier;
        image.color = new Color(1, 1, 1, alpha);
    }

    public void Frame(Component panel, float multiplier = 1.5f, float alpha = 1f)
    {
        // Thin frames have their own border so the corner radius stays the same.
        Slice(panel.GetComponent<Image>(), multiplier > 1f ? fineFrame : frame, Mathf.Min(1f, multiplier), alpha);
    }

    public void Inset(Component panel)
    {
        var image = panel.GetComponent<Image>();
        Slice(image, image.rectTransform.rect.height < 100f ? bar : inset, 1f);
    }

    public void Divider(Image image)
    {
        image.sprite = divider;
        image.color = Color.white;
        image.rectTransform.sizeDelta = new Vector2(image.rectTransform.sizeDelta.x, 7);
        image.raycastTarget = false;
    }

    public void Progress(Image background, Image fill)
    {
        Slice(background, track, 1f);
        fill.sprite = progress;
        fill.color = Color.white;
    }

    Sprite ButtonSprite(Image image, bool accent)
    {
        if (image.rectTransform.sizeDelta.y >= 48f)
            return accent ? boldPrimary : boldBasic;
        return accent ? primary : basic;
    }

    public void SetAccent(Button button, bool active)
    {
        var image = button.image;
        image.sprite = ButtonSprite(image, active);
    }

    public void Style(Button button, bool accent = false, bool icon = false)
    {
        var image = button.GetComponent<Image>();
        button.targetGraphic = image;
        if (icon)
        {
            image.sprite = close;
            image.type = Image.Type.Simple;
            image.color = Color.white;
        }
        else
        {
            Slice(image, ButtonSprite(image, accent), 1f);
        }

        button.transition = Selectable.Transition.ColorTint;
        var colors = ColorBlock.defaultColorBlock;
        colors.normalColor = new Color(.88f, .88f, .88f);
        colors.highlightedColor = Color.white;
        colors.selectedColor = new Color(.94f, .94f, .94f);
        colors.pressedColor = new Color(.68f, .66f, .64f);
        colors.disabledColor = new Color(.52f, .52f, .52f, .55f);
        colors.fadeDuration = .07f;
        button.colors = colors;

        var label = (Graphic)button.GetComponentInChildren<TMP_Text>(true) ?? button.GetComponentInChildren<Text>(true);
        if (label != null) label.color = Ink;
        if (!button.TryGetComponent<PixelButtonFeedback>(out var feedback))
            feedback = button.gameObject.AddComponent<PixelButtonFeedback>();
        feedback.Bind(label);
    }
}

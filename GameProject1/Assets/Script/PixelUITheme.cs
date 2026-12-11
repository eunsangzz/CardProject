using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Shared by scene-authored controls and panels created during play.
public sealed class PixelUITheme : ScriptableObject
{
    [SerializeField] Sprite basic, primary, close, frame, inset, divider;
    [SerializeField] Sprite track, progress, health;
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
        => Slice(panel.GetComponent<Image>(), frame, multiplier, alpha);

    public void Inset(Component panel)
        => Slice(panel.GetComponent<Image>(), inset, .8f);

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

    public void SetAccent(Button button, bool active)
    {
        button.image.sprite = active ? primary : basic;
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
            float height = image.rectTransform.sizeDelta.y;
            Slice(image, accent ? primary : basic, height >= 48 ? .5f : 1f);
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

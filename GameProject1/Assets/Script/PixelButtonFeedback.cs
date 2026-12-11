using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Only move the caption. The button's raycast rectangle stays fixed during a press.
[RequireComponent(typeof(Button)), DisallowMultipleComponent]
public sealed class PixelButtonFeedback : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
    IPointerDownHandler, IPointerUpHandler
{
    [SerializeField] Graphic caption;
    Button button;
    bool down, inside, lowered;

    public void Bind(Graphic label) => caption = label;
    void Awake() => button = GetComponent<Button>();

    public void OnPointerEnter(PointerEventData data) { inside = true; Refresh(); }
    public void OnPointerExit(PointerEventData data) { inside = false; Refresh(); }
    public void OnPointerDown(PointerEventData data)
    {
        if (data.button != PointerEventData.InputButton.Left || !button.IsInteractable()) return;
        down = inside = true;
        Refresh();
    }
    public void OnPointerUp(PointerEventData data)
    {
        if (data.button != PointerEventData.InputButton.Left) return;
        down = false;
        Refresh();
    }
    void OnDisable()
    {
        down = inside = false;
        Refresh();
    }

    void Refresh()
    {
        if (!caption) return;
        bool hover = inside && button && button.IsInteractable();
        bool press = down && hover;
        caption.color = hover && !press ? PixelUITheme.Gold : PixelUITheme.Ink;
        if (lowered == press) return;
        caption.rectTransform.anchoredPosition += Vector2.up * (press ? -2f : 2f);
        lowered = press;
    }
}

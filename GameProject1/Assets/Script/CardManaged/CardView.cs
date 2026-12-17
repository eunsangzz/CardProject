using TMPro;
using UnityEngine;

public class CardView : MonoBehaviour, IPoolable
{
    public int CardId { get; private set; }
    
    [SerializeField] private GameObject shadow;

    public void Init(int id)
    {
        CardId = id;
    }

    // The face's SortingGroup keeps the counter with the card during a drag.
    internal static void SetStackCount(GameObject card, int count)
    {
        if (!card) return;
        var face = card.transform.Find("Card_Alt1_Front");
        if (!face) return;
        var badge = face.Find("Stack count");
        if (count < 2)
        {
            if (badge) badge.gameObject.SetActive(false);
            return;
        }

        if (!badge)
        {
            var title = face.Find("Card name")?.GetComponent<TextMeshPro>();
            if (!title || !face.TryGetComponent<SpriteRenderer>(out var frame)) return;

            var background = new GameObject("Stack count", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            badge = background.transform;
            badge.SetParent(face, false);
            background.sprite = frame.sprite;
            background.drawMode = SpriteDrawMode.Sliced;
            background.sortingOrder = 40;

            var text = Instantiate(title, badge, false);
            text.name = "Number";
            text.rectTransform.localPosition = new Vector3(0, .005f, -.001f);
            text.fontSizeMax = text.fontSize = 1.8f;
            text.color = PixelUITheme.Ink;
            text.sortingOrder = 41;
        }

        badge.gameObject.SetActive(true);
        float width = count < 10 ? .24f : count < 100 ? .31f : .4f;
        badge.localPosition = new Vector3(.5f - width * .5f, .56f, -.004f);
        badge.GetComponent<SpriteRenderer>().size = new Vector2(width, .24f);
        var number = badge.GetComponentInChildren<TextMeshPro>(true);
        number.rectTransform.sizeDelta = new Vector2(width - .045f, .21f);
        number.text = count.ToString();
    }

    public void OnSpawned()
    {
        if (shadow) shadow.SetActive(false);
    }

    public void OnDespawned()
    {
        if (shadow) shadow.SetActive(false);
    }
}

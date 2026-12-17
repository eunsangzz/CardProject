using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Temporary visual state only. DayNightManager owns the inventory and the save cursor.
public sealed class NightPresentation : MonoBehaviour
{
    private enum Icon { Sunset, Moon, Sun, Heart, Hungry, Alarm, Star, Glow }

    private static readonly Color Dusk = new Color32(202, 67, 32, 94);
    private static readonly Color Midnight = new Color32(10, 17, 54, 204);
    private static readonly Color Dawn = new Color32(255, 201, 99, 88);
    private static readonly Color Coral = new Color32(255, 135, 104, 255);
    private RectTransform _root;
    private Camera _camera;
    private TMP_FontAsset _font;
    private Texture2D _icons;
    private Image _sky;
    private CanvasGroup _stars;
    private AudioSource _audio;
    private AudioClip _bite, _birds, _alarm, _chime;
    private Material _hunger;
    private Action _restoreCard;
    private int _flights;
    public bool Serving => _flights > 0;

    internal static NightPresentation Create(Transform parent, Camera camera)
    {
        var host = new GameObject("Night presentation", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        host.transform.SetParent(parent, false);
        var canvas = host.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 31000; // Leave the tutorial and pause menu above the sky.
        var scaler = host.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        var view = host.AddComponent<NightPresentation>();
        view._camera = camera;
        view._root = host.GetComponent<RectTransform>();
        view._font = Resources.Load<TutorialScenario>("Tutorial/FirstPlay").Font;
        view._icons = Resources.Load<Texture2D>("Night/Icons");
        view._audio = host.AddComponent<AudioSource>();
        view._audio.playOnAwake = false;
        view._audio.volume = .58f;
        if (!FindObjectOfType<AudioListener>()) camera.gameObject.AddComponent<AudioListener>();
        view._bite = Resources.Load<AudioClip>("Night/Bite");
        view._birds = Resources.Load<AudioClip>("Night/Birds");
        view._alarm = Resources.Load<AudioClip>("Night/Alarm");
        view._chime = Resources.Load<AudioClip>("Night/Chime");
        view.BuildSky();
        return view;
    }

    private static T Make<T>(Transform parent, string name, float x, float y, float width, float height) where T : Component
    {
        var obj = new GameObject(name, typeof(RectTransform), typeof(T));
        var rect = (RectTransform)obj.transform;
        rect.SetParent(parent, false);
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = new Vector2(x, y);
        var component = obj.GetComponent<T>();
        if (component is Graphic graphic) graphic.raycastTarget = false;
        return component;
    }

    private RawImage Pixel(Transform parent, Icon icon, float x, float y, float size)
    {
        var image = Make<RawImage>(parent, icon.ToString(), x, y, size, size);
        image.texture = _icons;
        image.uvRect = new Rect((int)icon / 8f, 0, 1f / 8f, 1);
        return image;
    }

    private void Label(Transform parent, string text, float x, float y, int size, Color color, float width,
        TextAlignmentOptions align = TextAlignmentOptions.Center)
    {
        var label = Make<TextMeshProUGUI>(parent, text, x, y, width, size * 1.6f);
        label.font = _font;
        label.text = text;
        label.fontSize = size;
        label.color = color;
        label.alignment = align;
        label.enableWordWrapping = false;
    }

    private void BuildSky()
    {
        _sky = Make<Image>(_root, "Sky", 0, 0, 0, 0);
        _sky.rectTransform.anchorMin = Vector2.zero;
        _sky.rectTransform.anchorMax = Vector2.one;
        _sky.color = Color.clear;
        _stars = Make<CanvasGroup>(_sky.transform, "Starlight", 0, 0, 0, 0);
        var rect = (RectTransform)_stars.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        _stars.alpha = 0;
        // Keep the effect independent of the random stream used for card placement.
        var random = new System.Random(281);
        for (int i = 0; i < 64; i++)
        {
            var star = Pixel(rect, Icon.Star, 0, 0, 22 + i % 5 * 9);
            star.rectTransform.anchorMin = star.rectTransform.anchorMax =
                new Vector2((float)random.NextDouble(), .06f + .8f * (float)random.NextDouble());
            star.color = i % 3 == 0 ? PixelUITheme.Gold : new Color(.84f, .91f, 1, .8f);
        }
    }

    private void OnDestroy()
    {
        if (_hunger) Destroy(_hunger);
    }

    internal void Clear(bool interrupted = true)
    {
        StopAllCoroutines();
        _flights = 0;
        _restoreCard?.Invoke();
        _restoreCard = null;
        if (interrupted) _audio.Stop();
        _sky.color = Color.clear;
        _stars.alpha = 0;
        foreach (Transform child in _root)
            if (child != _sky.transform) Hide(child.gameObject);
        _sky.gameObject.SetActive(false);
    }

    internal void RestoreSky(int step)
    {
        _sky.gameObject.SetActive(step < 10);
        _sky.color = step < 7 ? Dusk : Midnight;
        _stars.alpha = step < 7 ? 0 : 1;
    }

    private static void Hide(GameObject obj)
    {
        obj.SetActive(false);
        Destroy(obj);
    }

    private static IEnumerator Animate(float seconds, Action<float> draw)
    {
        float time = 0;
        while (time < seconds)
        {
            if (!GameTimeController.IsSimulationPaused)
            {
                time += Time.deltaTime;
                draw(Mathf.Clamp01(time / seconds));
                if (time >= seconds) yield break;
            }
            yield return null;
        }
    }

    private CanvasGroup Panel(string name, float width, float height)
    {
        var panel = Make<Image>(_root, name, 0, 0, width, height);
        PixelUITheme.Current.Frame(panel, 1f);
        var group = panel.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0;
        return group;
    }

    private CanvasGroup Banner(Icon icon, string text, float width, Color color)
    {
        var group = Panel(icon + " banner", width, 116);
        Pixel(group.transform, icon, 60 - width / 2, 0, 80);
        Label(group.transform, text, 39, 0, 43, color, width - 130);
        return group;
    }

    private static void Reveal(CanvasGroup group, float t)
    {
        group.alpha = Mathf.SmoothStep(0, 1, Mathf.Min(t * 5, (1 - t) * 6));
        group.transform.localScale = Vector3.one * (.91f + .09f * group.alpha);
    }

    internal IEnumerator Sunset()
    {
        _sky.gameObject.SetActive(true);
        var banner = Banner(Icon.Sunset, "하루가 저물었습니다", 546, PixelUITheme.Gold);
        _audio.PlayOneShot(_chime);
        yield return Animate(.65f, t => {
            _sky.color = new Color(Dusk.r, Dusk.g, Dusk.b, Dusk.a * Mathf.SmoothStep(0, 1, t * 1.6f));
            Reveal(banner, t);
        });
        Hide(banner.gameObject);
    }

    private Vector2 OnBoard(Vector3 world)
    {
        Vector2 uv = _camera.WorldToViewportPoint(world);
        return Vector2.Scale(uv - Vector2.one * .5f, _root.rect.size);
    }

    internal IEnumerator Serve(GameObject food, GameObject resident, int residents)
    {
        if (!food || !resident) yield break;
        var face = food.transform.Find("Card_Alt1_Front");
        var item = face ? face.Find("Item")?.GetComponent<SpriteRenderer>() : null;
        if (!item || !item.sprite) yield break;
        var origin = face.localPosition;
        var scale = face.localScale;
        var glow = Pixel(_root, Icon.Glow, 0, 0, 430);
        glow.color = Color.clear;
        _restoreCard = () => { if (face) { face.localPosition = origin; face.localScale = scale; } };
        yield return Animate(Mathf.Min(.19f, .76f / residents), t => {
            float lift = Mathf.Sin(t * Mathf.PI);
            face.localPosition = origin + Vector3.up * (.15f * lift);
            face.localScale = scale * (1 + .10f * lift);
            glow.rectTransform.anchoredPosition = OnBoard(item.transform.position);
            glow.color = new Color(1f, .8f, .24f, .65f * lift);
        });
        _restoreCard();
        _restoreCard = null;
        Hide(glow.gameObject);
        // Detach the icon before the source card goes back to the pool.
        StartCoroutine(Flight(item.sprite, OnBoard(item.transform.position), resident.transform));
    }

    private IEnumerator Flight(Sprite sprite, Vector2 start, Transform resident)
    {
        _flights++;
        var icon = Make<Image>(_root, "Meal", start.x, start.y, 112, 112);
        icon.sprite = sprite;
        icon.preserveAspect = true;
        var sparks = new RawImage[4];
        for (int i = 0; i < sparks.Length; i++)
            sparks[i] = Pixel(_root, Icon.Star, start.x, start.y, 74 - i * 11);
        Vector2 end = OnBoard(resident.position);
        Vector2 Arc(float p)
        {
            float height = Mathf.Min(180f, _root.rect.height * .5f - Mathf.Max(start.y, end.y) - 76f);
            return Vector2.Lerp(start, end, p) + Vector2.up * (4 * p * (1 - p) * height);
        }
        yield return Animate(.46f, t => {
            if (resident) end = OnBoard(resident.position);
            float p = Mathf.SmoothStep(0, 1, t);
            icon.rectTransform.anchoredPosition = Arc(p);
            icon.rectTransform.localScale = Vector3.one * (1 + .18f * Mathf.Sin(p * Mathf.PI) - .5f * p);
            icon.rectTransform.localRotation = Quaternion.Euler(0, 0, 22 * Mathf.Sin(p * Mathf.PI * 2));
            for (int i = 0; i < sparks.Length; i++)
            {
                sparks[i].rectTransform.anchoredPosition = Arc(Mathf.Max(0, p - .07f * (i + 1)));
                sparks[i].color = new Color(1, .86f, .48f, 1 - p);
            }
        });
        Hide(icon.gameObject);
        foreach (var spark in sparks) Hide(spark.gameObject);
        _audio.PlayOneShot(_bite, 1f / Mathf.Sqrt(_flights));
        var heart = Pixel(_root, Icon.Heart, 0, 0, 72);
        yield return Animate(.36f, t => {
            var pos = end + Vector2.up * (54 + 100 * t);
            pos.y = Mathf.Min(pos.y, _root.rect.height * .5f - 120);
            heart.rectTransform.anchoredPosition = pos;
            heart.rectTransform.localScale = Vector3.one * (.82f + .35f * Mathf.Sin(t * Mathf.PI));
            heart.color = new Color(1, 1, 1, 1 - t * t);
        });
        Hide(heart.gameObject);
        _flights--;
    }

    internal IEnumerator Hunger(GameObject resident, int missing)
    {
        if (!resident) yield break;
        var face = resident.transform.Find("Card_Alt1_Front");
        if (!face) yield break;
        var sprites = face.GetComponentsInChildren<SpriteRenderer>();
        var materials = sprites.Select(s => s.sharedMaterial).ToArray();
        if (!_hunger) _hunger = new Material(Resources.Load<Shader>("Night/Hunger"));
        foreach (var sprite in sprites) sprite.sharedMaterial = _hunger;
        var labels = face.GetComponentsInChildren<TMP_Text>();
        var alphas = labels.Select(label => label.alpha).ToArray();
        var origin = face.localPosition;
        var scale = face.localScale;
        _restoreCard = () => {
            if (!face) return;
            face.localPosition = origin;
            face.localScale = scale;
            for (int i = 0; i < sprites.Length; i++) sprites[i].sharedMaterial = materials[i];
            for (int i = 0; i < labels.Length; i++) labels[i].alpha = alphas[i];
        };
        var pos = OnBoard(resident.transform.position);
        var warning = Pixel(_root, Icon.Hungry, pos.x, Mathf.Min(pos.y + 88, _root.rect.height * .5f - 140), 96);
        yield return Animate(Mathf.Min(.74f, 1.4f / missing), t => {
            float fade = Mathf.SmoothStep(0, 1, (t - .38f) * 1.65f);
            face.localPosition = origin + Vector3.down * (.19f * fade);
            face.localScale = scale * (1 - .23f * fade);
            _hunger.SetFloat("_Desaturate", Mathf.Clamp01(t * 3));
            _hunger.color = new Color(1, 1, 1, 1 - fade);
            for (int i = 0; i < labels.Length; i++) labels[i].alpha = alphas[i] * (1 - fade);
            warning.rectTransform.localScale = Vector3.one * (1 + .13f * Mathf.Sin(t * 12));
            warning.color = new Color(1, 1, 1, 1 - fade);
        });
        _restoreCard();
        _restoreCard = null;
        Hide(warning.gameObject);
    }

    internal IEnumerator Summary(int day, SavedDay state, int remaining)
    {
        var group = Panel("Night summary", 586, 402);
        var panel = group.transform;
        Pixel(panel, Icon.Moon, -113, 134, 84);
        Label(panel, $"{day}일차 종료", 36, 134, 41, PixelUITheme.Gold, 290);
        var inset = Make<Image>(panel, "Totals", 0, -4, 490, 188);
        PixelUITheme.Current.Inset(inset);
        void Row(string name, string value, float y)
        {
            Label(panel, name, -90, y, 29, PixelUITheme.Ink, 210, TextAlignmentOptions.Left);
            Label(panel, value, 90, y, 31, PixelUITheme.Gold, 210, TextAlignmentOptions.Right);
        }
        bool full = state.deaths == 0;
        Row("주민", full ? $"{state.residents}명" : $"{state.residents}명 → {state.residents - state.deaths}명", 51);
        Row("음식 소모", $"{state.consumed}개", -4);
        Row("남은 음식", $"{remaining}개", -59);
        Label(panel, full ? "모든 주민이 식사를 마쳤습니다" : $"음식이 부족해 주민 {state.deaths}명을 잃었습니다",
            0, -139, 26, full ? new Color32(172, 227, 151, 255) : Coral, 536);
        yield return Animate(1.23f, t => {
            float blend = Mathf.SmoothStep(0, 1, t * 4);
            _sky.color = Color.Lerp(Dusk, Midnight, blend);
            _stars.alpha = blend * (.85f + .15f * Mathf.Sin(t * 10));
            Reveal(group, t);
        });
        Hide(group.gameObject);
    }

    internal IEnumerator Morning(int day, List<GameObject> cards, bool raid)
    {
        var banner = Banner(Icon.Sun, $"{day}일차", 320, PixelUITheme.Gold);
        var faces = cards.Where(c => c && c.activeInHierarchy).Select(c => c.transform.Find("Card_Alt1_Front"))
            .Where(f => f).ToArray();
        var origins = faces.Select(f => f.localPosition).ToArray();
        _restoreCard = () => {
            for (int i = 0; i < faces.Length; i++)
                if (faces[i]) faces[i].localPosition = origins[i];
        };
        _audio.PlayOneShot(_birds);
        yield return Animate(.85f, t => {
            _stars.alpha = Mathf.Max(0, 1 - 3 * t);
            _sky.color = t < .5f ? Color.Lerp(Midnight, Dawn, t * 2) : Color.Lerp(Dawn, Color.clear, 2 * t - 1);
            Reveal(banner, t);
            for (int i = 0; i < faces.Length; i++)
            {
                if (!faces[i]) continue;
                float bounce = Mathf.Clamp01((t - .38f - i % 6 * .035f) * 2.4f);
                faces[i].localPosition = origins[i] + Vector3.up * (.5f * bounce * (1 - bounce));
            }
        });
        _restoreCard();
        _restoreCard = null;
        Hide(banner.gameObject);
        if (!raid) yield break;
        var alarm = Banner(Icon.Alarm, "적이 다가옵니다!", 474, Coral);
        _audio.PlayOneShot(_alarm);
        yield return Animate(.73f, t => {
            Reveal(alarm, t);
            _sky.color = new Color(.8f, .045f, .03f, .32f * Mathf.Abs(Mathf.Sin(t * 2 * Mathf.PI)));
        });
        Hide(alarm.gameObject);
    }
}

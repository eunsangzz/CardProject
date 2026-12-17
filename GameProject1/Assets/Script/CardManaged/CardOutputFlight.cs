using UnityEngine;
using UnityEngine.Rendering;

// The inventory and the collider stay at the landing point. Saving never captures an intermediate pose.
public sealed class CardOutputFlight : MonoBehaviour
{
    private const float Flight = .73f, Bounce = .18f;
    private Transform _face;
    private SortingGroup _sorting;
    private SpriteRenderer _shadow;
    private CardWorkEffects _effects;
    private Vector3 _start;
    private int _order;
    private float _elapsed, _turn, _height;
    private bool _landed;

    internal static bool IsFlying(GameObject card)
        => card.TryGetComponent<CardOutputFlight>(out var flight) && flight.isActiveAndEnabled;

    internal static void Settle(GameObject card)
    {
        if (card.TryGetComponent<CardOutputFlight>(out var flight)) flight.enabled = false;
    }

    internal static void Launch(GameObject card, Vector3 origin, int sequence, float delay = 0)
    {
        var face = card.transform.Find("Card_Alt1_Front");
        if (!face || !face.TryGetComponent<SortingGroup>(out var sorting)) return;
        var flight = card.GetComponent<CardOutputFlight>() ?? card.AddComponent<CardOutputFlight>();
        flight.Begin(face, sorting, origin, sequence, delay);
    }

    private void Begin(Transform face, SortingGroup sorting, Vector3 origin, int sequence, float delay)
    {
        _face = face;
        _sorting = sorting;
        _order = sorting.sortingOrder;
        _sorting.sortingOrder = 220;
        _elapsed = -delay;
        _landed = false;
        _start = origin;
        _turn = (sequence % 2 == 0 ? -1 : 1) * Mathf.Sign(transform.position.x - origin.x);
        _height = sequence % 2 == 0 ? 1.28f : 1.37f;
        var camera = Camera.main;
        if (camera && camera.orthographic)
        {
            float top = camera.transform.position.y + camera.orthographicSize * .84f;
            _height = Mathf.Clamp(top - Mathf.Max(origin.y, transform.position.y) - CardSpawner.CardHeight * .63f, .08f, _height);
        }
        if (!_shadow)
        {
            _shadow = new GameObject("Output shadow").AddComponent<SpriteRenderer>();
            _shadow.transform.SetParent(transform, false);
            _shadow.sprite = face.GetComponent<SpriteRenderer>().sprite;
            _shadow.drawMode = SpriteDrawMode.Sliced;
            _shadow.size = new Vector2(1, 1.36f);
        }
        _shadow.enabled = true;
        _effects = CardWorkEffects.Get(gameObject);
        if (delay <= 0) _effects.Launch();
        enabled = true;
        Pose();
    }

    private void Update()
    {
        if (!GameplayAccess.IsDaytime || TurnBattleManager.IsBattleRunning)
        {
            enabled = false;
            return;
        }

        bool waiting = _elapsed < 0;
        _elapsed += CardWorkEffects.VisualDeltaTime;
        if (_elapsed < 0) return;
        if (waiting) _effects.Launch();
        if (!_landed && _elapsed >= Flight)
        {
            _landed = true;
            _effects.Burst(transform.position, true);
        }
        if (_elapsed >= Flight + Bounce)
        {
            enabled = false;
            CardStackService.TryStackNearby(DataController.instance.gameData.Card, gameObject);
            return;
        }
        Pose();
    }

    private void Pose()
    {
        if (_elapsed < 0)
        {
            _face.localScale = Vector3.zero;
            _shadow.enabled = false;
            return;
        }
        _shadow.enabled = true;
        float t = Mathf.Clamp01(_elapsed / Flight);
        float bounce = Mathf.Clamp01((_elapsed - Flight) / Bounce);
        float height = 4 * t * (1 - t) * _height + .42f * bounce * (1 - bounce);
        var ground = Vector3.Lerp(_start, transform.position, t * (1.115f - .115f * t));
        float pop = 1 - Mathf.Pow(1 - Mathf.Clamp01(_elapsed / .395f), 3);
        float scale = .11f + .89f * pop + .045f * Mathf.Sin(t * Mathf.PI);
        float impact = Mathf.Clamp01(1 - Mathf.Abs(_elapsed - Flight) / .065f);
        float angle = _turn * (16 * Mathf.Sin(Mathf.PI * t) + 6 * (1 - t) - 2.5f * Mathf.Sin(Mathf.PI * bounce));
        _face.position = ground + Vector3.up * (.21f * (1 - t) + height - .04f * impact);
        _face.localRotation = Quaternion.Euler(0, _turn * 38 * (1 - pop), angle);
        _face.localScale = new Vector3(1 + .04f * impact, 1 - .09f * impact, 1) * scale;
        _shadow.transform.position = ground + new Vector3(.035f + .075f * height, -.07f, .04f);
        _shadow.transform.localScale = Vector3.one * (scale * (1 - .14f * height));
        _shadow.color = new Color(.15f, .08f, .03f, pop * (.24f - .09f * height) * (1 - bounce));
    }

    private void OnDisable()
    {
        enabled = false; // Pooled cards must stay idle when reactivated.
        // A card may be sold, reused or assigned to another job during the effect.
        if (_face)
        {
            _face.localPosition = Vector3.zero;
            _face.localScale = Vector3.one;
            _face.localRotation = Quaternion.identity;
        }
        if (_sorting && _sorting.sortingOrder == 220) _sorting.sortingOrder = _order;
        if (_shadow) _shadow.enabled = false;
    }
}

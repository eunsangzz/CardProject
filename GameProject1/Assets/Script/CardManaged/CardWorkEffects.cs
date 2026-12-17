using UnityEngine;

// Reuse a small set of world-space particles on each working or produced card.
public sealed class CardWorkEffects : MonoBehaviour
{
    private static Sprite _star, _chip;
    private static AudioClip _chop, _launch, _land;
    private readonly SpriteRenderer[] _particles = new SpriteRenderer[10];
    private AudioSource _audio;
    private Vector3 _center;
    private float _age, _lastHit = -1;
    private bool _landing;

    // Follow the work clock at normal speeds. Let an earned card finish landing even on pause.
    internal static float VisualDeltaTime => Time.timeScale <= 0
        ? Time.unscaledDeltaTime
        : Time.deltaTime / Mathf.Max(1f, Time.timeScale / 2.5f);

    public static CardWorkEffects Get(GameObject card)
        => card.GetComponent<CardWorkEffects>() ?? card.AddComponent<CardWorkEffects>();

    private void Awake()
    {
        if (!_chip)
        {
            var sheet = Resources.Load<Texture2D>("Night/Icons");
            var cell = new Rect(6 * sheet.width / 8, 0, sheet.width / 8, sheet.height);
            _star = Sprite.Create(sheet, cell, Vector2.one * .5f, cell.width, 0, SpriteMeshType.FullRect);
            _chip = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.one * .5f, 1);
            _chop = Resources.Load<AudioClip>("Work/Chop");
            _launch = Resources.Load<AudioClip>("Work/Launch");
            _land = Resources.Load<AudioClip>("Work/Land");
        }
        _audio = gameObject.AddComponent<AudioSource>();
        _audio.playOnAwake = false;
        if (!FindObjectOfType<AudioListener>() && Camera.main) Camera.main.gameObject.AddComponent<AudioListener>();
        enabled = false;
    }

    public void Launch() => _audio.PlayOneShot(_launch, .47f);

    public void Burst(Vector3 position, bool landing)
    {
        // At high simulation speeds multiple work ticks can occur in quick succession.
        if (!landing && Time.unscaledTime - _lastHit < .35f) return;
        if (!landing) _lastHit = Time.unscaledTime;
        _landing = landing;
        _audio.PlayOneShot(landing ? _land : _chop, landing ? .48f : .26f);
        _center = position;
        _age = 0;
        enabled = true;
        for (int i = 0; i < _particles.Length; i++)
        {
            if (!_particles[i])
            {
                var particle = new GameObject("Work spark").AddComponent<SpriteRenderer>();
                particle.transform.SetParent(transform, false);
                _particles[i] = particle;
            }
            var p = _particles[i];
            bool sparkle = landing || i % 3 == 0;
            p.sprite = sparkle ? _star : _chip;
            p.sortingOrder = landing ? 260 : 145;
            p.color = sparkle ? new Color(1f, .90f, .48f) :
                i % 2 == 0 ? new Color(.6f, .33f, .12f) : new Color(1, .75f, .36f);
            p.enabled = true;
            p.transform.localScale = Vector3.zero;
        }
    }

    private void Update()
    {
        _age += VisualDeltaTime;
        if (_age >= .52f) { enabled = false; return; }
        for (int i = 0; i < _particles.Length; i++)
        {
            var p = _particles[i];
            float seed = Mathf.Repeat(.618f * i, 1);
            float t = Mathf.Clamp01((_age - i % 3 * .022f) / (.32f + seed * .15f));
            float ease = 1 - (1 - t) * (1 - t);
            float size = Mathf.Sin(Mathf.PI * t);
            Vector3 offset;
            if (_landing)
            {
                float angle = i * 2.4f;
                offset = new Vector3(Mathf.Cos(angle) * .91f, Mathf.Sin(angle) * 1.19f) * (.72f + .42f * ease);
                p.transform.localScale = Vector3.one * ((.29f + seed * .19f) * size);
                p.transform.localRotation = Quaternion.identity;
            }
            else
            {
                offset = new Vector3((i % 2 == 0 ? -1 : 1) * (.32f + .79f * seed) * ease,
                    (1.1f + 1.5f * seed) * t - 2.8f * t * t);
                p.transform.localScale = (i % 3 == 0 ? Vector3.one * .31f : new Vector3(.078f, .037f, 1)) * size;
                p.transform.localRotation = Quaternion.Euler(0, 0, i % 3 == 0 ? 0 : 350 * t + i * 47);
            }
            p.transform.position = _center + offset;
        }
    }

    private void OnDisable()
    {
        enabled = false; // Pooled cards must stay idle when reactivated.
        foreach (var p in _particles) if (p) p.enabled = false;
    }
}

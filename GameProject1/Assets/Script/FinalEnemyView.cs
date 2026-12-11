using TMPro;
using UnityEngine;

public sealed class FinalEnemyView : MonoBehaviour
{
    public const string GuardKind = "FinalGuard", BossKind = "FinalBoss";
    public static bool IsFinalKind(string kind) => kind == GuardKind || kind == BossKind;

    private EnemyCombatStats _stats;
    private TextMeshPro _warning;
    private Transform _fill;
    private Vector3 _fullScale, _fullPosition;
    private float _width;

    private void Awake()
    {
        _stats = GetComponent<EnemyCombatStats>();
        _warning = transform.Find("Card_Alt1_Front/Warning")?.GetComponent<TextMeshPro>();
        _fill = transform.Find("Card_Alt1_Front/Health fill");
        _fullScale = _fill.localScale;
        _fullPosition = _fill.localPosition;
        _width = _fill.GetComponent<SpriteRenderer>().sprite.bounds.size.x * _fullScale.x;
    }

    private void LateUpdate()
    {
        if (_warning)
        {
            bool heavyAttack = _stats.AttacksMade % 3 == 2;
            _warning.text = heavyAttack ? "다음은 강타!" : "3회째 강타";
            _warning.color = heavyAttack ? new Color32(255, 133, 105, 255) : new Color32(255, 230, 166, 255);
        }
        float ratio = Mathf.Clamp01((float)_stats.CurrentHealth / _stats.MaxHealth);
        _fill.localScale = new Vector3(_fullScale.x * ratio, _fullScale.y, _fullScale.z);
        _fill.localPosition = _fullPosition + Vector3.left * (_width * (1f - ratio) * .5f);
    }
}

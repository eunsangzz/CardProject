using TMPro;
using UnityEngine;

public class EnemyCardStatView : MonoBehaviour
{
    [SerializeField] private EnemyCombatStats stats;
    private TextMeshPro healthText, attackText;
    private int lastHealth = -1, lastAttack = -1, lastMaxHealth = -1;

    private void Awake()
    {
        if (!stats) stats = GetComponent<EnemyCombatStats>();
        healthText = transform.Find("Card_Alt1_Front/Health")?.GetComponent<TextMeshPro>();
        attackText = transform.Find("Card_Alt1_Front/Attack")?.GetComponent<TextMeshPro>();
    }

    private void LateUpdate()
    {
        if (!stats || !healthText || !attackText) return;
        if (lastHealth != stats.CurrentHealth || lastMaxHealth != stats.MaxHealth)
        {
            lastHealth = stats.CurrentHealth;
            lastMaxHealth = stats.MaxHealth;
            healthText.text = FinalEnemyView.IsFinalKind(stats.SaveKind)
                ? $"{lastHealth}/{lastMaxHealth}" : lastHealth.ToString();
        }
        if (lastAttack != stats.AttackPower)
        {
            lastAttack = stats.AttackPower;
            attackText.text = lastAttack.ToString();
        }
    }
}

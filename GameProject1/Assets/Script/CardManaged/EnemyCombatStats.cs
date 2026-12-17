using UnityEngine;

public class EnemyCombatStats : MonoBehaviour
{
    public int AttacksMade { get; private set; }
    public int NextAttackDamage()
    {
        AttacksMade++;
        return attackPower * (SaveKind == FinalEnemyView.BossKind && AttacksMade % 3 == 0 ? 2 : 1);
    }
    public string SaveId { get; private set; } = System.Guid.NewGuid().ToString("N");
    public string SaveKind { get; set; } = "DefaultEnemy";
    public SavedEnemy CaptureState() => new SavedEnemy
    { id = SaveId, kind = SaveKind, attack = attackPower, maximumHealth = maxHealth, health = currentHealth, attacksMade = AttacksMade };
    public void RestoreState(SavedEnemy state)
    { AttacksMade = state.attacksMade; SaveId = state.id; SaveKind = state.kind; attackPower = state.attack; maxHealth = state.maximumHealth; currentHealth = state.health; }
    [Header("Card Stats")]
    [SerializeField, Min(1), Tooltip("카드에 표시되고 전투에 사용되는 공격력입니다.")]
    private int attackPower = 1;

    [SerializeField, Min(1), Tooltip("새로 생성된 적의 최대 체력입니다.")]
    private int maxHealth = 5;

    [SerializeField, HideInInspector]
    private int currentHealth;

    public int AttackPower => attackPower;
    public int MaxHealth => maxHealth;
    public int CurrentHealth => currentHealth;
    public bool IsDead => currentHealth <= 0;

    public void AddSpawnGrowth(int healthBonus)
    {
        int bonus = Mathf.Max(0, healthBonus);
        maxHealth = Mathf.Max(1, maxHealth + bonus);
        currentHealth = maxHealth;
    }

    private void Awake()
    {
        transform.localScale *= CardSpawner.CardScale;
        maxHealth = Mathf.Max(1, maxHealth);
        attackPower = Mathf.Max(1, attackPower);
        currentHealth = maxHealth;
    }

    private void OnValidate()
    {
        maxHealth = Mathf.Max(1, maxHealth);
        attackPower = Mathf.Max(1, attackPower);

        if (!Application.isPlaying)
            currentHealth = maxHealth;
    }

    public void Configure(int health, int attack)
    {
        maxHealth = Mathf.Max(1, health);
        currentHealth = maxHealth;
        attackPower = Mathf.Max(1, attack);
    }

    public void TakeDamage(int damage)
    {
        if (damage <= 0 || IsDead) return;
        currentHealth = Mathf.Max(0, currentHealth - damage);
    }
}

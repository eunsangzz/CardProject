using UnityEngine;

public class ResidentCombatStats : MonoBehaviour
{
    [Header("Card Stats")]
    [SerializeField, Min(1), Tooltip("새 주민 카드의 공격력입니다.")]
    private int initialAttackPower = 6;

    [SerializeField, Min(1), Tooltip("새 주민 카드의 최대 체력입니다.")]
    private int initialMaxHealth = 18;

    private CardIdentity _identity;

    private CardCombatData CombatData => _identity.Data.combat;

    public int AttackPower => CombatData.attackPower + WeaponAttackBonus;
    public WeaponType WeaponType => CombatData.weaponType;
    public int WeaponAttackBonus => GetWeaponAttackBonus(WeaponType);
    public int MaxHealth => CombatData.maxHealth;
    public int CurrentHealth => CombatData.currentHealth;
    public ArmorType ArmorType => CombatData.armorType;
    public int ArmorDurability => CombatData.armorDurability;
    public bool IsDead => CurrentHealth <= 0;
    public bool IsInitialized => _identity != null && _identity.Data.combat != null;

    public void Initialize(CardIdentity identity)
    {
        Bind(identity);

        CombatData.enabled = true;
        CombatData.attackPower = initialAttackPower;
        CombatData.maxHealth = initialMaxHealth;
        CombatData.currentHealth = initialMaxHealth;
        CombatData.weaponType = WeaponType.None;
    }

    private void OnValidate()
    {
        initialAttackPower = Mathf.Max(1, initialAttackPower);
        initialMaxHealth = Mathf.Max(1, initialMaxHealth);
    }

    public void Bind(CardIdentity identity)
    {
        _identity = identity;

        if (_identity.Data.combat == null)
            _identity.Data.combat = new CardCombatData();
    }

    public void TakeDamage(int damage)
    {
        if (damage <= 0 || IsDead) return;
        GameSaveController.RequestSave();

        if (CombatData.armorType != ArmorType.None && CombatData.armorDurability > 0)
        {
            int absorbed = Mathf.Min(damage, CombatData.armorDurability);
            CombatData.armorDurability -= absorbed;
            damage -= absorbed;

            if (CombatData.armorDurability <= 0)
            {
                CombatData.armorType = ArmorType.None;
                CombatData.armorDurability = 0;
            }
        }

        if (damage <= 0)
            return;

        CombatData.currentHealth = Mathf.Max(0, CurrentHealth - damage);
    }

    public void Heal(int amount)
    {
        if (amount <= 0 || IsDead) return;
        CombatData.currentHealth = Mathf.Min(MaxHealth, CurrentHealth + amount);
        GameSaveController.RequestSave();
    }

    public void EquipArmor(ArmorType armorType)
    {
        CombatData.armorType = armorType;
        CombatData.armorDurability = GetArmorMaxDurability(armorType);
        GameSaveController.RequestSave();
    }

    public bool TryEquipWeapon(WeaponType weapon)
    {
        if (!IsInitialized || IsDead || GetWeaponAttackBonus(weapon) <= WeaponAttackBonus)
            return false;
        // Equipment is a separate bonus, so repeated grants never stack base attack.
        CombatData.weaponType = weapon;
        GameSaveController.RequestSave();
        return true;
    }

    public static int GetWeaponAttackBonus(WeaponType weapon) =>
        weapon == WeaponType.WoodSword ? 2 : 0;

    public static string GetWeaponName(WeaponType weapon) =>
        weapon == WeaponType.WoodSword ? "목검" : "없음";

    public void ResetArmorForBattle()
    {
        if (CombatData.armorType == ArmorType.None)
            return;

        CombatData.armorDurability = GetArmorMaxDurability(CombatData.armorType);
    }

    public static int GetArmorMaxDurability(ArmorType armorType)
    {
        switch (armorType)
        {
            case ArmorType.Wood:
                return 5;
            case ArmorType.Iron:
                return 10;
            default:
                return 0;
        }
    }
}

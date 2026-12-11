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
            // Keep the slot at zero for repairs. EquippedArmor only exposes functional armor.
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

    // Manual swaps may change weapon class in either direction. Tutorial grants remain upgrade-only.
    internal void WearEquipment(EquipmentDefinition gear, int durability)
    {
        if (gear.Weapon != WeaponType.None)
            CombatData.weaponType = gear.Weapon;
        else
        {
            CombatData.armorType = gear.Armor;
            CombatData.armorDurability = durability;
        }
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

    public static int GetWeaponAttackBonus(WeaponType weapon) => EquipmentCatalog.Find(weapon)?.AttackBonus ?? 0;

    public static string GetWeaponName(WeaponType weapon)
    {
        var item = EquipmentCatalog.Find(weapon);
        return item == null ? "없음" : EndingCatalog.Name(item.Card);
    }

    public ArmorType EquippedArmor => ArmorDurability > 0 ? ArmorType : ArmorType.None;
    public string RoleName
    {
        get
        {
            var weapon = EquipmentCatalog.Find(WeaponType);
            if (EquippedArmor == ArmorType.None) return weapon?.Role ?? "주민";
            return weapon?.ArmoredRole ?? "수비병";
        }
    }

    public static int GetArmorMaxDurability(ArmorType armorType)
    {
        switch (armorType)
        {
            case ArmorType.Steel:
                return 20;
            case ArmorType.Wood:
                return 5;
            case ArmorType.Iron:
                return 10;
            default:
                return 0;
        }
    }
}

using TMPro;
using UnityEngine;

public class ResidentCardStatView : MonoBehaviour
{
    [SerializeField] private ResidentCombatStats stats;
    private TextMeshPro healthText, attackText;
    private TextMeshPro cardName;
    private SpriteRenderer[] layers;
    private WeaponType lastWeapon;
    private ArmorType lastArmorType;
    private int lastHealth = -1, lastAttack = -1, lastArmor = -1;

    private void Awake()
    {
        if (!stats) stats = GetComponent<ResidentCombatStats>();
        var front = transform.Find("Card_Alt1_Front");
        if (!front) return;
        healthText = front.Find("Health")?.GetComponent<TextMeshPro>();
        attackText = front.Find("Attack")?.GetComponent<TextMeshPro>();
        cardName = front.Find("Card name")?.GetComponent<TextMeshPro>();
        layers = new SpriteRenderer[EquipmentCatalog.All.Length];
        for (int i = 0; i < layers.Length; i++)
            layers[i] = front.Find(EquipmentCatalog.All[i].Card.ToString())?.GetComponent<SpriteRenderer>();
    }

    private void LateUpdate()
    {
        if (!stats || !stats.IsInitialized || !healthText || !attackText) return;
        if (lastHealth < 0 || lastWeapon != stats.WeaponType || lastArmorType != stats.EquippedArmor)
        {
            lastWeapon = stats.WeaponType;
            lastArmorType = stats.EquippedArmor;
            if (cardName) cardName.text = stats.RoleName;
            for (int i = 0; i < layers.Length; i++)
            {
                var gear = EquipmentCatalog.All[i];
                if (layers[i]) layers[i].enabled = gear.Weapon != WeaponType.None
                    ? gear.Weapon == lastWeapon : gear.Armor == lastArmorType;
            }
        }

        if (lastHealth != stats.CurrentHealth || lastArmor != stats.ArmorDurability)
        {
            lastHealth = stats.CurrentHealth;
            lastArmor = stats.ArmorDurability;
            healthText.text = lastArmor > 0 ? $"{lastHealth}+{lastArmor}" : lastHealth.ToString();
        }
        if (lastAttack != stats.AttackPower)
        {
            lastAttack = stats.AttackPower;
            attackText.text = lastAttack.ToString();
        }
    }
}

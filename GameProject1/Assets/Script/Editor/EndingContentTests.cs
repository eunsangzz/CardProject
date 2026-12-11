using System;
using NUnit.Framework;

public class EndingContentTests
{
    [Test] public void ExpansionAddsContentWithoutChangingLegacyIds()
    {
        Assert.AreEqual(0, (int)CardId.Wood);
        Assert.AreEqual(100, (int)CardId.Player);
        Assert.AreEqual(104, (int)CardId.IronSword);
        foreach (var name in new[] { "Farm", "Warehouse", "CharcoalKiln", "Infirmary", "Beacon", "Grain", "Bread", "Charcoal", "Steel", "Herb", "Medicine", "SteelSword", "SteelArmor" })
            Assert.IsTrue(Enum.IsDefined(typeof(CardId), name), "Missing playable card: " + name);
    }
    [Test] public void IronAndSteelWeaponsHaveSeparateNonStackingBonuses()
    {
        Assert.AreEqual(4, ResidentCombatStats.GetWeaponAttackBonus((WeaponType)2));
        Assert.AreEqual(8, ResidentCombatStats.GetWeaponAttackBonus((WeaponType)3));
        Assert.AreEqual(20, ResidentCombatStats.GetArmorMaxDurability((ArmorType)3));
    }
}

using System;
using System.Collections.Generic;
using System.Linq;

// The same immutable definitions drive crafting, UI and restored-job validation.
public sealed class EndingRecipe
{
    public readonly string Key;
    public readonly CardId Output;
    public readonly int Quantity;
    public readonly float Duration;
    public readonly CardId? Station;
    public readonly Dictionary<CardId, int> Materials;
    public bool IsBuilding => !Station.HasValue;
    public EndingRecipe(string key, CardId output, int count, float seconds, CardId? station, params object[] materials)
    {
        Key = key; Output = output; Quantity = count; Duration = seconds; Station = station;
        Materials = new Dictionary<CardId, int>();
        for (int i = 0; i < materials.Length; i += 2) Materials.Add((CardId)materials[i], (int)materials[i + 1]);
    }
    public CardId[] Outputs => Enumerable.Repeat(Output, Quantity).ToArray();
    public string Description => (Materials.Count == 0 ? "재료 소모 없음" : string.Join(" + ", Materials.Select(p => EndingCatalog.Name(p.Key) + " " + p.Value))) +
        $" → {EndingCatalog.Name(Output)} {Quantity} · {Duration:0}초 · 주민 1명";
}

public static class EndingCatalog
{
    public static readonly EndingRecipe[] Recipes = {
        new EndingRecipe("Farm", CardId.Farm, 1, 30, null, CardId.Panel, 2, CardId.Brick, 2),
        new EndingRecipe("Warehouse", CardId.Warehouse, 1, 30, null, CardId.Panel, 3, CardId.Brick, 2),
        new EndingRecipe("Kiln", CardId.CharcoalKiln, 1, 30, null, CardId.Brick, 3, CardId.Stone, 2),
        new EndingRecipe("Infirmary", CardId.Infirmary, 1, 45, null, CardId.Panel, 3, CardId.Brick, 2, CardId.IronIngot, 1),
        new EndingRecipe("Beacon", CardId.Beacon, 1, 60, null, CardId.GoldIngot, 10, CardId.Panel, 4, CardId.Brick, 4, CardId.IronIngot, 2),
        new EndingRecipe("Grain", CardId.Grain, 3, 40, CardId.Farm),
        new EndingRecipe("Herb", CardId.Herb, 2, 40, CardId.Farm),
        new EndingRecipe("Bread", CardId.Bread, 3, 15, CardId.Kitchen, CardId.Grain, 2),
        new EndingRecipe("Charcoal", CardId.Charcoal, 1, 15, CardId.CharcoalKiln, CardId.Wood, 2),
        new EndingRecipe("Steel", CardId.Steel, 1, 20, CardId.Forge, CardId.IronIngot, 2, CardId.Charcoal, 1),
        new EndingRecipe("Medicine", CardId.Medicine, 1, 15, CardId.Infirmary, CardId.Herb, 2),
        new EndingRecipe("MineIron", CardId.Iron, 1, 30, CardId.Mine),
        new EndingRecipe("MineGold", CardId.Gold, 1, 60, CardId.Mine),
        new EndingRecipe("WoodSword", CardId.WoodSword, 1, 5, CardId.Armory, CardId.Wood, 2, CardId.Branch, 1),
        new EndingRecipe("Spear", CardId.Spear, 1, 8, CardId.Armory, CardId.IronIngot, 1, CardId.Branch, 2),
        new EndingRecipe("IronSword", CardId.IronSword, 1, 10, CardId.Armory, CardId.IronIngot, 2, CardId.Branch, 1),
        new EndingRecipe("Axe", CardId.Axe, 1, 12, CardId.Armory, CardId.IronIngot, 2, CardId.Panel, 1),
        new EndingRecipe("WarHammer", CardId.WarHammer, 1, 18, CardId.Armory, CardId.Steel, 1, CardId.IronIngot, 1, CardId.Panel, 1),
        new EndingRecipe("SteelSword", CardId.SteelSword, 1, 20, CardId.Armory, CardId.Steel, 2, CardId.Panel, 1),
        new EndingRecipe("WoodArmor", CardId.WoodShield, 1, 5, CardId.Armory, CardId.Wood, 2, CardId.Branch, 1),
        new EndingRecipe("IronArmor", CardId.IronShield, 1, 8, CardId.Armory, CardId.IronIngot, 2, CardId.Panel, 1),
        new EndingRecipe("SteelArmor", CardId.SteelArmor, 1, 20, CardId.Armory, CardId.Steel, 2, CardId.Brick, 1)
    };
    public static EndingRecipe Find(string action) => Recipes.FirstOrDefault(r => "Expansion:" + r.Key == action);
    public static bool IsExpansion(CardId id) => ((int)id >= 21 && (int)id <= 31) || (id >= CardId.SteelSword && IsEquipment(id));
    public static bool IsEquipment(CardId id) => EquipmentCatalog.Find(id) != null;
    public static readonly Dictionary<CardId, string> Names = new Dictionary<CardId, string> {
        {CardId.Wood,"목재"},{CardId.Stone,"돌"},{CardId.Tree,"나무"},{CardId.Rock,"바위"},
        {CardId.Branch,"나뭇가지"},{CardId.Panel,"판자"},{CardId.Brick,"벽돌"},{CardId.Iron,"철광석"},{CardId.Gold,"금광석"},
        {CardId.IronIngot,"철괴"},{CardId.GoldIngot,"금괴"},{CardId.House,"집"},{CardId.Forge,"용광로"},
        {CardId.Timber,"제재소"},{CardId.Mine,"광산"},{CardId.Kitchen,"주방"},{CardId.Armory,"무기고"},
        {CardId.Banana,"바나나"},{CardId.StrawBerry,"딸기"},{CardId.BananaTree,"바나나나무"},{CardId.StrawBerryTree,"딸기나무"},
        {CardId.Farm,"농장"},{CardId.Warehouse,"창고"},{CardId.CharcoalKiln,"숯가마"},{CardId.Infirmary,"의무소"},
        {CardId.Beacon,"봉화대"},{CardId.Grain,"곡물"},{CardId.Bread,"빵"},{CardId.Charcoal,"숯"},{CardId.Steel,"강철"},
        {CardId.Herb,"약초"},{CardId.Medicine,"치료약"},{CardId.WoodSword,"목검"},{CardId.IronSword,"철검"},
        {CardId.SteelSword,"강철검"},{CardId.WoodShield,"목재 방어구"},{CardId.IronShield,"철 방어구"},
        {CardId.Spear,"창"},{CardId.Axe,"도끼"},{CardId.WarHammer,"전투 망치"},
        {CardId.SteelArmor,"강철 방어구"},{CardId.Player,"주민"}
    };
    public static string Name(CardId id) => Names.TryGetValue(id, out var name) ? name : id.ToString();
    public static int SalePrice(CardId id)
    {
        switch (id) {
            case CardId.Grain: case CardId.Herb: return 1;
            case CardId.Bread: case CardId.Charcoal: case CardId.WoodSword: case CardId.WoodShield: return 2;
            case CardId.Medicine: return 3;
            case CardId.Steel: case CardId.Farm: case CardId.CharcoalKiln: case CardId.IronSword: case CardId.IronShield: return 8;
            case CardId.Spear: return 6;
            case CardId.Axe: case CardId.Warehouse: return 10;
            case CardId.WarHammer: return 14;
            case CardId.Infirmary: return 12;
            case CardId.SteelSword: case CardId.SteelArmor: return 16;
            default: return -1;
        }
    }
}

// One definition drives the portrait layer, workshop and resident card title.
public sealed class EquipmentDefinition
{
    public readonly CardId Card;
    public readonly WeaponType Weapon;
    public readonly ArmorType Armor;
    public readonly int AttackBonus;
    public readonly string Role, ArmoredRole;

    public EquipmentDefinition(CardId card, WeaponType weapon, int attack, string role, string armoredRole)
    {
        Card = card;
        Weapon = weapon;
        AttackBonus = attack;
        Role = role;
        ArmoredRole = armoredRole;
    }

    public EquipmentDefinition(CardId card, ArmorType armor)
    {
        Card = card;
        Armor = armor;
    }

    public string Effect => Weapon != WeaponType.None
        ? $"공격 +{AttackBonus} · {Role} / {ArmoredRole}"
        : $"내구도 {ResidentCombatStats.GetArmorMaxDurability(Armor)}";
}

public static class EquipmentCatalog
{
    public static readonly EquipmentDefinition[] All =
    {
        new EquipmentDefinition(CardId.WoodSword, WeaponType.WoodSword, 2, "검사", "기사"),
        new EquipmentDefinition(CardId.Spear, WeaponType.Spear, 3, "창병", "창기사"),
        new EquipmentDefinition(CardId.IronSword, WeaponType.IronSword, 4, "검사", "기사"),
        new EquipmentDefinition(CardId.Axe, WeaponType.Axe, 5, "도끼병", "도끼기사"),
        new EquipmentDefinition(CardId.WarHammer, WeaponType.WarHammer, 7, "망치병", "망치기사"),
        new EquipmentDefinition(CardId.SteelSword, WeaponType.SteelSword, 8, "검사", "기사"),
        new EquipmentDefinition(CardId.WoodShield, ArmorType.Wood),
        new EquipmentDefinition(CardId.IronShield, ArmorType.Iron),
        new EquipmentDefinition(CardId.SteelArmor, ArmorType.Steel)
    };

    public static EquipmentDefinition Find(CardId id)
    {
        foreach (var item in All) if (item.Card == id) return item;
        return null;
    }

    public static EquipmentDefinition Find(ArmorType armor)
    {
        if (armor == ArmorType.None) return null;
        foreach (var item in All) if (item.Armor == armor) return item;
        return null;
    }

    public static EquipmentDefinition Find(WeaponType weapon)
    {
        if (weapon == WeaponType.None) return null;
        foreach (var item in All) if (item.Weapon == weapon) return item;
        return null;
    }
}

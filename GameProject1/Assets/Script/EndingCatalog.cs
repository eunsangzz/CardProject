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
    public bool IsContinuous => Station == CardId.LoggingCamp || Station == CardId.Quarry;
    public string Timing => IsContinuous ? $"{Duration:0}초마다 반복" : $"{Duration:0}초";
    public EndingRecipe(string key, CardId output, int count, float seconds, CardId? station, params object[] materials)
    {
        Key = key; Output = output; Quantity = count; Duration = seconds; Station = station;
        Materials = new Dictionary<CardId, int>();
        for (int i = 0; i < materials.Length; i += 2) Materials.Add((CardId)materials[i], (int)materials[i + 1]);
    }
    // The worker and station are part of the recipe, but are never consumed.
    public bool Matches(Dictionary<CardId, int> counts)
    {
        if (counts.Count != Materials.Count + (Station.HasValue ? 2 : 1) ||
            !counts.TryGetValue(CardId.Player, out int workers) || workers != 1) return false;
        if (Station.HasValue && (!counts.TryGetValue(Station.Value, out int stations) || stations != 1)) return false;
        foreach (var input in Materials)
            if (!counts.TryGetValue(input.Key, out int amount) || amount != input.Value) return false;
        return true;
    }

    public string Requirements => string.Join(" + ", new[] { "주민 1" }
        .Concat(Station.HasValue ? new[] { EndingCatalog.Name(Station.Value) } : Array.Empty<string>())
        .Concat(Materials.Select(p => EndingCatalog.Name(p.Key) + " " + p.Value)));

    public string UnlockHint => Key switch
    {
        "Infirmary" => "주방 보유",
        "Beacon" => "첫 일반 전투 승리 후 한 채만 건설",
        _ => ""
    };

    public CardId[] Outputs => Enumerable.Repeat(Output, Quantity).ToArray();
    public string Description => $"{Requirements} → {EndingCatalog.Name(Output)} {Quantity} · {Timing}" +
        (Output == CardId.Warehouse ? " · 카드 한도 +15, 맵 확장 (최대 3채)" : "");
}

public static class EndingCatalog
{
    // These five buildings keep their original Craft: action IDs for saves and the tutorial.
    public static readonly EndingRecipe[] BasicBuildings = {
        new EndingRecipe("Mine", CardId.Mine, 1, 15, null, CardId.Wood, 1, CardId.Stone, 3),
        new EndingRecipe("Timber", CardId.Timber, 1, 15, null, CardId.Wood, 3, CardId.Stone, 1),
        new EndingRecipe("Forge", CardId.Forge, 1, 20, null, CardId.Branch, 1, CardId.Brick, 2),
        new EndingRecipe("House", CardId.House, 1, 30, null, CardId.Panel, 3, CardId.Brick, 3),
        new EndingRecipe("Armory", CardId.Armory, 1, 30, null, CardId.Brick, 2, CardId.Panel, 2, CardId.IronIngot, 1)
    };
    public static readonly EndingRecipe[] Recipes = {
        new EndingRecipe("LoggingCamp", CardId.LoggingCamp, 1, 20, null, CardId.Wood, 3, CardId.Branch, 2),
        new EndingRecipe("Quarry", CardId.Quarry, 1, 20, null, CardId.Stone, 3, CardId.Branch, 2),
        new EndingRecipe("Kitchen", CardId.Kitchen, 1, 30, null, CardId.Wood, 2, CardId.Stone, 2, CardId.IronIngot, 2),
        new EndingRecipe("Farm", CardId.Farm, 1, 30, null, CardId.Panel, 2, CardId.Brick, 2),
        new EndingRecipe("Warehouse", CardId.Warehouse, 1, 20, null, CardId.Panel, 3, CardId.Brick, 2),
        new EndingRecipe("Kiln", CardId.CharcoalKiln, 1, 30, null, CardId.Brick, 3, CardId.Stone, 2),
        new EndingRecipe("Infirmary", CardId.Infirmary, 1, 30, null, CardId.Panel, 3, CardId.Brick, 2, CardId.IronIngot, 1),
        new EndingRecipe("Beacon", CardId.Beacon, 1, 60, null, CardId.GoldIngot, 10, CardId.Panel, 4, CardId.Brick, 4, CardId.IronIngot, 2),
        new EndingRecipe("Logging", CardId.Wood, 1, 8, CardId.LoggingCamp),
        new EndingRecipe("Quarrying", CardId.Stone, 1, 8, CardId.Quarry),
        new EndingRecipe("Grain", CardId.Grain, 3, 18, CardId.Farm),
        new EndingRecipe("Herb", CardId.Herb, 2, 16, CardId.Farm),
        new EndingRecipe("Bread", CardId.Bread, 3, 9, CardId.Kitchen, CardId.Grain, 2),
        new EndingRecipe("Charcoal", CardId.Charcoal, 1, 8, CardId.CharcoalKiln, CardId.Wood, 2),
        new EndingRecipe("Steel", CardId.Steel, 1, 12, CardId.Forge, CardId.IronIngot, 2, CardId.Charcoal, 1),
        new EndingRecipe("Medicine", CardId.Medicine, 1, 8, CardId.Infirmary, CardId.Herb, 2),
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
    public static readonly EndingRecipe[] StackRecipes = BasicBuildings.Concat(Recipes).ToArray();
    public static EndingRecipe Find(string action) => Recipes.FirstOrDefault(r => "Expansion:" + r.Key == action);

    // Jobs already in old saves finish once. These two recipes cannot be started on the board.
    internal static EndingRecipe FindForSavedWork(string action) => action switch
    {
        "Expansion:MineIron" => new EndingRecipe("MineIron", CardId.Iron, 1, 30, CardId.Mine),
        "Expansion:MineGold" => new EndingRecipe("MineGold", CardId.Gold, 1, 60, CardId.Mine),
        _ => Find(action)
    };

    public static bool IsExpansion(CardId id) => ((int)id >= 21 && (int)id <= (int)CardId.LegacyPack) || (id >= CardId.SteelSword && IsEquipment(id));
    public static bool IsEquipment(CardId id) => EquipmentCatalog.Find(id) != null;
    public static readonly Dictionary<CardId, string> Names = new Dictionary<CardId, string> {
        {CardId.Wood,"목재"},{CardId.Stone,"돌"},{CardId.Tree,"나무"},{CardId.Rock,"바위"},
        {CardId.Branch,"나뭇가지"},{CardId.Panel,"판자"},{CardId.Brick,"벽돌"},{CardId.Iron,"철광석"},{CardId.Gold,"금광석"},
        {CardId.IronIngot,"철괴"},{CardId.GoldIngot,"금괴"},{CardId.House,"집"},{CardId.Forge,"용광로"},
        {CardId.Timber,"제재소"},{CardId.Mine,"벽돌공장"},{CardId.Kitchen,"주방"},{CardId.Armory,"무기고"},
        {CardId.Banana,"바나나"},{CardId.StrawBerry,"딸기"},{CardId.BananaTree,"바나나나무"},{CardId.StrawBerryTree,"딸기나무"},
        {CardId.IronVein,"철광맥"},{CardId.GoldVein,"금광맥"},
        {CardId.LoggingCamp,"벌목장"},{CardId.Quarry,"채석장"},
        {CardId.Farm,"농장"},{CardId.Warehouse,"창고"},{CardId.CharcoalKiln,"숯가마"},{CardId.Infirmary,"의무소"},
        {CardId.Beacon,"봉화대"},{CardId.Grain,"곡물"},{CardId.Bread,"빵"},{CardId.Charcoal,"숯"},{CardId.Steel,"강철"},
        {CardId.Herb,"약초"},{CardId.Medicine,"치료약"},{CardId.WoodSword,"목검"},{CardId.IronSword,"철검"},
        {CardId.SteelSword,"강철검"},{CardId.WoodShield,"목재 방어구"},{CardId.IronShield,"철 방어구"},
        {CardId.Spear,"창"},{CardId.Axe,"도끼"},{CardId.WarHammer,"전투 망치"},
        {CardId.SteelArmor,"강철 방어구"},{CardId.Player,"주민"}
    };
    public static string Name(CardId id) => Names.TryGetValue(id, out var name) ? name : CardPackCatalog.Find(id)?.Label ?? id.ToString();
    public static int SalePrice(CardId id)
    {
        var pack = CardPackCatalog.Find(id);
        if (pack != null) return pack.Price - 1;
        return id switch
        {
            CardId.Banana or CardId.StrawBerry or CardId.Grain or CardId.Herb or CardId.Branch => 1,
            CardId.Wood or CardId.Stone or CardId.Tree or CardId.Rock or CardId.BananaTree or CardId.StrawBerryTree or CardId.Iron or CardId.IronVein or CardId.GoldVein or CardId.Bread => 2,
            CardId.Medicine => 3,
            CardId.Gold or CardId.WoodSword or CardId.WoodShield => 4,
            CardId.Brick or CardId.Player or CardId.LoggingCamp or CardId.Quarry or CardId.Charcoal => 5,
            CardId.Panel or CardId.Forge => 6,
            CardId.Spear => 7,
            CardId.Timber or CardId.Mine or CardId.Farm or CardId.CharcoalKiln => 8,
            CardId.IronSword or CardId.IronShield => 9,
            CardId.IronIngot or CardId.Warehouse => 10,
            CardId.Axe => 11,
            CardId.Infirmary => 12,
            CardId.GoldIngot => 14,
            CardId.House or CardId.Kitchen or CardId.WarHammer => 15,
            CardId.SteelSword or CardId.SteelArmor => 18,
            CardId.Armory => 20,
            CardId.Steel => 26,
            _ => -1
        };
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

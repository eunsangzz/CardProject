using System.Collections.Generic;
using System.Linq;

// Each slot gives one card. Keep the display, preview and draw tied to the same list.
public sealed class CardPack
{
    public readonly CardId Id;
    public readonly string Title, Label, Contents;
    public readonly int Tier, Price;
    private readonly CardId[][] _slots;
    public int Count => _slots.Length;
    public IReadOnlyList<IReadOnlyList<CardId>> Slots => _slots;

    internal CardPack(CardId id, string title, string label, int tier, int price, params CardId[][] slots)
    {
        Id = id;
        Title = title;
        Label = label;
        Tier = tier;
        Price = price;
        _slots = slots;
        Contents = string.Join(" + ", slots.Select(slot => string.Join("/", slot.Select(EndingCatalog.Name))));
    }

    // The saved identity fixes the roll across reloads without advancing combat or shop randomness.
    internal CardId[] Rewards(string uniqueId, IGuidedPurchasePolicy guidance)
    {
        uint seed = 2166136261;
        foreach (char c in uniqueId) seed = unchecked((seed ^ c) * 16777619);
        var result = new CardId[Count];
        for (int i = 0; i < Count; i++)
        {
            seed ^= seed << 13;
            seed ^= seed >> 17;
            seed ^= seed << 5;
            result[i] = _slots[i][seed % _slots[i].Length];
        }
        if (Id == CardId.ForestPack && guidance != null && guidance.TryPeek(out var guaranteed))
            result[0] = guaranteed;
        return result;
    }
}

public static class CardPackCatalog
{
    public static readonly IReadOnlyList<CardPack> All = new[]
    {
        new CardPack(CardId.ForestPack, "숲속의 시작", "숲속 팩", 0, 3,
            new[] { CardId.Tree, CardId.Rock, CardId.BananaTree }, new[] { CardId.Banana, CardId.StrawBerry }),
        new CardPack(CardId.NaturePack, "풍요로운 자연", "자연 팩", 0, 6,
            new[] { CardId.BananaTree }, new[] { CardId.StrawBerryTree }, new[] { CardId.Tree, CardId.Rock }),
        new CardPack(CardId.DepthsPack, "땅속의 보물", "광맥 팩", 1, 9,
            new[] { CardId.IronVein }, new[] { CardId.GoldVein }, new[] { CardId.Rock, CardId.IronVein, CardId.GoldVein }),
        new CardPack(CardId.SettlerPack, "새로운 정착민", "정착민 팩", 1, 16,
            new[] { CardId.Player }, new[] { CardId.Banana, CardId.StrawBerry }, new[] { CardId.Tree, CardId.BananaTree }),
        new CardPack(CardId.AdventurePack, "모험의 준비", "모험 팩", 2, 22,
            new[] { CardId.IronSword }, new[] { CardId.WoodShield, CardId.IronShield }, new[] { CardId.Medicine }),
        new CardPack(CardId.LegacyPack, "오래된 유산", "유산 팩", 2, 60,
            new[] { CardId.GoldIngot }, new[] { CardId.Steel }, new[] { CardId.SteelSword, CardId.SteelArmor })
    };

    public static CardPack Find(CardId id)
    {
        foreach (var pack in All) if (pack.Id == id) return pack;
        return null;
    }
}

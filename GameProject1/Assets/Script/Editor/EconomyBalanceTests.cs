using System;
using System.Linq;
using NUnit.Framework;

public class EconomyBalanceTests
{
    private static int Sale(CardId id) => EndingCatalog.SalePrice(id);

    [Test]
    public void EvenTheMostValuableRollCannotFundMoreThanItsPurchase()
    {
        foreach (var pack in CardPackCatalog.All)
        {
            Assert.That(Sale(pack.Id), Is.InRange(0, pack.Price - 1), pack.Title);
            Assert.IsTrue(pack.Slots.SelectMany(slot => slot).All(card => Sale(card) >= 0), pack.Title);
            int maximum = pack.Slots.Sum(slot => slot.Max(Sale));
            Assert.LessOrEqual(maximum, pack.Price, pack.Title);
        }
    }

    [Test]
    public void EvenTheLeastValuableHarvestCoversThePriceOfAResourcePack()
    {
        var commands = CardCommandRegistry.Bulid();
        int Gathered(CardId source) => commands.TryGetValue(source.ToString(), out var command)
            ? command.Outputs.Sum(Sale) : Sale(source);
        foreach (var id in new[] { CardId.ForestPack, CardId.NaturePack, CardId.DepthsPack })
        {
            var pack = CardPackCatalog.Find(id);
            int minimum = pack.Slots.Sum(slot => slot.Min(Gathered));
            Assert.Greater(minimum, pack.Price, pack.Title);
        }
    }

    [Test]
    public void EarlySourcesAreFasterAndAnUninterruptedStationYieldsFifteenCardsPerDay()
    {
        var commands = CardCommandRegistry.Bulid();
        foreach (var pair in new[] { ("Tree", "Logging"), ("Rock", "Quarrying") })
        {
            var source = commands[pair.Item1];
            var station = EndingCatalog.Find("Expansion:" + pair.Item2);
            Assert.AreEqual(station.Output, source.Outputs.First());
            Assert.Less(source.Duration / source.Outputs.Count, station.Duration / station.Quantity);
            Assert.AreEqual(15, 120 / station.Duration * station.Quantity);
        }
    }

    [Test]
    public void ProcessingRawMaterialsIncreasesTheSaleValue()
    {
        var basic = (CardId[])typeof(CardManager).GetField("_stdIndexToCardId",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null);
        var commands = CardCommandRegistry.Bulid();
        foreach (var key in new[] { "Wood", "ForgeIron", "ForgeGold", "Mine", "Timber" })
        {
            var command = commands[key];
            int cost = command.Requirements.Sum(r => Sale(basic[r.CardIndex]) * r.Count) + command.GoldCost;
            if (command.ConsumeTarget) cost += Sale((CardId)Enum.Parse(typeof(CardId), key));
            Assert.Greater(command.Outputs.Sum(Sale), cost, key);
        }
        foreach (var key in new[] { "Bread", "Medicine", "Charcoal", "Steel" })
        {
            var recipe = EndingCatalog.Find("Expansion:" + key);
            Assert.Greater(recipe.Outputs.Sum(Sale), recipe.Materials.Sum(m => Sale(m.Key) * m.Value), key);
        }
    }

    [Test]
    public void AHouseSavesMoneyWithoutMakingResidentResaleProfitable()
    {
        var recruit = CardPackCatalog.Find(CardId.SettlerPack);
        var house = new HouseSpawnPlayerCommand();
        Assert.IsTrue(recruit.Slots.Any(slot => slot.Count == 1 && slot[0] == CardId.Player));
        Assert.Greater(house.GoldCost, Sale(CardId.Player));
        Assert.Less(house.GoldCost, recruit.Price);
        Assert.LessOrEqual(house.Duration * house.WorkerCost, 30);
    }
}

using System.Linq;
using NUnit.Framework;
using UnityEngine;

public class TutorialProgressTests
{
    private TutorialScenario _scenario;
    private TutorialProgress _progress;

    [SetUp]
    public void SetUp()
    {
        _scenario = Resources.Load<TutorialScenario>("Tutorial/FirstPlay");
        Assert.IsNotNull(_scenario);
        Assert.IsNotNull(_scenario.Font, "The built player must include the Korean font.");
        _progress = new TutorialProgress();
    }

    [Test]
    public void GuidedSequenceOnlyAdvancesOnCommittedMatchingPurchases()
    {
        var sequence = new GuidedPurchaseSequence(_scenario.GuidedPurchases);
        for (int i = 0; i < _scenario.GuidedPurchases.Length; i++)
        {
            Assert.IsTrue(sequence.TryPeek(out CardId expected));
            Assert.AreEqual(_scenario.GuidedPurchases[i], expected);
            sequence.TryPeek(out _);
            sequence.Commit(CardId.GoldIngot);
            Assert.AreEqual(i, sequence.Index);
            sequence.Commit(expected);
            Assert.AreEqual(i + 1, sequence.Index);
        }
        Assert.IsFalse(sequence.TryPeek(out _));
    }

    [Test]
    public void EarlyAndDuplicateActionsAreRememberedBeforeTheirLesson()
    {
        var data = new GameData { WoodCard = 3, StoneCard = 1 };
        _progress.RecordBattle(new BattleResult(true, 1, 0));
        _progress.RecordNight();
        _progress.RecordWork(new WorkResult("Craft:Timber", new[] { CardId.Timber }), data);
        _progress.RecordWork(new WorkResult("Craft:Timber", new[] { CardId.Timber }), data);
        _progress.RecordWork(new WorkResult("BananaTreeToBananaCommand", new[] { CardId.Banana }), data);
        _progress.RecordSale(new TradeResult(CardId.Wood, 2));
        _progress.RecordPurchase(new TradeResult(CardId.BananaTree, -3));
        _progress.RecordPurchase(new TradeResult(CardId.Tree, -3));
        _progress.RecordWork(new WorkResult("TreeToWoodCommand", new[] { CardId.Wood }), data);
        Assert.AreEqual(TutorialStep.Welcome, _progress.Current(_scenario).Step);
        _progress.ConfirmWelcome();
        Assert.IsNull(_progress.Current(_scenario));
    }

    [Test]
    public void FailedOrUnrelatedResultsCannotCompleteAnObjective()
    {
        _progress.ConfirmWelcome();
        _progress.RecordPurchase(new TradeResult(CardId.Tree, 0));
        _progress.RecordSale(new TradeResult(CardId.Wood, 0));
        _progress.RecordWork(new WorkResult("TreeToWoodCommand", new CardId[0]), new GameData());
        _progress.RecordBattle(new BattleResult(false, 0, 1));
        Assert.AreEqual(TutorialStep.BuyTree, _progress.Current(_scenario).Step);
        foreach (var lesson in _scenario.Lessons)
            if (lesson.Step != TutorialStep.Welcome) Assert.IsFalse(_progress.IsComplete(lesson), lesson.Title);
    }

    [Test]
    public void ResetFromResultCallbackPreventsOldEventReachingNewSession()
    {
        int delivered = 0;
        System.Action<WorkResult> reset = result => GameplayEvents.BeginSession();
        System.Action<WorkResult> observe = result => delivered++;
        GameplayEvents.WorkCompleted += reset;
        GameplayEvents.WorkCompleted += observe;
        try
        {
            GameplayEvents.RaiseWorkCompleted(new WorkResult("TreeToWoodCommand", new[] { CardId.Wood }));
            Assert.AreEqual(0, delivered);
        }
        finally
        {
            GameplayEvents.WorkCompleted -= reset;
            GameplayEvents.WorkCompleted -= observe;
        }
    }

    [Test]
    public void TutorialEconomySupportsTimberAndTwoNightsWithoutGifts()
    {
        int gold = 10;
        int wood = 0, stone = 0, food = 0;
        var pack = CardPackCatalog.Find(CardId.ForestPack);
        Assert.IsTrue(pack.Slots[1].All(id => id == CardId.Banana || id == CardId.StrawBerry));
        foreach (CardId card in _scenario.GuidedPurchases)
        {
            Assert.GreaterOrEqual(gold, CardPurchasePolicy.Price);
            gold -= pack.Price;
            food++;
            if (card == CardId.Tree) wood += 2;
            if (card == CardId.Rock) stone += 2;
            if (card == CardId.BananaTree) food += 3;
            if (wood == 2 && gold == 7) { wood--; gold += EndingCatalog.SalePrice(CardId.Wood); }
        }
        Assert.AreEqual(0, gold);
        Assert.GreaterOrEqual(wood, 3);
        Assert.GreaterOrEqual(stone, 1);
        Assert.AreEqual(7, food);
        Assert.GreaterOrEqual((food - 2) * EndingCatalog.SalePrice(CardId.Banana), pack.Price);
    }
}

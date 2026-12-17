using System;
using System.Collections.Generic;

// Result history is independent of the currently displayed lesson.
public sealed class TutorialProgress
{
    private readonly HashSet<CardId> _purchases = new HashSet<CardId>();
    private readonly HashSet<CardId> _sales = new HashSet<CardId>();
    private readonly Dictionary<string, HashSet<CardId>> _work = new Dictionary<string, HashSet<CardId>>();
    private bool _welcomed, _materialsReady, _survivedNight, _wonBattle;

    public TutorialHistory CaptureState()
    {
        var state = new TutorialHistory { purchases = new List<CardId>(_purchases), sales = new List<CardId>(_sales),
            welcomed = _welcomed, materialsReady = _materialsReady, survivedNight = _survivedNight, wonBattle = _wonBattle };
        foreach (var pair in _work) state.work.Add(new TutorialWorkHistory { action = pair.Key, outputs = new List<CardId>(pair.Value) });
        return state;
    }
    public void RestoreState(TutorialHistory state)
    {
        _purchases.Clear(); _sales.Clear(); _work.Clear();
        foreach (var card in state.purchases) _purchases.Add(card);
        foreach (var card in state.sales) _sales.Add(card);
        foreach (var work in state.work) _work[work.action] = new HashSet<CardId>(work.outputs);
        _welcomed = state.welcomed; _materialsReady = state.materialsReady;
        _survivedNight = state.survivedNight; _wonBattle = state.wonBattle;
    }

    public void ConfirmWelcome() => _welcomed = true;
    public void RecordPurchase(TradeResult result)
    { if (result.GoldChange < 0) _purchases.Add(result.Card); }
    public void RecordPack(PackResult result) => _purchases.UnionWith(result.Cards);
    public void RecordSale(TradeResult result)
    { if (result.GoldChange > 0) _sales.Add(result.Card); }
    public void RecordWork(WorkResult result, GameData data)
    {
        if (!_work.TryGetValue(result.ActionId, out var outputs))
            _work[result.ActionId] = outputs = new HashSet<CardId>();
        foreach (CardId card in result.Outputs) outputs.Add(card);
        if (Array.IndexOf(result.Outputs, CardId.Timber) >= 0 ||
            (data != null && data.WoodCard >= 3 && data.StoneCard >= 1))
            _materialsReady = true;
    }
    public void RecordNight() => _survivedNight = true;
    public void RecordBattle(BattleResult result)
    { if (result.Won && result.ResidentsAlive > 0) _wonBattle = true; }

    public bool IsComplete(TutorialLesson lesson)
    {
        switch (lesson.Requirement)
        {
            case TutorialRequirement.Confirm: return _welcomed;
            case TutorialRequirement.Purchase: return _purchases.Contains(lesson.Card);
            case TutorialRequirement.Sale: return _sales.Contains(lesson.Card);
            case TutorialRequirement.Work:
                return _work.TryGetValue(lesson.ActionId, out var outputs) && outputs.Contains(lesson.Card);
            case TutorialRequirement.Materials: return _materialsReady;
            case TutorialRequirement.Night: return _survivedNight;
            case TutorialRequirement.Battle: return _wonBattle;
            default: return false;
        }
    }

    public TutorialLesson Current(TutorialScenario scenario)
    {
        foreach (var lesson in scenario.Lessons)
            if (!IsComplete(lesson)) return lesson;
        return null;
    }
}

public sealed class GuidedPurchaseSequence : IGuidedPurchasePolicy
{
    private readonly CardId[] _cards;
    public int Index { get; private set; }
    public GuidedPurchaseSequence(CardId[] cards) => _cards = (CardId[])cards.Clone();
    public void RestoreIndex(int index)
    {
        if (index < 0 || index > _cards.Length) throw new ArgumentOutOfRangeException(nameof(index));
        Index = index;
    }
    public bool TryPeek(out CardId card)
    {
        card = Index < _cards.Length ? _cards[Index] : default;
        return Index < _cards.Length;
    }
    public void Commit(CardId card)
    {
        if (TryPeek(out CardId expected) && expected == card) Index++;
    }
}

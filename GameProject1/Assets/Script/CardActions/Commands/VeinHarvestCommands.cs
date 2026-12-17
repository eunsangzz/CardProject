using System.Collections.Generic;

// Veins are finite sources. The harvest queue owns sequencing and consumes one card per cycle.
public abstract class VeinHarvestCommand : ICardCommand
{
    public int WorkerCost => 1;
    public bool ConsumeTarget => true;
    public int GoldCost => 0;
    public IReadOnlyList<CardRequirement> Requirements => System.Array.Empty<CardRequirement>();
    public bool CanExecute(GameData gameData) => gameData.Woker >= WorkerCost;
    public abstract float Duration { get; }
    public abstract IReadOnlyList<CardId> Outputs { get; }
}

public sealed class IronVeinToIronCommand : VeinHarvestCommand
{
    public override float Duration => 9f;
    public override IReadOnlyList<CardId> Outputs { get; } = new[] { CardId.Iron, CardId.Iron, CardId.Iron };
}

public sealed class GoldVeinToGoldCommand : VeinHarvestCommand
{
    public override float Duration => 12f;
    public override IReadOnlyList<CardId> Outputs { get; } = new[] { CardId.Gold, CardId.Gold };
}

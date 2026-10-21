using System.Collections;
using System.Collections.Generic;

public class ForgeGoldCommand : ICardCommand
{
    public int WorkerCost => 1;
    public float Duration => 5f;
    public IReadOnlyList<CardRequirement> Requirements { get; } =
        new[]
        {
            new CardRequirement(0, 2),
            new CardRequirement(10, 1),
            new CardRequirement(9, 1),
        };
    public bool ConsumeTarget => false;

    public bool CanExecute(GameData gameData) =>
        gameData.Woker >= WorkerCost &&
        gameData.WoodCard >= 2 &&
        gameData.GoldCard >= 1 &&
        gameData.BranchCard >= 1;

    public IReadOnlyList<CardId> Outputs => new[] { CardId.GoldIngot };
    public int GoldCost => 0;

}

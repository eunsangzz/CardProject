using System.Collections;
using System.Collections.Generic;

public class WoodToBranchCommand : ICardCommand
{
    public int WorkerCost => 1;
    public float Duration => 6f;
    public IReadOnlyList<CardRequirement> Requirements =>
        System.Array.Empty<CardRequirement>();
    public bool ConsumeTarget => true;
    public bool CanExecute(GameData gameData) => gameData.Woker >= WorkerCost;

    public IReadOnlyList<CardId> Outputs => new[] { CardId.Branch, CardId.Branch, CardId.Branch };
    public int GoldCost => 0;

}

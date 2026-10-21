using System.Collections;
using System.Collections.Generic;

public class TreeToWoodCommand : ICardCommand
{
    public int WorkerCost => 1;
    public float Duration => 4f;
    public IReadOnlyList<CardRequirement> Requirements =>
        System.Array.Empty<CardRequirement>();
    public bool ConsumeTarget => true;
    public bool CanExecute(GameData gameData) => gameData.Woker >= WorkerCost;

    public IReadOnlyList<CardId> Outputs => new[] { CardId.Wood, CardId.Wood };
    public int GoldCost => 0;

}

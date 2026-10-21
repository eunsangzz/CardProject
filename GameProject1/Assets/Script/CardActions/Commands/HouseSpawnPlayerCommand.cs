using System.Collections;
using System.Collections.Generic;

public class HouseSpawnPlayerCommand : ICardCommand
{
    public int WorkerCost => 2;
    public float Duration => 60f;
    public IReadOnlyList<CardRequirement> Requirements =>
        System.Array.Empty<CardRequirement>();
    public bool ConsumeTarget => false;

    public bool CanExecute(GameData gameData) =>
        gameData.Woker >= WorkerCost &&
        gameData.PlayerCount >= 2 &&
        gameData.gold > 15;

    public IReadOnlyList<CardId> Outputs => new[] { CardId.Player };
    public int GoldCost => 15;

}

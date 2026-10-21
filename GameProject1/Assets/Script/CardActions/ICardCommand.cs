using System.Collections;
using System.Collections.Generic;

public interface ICardCommand
{
    int WorkerCost { get; }
    float Duration { get; }
    IReadOnlyList<CardRequirement> Requirements { get; }
    bool ConsumeTarget { get; }
    bool CanExecute(GameData gameData);
    IReadOnlyList<CardId> Outputs { get; }
    int GoldCost { get; }
}

public interface IResidentUpgradeCommand : ICardCommand
{
    void ApplyToResident(ResidentCombatStats resident);
}

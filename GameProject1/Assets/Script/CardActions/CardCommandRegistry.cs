using System.Collections;
using System.Collections.Generic;
using UnityEngine;
 
//버튼이름에서 커맨트 매핑
public static class CardCommandRegistry
{
    // Only gatherable sources may repeat. Wood also starts recipes, so its count must stay exact.
    internal static CardId? HarvestTarget(string action) => action switch
    {
        nameof(TreeToWoodCommand) => CardId.Tree,
        nameof(RockToStoneCommand) => CardId.Rock,
        nameof(IronVeinToIronCommand) => CardId.IronVein,
        nameof(GoldVeinToGoldCommand) => CardId.GoldVein,
        nameof(BananaTreeToBananaCommand) => CardId.BananaTree,
        nameof(StrawberryTreeToStrawberryCommand) => CardId.StrawBerryTree,
        _ => null
    };

    public static Dictionary<string, ICardCommand> Bulid()
    {
        return new Dictionary<string, ICardCommand>
        {
            { "Tree", new TreeToWoodCommand() },
            { "Rock", new RockToStoneCommand() },
            { "IronVein", new IronVeinToIronCommand() },
            { "GoldVein", new GoldVeinToGoldCommand() },
            { "BananaTree", new BananaTreeToBananaCommand() },
            { "StrawBerryTree", new StrawberryTreeToStrawberryCommand() },
            { "Wood", new WoodToBranchCommand() },

            { "ForgeIron", new ForgeIronCommand() },
            { "ForgeGold", new ForgeGoldCommand() },
            { "Timber", new TimberToPanelCommand() },
            { "Mine", new MineToBrickCommand() },

            { "House", new HouseSpawnPlayerCommand() },
            { "WoodArmor", new WoodArmorCommand() },
            { "IronArmor", new IronArmorCommand() },
        };
    }
}

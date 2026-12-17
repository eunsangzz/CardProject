using System.Collections.Generic;
using UnityEngine;

// Zero is the default for older saves and campaigns that haven't built a sawmill.
public enum MerchantRequestStage { Locked = 0, BrokenCart = 1, CartRepaired = 2 }

internal static class MerchantRequest
{
    internal const string Title = "부서진 수레";
    internal const CardId Item = CardId.Panel;
    internal const int Reward = 8;

    internal static bool CanDeliver(GameData data, IReadOnlyList<GameObject> pile)
    {
        if (data.merchantRequest != MerchantRequestStage.BrokenCart || !GameplayAccess.CanStartDayAction ||
            pile == null || pile.Count == 0) return false;

        // Never pick a material out of a recipe or another resident's work.
        foreach (var card in pile)
            if (!card || !card.activeInHierarchy || !card.TryGetComponent<CardIdentity>(out var id) ||
                id.cardId != Item || !data.Card.Contains(card) || CardWorkService.IsLocked(card) ||
                CardOutputFlight.IsFlying(card)) return false;
        return true;
    }

    internal static bool TryDeliver(CardManager cards, IReadOnlyList<GameObject> pile)
    {
        var data = DataController.instance.gameData;
        if (!CanDeliver(data, pile)) return false;
        var last = pile[pile.Count - 1];
        if (!cards.TryGetCardIndexForCard(last, out int index)) return false;

        // Close the request before removal can trigger another inventory callback.
        int session = GameplayEvents.SessionVersion;
        data.merchantRequest = MerchantRequestStage.CartRepaired;
        if (!cards.RemoveSpecificCard(last, index))
        {
            data.merchantRequest = MerchantRequestStage.BrokenCart;
            return false;
        }
        if (session != GameplayEvents.SessionVersion) return false;
        data.AddGold(Reward);
        if (session != GameplayEvents.SessionVersion) return false;
        GameManager.Instance?.RecalculateTotals();
        GameSaveController.RequestSave();
        return true;
    }
}

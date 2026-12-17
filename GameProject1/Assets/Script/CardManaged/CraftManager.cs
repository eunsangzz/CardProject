using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Every manual recipe starts with the cards in one drop, including the chosen worker.
public class CraftManager : MonoBehaviour
{
    [SerializeField] private CardManager _cardManager;
    private StackRecipeChoice _choice;

    private void Awake()
    {
        if (!_cardManager) _cardManager = FindObjectOfType<CardManager>();
    }

    public bool TryStartWorkFromStack(IList<GameObject> stackCards, bool manualDrop = true)
    {
        if (!GameTimeController.CanStartWork || TurnBattleManager.IsBattleRunning ||
            !TryCountStack(stackCards, out var counts)) return false;

        var matches = EndingCatalog.StackRecipes.Where(recipe => recipe.Matches(counts)).ToArray();
        if (matches.Length == 0)
            return _cardManager && _cardManager.TryStartCommandFromStack(stackCards);

        // A returning worker may restack with a farm or mine. Wait for a deliberate drop.
        if (!manualDrop && matches.Length > 1) return false;
        if (manualDrop && _choice) _choice.Close();
        if (matches.Length == 1)
        {
            if (EndingInventory.TryStartFromStack(matches[0], stackCards, out var message)) return true;
            if (manualDrop) Choice.Notify(stackCards, message);
            return false;
        }

        if (!EndingInventory.CanStart(matches[0], out var reason))
        {
            Choice.Notify(stackCards, reason);
            return false;
        }
        Choice.Show(stackCards, matches);
        return true;
    }

    internal static bool TryCountStack(IList<GameObject> cards, out Dictionary<CardId, int> counts)
    {
        counts = new Dictionary<CardId, int>();
        if (cards == null || cards.Count < 2) return false;
        var inventory = DataController.instance.gameData.Card;
        var seen = new HashSet<GameObject>();
        foreach (var card in cards)
        {
            if (!card || !card.activeInHierarchy || !seen.Add(card) || !inventory.Contains(card) ||
                CardWorkService.IsLocked(card) || CardOutputFlight.IsFlying(card) ||
                !card.TryGetComponent<CardIdentity>(out var identity)) return false;
            counts.TryGetValue(identity.cardId, out int count);
            counts[identity.cardId] = count + 1;
        }
        return counts.ContainsKey(CardId.Player);
    }

    private StackRecipeChoice Choice => _choice ? _choice : (_choice = gameObject.AddComponent<StackRecipeChoice>());
}

using System.Collections.Generic;
using UnityEngine;

public sealed class MoveCardCommand : ICommand
{
    private readonly List<Transform> cardTransforms;
    private readonly string[] cardIds;
    private readonly List<Vector3> fromPositions;
    private readonly List<Vector3> toPositions;
    private bool _executed;

#if UNITY_EDITOR
    public string DebugName => "MoveCard";
#endif

    public MoveCardCommand(Transform cardTransform, Vector3 fromPos, Vector3 toPos)
        : this(
            new List<Transform> { cardTransform },
            new List<Vector3> { fromPos },
            new List<Vector3> { toPos })
    {
    }

    public MoveCardCommand(
        IList<Transform> transforms,
        IList<Vector3> fromPositions,
        IList<Vector3> toPositions)
    {
        cardTransforms = new List<Transform>(transforms);
        cardIds = new string[transforms.Count];
        for (int i = 0; i < transforms.Count; i++)
            if (transforms[i]) cardIds[i] = transforms[i].GetComponent<CardIdentity>()?.UniqueId;
        this.fromPositions = new List<Vector3>(fromPositions);
        this.toPositions = new List<Vector3>(toPositions);
    }

    public void Execute()
    {
        // The initial drop already resolved the target. Only redo needs to resolve it again.
        if (_executed) ReplayMove(toPositions);
        else MoveTo(toPositions);
        _executed = true;
    }

    public void Undo() => ReplayMove(fromPositions);

    private void ReplayMove(IList<Vector3> positions)
    {
        // Moving only the transforms would leave cards linked across the board.
        if (cardTransforms.Count == 0 || !IsOriginalCard(0))
        {
            MoveTo(positions);
            return;
        }
        var first = cardTransforms[0].gameObject;
        var pile = CardStackService.GetCards(first);
        if (CardWorkService.IsAnyLocked(pile)) return;
        if (pile.Count > cardTransforms.Count)
        {
            var kind = first.GetComponent<CardIdentity>().cardId;
            foreach (var member in pile)
            {
                if (member.GetComponent<CardIdentity>().cardId == kind) continue;
                MoveTo(positions);
                return;
            }

            int start = pile.IndexOf(first);
            if (start < 0 || start + cardTransforms.Count > pile.Count) return;
            for (int i = 0; i < cardTransforms.Count; i++)
                if (!IsOriginalCard(i) || pile[start + i] != cardTransforms[i].gameObject) return;
            CardStackService.SplitForDrag(first, cardTransforms.Count);
        }

        MoveTo(positions);
        CardStackService.TryStackNearby(DataController.instance.gameData.Card, first);
    }

    private bool IsOriginalCard(int i)
    {
        var card = cardTransforms[i];
        return card && card.gameObject.activeInHierarchy && card.GetComponent<CardIdentity>()?.UniqueId == cardIds[i];
    }

    private void MoveTo(IList<Vector3> positions)
    {
        int count = Mathf.Min(cardTransforms.Count, positions.Count);
        if (count == 0) return;
        // Undo may reference positions from before a warehouse was sold.
        var bounds = new Bounds(positions[0], Vector3.zero);
        for (int i = 1; i < count; i++) bounds.Encapsulate(positions[i]);
        Vector3 offset = CardStackService.ClampToView(bounds.center, Camera.main, bounds.extents) - bounds.center;
        for (int i = 0; i < count; i++)
        {
            var card = cardTransforms[i];
            // The first card of a dropped pile may be gone while the rest are still being harvested.
            if (IsOriginalCard(i) && !CardWorkService.IsLocked(card.gameObject))
                card.position = positions[i] + offset;
        }
    }
}

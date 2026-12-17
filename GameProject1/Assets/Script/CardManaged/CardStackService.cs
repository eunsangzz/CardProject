using System.Collections.Generic;
using UnityEngine;

public static class CardStackService
{
    private const float StackOffsetY = -0.16f;
    private const float StackOffsetZ = -0.01f;
    private const float MergeDistance = 0.75f;

    private sealed class StackGroup
    {
        public readonly List<GameObject> Cards = new List<GameObject>();
        public bool IsWork;
    }

    private static readonly Dictionary<GameObject, StackGroup> _groups =
        new Dictionary<GameObject, StackGroup>();

    public static void ResetSession()
    {
        foreach (var card in _groups.Keys) CardView.SetStackCount(card, 0);
        _groups.Clear();
    }

    internal static void KeepStacksInView(List<GameObject> cards, Camera camera)
    {
        // When a warehouse is sold, translate a pile as a unit so its offsets survive.
        Cleanup();
        foreach (var card in cards)
        {
            if (!card || !card.activeInHierarchy) continue;
            if (!_groups.TryGetValue(card, out var group))
            {
                card.transform.position = ClampToView(card.transform.position, camera);
                continue;
            }
            if (group.Cards[0] != card) continue;
            KeepStackInView(group, camera);
        }
    }

    private static void KeepStackInView(StackGroup group, Camera camera)
    {
        var bounds = new Bounds(group.Cards[0].transform.position, Vector3.zero);
        foreach (var member in group.Cards) bounds.Encapsulate(member.transform.position);
        if (group.IsWork)
        {
            // Leave room for the work meter and its tool below the HUD.
            var top = bounds.max;
            bounds.Encapsulate(top + Vector3.up * CardWorkProgress.Headroom);
        }
        Vector3 offset = ClampToView(bounds.center, camera, bounds.extents) - bounds.center;
        if (offset != Vector3.zero)
            foreach (var member in group.Cards) member.transform.position += offset;
    }

    internal static Vector3 ClampToView(Vector3 position, Camera camera, Vector3 extents = default, bool dragging = false)
    {
        if (!camera || !camera.orthographic) return position;
        Vector3 center = camera.transform.position;
        float x = Mathf.Max(0, camera.orthographicSize * camera.aspect - CardSpawner.CardWidth / 2 - extents.x);
        float y = Mathf.Max(0, camera.orthographicSize - CardSpawner.CardHeight / 2 - extents.y);
        float left = center.x - x;
        var merchant = MerchantStall.Instance;
        position.y = Mathf.Clamp(position.y, center.y - y, center.y + y);
        if (!dragging && merchant && merchant.OverlapsHeight(position.y, extents.y + CardSpawner.CardHeight / 2))
            left = Mathf.Max(left, merchant.LeftEdge + extents.x);
        position.x = Mathf.Clamp(position.x, left, center.x + x);
        return position;
    }

    public static void RestoreStack(List<GameObject> cards)
    {
        if (cards.Count < 2) return;
        var group = new StackGroup(); group.Cards.AddRange(cards);
        foreach (var card in cards) _groups[card] = group;
        Arrange(group);
    }

    public static List<GameObject> GetCards(GameObject card)
    {
        Cleanup();

        if (card != null && _groups.TryGetValue(card, out StackGroup group))
            return new List<GameObject>(group.Cards);

        return card == null
            ? new List<GameObject>()
            : new List<GameObject> { card };
    }

    // Match the visible width and height. A small gap is enough along either edge.
    private const float SameKindReach = 1.1f;
    private static readonly List<(GameObject anchor, CardId kind, Vector2 position, int count)> _nearby = new();

    private static bool TryGetIdleKind(GameObject card, out CardId kind, bool includeIncoming = false)
    {
        kind = default;
        if (!card || !card.activeInHierarchy || CardWorkService.IsLocked(card) ||
            (!includeIncoming && CardOutputFlight.IsFlying(card)) ||
            (card.TryGetComponent<MouseDrag>(out var drag) && drag.IsDragging) ||
            !card.TryGetComponent<CardIdentity>(out var identity)) return false;

        kind = identity.cardId;
        return true;
    }

    private static bool TryGetPile(GameObject card, out CardId kind, out StackGroup group, bool includeIncoming = false)
    {
        group = null;
        if (!TryGetIdleKind(card, out kind, includeIncoming)) return false;
        if (!_groups.TryGetValue(card, out group)) return true;
        if (group.Cards[0] != card) return false;

        // Mixed recipes and held piles stay intact.
        for (int i = 1; i < group.Cards.Count; i++)
            if (!TryGetIdleKind(group.Cards[i], out var other) || other != kind) return false;
        return true;
    }

    // Fast jobs can launch a second card before the first has touched down.
    internal static bool TryGetOutputLanding(GameObject card, CardId kind, out Vector3 landing)
    {
        landing = default;
        if (!TryGetPile(card, out var other, out var group, includeIncoming: true) || other != kind) return false;
        landing = card.transform.position + Vector3.up * (StackOffsetY * (group?.Cards.Count ?? 1));
        landing.z = 0;
        return true;
    }

    private static void CollectNearbyCandidates(GameObject card)
    {
        if (!TryGetPile(card, out var kind, out var group)) return;
        if (group == null)
        {
            _nearby.Add((card, kind, card.transform.position, 1));
            return;
        }

        // A long pile can be approached from either end.
        foreach (var member in group.Cards)
            _nearby.Add((card, kind, member.transform.position, group.Cards.Count));
    }

    // Resolve one closest pair at a time. A drop only considers the pile being placed.
    internal static bool TryStackNearby(List<GameObject> cards, GameObject placed = null)
    {
        if (cards == null || cards.Count < 2 || !GameplayAccess.CanInteract ||
            TurnBattleManager.IsBattleRunning || FinalBattleController.FreezesVillage)
            return false;

        if (placed && _groups.TryGetValue(placed, out var held)) placed = held.Cards[0];
        foreach (var card in cards) CollectNearbyCandidates(card);

        float closest = SameKindReach * SameKindReach;
        GameObject source = null, target = null;
        for (int i = 0; i < _nearby.Count; i++)
        {
            var a = _nearby[i];
            for (int j = i + 1; j < _nearby.Count; j++)
            {
                var b = _nearby[j];
                if (a.kind != b.kind || a.anchor == b.anchor) continue;
                if (placed && a.anchor != placed && b.anchor != placed) continue;

                var delta = a.position - b.position;
                delta.x /= CardSpawner.CardWidth;
                delta.y /= CardSpawner.CardHeight;
                if (delta.sqrMagnitude > closest) continue;
                closest = delta.sqrMagnitude;
                bool moveA = placed ? placed == a.anchor : a.count < b.count;
                source = moveA ? a.anchor : b.anchor;
                target = moveA ? b.anchor : a.anchor;
            }
        }
        _nearby.Clear();
        if (!target) return false;
        Merge(source, target);
        return true;
    }

    public static bool TryMergeWithMatchingCard(GameObject draggedCard, bool manualDrop = true)
    {
        if (draggedCard == null ||
            CardWorkService.IsLocked(draggedCard))
        {
            return false;
        }

        // Direct overlap takes priority over attracting another copy from nearby.
        GameObject bestTarget = FindDropTarget(draggedCard, true);
        if (bestTarget && CardWorkService.IsLocked(bestTarget))
        {
            // Only a deliberate overlap may extend a job. Nearby idle cards stay available.
            if (_groups.TryGetValue(bestTarget, out var work) && work.IsWork)
            {
                var incoming = GetCards(draggedCard);
                if (TryGetPile(incoming[0], out var kind, out _) &&
                    WorkExecution.Instance.TryAppendHarvest(bestTarget, kind, incoming))
                    return true;
            }
            bestTarget = FindDropTarget(draggedCard, false);
        }
        if (bestTarget == null)
        {
            // Releasing a previously assembled pile also reopens a dismissed choice.
            if (manualDrop && _groups.TryGetValue(draggedCard, out var pile) && !pile.IsWork &&
                pile.Cards.Exists(c => c.GetComponent<CardIdentity>()?.cardId == CardId.Player))
            {
                var craft = Object.FindObjectOfType<CraftManager>();
                if (craft && craft.TryStartWorkFromStack(new List<GameObject>(pile.Cards))) return true;
            }
            return TryStackNearby(DataController.instance.gameData.Card, draggedCard);
        }

        List<GameObject> mergedCards = Merge(draggedCard, bestTarget);
        CraftManager craftManager = Object.FindObjectOfType<CraftManager>();
        if (craftManager != null)
            craftManager.TryStartWorkFromStack(mergedCards, manualDrop);

        return true;
    }

    internal static bool IsSamePile(List<GameObject> cards)
    {
        if (cards.Count == 0 || !_groups.TryGetValue(cards[0], out var group) ||
            group.IsWork || group.Cards.Count != cards.Count) return false;
        for (int i = 0; i < cards.Count; i++)
            if (cards[i] != group.Cards[i]) return false;
        return true;
    }

    internal static GameObject FindDropTarget(GameObject draggedCard, bool includeLocked)
    {
        List<GameObject> draggedGroup = GetCards(draggedCard);
        GameObject bestTarget = null;
        float bestDistance = float.MaxValue;
        var gameData = DataController.instance != null
            ? DataController.instance.gameData
            : null;

        if (gameData == null || gameData.Card == null)
            return null;

        for (int i = 0; i < gameData.Card.Count; i++)
        {
            GameObject candidate = gameData.Card[i];
            if (candidate == null ||
                !candidate.activeInHierarchy ||
                draggedGroup.Contains(candidate) ||
                CardOutputFlight.IsFlying(candidate) ||
                (!includeLocked && CardWorkService.IsLocked(candidate)))
            {
                continue;
            }

            float distance = Vector2.Distance(
                draggedCard.transform.position,
                candidate.transform.position);

            if (distance <= MergeDistance && distance < bestDistance)
            {
                bestDistance = distance;
                bestTarget = candidate;
            }
        }

        return bestTarget;
    }

    public static void Detach(GameObject card)
    {
        if (card == null || !_groups.TryGetValue(card, out StackGroup group))
            return;

        RemoveMember(card, group);
        GameSaveController.RequestSave();
    }

    private static void RemoveMember(GameObject card, StackGroup group)
    {
        group.Cards.Remove(card);
        _groups.Remove(card);
        CardView.SetStackCount(card, 0);
        RefreshRemainder(group);
    }

    private static void RefreshRemainder(StackGroup group)
    {
        if (group.Cards.Count == 1)
        {
            var single = group.Cards[0];
            _groups.Remove(single);
            CardView.SetStackCount(single, 0);
        }
        else if (group.Cards.Count > 1)
            Arrange(group);
    }

    public static List<GameObject> SplitForDrag(GameObject card, int count)
    {
        Cleanup();

        if (card == null)
            return new List<GameObject>();

        if (!_groups.TryGetValue(card, out StackGroup group))
            return new List<GameObject> { card };

        if (CardWorkService.IsAnyLocked(group.Cards))
            return new List<GameObject>();

        int startIndex = group.Cards.IndexOf(card);
        if (startIndex < 0)
            startIndex = 0;

        int availableCount = group.Cards.Count - startIndex;
        int splitCount = Mathf.Clamp(count, 1, availableCount);
        if (splitCount >= group.Cards.Count)
            return new List<GameObject>(group.Cards);

        List<GameObject> splitCards = group.Cards.GetRange(startIndex, splitCount);
        GameSaveController.RequestSave();
        for (int i = 0; i < splitCards.Count; i++)
        {
            GameObject splitCard = splitCards[i];
            group.Cards.Remove(splitCard);
            _groups.Remove(splitCard);
            CardView.SetStackCount(splitCard, 0);
        }

        RefreshRemainder(group);

        if (splitCards.Count > 1)
        {
            var splitGroup = new StackGroup();
            AddUniqueActiveCards(splitGroup.Cards, splitCards);

            for (int i = 0; i < splitGroup.Cards.Count; i++)
                _groups[splitGroup.Cards[i]] = splitGroup;

            Arrange(splitGroup);
            return new List<GameObject>(splitGroup.Cards);
        }

        return splitCards;
    }

    public static void Remove(GameObject card)
    {
        Detach(card);
    }

    public static void CreateWorkStack(
        GameObject anchor,
        IList<GameObject> cards)
    {
        if (anchor == null || cards == null)
            return;

        var group = new StackGroup { IsWork = true };
        group.Cards.Add(anchor);

        for (int i = 0; i < cards.Count; i++)
        {
            GameObject card = cards[i];
            if (card == null || group.Cards.Contains(card))
                continue;

            Detach(card);
            group.Cards.Add(card);
        }

        if (group.Cards.Count < 2)
            return;

        for (int i = 0; i < group.Cards.Count; i++)
            _groups[group.Cards[i]] = group;

        Arrange(group);
        KeepStackInView(group, Camera.main);
    }

    internal static void AppendWorkCards(GameObject anchor, List<GameObject> incoming)
    {
        var group = _groups[anchor];
        foreach (var card in incoming)
        {
            group.Cards.Add(card);
            _groups[card] = group;
        }
        Arrange(group);
        KeepStackInView(group, Camera.main);
    }

    private static List<GameObject> Merge(GameObject sourceCard, GameObject targetCard)
    {
        List<GameObject> sourceCards = GetCards(sourceCard);
        List<GameObject> targetCards = GetCards(targetCard);
        var merged = new StackGroup();

        AddUniqueActiveCards(merged.Cards, targetCards);
        AddUniqueActiveCards(merged.Cards, sourceCards);

        if (merged.Cards.Count < 2)
            return merged.Cards;

        for (int i = 0; i < merged.Cards.Count; i++)
            _groups[merged.Cards[i]] = merged;

        Arrange(merged);
        KeepStackInView(merged, Camera.main);
        GameSaveController.RequestSave();
        return new List<GameObject>(merged.Cards);
    }

    private static void Arrange(StackGroup group)
    {
        if (group == null || group.Cards.Count == 0)
            return;

        GameObject anchor = group.Cards[0];
        if (anchor == null)
            return;

        Vector3 anchorPosition = anchor.transform.position;
        // The first resident stays at the front. Reveal only the tops of the cards behind it.
        int frontIndex = group.IsWork ? 0 : group.Cards.Count - 1;
        var step = new Vector3(0f, StackOffsetY, StackOffsetZ) * (group.IsWork ? -1f : 1f);
        for (int i = 0; i < group.Cards.Count; i++)
        {
            GameObject card = group.Cards[i];
            if (card) card.transform.position = anchorPosition + step * i;
        }

        for (int i = 0; i < group.Cards.Count; i++)
            CardView.SetStackCount(group.Cards[i], i == frontIndex ? group.Cards.Count : 0);
    }

    private static void AddUniqueActiveCards(
        List<GameObject> destination,
        List<GameObject> source)
    {
        for (int i = 0; i < source.Count; i++)
        {
            GameObject card = source[i];
            if (card != null && card.activeInHierarchy && !destination.Contains(card))
                destination.Add(card);
        }
    }

    private static void Cleanup()
    {
        var invalidCards = new List<GameObject>();
        foreach (KeyValuePair<GameObject, StackGroup> pair in _groups)
        {
            if (pair.Key == null || !pair.Key.activeInHierarchy)
                invalidCards.Add(pair.Key);
        }

        foreach (var card in invalidCards)
            if (_groups.TryGetValue(card, out var group)) RemoveMember(card, group);
    }
}

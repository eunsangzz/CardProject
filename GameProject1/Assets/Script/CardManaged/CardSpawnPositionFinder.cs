using System.Collections.Generic;
using UnityEngine;

public static class CardSpawnPositionFinder
{
    private const float GridStep = 1.15f;
    private const int RandomAttempts = 80;

    private static readonly Vector2[] OutputOffsets =
    {
        new(2.4f, 0), new(-2.4f, 0), new(0, -2.2f), new(0, 2.2f),
        new(1.75f, -2.1f), new(-1.75f, -2.1f), new(1.75f, 2.1f), new(-1.75f, 2.1f)
    };

    public static Vector3 FindWorkOutputPosition(List<GameObject> cards, CardId kind, Vector3 origin)
    {
        var camera = Camera.main;
        origin.z = 0;
        const float reach = 2.9f;
        float nearest = reach * reach;
        Vector3? pile = null;
        foreach (var card in cards)
        {
            if (!CardStackService.TryGetOutputLanding(card, kind, out var next)) continue;
            next = CardStackService.ClampToView(next, camera);
            float distance = (next - origin).sqrMagnitude;
            if (distance > nearest || OverlapsCard(next, origin)) continue;
            nearest = distance;
            pile = next;
        }
        if (pile.HasValue) return pile.Value;

        // Prefer an open side of the job. On crowded boards choose the least obstructed local spot.
        var best = origin;
        float clearance = -1;
        foreach (var offset in OutputOffsets)
        {
            var point = origin + (Vector3)offset;
            if (camera && camera.orthographic)
                point.y = Mathf.Min(point.y, camera.transform.position.y + camera.orthographicSize * .84f - CardSpawner.CardHeight / 2);
            point = CardStackService.ClampToView(point, camera);
            if (OverlapsCard(point, origin)) continue;
            if (IsAvailable(point, cards)) return point;
            float distance = GetNearestCardDistance(point, cards);
            if (distance <= clearance) continue;
            clearance = distance;
            best = point;
        }
        return best;
    }

    public static Vector3 FindAvailablePosition(IReadOnlyList<GameObject> cards)
    {
        float scale = GameManager.Instance ? GameManager.Instance.BoardScale : 1f;
        float minX = -5f * scale;
        if (MerchantStall.Instance) minX = Mathf.Max(minX, MerchantStall.Instance.LeftEdge);
        var area = Rect.MinMaxRect(minX, -4f * scale, 5f * scale, 2f * scale);
        for (int i = 0; i < RandomAttempts; i++)
        {
            Vector3 candidate = CreateRandomPosition(area);
            if (IsAvailable(candidate, cards))
                return candidate;
        }

        return FindBestGridPosition(cards, area);
    }

    private static Vector3 CreateRandomPosition(Rect area)
    {
        return new Vector3(
            Random.Range(area.xMin, area.xMax),
            Random.Range(area.yMin, area.yMax),
            0f);
    }

    private static bool OverlapsCard(Vector3 point, Vector3 position) =>
        Mathf.Abs(point.x - position.x) < CardSpawner.CardWidth &&
        Mathf.Abs(point.y - position.y) < CardSpawner.CardHeight;

    private static bool IsAvailable(Vector3 candidate, IReadOnlyList<GameObject> cards)
    {
        if (cards == null) return true;

        for (int i = 0; i < cards.Count; i++)
        {
            GameObject card = cards[i];
            if (card == null || !card.activeInHierarchy) continue;

            if (OverlapsCard(candidate, card.transform.position)) return false;
        }

        return true;
    }

    private static Vector3 FindBestGridPosition(IReadOnlyList<GameObject> cards, Rect area)
    {
        Vector3 bestPosition = CreateRandomPosition(area);
        float bestDistance = -1f;
        float offsetX = Random.Range(0f, GridStep);
        float offsetY = Random.Range(0f, GridStep);

        for (float y = area.yMin + offsetY; y <= area.yMax; y += GridStep)
        {
            for (float x = area.xMin + offsetX; x <= area.xMax; x += GridStep)
            {
                Vector3 candidate = new Vector3(x, y, 0f);
                float distance = GetNearestCardDistance(candidate, cards);

                if (distance > bestDistance)
                {
                    bestDistance = distance;
                    bestPosition = candidate;
                }
            }
        }

        return bestPosition;
    }

    private static float GetNearestCardDistance(
        Vector3 candidate,
        IReadOnlyList<GameObject> cards)
    {
        if (cards == null || cards.Count == 0)
            return float.MaxValue;

        float nearestDistance = float.MaxValue;

        for (int i = 0; i < cards.Count; i++)
        {
            GameObject card = cards[i];
            if (card == null || !card.activeInHierarchy) continue;

            float distance = Vector2.SqrMagnitude(
                (Vector2)(candidate - card.transform.position));
            nearestDistance = Mathf.Min(nearestDistance, distance);
        }

        return nearestDistance;
    }
}

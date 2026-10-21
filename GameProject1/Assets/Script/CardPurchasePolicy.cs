using UnityEngine;

public interface IGuidedPurchasePolicy
{
    bool TryPeek(out CardId card);
    void Commit(CardId card);
}

public static class CardPurchasePolicy
{
    public static IGuidedPurchasePolicy Guidance { get; set; }
    public const int Price = 3;

    public static CardId Select(GameData data)
    {
        if (Guidance != null && Guidance.TryPeek(out CardId guided)) return guided;
        // Preserve the existing common scene's normal shop pools and weighting.
        CardId[] pool = { CardId.Wood, CardId.Stone, CardId.Tree, CardId.Rock,
            CardId.BananaTree, CardId.Banana, CardId.BananaTree, CardId.Banana, CardId.Iron, CardId.Gold };
        if (data.storeUpgrade > 0)
        {
            int index = GameplayRandom.Range(2, 10);
            return pool[index == 6 ? 4 : index];
        }
        if (data.PlayerCount == 1)
            return GameplayRandom.Range(0, 10) > 7 ? CardId.Player : pool[GameplayRandom.Range(0, 5)];
        return GameplayRandom.Range(0, 8) > 6 ? CardId.BananaTree : pool[GameplayRandom.Range(0, 4)];
    }
}

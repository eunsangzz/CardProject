public interface IGuidedPurchasePolicy
{
    bool TryPeek(out CardId card);
    void Commit(CardId card);
}

public static class CardPurchasePolicy
{
    public static IGuidedPurchasePolicy Guidance { get; set; }
    public static int Price => CardPackCatalog.Find(CardId.ForestPack).Price;
    public const int MaxTier = 2;
    public static int UpgradeCost(int tier) => tier == 0 ? 20 : tier == 1 ? 50 : 0;
}

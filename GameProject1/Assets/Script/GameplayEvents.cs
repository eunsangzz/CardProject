using System;

public readonly struct TradeResult
{
    public CardId Card { get; }
    public int GoldChange { get; }
    public TradeResult(CardId card, int goldChange) { Card = card; GoldChange = goldChange; }
}

public readonly struct PackResult
{
    public CardPack Pack { get; }
    public System.Collections.Generic.IReadOnlyList<CardId> Cards { get; }
    public PackResult(CardPack pack, CardId[] cards) { Pack = pack; Cards = cards; }
}

public readonly struct WorkResult
{
    public string ActionId { get; }
    public CardId[] Outputs { get; }
    public WorkResult(string actionId, CardId[] outputs)
    {
        ActionId = actionId;
        Outputs = outputs ?? Array.Empty<CardId>();
    }
}

public readonly struct BattleResult
{
    public bool Won { get; }
    public int ResidentsAlive { get; }
    public int EnemiesAlive { get; }
    public BattleResult(bool won, int residents, int enemies)
    { Won = won; ResidentsAlive = residents; EnemiesAlive = enemies; }
}

public readonly struct FeedingResult
{
    public int ResidentsBefore { get; }
    public int FoodConsumed { get; }
    public int FoodRemaining { get; }
    public FeedingResult(int residents, int consumed, int remaining)
    { ResidentsBefore = residents; FoodConsumed = consumed; FoodRemaining = remaining; }
}

public static class GameplayEvents
{
    public static int SessionVersion { get; private set; }
    public static void BeginSession() => SessionVersion++;
    public static event Action<TradeResult> Purchased;
    public static event Action<PackResult> PackOpened;
    public static event Action<TradeResult> Sold;
    public static event Action<WorkResult> WorkCompleted;
    public static event Action<BattleResult> BattleFinished;
    public static event Action<FeedingResult> FeedingCompleted;
    public static event Action<int> EnemiesSpawned;
    public static event Action SessionReset;
    public static void RaisePurchased(TradeResult result) => Publish(Purchased, result);
    public static void RaisePackOpened(PackResult result) => Publish(PackOpened, result);
    public static void RaiseSold(TradeResult result) => Publish(Sold, result);
    public static void RaiseWorkCompleted(WorkResult result) => Publish(WorkCompleted, result);
    public static void RaiseBattleFinished(BattleResult result) => Publish(BattleFinished, result);
    public static void RaiseFeedingCompleted(FeedingResult result) => Publish(FeedingCompleted, result);
    public static void RaiseEnemiesSpawned(int count) => Publish(EnemiesSpawned, count);
    public static void RaiseSessionReset() => SessionReset?.Invoke();

    private static void Publish<T>(Action<T> handlers, T result)
    {
        GameSaveController.RequestSave();
        if (handlers == null) return;
        int version = SessionVersion;
        foreach (Action<T> handler in handlers.GetInvocationList())
        {
            if (version != SessionVersion) break;
            handler(result);
        }
    }
}

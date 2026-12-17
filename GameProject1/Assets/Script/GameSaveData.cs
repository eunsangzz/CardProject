using System;
using System.Collections.Generic;

// Save DTOs deliberately contain no Transform, Unity object or position fields.
[Serializable] public sealed class GameSaveData
{
    public int version = 1;
    public string runId;
    public string campaignId;
    public SavedEnding ending;
    public long savedUtcTicks;
    public bool defeated;
    public SavedEconomy economy;
    public double elapsedSeconds;
    public float speed = 1;
    public uint randomState;
    public List<SavedCard> cards = new List<SavedCard>();
    public List<SavedEnemy> enemies = new List<SavedEnemy>();
    public List<SavedStack> stacks = new List<SavedStack>();
    public List<SavedWork> works = new List<SavedWork>();
    public SavedDay day = new SavedDay();
    public SavedBattle battle = new SavedBattle();
    public bool hasTutorial;
    public SavedTutorial tutorial;
}
[Serializable] public sealed class SavedEconomy
{
    public int gold, Day, Stage, CardLimit, storeUpgrade, Boss1Hp, Boss2Hp;
    public int warehouseBonus;
    public MerchantRequestStage merchantRequest;
    public bool BossStage, FirstNightEnemySpawned;
    public static SavedEconomy Capture(GameData data) => new SavedEconomy
    {
        warehouseBonus = data.WarehouseBonus, gold = data.gold, Day = data.Day, Stage = data.Stage, CardLimit = data.CardLimit,
        merchantRequest = data.merchantRequest, storeUpgrade = data.storeUpgrade, Boss1Hp = data.Boss1Hp, Boss2Hp = data.Boss2Hp,
        BossStage = data.BossStage, FirstNightEnemySpawned = data.FirstNightEnemySpawned
    };
    public GameData ToRuntime() => new GameData
    {
        WarehouseBonus = warehouseBonus, gold = gold, Day = Day, Stage = Stage, CardLimit = CardLimit,
        merchantRequest = merchantRequest, storeUpgrade = storeUpgrade,
        Boss1Hp = Boss1Hp, Boss2Hp = Boss2Hp, BossStage = BossStage,
        FirstNightEnemySpawned = FirstNightEnemySpawned
    };
}
[Serializable] public sealed class SavedCard
{
    public string id;
    public CardId kind;
    public CardCombatData combat;
}
[Serializable] public sealed class SavedEnemy
{
    public string id, kind;
    public int attack, maximumHealth, health, attacksMade;
}
[Serializable] public sealed class SavedStack { public List<string> cards = new List<string>(); }
[Serializable] public sealed class SavedWork
{
    public string id, action, target;
    public List<string> residents = new List<string>();
    public List<string> materials = new List<string>();
    public List<string> queuedTargets = new List<string>();
    public List<CardId> outputs = new List<CardId>();
    public int produced;
    public float remaining, duration, interval;
    public bool canCancel, consumeTarget;
    public ArmorType armor;
}
[Serializable] public sealed class SavedDay
{
    public GamePhase phase;
    public float remaining;
    public bool manualSale;
    public int step, residents, consumed, deaths;
}
[Serializable] public sealed class SavedBattle
{
    public bool running, enemyTurn, hit;
    public List<string> residents = new List<string>();
    public List<string> enemies = new List<string>();
    public int index, stage, damage;
    public string attacker, target;
    public float remaining;
}
[Serializable] public sealed class SavedTutorial
{
    public int version, purchaseIndex;
    public bool running, forced, nightShown, enemyShown, saleShown, completedMessage;
    public string settlement;
    public TutorialHistory history = new TutorialHistory();
    public bool hasNotice;
    public SavedNotice notice;
    public List<SavedNotice> queued = new List<SavedNotice>();
}
[Serializable] public sealed class SavedNotice
{
    public string Title, Body;
    public TutorialTarget Target;
    public bool Pauses;
}
[Serializable] public sealed class TutorialHistory
{
    public List<CardId> purchases = new List<CardId>(), sales = new List<CardId>();
    public List<TutorialWorkHistory> work = new List<TutorialWorkHistory>();
    public bool welcomed, materialsReady, survivedNight, wonBattle;
}
[Serializable] public sealed class TutorialWorkHistory
{
    public string action;
    public List<CardId> outputs = new List<CardId>();
}

// Presentation/placement uses UnityEngine.Random; game decisions use this saved stream.
public static class GameplayRandom
{
    public static uint State = 2463534242;
    public static uint Next()
    {
        uint x = State == 0 ? 2463534242 : State;
        x ^= x << 13; x ^= x >> 17; x ^= x << 5;
        State = x;
        return x;
    }
    public static float Value => (Next() >> 8) / 16777216f;
    public static int Range(int min, int max) => min + (int)(Value * (max - min));
}

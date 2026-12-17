using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;
using UnityEngine;

public class GameSaveStoreTests
{
    private string _directory;
    private GameSaveStore _store;
    [SetUp] public void SetUp()
    {
        _directory = Path.Combine(Path.GetTempPath(), "CardSaveTests-" + Guid.NewGuid().ToString("N"));
        _store = new GameSaveStore(Path.Combine(_directory, "progress.json"));
    }
    [TearDown] public void TearDown() { if (Directory.Exists(_directory)) Directory.Delete(_directory, true); }
    private static GameSaveData Sample() => new GameSaveData
    {
        runId = "run-1", savedUtcTicks = DateTime.UtcNow.Ticks,
        economy = new SavedEconomy { gold = 7, Day = 2, CardLimit = 15 }, elapsedSeconds = 43.25,
        randomState = uint.MaxValue, day = new SavedDay { remaining = 76.5f },
        cards = { new SavedCard { id = "wood-1", kind = CardId.Wood } },
        stacks = { new SavedStack { cards = { "wood-1" } } }
    };
    [Test] public void RoundTripContainsNoPositionOrUnityObjectAndKeepsUnsignedRandomState()
    {
        var data = Sample(); _store.Write(data);
        Assert.IsTrue(_store.TryRead(out var loaded, out var message), message);
        Assert.AreEqual(7, loaded.economy.gold); Assert.AreEqual(43.25, loaded.elapsedSeconds);
        Assert.AreEqual(uint.MaxValue, loaded.randomState);
        Assert.AreEqual("wood-1", loaded.stacks[0].cards[0]);
        string json = File.ReadAllText(_store.Path);
        StringAssert.DoesNotContain("position", json); StringAssert.DoesNotContain("instanceID", json);
        StringAssert.DoesNotContain("Woker", json); StringAssert.DoesNotContain("QusetNum", json);
        Assert.IsFalse(loaded.hasTutorial);
    }
    [Test] public void MerchantRequestDefaultsToLockedAndRoundTripsEachStage()
    {
        var old = JsonUtility.FromJson<SavedEconomy>("{\"gold\":7}");
        Assert.AreEqual(MerchantRequestStage.Locked, old.ToRuntime().merchantRequest);
        var data = Sample();
        foreach (MerchantRequestStage stage in Enum.GetValues(typeof(MerchantRequestStage)))
        {
            data.economy.merchantRequest = stage;
            _store.Write(data);
            Assert.IsTrue(_store.TryRead(out var loaded, out var message), message);
            Assert.AreEqual(stage, loaded.economy.ToRuntime().merchantRequest);
        }
        data.economy.merchantRequest = (MerchantRequestStage)99;
        Assert.Throws<InvalidDataException>(() => _store.Write(data));
    }
    [Test] public void CorruptPrimaryUsesLastValidBackup()
    {
        var data = Sample(); _store.Write(data); data.economy.gold = 12; _store.Write(data);
        File.WriteAllText(_store.Path, "truncated");
        Assert.IsTrue(_store.TryRead(out var loaded, out var message), message);
        Assert.AreEqual(7, loaded.economy.gold); StringAssert.Contains("백업", message);
    }
    [Test] public void CorruptBothFilesFailsWithoutOverwritingEither()
    {
        _store.Write(Sample()); File.WriteAllText(_store.Path, "bad"); File.WriteAllText(_store.Path + ".bak", "bad backup");
        Assert.IsFalse(_store.TryRead(out _, out _)); Assert.AreEqual("bad", File.ReadAllText(_store.Path));
        Assert.AreEqual("bad backup", File.ReadAllText(_store.Path + ".bak"));
    }
    [Serializable] private class Envelope { public string payload, checksum; }
    [Test] public void FutureVersionDoesNotSilentlyLoadOlderBackup()
    {
        var data = Sample(); _store.Write(data); _store.Write(data); data.version = 99;
        string payload = JsonUtility.ToJson(data);
        using (var sha = SHA256.Create()) File.WriteAllText(_store.Path, JsonUtility.ToJson(new Envelope
            { payload = payload, checksum = Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(payload))) }));
        Assert.IsFalse(_store.TryRead(out _, out string message)); StringAssert.Contains("버전", message);
    }
    [Test] public void FailedWriteKeepsPreviousSaveReadable()
    {
        var data = Sample(); _store.Write(data); Directory.CreateDirectory(_store.Path + ".tmp");
        data.economy.gold = 99;
        Assert.Catch(() => _store.Write(data));
        Assert.IsTrue(_store.TryRead(out var loaded, out _)); Assert.AreEqual(7, loaded.economy.gold);
    }
    [Test] public void DefeatCannotBeReversedByFallingBackToPreDefeatBackup()
    {
        var data = Sample(); _store.Write(data);
        data.defeated = true; data.day.phase = GamePhase.GameOver; _store.Write(data);
        File.WriteAllText(_store.Path, "corrupt terminal snapshot");
        Assert.IsFalse(_store.TryRead(out _, out string message)); StringAssert.Contains("종료된", message);
        data.runId = "new-run"; data.defeated = false; data.day.phase = GamePhase.Daytime; _store.Write(data);
        Assert.IsTrue(_store.TryRead(out _, out _));
    }
    [Test] public void MissingDuplicateOrDanglingStackIdsAreRejected()
    {
        var data = Sample(); data.stacks.Clear(); Assert.Throws<InvalidDataException>(() => GameSaveStore.Validate(data));
        data = Sample(); data.stacks[0].cards.Add("wood-1"); Assert.Throws<InvalidDataException>(() => GameSaveStore.Validate(data));
        data = Sample(); data.stacks[0].cards.Add("missing"); Assert.Throws<InvalidDataException>(() => GameSaveStore.Validate(data));
    }
    [Test] public void UnsupportedWorkAndNonFiniteTimersAreRejected()
    {
        var data = Sample(); data.day.remaining = float.NaN;
        Assert.Throws<InvalidDataException>(() => GameSaveStore.Validate(data));
        var work = new SavedWork { action = "unknown", outputs = { CardId.Wood } };
        Assert.Throws<InvalidDataException>(() => WorkExecution.ValidateDefinition(work));
    }
    [Test] public void TutorialRoundTripPreservesHistoryAndOptionalNotice()
    {
        var progress = new TutorialProgress(); progress.ConfirmWelcome();
        progress.RecordPurchase(new TradeResult(CardId.Tree, -3));
        progress.RecordWork(new WorkResult("TreeToWoodCommand", new[] { CardId.Wood }), new GameData());
        var data = Sample(); data.hasTutorial = true; data.tutorial = new SavedTutorial
            { version = 1, running = true, purchaseIndex = 1, history = progress.CaptureState(), enemyShown = true };
        _store.Write(data); Assert.IsTrue(_store.TryRead(out var copy, out _));
        Assert.IsFalse(copy.tutorial.hasNotice); Assert.IsTrue(copy.tutorial.enemyShown);
        var restored = new TutorialProgress(); restored.RestoreState(copy.tutorial.history);
        Assert.AreEqual(JsonUtility.ToJson(progress.CaptureState()), JsonUtility.ToJson(restored.CaptureState()));
    }
    [Test] public void RestoredRandomStreamIgnoresPlacementRandomness()
    {
        uint previous = GameplayRandom.State;
        try
        {
            GameplayRandom.State = 12345;
            var expected = Enumerable.Range(0, 12).Select(_ => GameplayRandom.Next()).ToArray();
            GameplayRandom.State = 12345;
            for (int i = 0; i < expected.Length; i++)
            { _ = UnityEngine.Random.value; Assert.AreEqual(expected[i], GameplayRandom.Next()); }
        }
        finally { GameplayRandom.State = previous; }
    }
}

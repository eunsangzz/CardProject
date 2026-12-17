using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class DayNightSystemTests
{
    private GameData _data;
    private DataController _dataController;
    private GameManager _game;
    private DayNightManager _dayNight;
    private GameObject _host;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        // Unity replays setup while restoring a test after the Play Mode domain reload.
        if (!Application.isPlaying)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
        }

        // Seed an isolated session before Awake so tests never read the player's save.
        var dataHost = new GameObject("Test data");
        dataHost.SetActive(false);
        _dataController = dataHost.AddComponent<DataController>();
        _dataController.GameDataFileName = "DayNightSystemTests.json";
        _data = new GameData();
        SetField(_dataController, "_gameData", _data);
        dataHost.SetActive(true);

        CreateManagers();
        yield return null;
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        if (Application.isPlaying)
        {
            if (_host != null) Object.Destroy(_host);
            // Destroy before leaving Play mode to avoid OnApplicationQuit saving test data.
            if (_dataController != null) Object.Destroy(_dataController.gameObject);
            CardPurchasePolicy.Guidance = null;
            GameTimeController.ResetForNewGame();
            yield return null;
            yield return new ExitPlayMode();
        }
    }

    [UnityTest]
    public IEnumerator GuideCleanupToleratesChildDestructionDuringSceneUnload()
    {
        var view = TutorialView.Create();
        view.Show("Guide", "Body", "0/10", true, true);
        view.SetHighlights(new[] { _host.transform });
        foreach (Transform child in view.transform) Object.Destroy(child.gameObject);
        yield return null;
        Assert.DoesNotThrow(view.HideGuide);
        Object.Destroy(view.gameObject);
    }

    [UnityTest]
    public IEnumerator NightTutorialPausesFoodAndDayUntilDismissed()
    {
        PrepareFood(2, 2);
        _dayNight.OnNightStarted += () => GameTimeController.SetModalPaused(true);
        _dayNight.StartNight();

        yield return Frames(4);
        Assert.AreEqual(2, _data.BananaCard);
        Assert.AreEqual(2, _data.PlayerCount);
        Assert.AreEqual(0, _data.Day);
        Assert.IsTrue(_dayNight.IsNightRoutineRunning);

        GameTimeController.SetModalPaused(false);
        yield return Frames(40);
        Assert.AreEqual(0, _data.BananaCard);
        Assert.AreEqual(2, _data.PlayerCount);
        Assert.AreEqual(1, _data.Day);
        Assert.IsFalse(_dayNight.IsNightRoutineRunning);
    }

    [UnityTest]
    public IEnumerator PlayerPauseStopsFeedingBetweenResidents()
    {
        PrepareFood(3, 3);
        System.Action pauseAfterFirstFood = null;
        pauseAfterFirstFood = () =>
        {
            if (_data.BananaCard != 2) return;
            GameEvents.OnInventoryChanged -= pauseAfterFirstFood;
            Invoke(Object.FindObjectOfType<GameTimeController>(), "TogglePause");
        };
        GameEvents.OnInventoryChanged += pauseAfterFirstFood;
        try
        {
            _dayNight.StartNight();
            yield return Frames(6);
            Assert.IsTrue(GameTimeController.IsPlayerPaused);
            Assert.AreEqual(2, _data.BananaCard);
            Assert.AreEqual(0, _data.Day);

            Invoke(Object.FindObjectOfType<GameTimeController>(), "TogglePause");
            yield return Frames(40);
            Assert.AreEqual(0, _data.BananaCard);
            Assert.AreEqual(1, _data.Day);
        }
        finally
        {
            GameEvents.OnInventoryChanged -= pauseAfterFirstFood;
        }
    }

    [UnityTest]
    public IEnumerator PauseDuringStarvationStopsFurtherDeaths()
    {
        PrepareFood(3, 0);
        for (int i = 0; i < 3; i++)
            _data.Card.Add(new GameObject("Player"));
        System.Action pauseAfterFirstDeath = null;
        pauseAfterFirstDeath = () =>
        {
            if (_data.PlayerCount != 2) return;
            GameEvents.OnInventoryChanged -= pauseAfterFirstDeath;
            GameTimeController.SetModalPaused(true);
        };
        GameEvents.OnInventoryChanged += pauseAfterFirstDeath;
        try
        {
            _dayNight.StartNight();
            yield return Frames(6);
            Assert.AreEqual(2, _data.PlayerCount);
            Assert.IsTrue(_dayNight.IsNightRoutineRunning);
            GameTimeController.SetModalPaused(false);
            yield return Frames(40);
            Assert.AreEqual(0, _data.PlayerCount);
            Assert.AreEqual(0, _data.Day);
            Assert.IsFalse(_dayNight.IsNightRoutineRunning);
        }
        finally
        {
            GameEvents.OnInventoryChanged -= pauseAfterFirstDeath;
        }
    }

    [UnityTest]
    public IEnumerator MeetingSellLimitWhilePausedDoesNotStartFeeding()
    {
        PrepareFood(1, 1);
        _data.CardLimit = 0;
        _dayNight.StartNight();
        yield return Frames(3);
        GameTimeController.SetModalPaused(true);
        _data.CardLimit = 15;
        yield return Frames(4);
        Assert.IsTrue(_dayNight.IsSelling);
        Assert.AreEqual(1, _data.BananaCard);
        Assert.AreEqual(0, _data.Day);
        GameTimeController.SetModalPaused(false);
        yield return Frames(40);
        Assert.IsFalse(_dayNight.IsSelling);
        Assert.AreEqual(0, _data.BananaCard);
        Assert.AreEqual(1, _data.Day);
    }

    [UnityTest]
    public IEnumerator PauseAfterFeedingDefersDayAndEnemySpawn()
    {
        PrepareFood(1, 1);
        SetField(_dayNight, "firstEnemyDay", 1);
        _dayNight.OnAfterFeed += () => GameTimeController.SetModalPaused(true);
        _dayNight.StartNight();
        yield return Frames(30);
        Assert.AreEqual(0, _data.BananaCard);
        Assert.AreEqual(0, _data.Day);
        Assert.AreEqual(0, _data.EnemyCount);

        // Keep this test independent of enemy rendering/AI.
        SetField(_dayNight, "firstEnemyDay", 99);
        GameTimeController.SetModalPaused(false);
        yield return Frames(20);
        Assert.AreEqual(1, _data.Day);
    }

    [UnityTest]
    public IEnumerator NewGameCancelsSellingAndResetsTimeControls()
    {
        PrepareFood(1, 2);
        _data.CardLimit = 0;
        int finished = 0;
        _dayNight.OnNightFinished += () => finished++;
        _dayNight.StartNight();
        yield return Frames(3);
        Assert.IsTrue(_dayNight.IsSelling);
        Invoke(Object.FindObjectOfType<GameTimeController>(), "SelectSpeed", 5f);
        Invoke(Object.FindObjectOfType<GameTimeController>(), "TogglePause");
        GameTimeController.SetModalPaused(true);

        _game.resetForNewGame();
        Assert.IsFalse(_dayNight.IsNightRoutineRunning);
        Assert.AreEqual(GamePhase.Daytime, _dayNight.Phase);
        Assert.IsFalse(_dayNight.IsSelling);
        Assert.AreEqual(_dayNight.DayDuration, _dayNight.TimeLeft);
        Assert.IsFalse(GameTimeController.IsSimulationPaused);
        Assert.AreEqual(1f, Time.timeScale);

        yield return Frames(8);
        Assert.AreEqual(0, _data.Day, "The cancelled routine must not advance the new game.");
        Assert.AreEqual(1, _data.PlayerCount);
        Assert.AreEqual(0, finished);
    }

    [UnityTest]
    public IEnumerator SceneUnloadDiscardsManagersAndReentryStartsFresh()
    {
        PrepareFood(1, 2);
        _data.CardLimit = 0;
        _dayNight.StartNight();
        Scene oldScene = _host.scene;
        Scene nextScene = SceneManager.CreateScene("DayNight replacement");
        SceneManager.SetActiveScene(nextScene);
        yield return SceneManager.UnloadSceneAsync(oldScene);

        Assert.IsTrue(_host == null, "Scene managers must not survive in DontDestroyOnLoad.");
        Assert.IsTrue(DayNightManager.Instance == null);
        Assert.IsTrue(GameManager.Instance == null);

        CreateManagers();
        Assert.AreEqual(0, _data.Day);
        Assert.AreEqual(_dayNight.DayDuration, _dayNight.TimeLeft);
        Assert.IsFalse(_dayNight.IsNightRoutineRunning);
        Assert.AreEqual(_host.scene, nextScene);
        yield return Frames(4);
        Assert.AreEqual(0, _data.Day);
    }

    [UnityTest]
    public IEnumerator NightTransitionsOnceAndManualSaleDoesNotLeakIntoMorning()
    {
        PrepareFood(1, 1);
        var phases = new System.Collections.Generic.List<GamePhase>();
        _dayNight.OnPhaseChanged += phases.Add;
        Assert.IsTrue(_dayNight.TryToggleManualSale());
        _dayNight.StartNight();
        _dayNight.StartNight();
        yield return Frames(35);
        CollectionAssert.AreEqual(new[] { GamePhase.NightStarting, GamePhase.Feeding,
            GamePhase.StartingNextDay, GamePhase.Daytime }, phases);
        Assert.AreEqual(1, _data.Day);
        Assert.IsFalse(_dayNight.IsSelling);
    }

    [UnityTest]
    public IEnumerator ForcedSaleCannotBeToggledOff()
    {
        PrepareFood(1, 2);
        _data.CardLimit = 0;
        _dayNight.StartNight();
        yield return Frames(4);
        Assert.AreEqual(GamePhase.AwaitingSale, _dayNight.Phase);
        Assert.IsFalse(_dayNight.TryToggleManualSale());
        Assert.IsTrue(_dayNight.IsSelling);
    }

    [UnityTest]
    public IEnumerator DaytimeExtinctionLocksGameplayUntilNewGame()
    {
        int failures = 0;
        _dayNight.OnPhaseChanged += phase => { if (phase == GamePhase.GameOver) failures++; };
        _dayNight.TryToggleManualSale();
        var tutorialPause = GameTimeController.AcquirePause();
        _data.SetPlayer(0);
        _data.SetPlayer(0);
        tutorialPause.Dispose();
        GameTimeController.SetModalPaused(false);
        Invoke(Object.FindObjectOfType<GameTimeController>(), "SelectSpeed", 5f);
        Invoke(Object.FindObjectOfType<GameTimeController>(), "TogglePause");
        Assert.AreEqual(GamePhase.GameOver, _dayNight.Phase);
        Assert.AreEqual(1, failures);
        Assert.AreEqual(0f, Time.timeScale);
        Assert.IsFalse(GameplayAccess.CanInteract);
        Assert.IsFalse(_dayNight.IsSelling);
        Assert.IsFalse(_host.GetComponent<CardManager>().TryBuyCard());
        _dayNight.StartNight();
        yield return Frames(5);
        Assert.AreEqual(0, _data.Day);
        _game.resetForNewGame();
        Assert.AreEqual(GamePhase.Daytime, _dayNight.Phase);
        Assert.AreEqual(1f, Time.timeScale);
        Assert.IsTrue(GameplayAccess.CanInteract);
    }

    [UnityTest]
    public IEnumerator PauseOwnersAndOldHandlesCannotReleaseAnotherPause()
    {
        var first = GameTimeController.AcquirePause();
        var second = GameTimeController.AcquirePause();
        first.Dispose();
        Assert.AreEqual(0f, Time.timeScale);
        _game.resetForNewGame();
        var newPause = GameTimeController.AcquirePause();
        second.Dispose();
        Assert.AreEqual(0f, Time.timeScale);
        newPause.Dispose();
        Assert.AreEqual(1f, Time.timeScale);
        yield return null;
    }

    [UnityTest]
    public IEnumerator ResetInsidePhaseEventInvalidatesOldSettlement()
    {
        PrepareFood(1, 1);
        int nightsStarted = 0;
        int stalePhases = 0;
        _dayNight.OnNightStarted += () => nightsStarted++;
        _dayNight.OnPhaseChanged += phase =>
        {
            if (phase == GamePhase.NightStarting) _game.resetForNewGame();
        };
        _dayNight.OnPhaseChanged += phase =>
        {
            if (phase == GamePhase.NightStarting) stalePhases++;
        };
        _dayNight.StartNight();
        yield return Frames(20);
        Assert.AreEqual(0, nightsStarted);
        Assert.AreEqual(0, stalePhases);
        Assert.AreEqual(0, _data.Day);
        Assert.AreEqual(GamePhase.Daytime, _dayNight.Phase);
        Assert.AreEqual(1, _data.PlayerCount);
    }

    [UnityTest]
    public IEnumerator FailedPurchaseDoesNotConsumeGuidedResult()
    {
        var sequence = new GuidedPurchaseSequence(new[] { CardId.Tree, CardId.BananaTree });
        CardPurchasePolicy.Guidance = sequence;
        _data.SetGold(0);
        int results = 0;
        System.Action<TradeResult> handler = result => results++;
        GameplayEvents.Purchased += handler;
        try
        {
            Assert.IsFalse(_host.GetComponent<CardManager>().TryBuyCard());
            Assert.AreEqual(0, sequence.Index);
            Assert.AreEqual(0, results);
            Assert.AreEqual(0, _data.gold);
        }
        finally { GameplayEvents.Purchased -= handler; }
        yield return null;
    }

    [UnityTest]
    public IEnumerator SkippingGuideOnlyReleasesItsOwnPause()
    {
        var scenario = Object.Instantiate(Resources.Load<TutorialScenario>("Tutorial/FirstPlay"));
        scenario.Version = 987651;
        string key = TutorialPreferences.Key(scenario.Version);
        int previous = PlayerPrefs.GetInt(key, -1);
        PlayerPrefs.DeleteKey(key);
        var controller = _host.AddComponent<TutorialController>();
        SetField(controller, "scenario", scenario);
        System.IDisposable otherPause = null;
        try
        {
            yield return Frames(2);
            Assert.IsTrue(controller.IsRunning);
            Assert.AreEqual(TutorialStep.Welcome, controller.CurrentStep);
            otherPause = GameTimeController.AcquirePause();
            controller.Skip();
            Assert.IsFalse(controller.IsRunning);
            Assert.IsNull(CardPurchasePolicy.Guidance);
            Assert.AreEqual(0f, Time.timeScale);
            otherPause.Dispose();
            Assert.AreEqual(1f, Time.timeScale);
            Assert.IsFalse(TutorialPreferences.ShouldAutoStart(scenario.Version));
        }
        finally
        {
            otherPause?.Dispose();
            if (previous < 0) PlayerPrefs.DeleteKey(key); else PlayerPrefs.SetInt(key, previous);
            Object.Destroy(controller);
            Object.Destroy(scenario);
        }
    }

    [UnityTest]
    public IEnumerator GameOverDuringGuideCleansItWithoutCompletingProfile()
    {
        var scenario = Object.Instantiate(Resources.Load<TutorialScenario>("Tutorial/FirstPlay"));
        scenario.Version = 987652;
        string key = TutorialPreferences.Key(scenario.Version);
        int previous = PlayerPrefs.GetInt(key, -1);
        PlayerPrefs.DeleteKey(key);
        var controller = _host.AddComponent<TutorialController>();
        SetField(controller, "scenario", scenario);
        try
        {
            yield return Frames(2);
            Assert.IsTrue(controller.IsRunning);
            _data.SetPlayer(0);
            Assert.IsFalse(controller.IsRunning);
            Assert.IsNull(CardPurchasePolicy.Guidance);
            Assert.AreEqual(0f, Time.timeScale);
            Assert.IsTrue(TutorialPreferences.ShouldAutoStart(scenario.Version));
        }
        finally
        {
            if (previous < 0) PlayerPrefs.DeleteKey(key); else PlayerPrefs.SetInt(key, previous);
            Object.Destroy(controller);
            Object.Destroy(scenario);
        }
    }

    [UnityTest]
    public IEnumerator GuidedPurchasesAndRealWorkProduceTimberWithinStartingBudget()
    {
        // Lightweight card visuals, but the real factory, shop, work and recipe code.
        var cards = _host.GetComponent<CardManager>();
        var factory = _host.AddComponent<CardFactory>();
        var pool = _host.AddComponent<ObjectPool>();
        var spawner = _host.AddComponent<CardSpawner>();
        var prefabs = new System.Collections.Generic.Dictionary<int, GameObject>();
        foreach (CardId id in new[] { CardId.Tree, CardId.BananaTree, CardId.Rock,
            CardId.Wood, CardId.Stone, CardId.Banana, CardId.Timber, CardId.ForestPack, CardId.StrawBerry })
        {
            var prefab = new GameObject(id.ToString());
            prefab.transform.SetParent(_host.transform);
            prefab.SetActive(false);
            prefabs[(int)id] = prefab;
        }
        SetField(factory, "_map", prefabs);
        SetField(spawner, "factory", factory);
        SetField(spawner, "pool", pool);
        SetField(spawner, "cardParent", _host.transform);
        SetField(cards, "spawner", spawner);
        cards.BasicCardSet[0] = prefabs[(int)CardId.Wood];
        cards.BasicCardSet[1] = prefabs[(int)CardId.Stone];
        cards.BasicCardSet[5] = prefabs[(int)CardId.Banana];
        var craft = _host.AddComponent<CraftManager>();
        var resident = new GameObject("Player");
        resident.transform.SetParent(_host.transform);
        resident.AddComponent<CardIdentity>().InitializeNew(CardId.Player);
        _data.Card.Add(resident);

        var sequence = new GuidedPurchaseSequence(new[] {
            CardId.Tree, CardId.BananaTree, CardId.Tree, CardId.Rock });
        CardPurchasePolicy.Guidance = sequence;
        var purchases = new System.Collections.Generic.List<TradeResult>();
        var works = new System.Collections.Generic.List<WorkResult>();
        GameplayEvents.Purchased += purchases.Add;
        GameplayEvents.WorkCompleted += works.Add;
        Invoke(Object.FindObjectOfType<GameTimeController>(), "SelectSpeed", 5f);
        try
        {
            foreach (CardId id in new[] { CardId.Tree, CardId.BananaTree, CardId.Tree, CardId.Rock })
            {
                int goldBefore = _data.gold;
                Assert.IsTrue(cards.TryBuyCard());
                Assert.AreEqual(CardId.ForestPack, purchases[purchases.Count - 1].Card);
                Assert.IsTrue(cards.TryOpenPack(FindCard(CardId.ForestPack)));
                Assert.AreEqual(goldBefore - 3, _data.gold);
                Assert.AreEqual(-3, purchases[purchases.Count - 1].GoldChange);
                GameObject target = FindCard(id);
                Assert.IsNotNull(target);
                Assert.IsTrue(cards.TryStartCommandFromStack(new[] { resident, target }));
                Assert.AreEqual(0, _data.Woker);
                yield return WaitForWork();
                if (sequence.Index == 1)
                {
                    Assert.AreEqual(2, _data.WoodCard);
                    Assert.IsTrue(_dayNight.TryToggleManualSale());
                    Assert.IsTrue(cards.TrySellCard(FindCard(CardId.Wood)));
                    Assert.AreEqual(9, _data.gold);
                    Assert.IsTrue(_dayNight.TryToggleManualSale());
                }
            }
            Assert.AreEqual(4, sequence.Index);
            Assert.AreEqual(4, purchases.Count);
            Assert.AreEqual(4, works.Count);
            Assert.AreEqual(0, _data.gold);
            Assert.IsFalse(cards.TryBuyCard());
            Assert.AreEqual(4, sequence.Index);
            Assert.AreEqual(3, _data.WoodCard);
            Assert.AreEqual(2, _data.StoneCard);
            Assert.AreEqual(7, _data.BananaCard + _data.StrawBerryCard);

            var ingredients = new System.Collections.Generic.List<GameObject> { resident };
            ingredients.AddRange(cards.FindAvailableCardsByIndex(0, 3));
            ingredients.Add(FindCard(CardId.Stone));
            Assert.IsTrue(craft.TryStartWorkFromStack(ingredients));
            yield return WaitForWork();
            Assert.AreEqual(1, _data.TimberCard);
            Assert.AreEqual(0, _data.WoodCard);
            Assert.AreEqual(1, _data.StoneCard);
            Assert.AreEqual(5, works.Count);
            Assert.AreEqual("Craft:Timber", works[4].ActionId);
            CollectionAssert.AreEqual(new[] { CardId.Timber }, works[4].Outputs);
        }
        finally
        {
            GameplayEvents.Purchased -= purchases.Add;
            GameplayEvents.WorkCompleted -= works.Add;
            CardPurchasePolicy.Guidance = null;
        }
    }

    [UnityTest]
    public IEnumerator FirstBattleGrantsOneFreeWeaponAndKeepsItAfterGuide()
    {
        var scenario = Object.Instantiate(Resources.Load<TutorialScenario>("Tutorial/FirstPlay"));
        scenario.Version = 987653;
        string key = TutorialPreferences.Key(scenario.Version);
        int previous = PlayerPrefs.GetInt(key, -1);
        PlayerPrefs.DeleteKey(key);
        var first = CreateResident();
        var second = CreateResident();
        first.TakeDamage(3);
        int health = first.CurrentHealth;
        int baseAttack = first.AttackPower;
        int gold = _data.gold;
        var controller = _host.AddComponent<TutorialController>();
        SetField(controller, "scenario", scenario);
        System.IDisposable menuPause = null;
        try
        {
            yield return Frames(2);
            controller.Confirm();
            GameplayEvents.RaiseEnemiesSpawned(1);
            GameplayEvents.RaiseEnemiesSpawned(1);
            int equipped = (first.WeaponType != WeaponType.None ? 1 : 0) +
                (second.WeaponType != WeaponType.None ? 1 : 0);
            Assert.AreEqual(1, equipped, "Only one resident gets the one-time gift.");
            var recipient = first.WeaponType != WeaponType.None ? first : second;
            Assert.AreEqual(WeaponType.WoodSword, recipient.WeaponType);
            Assert.AreEqual(baseAttack + 2, recipient.AttackPower);
            Assert.IsFalse(recipient.TryEquipWeapon(WeaponType.WoodSword));
            Assert.AreEqual(baseAttack + 2, recipient.AttackPower);
            Assert.AreEqual(gold, _data.gold);
            Assert.AreEqual(health, first.CurrentHealth, "A weapon must not heal the resident.");
            Assert.AreEqual(0f, Time.timeScale);
            var view = Object.FindObjectOfType<TutorialView>();
            string explanation = view.transform.Find("Lesson/Body").GetComponent<TMPro.TextMeshProUGUI>().text;
            StringAssert.Contains("목검 1개 무료 지급", explanation);
            StringAssert.Contains($"{baseAttack} → {baseAttack + 2}", explanation);

            var copy = recipient.GetComponent<CardIdentity>().CaptureData().Clone();
            var restored = JsonUtility.FromJson<CardInstanceData>(JsonUtility.ToJson(copy));
            Assert.AreEqual(WeaponType.WoodSword, restored.combat.weaponType);
            Assert.AreEqual(baseAttack, restored.combat.attackPower, "Save base attack separately from equipment.");
            menuPause = GameTimeController.AcquirePause();
            controller.Confirm();
            Assert.AreEqual(0f, Time.timeScale);
            menuPause.Dispose();
            Assert.AreEqual(1f, Time.timeScale);
            controller.Skip();
            Assert.AreEqual(baseAttack + 2, recipient.AttackPower);
        }
        finally
        {
            menuPause?.Dispose();
            if (previous < 0) PlayerPrefs.DeleteKey(key); else PlayerPrefs.SetInt(key, previous);
            Object.Destroy(controller);
            Object.Destroy(scenario);
        }
    }

    [UnityTest]
    public IEnumerator SkippedOrCompletedGuideDoesNotGrantBattleWeapon()
    {
        var scenario = Object.Instantiate(Resources.Load<TutorialScenario>("Tutorial/FirstPlay"));
        scenario.Version = 987654;
        string key = TutorialPreferences.Key(scenario.Version);
        int previous = PlayerPrefs.GetInt(key, -1);
        var resident = CreateResident();
        TutorialController controller = null;
        try
        {
            foreach (int status in new[] { 0, 1, 2 })
            {
                PlayerPrefs.SetInt(key, status);
                controller = _host.AddComponent<TutorialController>();
                SetField(controller, "scenario", scenario);
                yield return Frames(2);
                if (status == 0) controller.Skip();
                Assert.IsFalse(controller.IsRunning);
                GameplayEvents.RaiseEnemiesSpawned(1);
                Assert.AreEqual(WeaponType.None, resident.WeaponType);
                Object.Destroy(controller);
                yield return Frames(2);
            }
        }
        finally
        {
            if (controller != null) Object.Destroy(controller);
            if (previous < 0) PlayerPrefs.DeleteKey(key); else PlayerPrefs.SetInt(key, previous);
            Object.Destroy(scenario);
        }
    }

    private ResidentCombatStats CreateResident()
    {
        var resident = new GameObject("Player");
        resident.transform.SetParent(_host.transform);
        var identity = resident.AddComponent<CardIdentity>();
        identity.InitializeNew(CardId.Player);
        var stats = resident.AddComponent<ResidentCombatStats>();
        stats.Initialize(identity);
        _data.Card.Add(resident);
        return stats;
    }

    private GameObject FindCard(CardId id)
    {
        return _data.Card.Find(card => card != null && card.activeInHierarchy &&
            card.TryGetComponent<CardIdentity>(out var identity) && identity.cardId == id);
    }

    private IEnumerator WaitForWork()
    {
        float deadline = Time.realtimeSinceStartup + 20f;
        while (_data.Woker == 0 && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.AreEqual(1, _data.Woker, "Work must finish and release the resident.");
        Assert.AreEqual(0, CardWorkService.ActiveWorkCardCount);
    }

    private void CreateManagers()
    {
        _host = new GameObject("Test managers");
        _game = _host.AddComponent<GameManager>();
        var cards = _host.AddComponent<CardManager>();
        cards.enabled = false; // Only the real inventory removal API is needed.
        _dayNight = _host.AddComponent<DayNightManager>();
        SetField(_dayNight, "firstEnemyDay", 99);
        SetField(_dayNight, "recurringEnemyDayInterval", 0);
    }

    private void PrepareFood(int players, int bananas)
    {
        _data.SetPlayer(players);
        _data.BananaCard = bananas;
        for (int i = 0; i < bananas; i++)
            _data.Card.Add(new GameObject("Banana"));
        _game.RecalculateTotals();
    }

    private static IEnumerator Frames(int count)
    {
        for (int i = 0; i < count; i++) yield return null;
    }

    private static void SetField(object target, string name, object value)
    {
        target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(target, value);
    }

    private static void Invoke(object target, string name, params object[] args)
    {
        target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(target, args);
    }
}

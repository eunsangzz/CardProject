using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

// Exercise the actual common play scene, factory, tutorial, and scene lifecycle.
public class SaveContinueTests
{
    private string _directory;
    private int _previousPreference;
    private string _preferenceKey;
    private GameData Data => DataController.instance.gameData;
    private CardManager Cards => Object.FindObjectOfType<CardManager>();
    private TutorialController Tutorial => Object.FindObjectOfType<TutorialController>();
    [UnitySetUp] public IEnumerator SetUp()
    {
        if (!Application.isPlaying)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
        }
        _directory = Path.Combine(Path.GetTempPath(), "CardContinueTests-" + Guid.NewGuid().ToString("N"));
        GameSaveController.FilePathOverride = Path.Combine(_directory, "progress.json");
        _preferenceKey = TutorialPreferences.Key(Resources.Load<TutorialScenario>("Tutorial/FirstPlay").Version);
        _previousPreference = PlayerPrefs.GetInt(_preferenceKey, -1);
        GameSessionLauncher.StartNewGame(true);
        yield return Frames(8);
        Assert.IsNotNull(GameSaveController.Instance); Assert.AreEqual(1, Data.PlayerCount);
        Tutorial.Confirm();
    }
    [UnityTearDown] public IEnumerator TearDown()
    {
        if (!Application.isPlaying) yield break;
        if (GameSaveController.Instance != null) Object.Destroy(GameSaveController.Instance);
        yield return null;
        if (_previousPreference < 0) PlayerPrefs.DeleteKey(_preferenceKey); else PlayerPrefs.SetInt(_preferenceKey, _previousPreference);
        PlayerPrefs.Save();
        if (Object.FindObjectOfType<DataController>() != null) Object.Destroy(DataController.instance.gameObject);
        yield return null;
        GameSaveController.FilePathOverride = null;
        if (Directory.Exists(_directory)) Directory.Delete(_directory, true);
        yield return new ExitPlayMode();
    }
    private GameObject Card(CardId kind) => Data.Card.First(c => c != null && c.activeInHierarchy && c.GetComponent<CardIdentity>().cardId == kind);
    private static string Id(GameObject card) => card.GetComponent<CardIdentity>().UniqueId;
    private static IEnumerator Frames(int count) { for (int i = 0; i < count; i++) yield return null; }
    private static void Resume(float speed = 5) => typeof(GameTimeController).GetMethod("SelectSpeed", BindingFlags.NonPublic | BindingFlags.Instance)
        .Invoke(Object.FindObjectOfType<GameTimeController>(), new object[] { speed });
    private IEnumerator Reload()
    {
        Assert.IsTrue(GameSaveController.Instance.SaveNow(), GameSaveController.Status);
        GameSessionLauncher.ContinueGame(); yield return Frames(8);
        Assert.AreEqual("Tuto", SceneManager.GetActiveScene().name);
        Assert.IsTrue(GameTimeController.IsPlayerPaused); Assert.AreEqual(0, Time.timeScale);
    }
    [UnityTest] public IEnumerator CardsStatsStacksGoldClockAndTutorialSurviveSceneReload()
    {
        var stall = MerchantStall.Instance;
        EndingPlayTests.DrawCard(stall.Basket.position);
        Assert.AreEqual(0, Tutorial.CaptureState().purchaseIndex);
        EndingPlayTests.DrawCard(Camera.main.WorldToScreenPoint(new Vector3(-2, 0, 0)));
        Assert.AreEqual(0, Tutorial.CaptureState().purchaseIndex);
        Assert.AreEqual(7, Data.gold);
        for (var pending = Reload(); pending.MoveNext();) yield return pending.Current;
        Assert.IsTrue(Cards.TryOpenPack(Card(CardId.ForestPack)));
        Assert.AreEqual(1, Tutorial.CaptureState().purchaseIndex);
        Assert.AreEqual(7, Data.gold);
        Assert.AreEqual(1, Data.TreeCard);
        Assert.IsTrue(Cards.ForceSpawnCard(CardId.Wood)); Assert.IsTrue(Cards.ForceSpawnCard(CardId.Stone));
        var resident = Card(CardId.Player).GetComponent<ResidentCombatStats>();
        resident.TakeDamage(2); resident.EquipArmor(ArmorType.Wood); resident.TryEquipWeapon(WeaponType.WoodSword);
        CardStackService.RestoreStack(new List<GameObject> { Card(CardId.Stone), Card(CardId.Wood) });
        string player = Id(Card(CardId.Player)); string stone = Id(Card(CardId.Stone)); string wood = Id(Card(CardId.Wood));
        Card(CardId.Player).transform.position = new Vector3(100, 100, 0);
        GameTimeController.RestorePaused(2);
        var before = GameSaveController.Instance.CaptureState();
        yield return Reload();
        var after = GameSaveController.Instance.CaptureState();
        Assert.AreEqual(before.economy.gold, Data.gold); Assert.AreEqual(2, GameTimeController.SelectedSpeed);
        Assert.That(after.elapsedSeconds, Is.EqualTo(before.elapsedSeconds).Within(1e-9)); Assert.AreEqual(before.day.remaining, after.day.remaining);
        Assert.AreEqual(before.tutorial.purchaseIndex, after.tutorial.purchaseIndex);
        Assert.AreEqual(TutorialStep.GatherWood, Tutorial.CurrentStep);
        Assert.AreEqual(1, Data.PlayerCount); Assert.AreEqual(player, Id(Card(CardId.Player)));
        Assert.AreEqual(JsonUtility.ToJson(before.cards.Single(c => c.id == player).combat), JsonUtility.ToJson(after.cards.Single(c => c.id == player).combat));
        CollectionAssert.AreEqual(new[] { stone, wood }, CardStackService.GetCards(Card(CardId.Stone)).Select(Id).ToArray());
        Assert.Less(Card(CardId.Player).transform.position.magnitude, 10);
        Resume(2); yield return Frames(2); Assert.AreEqual(2, Time.timeScale);
    }
    [UnityTest] public IEnumerator PartialWorkKeepsProducedOutputAndFinishesExactlyOnce()
    {
        Assert.IsTrue(Cards.TryBuyCard());
        Assert.IsTrue(Cards.TryOpenPack(Card(CardId.ForestPack)));
        Assert.IsTrue(Cards.TryStartCommandFromStack(new[] { Card(CardId.Player), Card(CardId.Tree) }));
        Resume();
        float deadline = Time.realtimeSinceStartup + 5;
        while (Data.WoodCard == 0 && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.AreEqual(1, Data.WoodCard); GameTimeController.RestorePaused(5);
        var work = WorkExecution.Instance.CaptureState().Single(); Assert.AreEqual(1, work.produced);
        yield return Reload();
        Assert.AreEqual(work.remaining, WorkExecution.Instance.CaptureState().Single().remaining);
        Assert.AreEqual(0, Data.Woker); Assert.IsTrue(CardWorkService.IsLocked(Card(CardId.Player)));
        int completions = 0; Action<WorkResult> listener = _ => completions++;
        GameplayEvents.WorkCompleted += listener;
        try
        {
            Resume(); deadline = Time.realtimeSinceStartup + 5;
            while (Data.Woker == 0 && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.AreEqual(2, Data.WoodCard); Assert.AreEqual(0, Data.TreeCard);
            Assert.AreEqual(1, Data.Woker); Assert.AreEqual(1, completions);
        }
        finally { GameplayEvents.WorkCompleted -= listener; }
    }
    [UnityTest] public IEnumerator ReservedCraftMaterialsSurviveAndAreConsumedOnce()
    {
        for (int i = 0; i < 3; i++) Assert.IsTrue(Cards.ForceSpawnCard(CardId.Wood));
        Assert.IsTrue(Cards.ForceSpawnCard(CardId.Stone));
        Assert.IsTrue(Object.FindObjectOfType<CraftManager>().TryStartWorkFromStack(Data.Card.ToArray()));
        GameTimeController.RestorePaused(5); yield return Reload();
        Assert.AreEqual(3, Data.WoodCard); Assert.AreEqual(1, Data.StoneCard); Assert.AreEqual(0, Data.Woker);
        Resume(); float deadline = Time.realtimeSinceStartup + 8;
        while (Data.Woker == 0 && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.AreEqual(1, Data.TimberCard); Assert.AreEqual(0, Data.WoodCard); Assert.AreEqual(0, Data.StoneCard);
        Assert.AreEqual(1, Data.Woker);
    }
    [UnityTest] public IEnumerator FirstEnemyNoticeGiftAndPauseSurviveWithoutSecondGift()
    {
        GameplayEvents.RaiseEnemiesSpawned(1);
        Assert.AreEqual(WeaponType.WoodSword, Card(CardId.Player).GetComponent<ResidentCombatStats>().WeaponType);
        var before = Tutorial.CaptureState(); Assert.IsTrue(before.hasNotice); Assert.IsTrue(before.enemyShown);
        yield return Reload();
        Assert.AreEqual(before.notice.Body, Tutorial.CaptureState().notice.Body);
        Assert.IsTrue(GameTimeController.IsModalPaused);
        int attack = Card(CardId.Player).GetComponent<ResidentCombatStats>().AttackPower;
        GameplayEvents.RaiseEnemiesSpawned(1); Tutorial.Confirm();
        Assert.AreEqual(attack, Card(CardId.Player).GetComponent<ResidentCombatStats>().AttackPower);
        Assert.IsFalse(GameTimeController.IsModalPaused); Assert.IsTrue(GameTimeController.IsPlayerPaused);
    }
    [UnityTest] public IEnumerator MidFeedingResumeDoesNotConsumeFoodTwiceOrAdvanceTwoDays()
    {
        Tutorial.Skip(); Assert.IsTrue(Cards.ForceSpawnCard(CardId.Player));
        Assert.IsTrue(Cards.ForceSpawnCard(CardId.Banana)); Assert.IsTrue(Cards.ForceSpawnCard(CardId.Banana));
        DayNightManager.Instance.StartNight();
        float deadline = Time.realtimeSinceStartup + 5;
        while (Data.BananaCard == 2 && Time.realtimeSinceStartup < deadline) yield return null;
        GameTimeController.RestorePaused(1); Assert.AreEqual(1, Data.BananaCard);
        Assert.AreEqual(1, DayNightManager.Instance.CaptureState().consumed);
        yield return Reload(); Assert.AreEqual(GamePhase.Feeding, DayNightManager.Instance.Phase);
        Resume(1); yield return FinishNight();
        Assert.AreEqual(0, Data.BananaCard); Assert.AreEqual(2, Data.PlayerCount); Assert.AreEqual(1, Data.Day);
        Assert.AreEqual(GamePhase.Daytime, DayNightManager.Instance.Phase);
    }
    [UnityTest] public IEnumerator BattleAfterDamageRestoreDoesNotApplyTheHitAgain()
    {
        Tutorial.Skip();
        var enemy = DayNightManager.Instance.RestoreEnemy(new SavedEnemy
            { id = "test-enemy", kind = DayNightManager.Instance.EnemySaveKind, attack = 1, maximumHealth = 100, health = 95 }, Vector3.left * 5);
        Data.EnemyCount = 1;
        var battle = new SavedBattle { running = true, stage = 2, remaining = 0.18f, hit = true, damage = 5,
            attacker = Id(Card(CardId.Player)), target = "test-enemy", residents = { Id(Card(CardId.Player)) }, enemies = { "test-enemy" } };
        TurnBattleManager.Instance.RestoreState(battle); GameTimeController.RestorePaused(1);
        yield return Reload();
        var restored = Object.FindObjectOfType<EnemyCombatStats>(); Assert.AreEqual(95, restored.CurrentHealth);
        Assert.AreEqual(2, TurnBattleManager.Instance.CaptureState().stage);
        Resume(1); float deadline = Time.realtimeSinceStartup + 2;
        while (TurnBattleManager.Instance.CaptureState().stage == 2 && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.AreEqual(95, restored.CurrentHealth); Assert.AreEqual(3, TurnBattleManager.Instance.CaptureState().stage);
    }
    [UnityTest] public IEnumerator GameOverDisablesContinueAndNewRunRestoresNormalInitialization()
    {
        Tutorial.Skip(); Cards.RemoveSpecificCard(Card(CardId.Player), 20);
        Assert.AreEqual(GamePhase.GameOver, DayNightManager.Instance.Phase);
        yield return Frames(2); Assert.IsFalse(GameSaveController.Store.TryRead(out _, out _));
        GameSaveController.PrepareNew(); SceneManager.LoadScene("Tuto"); yield return Frames(8);
        Assert.AreEqual(1, Data.PlayerCount); Assert.AreEqual(10, Data.gold); Assert.AreEqual(0, Data.Day);
        Assert.IsFalse(Tutorial.IsRunning); Assert.IsNull(CardPurchasePolicy.Guidance);
        Assert.IsTrue(GameSaveController.Store.TryRead(out _, out _));
    }
    private static UnityEngine.UI.Button Button(string label) => Object.FindObjectsOfType<UnityEngine.UI.Button>()
        .Single(b => b.GetComponentInChildren<TMPro.TextMeshProUGUI>()?.text == label);
    [UnityTest] public IEnumerator MenuSaveReturnContinueAndOverwriteCancellationKeepTheRun()
    {
        Assert.IsTrue(Cards.TryBuyCard());
        Assert.IsTrue(Cards.TryOpenPack(Card(CardId.ForestPack)));
        string resident = Id(Card(CardId.Player));
        var view = Object.FindObjectOfType<TutorialView>(); view.OpenMenu();
        Assert.IsTrue(GameTimeController.IsModalPaused);
        Button("저장").onClick.Invoke(); yield return Frames(3);
        Assert.IsTrue(GameSaveController.Store.TryRead(out var saved, out _)); Assert.AreEqual(7, saved.economy.gold);
        Button("저장 후 시작 화면").onClick.Invoke(); yield return Frames(8);
        Assert.AreEqual("StartScene", SceneManager.GetActiveScene().name); Assert.IsFalse(GameTimeController.IsModalPaused);
        Assert.IsNull(Object.FindObjectOfType<GameManager>());
        Assert.IsNull(Object.FindObjectOfType<CardManager>());
        Assert.IsNull(Object.FindObjectOfType<DayNightManager>());
        string beforeInspection = File.ReadAllText(GameSaveController.Store.Path);
        Button("저장 파일 확인").onClick.Invoke(); yield return Frames(2);
        Assert.IsTrue(Object.FindObjectsOfType<TMPro.TextMeshProUGUI>().Any(t => t.text.Contains("나무  × 1")));
        Button("닫기").onClick.Invoke();
        Assert.AreEqual(beforeInspection, File.ReadAllText(GameSaveController.Store.Path));
        Assert.IsTrue(Button("이어하기").interactable);
        Button("처음부터 하기").onClick.Invoke(); yield return Frames(2);
        Assert.IsTrue(GameTimeController.IsModalPaused); Button("취소").onClick.Invoke(); yield return Frames(2);
        Assert.IsFalse(GameTimeController.IsModalPaused); Assert.IsTrue(GameSaveController.Store.TryRead(out var unchanged, out _));
        Assert.AreEqual(saved.runId, unchanged.runId);
        Button("이어하기").onClick.Invoke(); yield return Frames(8);
        Assert.AreEqual("Tuto", SceneManager.GetActiveScene().name); Assert.AreEqual(7, Data.gold);
        Assert.AreEqual(resident, Id(Card(CardId.Player))); Assert.IsTrue(GameTimeController.IsPlayerPaused);
        Assert.IsFalse(GameTimeController.IsModalPaused);
    }
    [UnityTest] public IEnumerator StartMenuHandlesEmptyCorruptAndRecoveredSavesWithoutChangingFiles()
    {
        GameSessionLauncher.ReturnToMenu(); yield return Frames(8);
        var menu = Object.FindObjectOfType<StartMenuController>(); Assert.IsNotNull(menu);
        string path = GameSaveController.Store.Path;
        string valid = File.ReadAllText(path);
        File.Delete(path); File.Delete(path + ".bak");
        menu.RefreshSaveInfo(); Assert.IsFalse(Button("이어하기").interactable);
        Assert.IsFalse(File.Exists(path));
        File.WriteAllText(path, "corrupt"); menu.RefreshSaveInfo();
        Assert.IsFalse(Button("이어하기").interactable);
        Assert.AreEqual("corrupt", File.ReadAllText(path));
        File.WriteAllText(path + ".bak", valid); menu.RefreshSaveInfo();
        Assert.IsTrue(Button("이어하기").interactable);
        Assert.IsTrue(Object.FindObjectsOfType<TMPro.TextMeshProUGUI>().Any(t => t.text.Contains("백업")));
        Assert.AreEqual("corrupt", File.ReadAllText(path));
        Assert.IsNull(GameSaveController.Pending); Assert.IsFalse(GameSaveController.IsRestoring);
    }
    [UnityTest] public IEnumerator StartMenuDisablesDefeatedSaveAndConfirmedNewGameStartsFresh()
    {
        Tutorial.Skip(); Cards.RemoveSpecificCard(Card(CardId.Player), 20); yield return Frames(2);
        GameSessionLauncher.ReturnToMenu(); yield return Frames(8);
        Assert.IsFalse(Button("이어하기").interactable);
        Assert.IsTrue(Object.FindObjectsOfType<TMPro.TextMeshProUGUI>().Any(t => t.text == "마무리된 여정"));
        Button("처음부터 하기").onClick.Invoke(); yield return Frames(2);
        Assert.AreEqual("StartScene", SceneManager.GetActiveScene().name);
        Button("새 게임 시작").onClick.Invoke(); yield return Frames(8);
        Assert.AreEqual("Tuto", SceneManager.GetActiveScene().name);
        Assert.AreEqual(10, Data.gold); Assert.AreEqual(1, Data.PlayerCount);
        Assert.AreEqual(GamePhase.Daytime, DayNightManager.Instance.Phase);
        Assert.IsTrue(GameSaveController.Store.TryRead(out _, out _));
    }
    [UnityTest] public IEnumerator FailedMenuSaveDoesNotLeaveTheCurrentScene()
    {
        Object.FindObjectOfType<TutorialView>().OpenMenu();
        Directory.CreateDirectory(GameSaveController.Store.Path + ".tmp");
        Button("저장 후 시작 화면").onClick.Invoke(); yield return Frames(4);
        Assert.AreEqual("Tuto", SceneManager.GetActiveScene().name);
        StringAssert.StartsWith("저장 실패", GameSaveController.Status);
        Assert.IsTrue(GameTimeController.IsModalPaused);
        Assert.IsTrue(GameSaveController.Store.TryRead(out _, out _));
        Directory.Delete(GameSaveController.Store.Path + ".tmp");
        Button("확인").onClick.Invoke();
    }
    private static IEnumerator FinishNight()
    {
        float deadline = Time.realtimeSinceStartup + 8;
        while (DayNightManager.Instance.IsNightRoutineRunning && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.AreEqual(GamePhase.Daytime, DayNightManager.Instance.Phase);
    }
    [UnityTest] public IEnumerator ForcedSaleRestoresItsGateAndFinishesOneNight()
    {
        Tutorial.Skip(); Cards.ForceSpawnCard(CardId.Wood); Cards.ForceSpawnCard(CardId.Banana);
        Data.SetCardLimit(1); DayNightManager.Instance.StartNight();
        float deadline = Time.realtimeSinceStartup + 4;
        while (!DayNightManager.Instance.IsSelling && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.AreEqual(GamePhase.AwaitingSale, DayNightManager.Instance.Phase);
        yield return Reload(); Assert.IsTrue(DayNightManager.Instance.IsSelling);
        Assert.IsFalse(DayNightManager.Instance.TryToggleManualSale());
        Assert.IsTrue(Cards.TrySellCard(Card(CardId.Wood))); Resume(1); yield return FinishNight();
        Assert.AreEqual(1, Data.Day); Assert.AreEqual(1, Data.PlayerCount); Assert.AreEqual(0, Data.BananaCard);
        Assert.AreEqual(GamePhase.Daytime, DayNightManager.Instance.Phase);
    }
    [UnityTest] public IEnumerator BattleBeforeDamageRestoresTheRolledHitAndAppliesItOnce()
    {
        Tutorial.Skip(); DayNightManager.Instance.RestoreEnemy(new SavedEnemy
            { id = "test-enemy", kind = DayNightManager.Instance.EnemySaveKind, attack = 1, maximumHealth = 100, health = 100 }, Vector3.left * 5);
        Data.EnemyCount = 1;
        TurnBattleManager.Instance.RestoreState(new SavedBattle { running = true, stage = 1, remaining = 0.18f, hit = true, damage = 5,
            attacker = Id(Card(CardId.Player)), target = "test-enemy", residents = { Id(Card(CardId.Player)) }, enemies = { "test-enemy" } });
        GameTimeController.RestorePaused(1); uint random = GameplayRandom.State;
        yield return Reload(); Assert.AreEqual(random, GameplayRandom.State);
        Resume(1); float deadline = Time.realtimeSinceStartup + 2;
        while (TurnBattleManager.Instance.CaptureState().stage == 1 && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.AreEqual(95, Object.FindObjectOfType<EnemyCombatStats>().CurrentHealth);
        Assert.AreEqual(random, GameplayRandom.State); Assert.AreEqual(2, TurnBattleManager.Instance.CaptureState().stage);
    }
    [UnityTest] public IEnumerator ReusedPooledResidentDoesNotInheritADeadResidentsJob()
    {
        Assert.IsTrue(Cards.TryBuyCard());
        Assert.IsTrue(Cards.TryOpenPack(Card(CardId.ForestPack)));
        var worker = Card(CardId.Player);
        Assert.IsTrue(Cards.TryStartCommandFromStack(new[] { worker, Card(CardId.Tree) }));
        Assert.IsTrue(Cards.ForceSpawnCard(CardId.Player));
        Assert.IsTrue(Cards.RemoveSpecificCard(worker, 20));
        Assert.IsTrue(Cards.ForceSpawnCard(CardId.Player));
        Assert.AreEqual(0, WorkExecution.Instance.CaptureState().Count);
        Assert.AreEqual(2, Data.Woker); Assert.AreEqual(1, Data.TreeCard);
        Assert.IsTrue(GameSaveController.Instance.SaveNow(), GameSaveController.Status);
        yield return Reload(); Assert.AreEqual(2, Data.PlayerCount); Assert.AreEqual(2, Data.Woker);
    }
    [UnityTest] public IEnumerator FinishedRestoredWorkKeepsResidentWithItsSurvivingWorkshop()
    {
        Cards.ForceSpawnCard(CardId.Timber); Cards.ForceSpawnCard(CardId.Wood);
        Cards.ForceSpawnCard(CardId.Wood); Cards.ForceSpawnCard(CardId.Branch);
        Assert.IsTrue(Cards.TryStartCommandFromStack(Data.Card.ToArray()));
        GameTimeController.RestorePaused(5); yield return Reload(); Resume();
        float deadline = Time.realtimeSinceStartup + 4;
        while (Data.Woker == 0 && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.AreEqual(1, Data.PanelCard); Assert.AreEqual(1, Data.Woker);
        CollectionAssert.AreEquivalent(new[] { Id(Card(CardId.Player)), Id(Card(CardId.Timber)) },
            CardStackService.GetCards(Card(CardId.Player)).Select(Id).ToArray());
    }

    private static void CheckPixelButtons()
    {
        var buttons = Object.FindObjectsOfType<Button>(true)
            .Where(b => b.gameObject.scene.isLoaded && b.GetComponentInParent<Canvas>(true) != null).ToArray();
        Assert.IsNotEmpty(buttons);
        foreach (var button in buttons)
        {
            var image = button.image;
            Assert.IsTrue(image && image.sprite, button.name);
            Assert.IsNotNull(button.GetComponent<PixelButtonFeedback>(), button.name);
            if (image.sprite.name != "1_exit_s")
            {
                Assert.Contains(image.sprite.name, new[] { "RoundedButton", "RoundedPrimary", "RoundedButtonBold", "RoundedPrimaryBold" }, button.name);
                Assert.AreEqual(Image.Type.Sliced, image.type, button.name);
                Assert.Greater(image.sprite.border.x, 0f, button.name);
                Assert.AreEqual(1f, image.pixelsPerUnitMultiplier, button.name);
            }
            Assert.Greater(button.colors.highlightedColor.r, button.colors.normalColor.r);
            Assert.Less(button.colors.pressedColor.r, button.colors.normalColor.r);
            Assert.Less(button.colors.disabledColor.a, .75f);
        }
    }

    [UnityTest]
    public IEnumerator PixelButtonsAcrossScenes()
    {
        var speed = GameObject.Find("Speed2x").GetComponent<Button>();
        speed.onClick.Invoke();
        Assert.AreEqual("RoundedPrimary", speed.image.sprite.name);
        var view = Object.FindObjectOfType<TutorialView>();
        view.OpenMenu();
        yield return Frames(3);
        CheckPixelButtons();
        Assert.IsFalse(speed.interactable);
        var button = Button("계속하기");
        var text = button.GetComponentInChildren<TMP_Text>();
        var pos = text.rectTransform.anchoredPosition;
        var pointer = new PointerEventData(EventSystem.current);
        ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
        yield return new WaitForSecondsRealtime(.15f);
        float hover = button.image.canvasRenderer.GetColor().r;
        Assert.Greater(hover, button.colors.normalColor.r);
        Assert.AreEqual(PixelUITheme.Gold, text.color);
        ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerDownHandler);
        yield return new WaitForSecondsRealtime(.15f);
        Assert.Less(button.image.canvasRenderer.GetColor().r, hover);
        Assert.Less(text.rectTransform.anchoredPosition.y, pos.y);
        ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerExitHandler);
        Assert.AreEqual(pos, text.rectTransform.anchoredPosition);
        ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
        ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerUpHandler);
        Assert.AreEqual(pos, text.rectTransform.anchoredPosition);
        ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerDownHandler);
        button.onClick.Invoke();
        Assert.AreEqual(pos, text.rectTransform.anchoredPosition);
        Assert.IsTrue(speed.interactable);
        var workshop = Object.FindObjectOfType<EndingUI>();
        workshop.Open(1);
        yield return Frames(2);
        CheckPixelButtons();
        GameSessionLauncher.ReturnToMenu();
        yield return Frames(10);
        Assert.IsNotNull(Object.FindObjectOfType<StartMenuController>());
        Assert.IsTrue(Button("이어하기").interactable);
        Button("저장 파일 확인").onClick.Invoke();
        yield return Frames(2);
        CheckPixelButtons();
        Button("닫기").onClick.Invoke();
        Button("처음부터 하기").onClick.Invoke();
        yield return Frames(2);
        CheckPixelButtons();
        Button("취소").onClick.Invoke();
    }
}

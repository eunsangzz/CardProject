using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object=UnityEngine.Object;

public class EndingPlayTests
{
    private string _directory, _key;
    private int _preference;
    private GameData Data=>DataController.instance.gameData;
    private CardManager Cards=>Object.FindObjectOfType<CardManager>();
    private FinalBattleController Final=>FinalBattleController.Instance;
    [UnitySetUp] public IEnumerator Setup()
    {
        if(!Application.isPlaying){EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);yield return new EnterPlayMode();}
        _directory=Path.Combine(Path.GetTempPath(),"EndingPlay-"+Guid.NewGuid().ToString("N"));
        GameSaveController.FilePathOverride=Path.Combine(_directory,"progress.json");
        _key=TutorialPreferences.Key(Resources.Load<TutorialScenario>("Tutorial/FirstPlay").Version);
        _preference=PlayerPrefs.GetInt(_key,-1);PlayerPrefs.SetInt(_key,1);
        GameSessionLauncher.StartNewGame(false);for(int frame=0;frame<10;frame++)yield return null;
        var tutorial=Object.FindObjectOfType<TutorialController>();if(tutorial!=null)tutorial.Skip();
        GameTimeController.ResumeSelectedSpeed();for(int frame=0;frame<2;frame++)yield return null;
        Assert.IsNotNull(GameSaveController.Instance);
    }
    [UnityTearDown] public IEnumerator Teardown()
    {
        if(!Application.isPlaying)yield break;
        if(GameSaveController.Instance!=null)Object.Destroy(GameSaveController.Instance);
        if(Final!=null)Object.Destroy(Final.gameObject);
        yield return null;
        if(_preference<0)PlayerPrefs.DeleteKey(_key);else PlayerPrefs.SetInt(_key,_preference);PlayerPrefs.Save();
        if(Object.FindObjectOfType<DataController>()!=null)Object.Destroy(DataController.instance.gameObject);
        yield return null;
        GameSaveController.FilePathOverride=null;
        if(Directory.Exists(_directory))Directory.Delete(_directory,true);
        yield return new ExitPlayMode();
    }
    private static IEnumerator Frames(int n){while(n-->0)yield return null;}
    private void Spawn(CardId id,int count=1){for(int i=0;i<count;i++)Assert.IsTrue(Cards.ForceSpawnCard(id),id.ToString());}
    private ResidentCombatStats Resident()=>EndingInventory.Cards(CardId.Player).First().GetComponent<ResidentCombatStats>();
    private IEnumerator Reload()
    {
        Assert.IsTrue(GameSaveController.Instance.SaveNow(),GameSaveController.Status);
        GameSessionLauncher.ContinueGame();for(int frame=0;frame<10;frame++)yield return null;
        Assert.AreEqual("Tuto",SceneManager.GetActiveScene().name);Assert.IsTrue(GameTimeController.IsPlayerPaused);
    }
    private void PrepareBattle()
    {
        Spawn(CardId.Beacon);Spawn(CardId.Player,2);Final.State.firstBattleWon=true;
        foreach(var c in EndingInventory.Cards(CardId.Player)){var r=c.GetComponent<ResidentCombatStats>();r.TryEquipWeapon(WeaponType.SteelSword);r.EquipArmor(ArmorType.Steel);}
    }
    [UnityTest] public IEnumerator EditorDebugToolsAndNormalPurchasesRemainAvailable()
    {
        var tool = Object.FindObjectOfType<RuntimeDebugTool>();
        Assert.IsNotNull(tool);
        Assert.IsFalse((bool)typeof(RuntimeDebugTool).GetField("_visible", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(tool));
        int balance = Data.gold;
        int count = EndingInventory.Count(CardId.GoldIngot);
        Cards.Cheat();
        Assert.AreEqual(count + 1, EndingInventory.Count(CardId.GoldIngot));
        Assert.AreEqual(count + 1, Data.GoldIngotCard);
        Assert.AreEqual(balance, Data.gold);
        int inventory = Data.Card.Count;
        Assert.IsTrue(Cards.TryBuyCard());
        Assert.AreEqual(balance - CardPurchasePolicy.Price, Data.gold);
        Assert.AreEqual(inventory + 1, Data.Card.Count);
        yield return null;
    }

    [UnityTest] public IEnumerator AllContentSpawnsAndWarehouseLimitDoesNotAccumulateOnReload()
    {
        float initialSize = Camera.main.orthographicSize;
        foreach(CardId id in Enum.GetValues(typeof(CardId)))if(EndingCatalog.IsExpansion(id))Spawn(id);
        Assert.AreEqual(30,Data.CardLimit);int count=Data.CardCount;
        GameManager.Instance.RecalculateTotals();Assert.AreEqual(30,Data.CardLimit);
        for(var reload=Reload();reload.MoveNext();)yield return reload.Current;Assert.AreEqual(30,Data.CardLimit);Assert.AreEqual(count,Data.CardCount);
        Assert.AreEqual(initialSize * 1.12f, Camera.main.orthographicSize, 0.001f);
        Assert.Greater(Data.Card.Max(c => Mathf.Abs(c.transform.position.x)), initialSize);
        EndingInventory.Remove(EndingInventory.Cards(CardId.Warehouse).First());Assert.AreEqual(15,Data.CardLimit);
        Assert.AreEqual(initialSize, Camera.main.orthographicSize, 0.001f);
    }

    [UnityTest] public IEnumerator WarehouseCraftExpandsBoardAndSaleKeepsStacksVisible()
    {
        var camera = Camera.main;
        float initialSize = camera.orthographicSize;
        Assert.AreEqual(5.4f, initialSize, .001f);
        var ground = GameObject.Find("Ground").GetComponent<SpriteRenderer>();
        float initialHeight = ground.bounds.size.y;
        var recipe = EndingCatalog.Find("Expansion:Warehouse");
        foreach (var input in recipe.Materials) Spawn(input.Key, input.Value);
        Assert.IsTrue(EndingInventory.TryStartFromStack(recipe, Data.Card.ToArray(), out var reason), reason);
        Assert.AreEqual(initialSize, camera.orthographicSize);
        Time.timeScale = 20;
        float deadline = Time.realtimeSinceStartup + 6;
        while (Data.Woker == 0 && Time.realtimeSinceStartup < deadline) yield return null;
        Time.timeScale = 1;
        Assert.AreEqual(1, EndingInventory.Count(CardId.Warehouse), "Warehouse craft did not complete.");
        Assert.AreEqual(30, Data.CardLimit);
        Assert.AreEqual(initialSize * 1.12f, camera.orthographicSize, 0.001f);
        Assert.AreEqual(initialHeight * 1.12f, ground.bounds.size.y, 0.001f);
        Spawn(CardId.Warehouse, 3);
        Assert.AreEqual(60, Data.CardLimit);
        Assert.AreEqual(initialSize * 1.36f, camera.orthographicSize, 0.001f);
        Assert.IsTrue(Enumerable.Range(0, 64).Select(_ => CardSpawnPositionFinder.FindAvailablePosition(Data.Card))
            .Any(p => Mathf.Abs(p.x) > initialSize || p.y < -.8f * initialSize || p.y > .4f * initialSize),
            "New cards should use the expanded area.");

        Spawn(CardId.Wood, 2);
        var stack = EndingInventory.Cards(CardId.Wood).ToList();
        stack[0].transform.position = new Vector3(0, -5.5f, 0);
        CardStackService.RestoreStack(stack);
        Vector3 offset = stack[1].transform.position - stack[0].transform.position;
        Assert.IsTrue(DayNightManager.Instance.TryToggleManualSale());
        foreach (var warehouse in EndingInventory.Cards(CardId.Warehouse).ToArray())
            Assert.IsTrue(Cards.TrySellCard(warehouse));
        Assert.IsTrue(DayNightManager.Instance.TryToggleManualSale());
        Assert.AreEqual(initialSize, camera.orthographicSize, 0.001f);
        Assert.GreaterOrEqual(stack[1].transform.Find("Card_Alt1_Front").GetComponent<SpriteRenderer>().bounds.min.y,
            -initialSize - 0.001f);
        Assert.Less((stack[1].transform.position - stack[0].transform.position - offset).magnitude, 0.001f);
        Spawn(CardId.Warehouse);
        var reused = EndingInventory.Cards(CardId.Warehouse).Single();
        Assert.AreEqual(1.5f * 0.92f, reused.transform.localScale.x, 0.001f);
        Assert.AreEqual(initialSize * 1.12f, camera.orthographicSize, 0.001f);
    }
    [UnityTest] public IEnumerator RepairWornAndBrokenArmorThroughWorkshop()
    {
        var resident = Resident();
        resident.EquipArmor(ArmorType.Iron);
        resident.TakeDamage(10);
        Assert.AreEqual(ArmorType.None, resident.EquippedArmor);
        Assert.AreEqual(ArmorType.Iron, resident.ArmorType, "Broken armor must remain repairable.");
        Spawn(CardId.SteelArmor);
        Assert.IsTrue(EndingInventory.TryUse(CardId.SteelArmor, resident, out var reason), reason);
        resident.TakeDamage(7);
        var loose = EndingInventory.Cards(CardId.IronShield).Single();
        Assert.IsFalse(EndingInventory.TryUseCard(loose, resident, out reason));
        Data.SetGold(5);
        for (var reload = Reload(); reload.MoveNext();) yield return reload.Current;
        resident = Resident();
        var ui = Object.FindObjectOfType<EndingUI>();
        ui.Open(2);
        var tab = GameObject.Find("방어구 수리");
        Assert.IsNotNull(tab);
        tab.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
        yield return null;
        var buttons = ui.GetComponentsInChildren<UnityEngine.UI.Button>()
            .Where(b => b.name == "수리").OrderByDescending(b => b.transform.position.y).ToArray();
        Assert.AreEqual(2, buttons.Length);
        Assert.IsTrue(buttons[0].interactable);
        buttons[0].onClick.Invoke();
        Assert.AreEqual(20, resident.ArmorDurability);
        Assert.AreEqual(3, Data.gold);
        buttons[0].onClick.Invoke();
        Assert.AreEqual(3, Data.gold);
        buttons[1].onClick.Invoke();
        Assert.AreEqual(0, Data.gold);
        Assert.AreEqual(1, EndingInventory.Count(CardId.IronShield));
        for (var reload = Reload(); reload.MoveNext();) yield return reload.Current;
        Assert.AreEqual(0, Data.gold);
        Assert.AreEqual(20, Resident().ArmorDurability);
        Assert.IsTrue(EndingInventory.TryUse(CardId.IronShield, Resident(), out reason), reason);
        Assert.AreEqual(10, Resident().ArmorDurability);
        Assert.AreEqual(1, EndingInventory.Count(CardId.SteelArmor));
    }

    [UnityTest] public IEnumerator RepairChecksPriceAndBattleStateAndRestoresBrokenArmor()
    {
        PrepareBattle();
        var resident = Resident();
        var target = resident.gameObject;
        resident.EquipArmor(ArmorType.Wood);
        resident.TakeDamage(6);
        Data.SetGold(1);
        Assert.IsFalse(EndingInventory.TryRepair(target, out _));
        Assert.AreEqual(1, Data.gold);
        Assert.AreEqual(0, resident.ArmorDurability);
        Assert.AreEqual(17, resident.CurrentHealth);
        Data.SetGold(10);
        CardWorkService.Lock(target);
        Assert.IsFalse(EndingInventory.TryRepair(target, out _));
        CardWorkService.Unlock(target);
        Assert.IsTrue(EndingInventory.TryRepair(target, out var message), message);
        Assert.AreEqual(8, Data.gold);
        Assert.AreEqual(17, resident.CurrentHealth);
        Assert.AreEqual(5, resident.ArmorDurability);
        Assert.AreEqual("기사", resident.RoleName);
        resident.TakeDamage(1);
        Assert.IsTrue(DayNightManager.Instance.TryToggleManualSale());
        Assert.IsFalse(EndingInventory.TryRepair(target, out _));
        Assert.IsTrue(Final.TryStart(out message), message);
        Assert.AreEqual(4, resident.ArmorDurability);
        Assert.IsFalse(EndingInventory.TryRepair(target, out _));
        Assert.AreEqual(8, Data.gold);
        foreach (var enemy in Object.FindObjectsOfType<EnemyCombatStats>()) enemy.TakeDamage(1000);
        for (int i = 0; i < 12; i++) yield return null;
        Assert.IsTrue(FinalBattleController.IsIntermission);
        Assert.IsTrue(EndingInventory.TryRepair(target, out message), message);
        Assert.AreEqual(7, Data.gold);
        Assert.IsTrue(Final.StartBoss());
        Assert.AreEqual(5, resident.ArmorDurability);
        Assert.AreEqual(WeaponType.SteelSword, resident.WeaponType);
    }

    [UnityTest] public IEnumerator RepairWorkshopShowsEachArmorAndPrice()
    {
        Spawn(CardId.Player, 2);
        var team = EndingInventory.Cards(CardId.Player).Select(c => c.GetComponent<ResidentCombatStats>()).ToArray();
        team[0].TryEquipWeapon(WeaponType.IronSword);
        team[0].EquipArmor(ArmorType.Steel);
        team[0].TakeDamage(7);
        team[1].TryEquipWeapon(WeaponType.Axe);
        team[1].EquipArmor(ArmorType.Iron);
        team[1].TakeDamage(10);
        team[2].EquipArmor(ArmorType.Wood);
        team[2].TakeDamage(4);
        Spawn(CardId.SteelArmor);
        Assert.IsTrue(EndingInventory.TryUse(CardId.SteelArmor, team[2], out var reason), reason);
        Spawn(CardId.IronShield);
        var ui = Object.FindObjectOfType<EndingUI>();
        ui.Open(3);
        for (int i = 0; i < 3; i++) yield return null;
        var buttons = ui.GetComponentsInChildren<UnityEngine.UI.Button>().Where(b => b.name == "수리").ToArray();
        Assert.AreEqual(5, buttons.Length);
        Assert.AreEqual(3, buttons.Count(b => b.interactable));
        CaptureScreen("armor-repair");
        buttons[1].onClick.Invoke();
        yield return null;
        Assert.AreEqual(10, team[1].ArmorDurability);
        Assert.AreEqual("도끼기사", team[1].RoleName);
        Assert.IsFalse(buttons[1].interactable);
        Assert.AreEqual(2, buttons.Count(b => b.interactable));
        CaptureScreen("armor-repaired");
    }

    private static void DropOn(GameObject card, GameObject target)
    {
        var drag = card.GetComponent<MouseDrag>();
        Assert.IsNotNull(drag);
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        typeof(MouseDrag).GetField("blockWhenPointerOverUI", flags).SetValue(drag, false);
        drag.SendMessage("OnMouseDown");
        Assert.IsTrue((bool)typeof(MouseDrag).GetField("_dragging", flags).GetValue(drag));
        typeof(MouseDrag).GetMethod("MoveStack", flags).Invoke(drag,
            new object[] { target.transform.position - card.transform.position });
        drag.SendMessage("OnMouseUp");
    }

    [UnityTest] public IEnumerator EquipmentDropReturnsExactSlotAndKeepsDurability()
    {
        var resident = Resident();
        var target = resident.gameObject;
        target.transform.position = Vector3.zero;
        var start = new Vector3(-3, 0, 0);
        Spawn(CardId.Axe, 2);
        var axes = EndingInventory.Cards(CardId.Axe).ToArray();
        axes[0].transform.position = Vector3.right * 4;
        axes[1].transform.position = start;
        DropOn(axes[1], target);
        Assert.AreEqual(WeaponType.Axe, resident.WeaponType);
        Assert.AreSame(axes[0], EndingInventory.Cards(CardId.Axe).Single());
        Assert.IsFalse(axes[1].activeSelf);

        Spawn(CardId.IronShield);
        var armor = EndingInventory.Cards(CardId.IronShield).Single();
        armor.transform.position = start;
        DropOn(armor, target);
        resident.TakeDamage(4);
        Assert.AreEqual(6, resident.ArmorDurability);
        Assert.AreEqual("도끼기사", resident.RoleName);
        Assert.AreEqual("도끼기사", Object.FindObjectOfType<UImanager>().CardNameText.text);

        Spawn(CardId.WoodSword);
        var sword = EndingInventory.Cards(CardId.WoodSword).Single();
        sword.transform.position = start;
        int count = Data.CardCount;
        DropOn(sword, target);
        Assert.AreEqual(WeaponType.WoodSword, resident.WeaponType);
        Assert.AreEqual(6, resident.ArmorDurability);
        Assert.AreEqual(count, Data.CardCount);
        var returned = EndingInventory.Cards(CardId.Axe).Single(c => c != axes[0]);
        Assert.AreEqual(start, returned.transform.position);
        Assert.AreEqual(1, CardStackService.GetCards(target).Count);

        Spawn(CardId.SteelArmor);
        var steel = EndingInventory.Cards(CardId.SteelArmor).Single();
        steel.transform.position = Vector3.right * 2;
        DropOn(steel, target);
        Assert.AreEqual(20, resident.ArmorDurability);
        Assert.AreEqual(1, EndingInventory.Count(CardId.IronShield));
        Assert.AreEqual(0, EndingInventory.Count(CardId.SteelArmor));
        for (var reload = Reload(); reload.MoveNext();) yield return reload.Current;
        Assert.AreEqual(2, EndingInventory.Count(CardId.Axe));
        Assert.IsTrue(EndingInventory.TryUse(CardId.IronShield, Resident(), out var reason), reason);
        Assert.AreEqual(6, Resident().ArmorDurability);
        Assert.AreEqual(WeaponType.WoodSword, Resident().WeaponType);
        Assert.AreEqual(1, EndingInventory.Count(CardId.SteelArmor));
        Assert.AreEqual(0, EndingInventory.Count(CardId.IronShield));
        yield return null;
        Assert.AreEqual("기사", Resident().transform.Find("Card_Alt1_Front/Card name").GetComponent<TMPro.TextMeshPro>().text);
    }

    [UnityTest] public IEnumerator EquipmentStacksAndBlockedDropsKeepTheirCards()
    {
        var resident = Resident();
        resident.transform.position = Vector3.zero;
        Spawn(CardId.Spear, 3);
        var cards = EndingInventory.Cards(CardId.Spear).ToList();
        cards[0].transform.position = Vector3.left * 4;
        CardStackService.RestoreStack(cards);
        var start = cards[2].transform.position;
        CardWorkService.Lock(resident.gameObject);
        DropOn(cards[2], resident.gameObject);
        Assert.AreEqual(start, cards[2].transform.position);
        Assert.AreEqual(WeaponType.None, resident.WeaponType);
        Assert.AreEqual(3, CardStackService.GetCards(cards[0]).Count);
        CardWorkService.Unlock(resident.gameObject);
        DropOn(cards[2], resident.gameObject);
        Assert.AreEqual(WeaponType.Spear, resident.WeaponType);
        Assert.AreEqual(2, CardStackService.GetCards(cards[0]).Count);
        Assert.AreEqual(Vector3.left * 4, cards[0].transform.position);
        DropOn(cards[1], resident.gameObject);
        Assert.AreEqual(2, EndingInventory.Count(CardId.Spear));
        Assert.AreEqual(1, CardStackService.GetCards(resident.gameObject).Count);
        Spawn(CardId.Stone);
        var stone = EndingInventory.Cards(CardId.Stone).Single();
        stone.transform.position = Vector3.right * 4;
        DropOn(stone, resident.gameObject);
        Assert.AreEqual(2, CardStackService.GetCards(resident.gameObject).Count);
        yield return null;
    }

    [UnityTest] public IEnumerator ArmoryWorkReturnsWornArmorAndAllEquipmentCanBeDropped()
    {
        var resident = Resident();
        resident.EquipArmor(ArmorType.Iron);
        resident.TakeDamage(3);
        Spawn(CardId.Armory);
        Spawn(CardId.Wood, 2);
        Spawn(CardId.Branch);
        var stack = new[] { resident.gameObject, EndingInventory.Cards(CardId.Armory).First(),
            EndingInventory.Cards(CardId.Branch).First() }.Concat(EndingInventory.Cards(CardId.Wood).Take(2)).ToArray();
        var workshop = Object.FindObjectOfType<EndingUI>();
        workshop.Open(3);
        Assert.IsTrue(Cards.TryStartCommandFromStack(stack));
        Time.timeScale = 20;
        for (int frame = 0; frame < 1500 && WorkExecution.Instance.CaptureState().Count > 0; frame++) yield return null;
        Time.timeScale = 1;
        Assert.AreEqual(ArmorType.Wood, resident.EquippedArmor);
        Assert.AreEqual(2, workshop.GetComponentsInChildren<UnityEngine.UI.Button>().Count(b => b.name == "수리"));
        var returned = EndingInventory.Cards(CardId.IronShield).Single();
        Assert.AreEqual(7, returned.GetComponent<CardIdentity>().Data.combat.armorDurability);
        CardStackService.Detach(resident.gameObject);
        foreach (var card in Data.Card) card.transform.position = Vector3.left * 5;
        resident.transform.position = Vector3.zero;
        resident.TakeDamage(resident.ArmorDurability);
        foreach (var gear in EquipmentCatalog.All)
        {
            if (gear.Card != CardId.IronShield) Spawn(gear.Card);
            var card = EndingInventory.Cards(gear.Card).Single();
            card.transform.position = Vector3.right * 3;
            DropOn(card, resident.gameObject);
            if (gear.Weapon != WeaponType.None) Assert.AreEqual(gear.Weapon, resident.WeaponType);
            else Assert.AreEqual(gear.Armor, resident.EquippedArmor);
            if (gear.Card == CardId.IronShield) Assert.AreEqual(7, resident.ArmorDurability);
            Assert.IsFalse(card.activeSelf, gear.Card.ToString());
        }
        yield return null;
    }

    [UnityTest] public IEnumerator AllEquipmentChangesPortraitAndTitle()
    {
        var resident = Resident();
        var front = resident.transform.Find("Card_Alt1_Front");
        var label = front.Find("Card name").GetComponent<TMPro.TextMeshPro>();
        var weapons = new[] { "WoodSword", "Spear", "IronSword", "Axe", "WarHammer", "SteelSword" };
        var roles = new[] { "검사", "창병", "검사", "도끼병", "망치병", "검사" };
        var armored = new[] { "기사", "창기사", "기사", "도끼기사", "망치기사", "기사" };
        var armors = new[] { "WoodShield", "IronShield", "SteelArmor" };
        Assert.AreEqual("주민", label.text);
        for (int i = -1; i < weapons.Length; i++)
        {
            if (i >= 0)
            {
                var weapon = (CardId)Enum.Parse(typeof(CardId), weapons[i]);
                Spawn(weapon);
                Assert.IsTrue(EndingInventory.TryUse(weapon, resident, out var reason), reason);
                yield return null;
                Assert.AreEqual(roles[i], label.text);
            }
            foreach (var armor in armors)
            {
                var item = (CardId)Enum.Parse(typeof(CardId), armor);
                Spawn(item);
                Assert.IsTrue(EndingInventory.TryUse(item, resident, out var reason), reason);
                yield return null;
                Assert.AreEqual(i < 0 ? "수비병" : armored[i], label.text);
                foreach (var key in weapons.Concat(armors))
                {
                    var layer = front.Find(key).GetComponent<SpriteRenderer>();
                    Assert.AreEqual(key == armor || (i >= 0 && key == weapons[i]), layer.enabled, key);
                    Assert.AreEqual("Resident" + key, layer.sprite.name);
                }
                resident.TakeDamage(resident.ArmorDurability);
                yield return null;
                Assert.AreEqual(i < 0 ? "주민" : roles[i], label.text);
                Assert.IsFalse(front.Find(armor).GetComponent<SpriteRenderer>().enabled);
            }
        }
    }

    [UnityTest] public IEnumerator NewArmoryRecipesCraftEquipAndReload()
    {
        Spawn(CardId.Armory);
        foreach (var key in new[] { "Spear", "Axe", "WarHammer" })
        {
            var recipe = EndingCatalog.Find("Expansion:" + key);
            Assert.IsNotNull(recipe, key);
            Assert.AreEqual(CardId.Armory, recipe.Station);
            Assert.IsFalse(EndingInventory.CanStart(recipe, out _));
            foreach (var input in recipe.Materials) Spawn(input.Key, input.Value);
            var pile = new[] { Resident().gameObject, EndingInventory.Cards(CardId.Armory).Single() }
                .Concat(recipe.Materials.SelectMany(input => EndingInventory.Cards(input.Key).Take(input.Value))).ToArray();
            Assert.IsTrue(EndingInventory.TryStartFromStack(recipe, pile, out var reason), reason);
            Time.timeScale = 20;
            for (int i = 0; i < 1500 && WorkExecution.Instance.CaptureState().Count > 0; i++) yield return null;
            Time.timeScale = 1;
            Assert.AreEqual(1, EndingInventory.Count(recipe.Output), key);
            Assert.AreEqual(1, EndingInventory.Count(CardId.Armory));
            foreach (var input in recipe.Materials) Assert.AreEqual(0, EndingInventory.Count(input.Key));
            Assert.IsTrue(EndingInventory.TryUse(recipe.Output, Resident(), out reason), reason);
            Assert.AreEqual(0, EndingInventory.Count(recipe.Output));
            Assert.AreEqual(key, Resident().WeaponType.ToString());
        }
        Resident().EquipArmor(ArmorType.Iron);
        for (var reload = Reload(); reload.MoveNext();) yield return reload.Current;
        var face = Resident().transform.Find("Card_Alt1_Front");
        Assert.AreEqual("망치기사", face.Find("Card name").GetComponent<TMPro.TextMeshPro>().text);
        Assert.IsTrue(face.Find("WarHammer").GetComponent<SpriteRenderer>().enabled);
        Assert.IsTrue(face.Find("IronShield").GetComponent<SpriteRenderer>().enabled);
    }

    [UnityTest] public IEnumerator ResidentEquipmentArtFollowsGearAndArmorBreaks()
    {
        var resident = Resident();
        var residentId = resident.GetComponent<CardIdentity>().UniqueId;
        Spawn(CardId.Player);
        var other = EndingInventory.Cards(CardId.Player).Single(go => go != resident.gameObject);
        AssertResidentArt(resident, false, false, false);
        foreach (var id in new[] { CardId.WoodSword, CardId.SteelArmor, CardId.IronSword, CardId.SteelSword })
        {
            Spawn(id);
            Assert.IsTrue(EndingInventory.TryUse(id, resident, out var reason), reason);
            yield return null;
            AssertResidentArt(resident, id == CardId.WoodSword || id == CardId.SteelArmor,
                id == CardId.SteelSword, id != CardId.WoodSword);
            AssertResidentArt(other.GetComponent<ResidentCombatStats>(), false, false, false);
        }

        for (var reload = Reload(); reload.MoveNext();) yield return reload.Current;
        resident = EndingInventory.Cards(CardId.Player)
            .Single(go => go.GetComponent<CardIdentity>().UniqueId == residentId).GetComponent<ResidentCombatStats>();
        AssertResidentArt(resident, false, true, true);
        resident.TakeDamage(resident.ArmorDurability);
        yield return null;
        AssertResidentArt(resident, false, true, false);
        Assert.AreEqual(WeaponType.SteelSword, resident.WeaponType);
    }

    private static void AssertResidentArt(ResidentCombatStats resident, bool wood, bool steel, bool armor)
    {
        var front = resident.transform.Find("Card_Alt1_Front");
        foreach (var pair in new[] { ("WoodSword", wood), ("SteelSword", steel), ("SteelArmor", armor) })
        {
            var layer = front.Find(pair.Item1)?.GetComponent<SpriteRenderer>();
            Assert.IsNotNull(layer, pair.Item1);
            Assert.AreEqual("Resident" + pair.Item1, layer.sprite.name);
            Assert.AreEqual(pair.Item2, layer.enabled, pair.Item1);
        }
    }

    [UnityTest] public IEnumerator MedicineEquipmentAndShopAreConsumedExactlyOnce()
    {
        Spawn(CardId.Medicine,2);Spawn(CardId.SteelSword,2);Spawn(CardId.SteelArmor,2);
        var r=Resident();Assert.IsFalse(EndingInventory.TryUse(CardId.Medicine,r,out _));Assert.AreEqual(2,EndingInventory.Count(CardId.Medicine));
        r.TakeDamage(15);Assert.IsTrue(EndingInventory.TryUse(CardId.Medicine,r,out _));Assert.AreEqual(15,r.CurrentHealth);
        Assert.IsTrue(EndingInventory.TryUse(CardId.SteelSword,r,out _));Assert.AreEqual(14,r.AttackPower);
        Assert.IsFalse(EndingInventory.TryUse(CardId.SteelSword,r,out _));Assert.AreEqual(1,EndingInventory.Count(CardId.SteelSword));
        Assert.IsTrue(EndingInventory.TryUse(CardId.SteelArmor,r,out _));Assert.IsFalse(EndingInventory.TryUse(CardId.SteelArmor,r,out _));
        Data.SetGold(70);Assert.IsTrue(EndingInventory.TryUpgradeShop());Assert.AreEqual(1,Data.storeUpgrade);Assert.AreEqual(50,Data.gold);
        Assert.IsTrue(EndingInventory.TryUpgradeShop());Assert.AreEqual(2,Data.storeUpgrade);Assert.AreEqual(0,Data.gold);
        for(var reload=Reload();reload.MoveNext();)yield return reload.Current;Assert.AreEqual(14,Resident().AttackPower);Assert.AreEqual(15,Resident().CurrentHealth);Assert.AreEqual(20,Resident().ArmorDurability);
    }
    [UnityTest] public IEnumerator PartialBreadProductionResumesWithoutDuplicateAndCannotRefundIngredients()
    {
        Spawn(CardId.Kitchen);Spawn(CardId.Grain,2);
        Assert.IsTrue(EndingInventory.TryStartFromStack(EndingCatalog.Find("Expansion:Bread"),Data.Card.ToArray(),out var reason),reason);
        var state=WorkExecution.Instance.CaptureState().Single();Assert.IsTrue(state.canCancel);
        Time.timeScale=20;
        for(int i=0;i<1000&&EndingInventory.Count(CardId.Bread)==0;i++)yield return null;
        Time.timeScale=0;
        Assert.AreEqual(1,EndingInventory.Count(CardId.Bread));
        Assert.IsFalse(CardWorkService.TryCancelWork(EndingInventory.Cards(CardId.Player).First()));
        for(var reload=Reload();reload.MoveNext();)yield return reload.Current;GameTimeController.ResumeSelectedSpeed();Time.timeScale=20;
        for(int i=0;i<1200&&WorkExecution.Instance.CaptureState().Count>0;i++)yield return null;
        Assert.AreEqual(3,EndingInventory.Count(CardId.Bread));Assert.AreEqual(0,EndingInventory.Count(CardId.Grain));
    }
    [UnityTest] public IEnumerator FeedingUsesFruitBeforeBreadAndLeavesGrainAndHerbs()
    {
        Spawn(CardId.Player,2);Spawn(CardId.Banana);Spawn(CardId.StrawBerry);Spawn(CardId.Bread,2);Spawn(CardId.Grain);Spawn(CardId.Herb);
        Assert.AreEqual(4,Data.FoodCount);DayNightManager.Instance.StartNight();
        bool sawFirst=false,sawSecond=false;
        float deadline = Time.realtimeSinceStartup + 8;
        while (DayNightManager.Instance.IsNightRoutineRunning && Time.realtimeSinceStartup < deadline)
        {
            yield return null;
            if(EndingInventory.Count(CardId.Banana)==0 && EndingInventory.Count(CardId.StrawBerry)==1)
            {sawFirst=true;Assert.AreEqual(2,EndingInventory.Count(CardId.Bread));}
            if(EndingInventory.Count(CardId.StrawBerry)==0 && EndingInventory.Count(CardId.Bread)==2)sawSecond=true;
        }
        Assert.IsTrue(sawFirst);Assert.IsTrue(sawSecond);Assert.AreEqual(1,Data.Day);Assert.AreEqual(3,Data.PlayerCount);
        Assert.AreEqual(GamePhase.Daytime, DayNightManager.Instance.Phase);
        Assert.AreEqual(1,EndingInventory.Count(CardId.Bread));Assert.AreEqual(1,EndingInventory.Count(CardId.Grain));Assert.AreEqual(1,EndingInventory.Count(CardId.Herb));
    }
    [UnityTest] public IEnumerator NightPresentationShowsMealsLossAndRaid()
    {
        Spawn(CardId.Player, 2);
        Spawn(CardId.Tree, 2);
        Spawn(CardId.Wood, 2);
        Spawn(CardId.Banana);
        Spawn(CardId.Bread);
        var residents = EndingInventory.Cards(CardId.Player).ToArray();
        var survivor = residents[2];
        // Set up a clear 16:9 board before capturing the flight and the two different outcomes.
        Camera.main.aspect = 16f / 9f;
        residents[0].transform.position = new Vector3(0, -1.5f, 0);
        residents[1].transform.position = new Vector3(3, -2, 0);
        survivor.transform.position = new Vector3(4, 1.1f, 0);
        EndingInventory.Cards(CardId.Banana).First().transform.position = new Vector3(-4, 1, 0);
        EndingInventory.Cards(CardId.Bread).First().transform.position = new Vector3(-3, -2, 0);
        EndingInventory.Cards(CardId.Tree).First().transform.position = new Vector3(-6, -1.4f, 0);
        EndingInventory.Cards(CardId.Tree).Last().transform.position = new Vector3(6, .3f, 0);
        EndingInventory.Cards(CardId.Wood).First().transform.position = new Vector3(-1.6f, 1.6f, 0);
        EndingInventory.Cards(CardId.Wood).Last().transform.position = new Vector3(1.6f, 1.4f, 0);
        Data.SetDay(1);
        var manager = DayNightManager.Instance;
        manager.StartNight();
        float deadline = Time.realtimeSinceStartup + 9;
        foreach (var stage in new[] { "Sunset banner", "Meal", "Heart", "Hungry", "Night summary", "Sun banner", "Alarm banner" })
        {
            while (!GameObject.Find(stage) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsNotNull(GameObject.Find(stage), stage);
            if (stage == "Meal")
            {
                GameTimeController.RestorePaused(1);
                var icon = GameObject.Find(stage).transform;
                var pos = icon.position;
                yield return Frames(5);
                Assert.AreEqual(pos, icon.position);
                Assert.AreEqual(1, Data.FoodCount);
                GameTimeController.ResumeSelectedSpeed();
            }
            if (stage == "Night summary")
            {
                Assert.IsNotNull(GameObject.Find("음식이 부족해 주민 1명을 잃었습니다"));
                Assert.IsFalse(residents[0].activeSelf);
                Assert.IsTrue(survivor.activeSelf);
            }
            float wait = Time.time + (stage == "Heart" ? .1f : stage == "Night summary" ? .45f : stage == "Hungry" ? .28f : .21f);
            while (Time.time < wait && Time.realtimeSinceStartup < deadline) yield return null;
            CaptureScreen("night-" + stage);
        }
        while (manager.IsNightRoutineRunning && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.AreEqual(GamePhase.Daytime, manager.Phase);
        Assert.AreEqual(2, Data.PlayerCount);
        Assert.AreEqual(0, Data.FoodCount);
        Assert.AreEqual(2, Data.Day);
        Assert.AreEqual(1, Data.EnemyCount);
        Assert.IsNull(GameObject.Find("Night summary"));
    }
    [UnityTest] public IEnumerator AcceleratedNightsCanRepeatAndStopOnStarvation()
    {
        var manager = DayNightManager.Instance;
        Spawn(CardId.StrawBerry);
        GameTimeController.RestorePaused(2);
        GameTimeController.ResumeSelectedSpeed();
        manager.StartNight();
        float deadline = Time.realtimeSinceStartup + 6;
        while (manager.IsNightRoutineRunning && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.AreEqual(1, Data.Day);
        Assert.AreEqual(0, Data.FoodCount);
        Assert.AreEqual(GamePhase.Daytime, manager.Phase);
        GameTimeController.RestorePaused(5);
        GameTimeController.ResumeSelectedSpeed();
        manager.StartNight();
        while (manager.IsNightRoutineRunning && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.AreEqual(GamePhase.GameOver, manager.Phase);
        Assert.AreEqual(1, Data.Day);
        Assert.AreEqual(0, Data.PlayerCount);
        Assert.IsNull(GameObject.Find("Night presentation/Sky"));
        Assert.IsNull(GameObject.Find("Hungry"));
    }
    [UnityTest] public IEnumerator NightEnemiesKeepTheirFacesAndStatsOnReload()
    {
        var day = DayNightManager.Instance;
        var spawn = typeof(DayNightManager).GetMethod("SpawnEnemiesForDay", BindingFlags.NonPublic | BindingFlags.Instance);
        var expected = new[] { "RatEnemy", "BatEnemy", "SnakeEnemy", "BoarEnemy", "WolfEnemy", "DefaultEnemy" };
        GameTimeController.RestorePaused(1);
        foreach (int date in new[] { 2, 7, 14, 21 })
        {
            Data.SetDay(date);
            spawn.Invoke(day, new object[] { Data });
            Assert.AreEqual(date < 7 ? 1 : date < 14 ? 2 : date < 21 ? 4 : 6, Data.EnemyCount);
        }
        var enemies = Object.FindObjectsOfType<EnemyCombatStats>();
        CollectionAssert.AreEquivalent(expected, enemies.Select(e => e.SaveKind));
        foreach (var enemy in enemies)
        {
            enemy.TakeDamage(1);
            enemy.NextAttackDamage();
        }
        var saved = enemies.ToDictionary(e => e.SaveId, e => JsonUtility.ToJson(e.CaptureState()));
        for (var reload = Reload(); reload.MoveNext();) yield return reload.Current;
        var restored = Object.FindObjectsOfType<EnemyCombatStats>();
        CollectionAssert.AreEquivalent(expected, restored.Select(e => e.SaveKind));
        foreach (var enemy in restored)
        {
            Assert.AreEqual(saved[enemy.SaveId], JsonUtility.ToJson(enemy.CaptureState()));
            Assert.IsNotNull(enemy.GetComponent<EnemyAI>());
            var face = enemy.transform.Find("Card_Alt1_Front");
            Assert.AreEqual(enemy.SaveKind, face.Find("Item").GetComponent<SpriteRenderer>().sprite.name);
            Assert.AreEqual(enemy.CurrentHealth.ToString(), face.Find("Health").GetComponent<TMPro.TextMeshPro>().text);
        }
        Assert.Throws<InvalidDataException>(() => DayNightManager.Instance.RestoreEnemy(
            new SavedEnemy { kind = "UnknownEnemy" }, Vector3.zero));
    }

    [UnityTest] public IEnumerator FinalBattleSavesGuardsAndIntermissionAndKeepsArmorDamage()
    {
        PrepareBattle();Spawn(CardId.Medicine,2);
        Assert.IsTrue(Final.TryStart(out var reason),reason);float clock=DayNightManager.Instance.TimeLeft;
        for(int frame=0;frame<5;frame++)yield return null;Assert.AreEqual(clock,DayNightManager.Instance.TimeLeft);
        for(var reload=Reload();reload.MoveNext();)yield return reload.Current;Assert.AreEqual(FinalBattlePhase.Guards,Final.State.phase);Assert.AreEqual(3,Object.FindObjectsOfType<EnemyCombatStats>().Length);
        GameTimeController.ResumeSelectedSpeed();
        foreach(var enemy in Object.FindObjectsOfType<EnemyCombatStats>())enemy.TakeDamage(1000);
        for(int frame=0;frame<10;frame++)yield return null;
        Assert.AreEqual(FinalBattlePhase.Intermission,Final.State.phase);
        Resident().TakeDamage(7);int armor=Resident().ArmorDurability;
        for(var reload=Reload();reload.MoveNext();)yield return reload.Current;Assert.IsTrue(FinalBattleController.IsIntermission);Assert.AreEqual(armor,Resident().ArmorDurability);
        Assert.IsTrue(Final.StartBoss());Assert.AreEqual(armor,Resident().ArmorDurability);
        var boss=Object.FindObjectsOfType<EnemyCombatStats>().Single(e=>e.SaveKind==FinalEnemyView.BossKind);
        Assert.AreEqual(12,boss.NextAttackDamage());Assert.AreEqual(12,boss.NextAttackDamage());
        for(var reload=Reload();reload.MoveNext();)yield return reload.Current;boss=Object.FindObjectsOfType<EnemyCombatStats>().Single(e=>e.SaveKind==FinalEnemyView.BossKind);
        Assert.AreEqual(24,boss.NextAttackDamage());
    }
    [UnityTest] public IEnumerator FinalBattleBlocksSellingEvenIfSaleModeWasEnabledBeforeDeparture()
    {
        PrepareBattle();Spawn(CardId.Wood);Assert.IsTrue(DayNightManager.Instance.TryToggleManualSale());
        Assert.IsTrue(Final.TryStart(out var reason),reason);
        Assert.IsFalse(Cards.TrySellCard(EndingInventory.Cards(CardId.Wood).First()));
        Assert.IsFalse(DayNightManager.Instance.TryToggleManualSale());
        yield return null;
    }
    [UnityTest] public IEnumerator DefeatMenuAndRetryRestorePreBattleAndNewCampaignCannotRetry()
    {
        PrepareBattle();Spawn(CardId.Medicine,2);int count=Data.PlayerCount;
        var checkpoint=GameSaveController.Instance.CaptureState();Assert.IsTrue(Final.TryStart(out var reason),reason);
        DayNightManager.Instance.EnterGameOver();for(int frame=0;frame<3;frame++)yield return null;
        Assert.AreEqual(FinalBattlePhase.Defeated,Final.State.phase);
        GameSessionLauncher.ReturnToMenu();for(int frame=0;frame<10;frame++)yield return null;
        Assert.AreEqual("StartScene",SceneManager.GetActiveScene().name);Assert.IsTrue(GameSaveController.CanRetryFinal(out reason),reason);
        GameSessionLauncher.RetryFinalBattle();for(int frame=0;frame<10;frame++)yield return null;
        Assert.AreEqual(count,Data.PlayerCount);Assert.AreEqual(2,EndingInventory.Count(CardId.Medicine));Assert.IsTrue(GameTimeController.IsPlayerPaused);
        Assert.AreEqual(FinalBattlePhase.Preparation,Final.State.phase);Assert.AreNotEqual(checkpoint.runId,GameSaveController.Instance.CaptureState().runId);
        Assert.AreEqual(checkpoint.campaignId,GameSaveController.Instance.CaptureState().campaignId);
    }
    [UnityTest] public IEnumerator GoldDoesNotClearAndVictoryPersistsWithoutReplayingFinalBattle()
    {
        Spawn(CardId.GoldIngot,10);for(int frame=0;frame<3;frame++)yield return null;Assert.AreEqual(FinalBattlePhase.Preparation,Final.State.phase);
        Assert.IsTrue(GameSaveController.Instance.CreateFinalCheckpoint(out _));
        Final.Restore(new SavedEnding{phase=FinalBattlePhase.Boss,firstBattleWon=true,enemiesDefeated=8});
        GameplayEvents.RaiseBattleFinished(new BattleResult(true,1,0));for(int frame=0;frame<3;frame++)yield return null;
        Assert.AreEqual(FinalBattlePhase.Completed,Final.State.phase);Assert.IsTrue(GameTimeController.IsSimulationPaused);
        Assert.IsTrue(Final.FinishEnding(false));Assert.IsFalse(FinalBattleController.FreezesVillage);
        Assert.IsFalse(File.Exists(GameSaveController.FilePathOverride + ".checkpoint"));
        Assert.IsFalse(File.Exists(GameSaveController.FilePathOverride + ".checkpoint.bak"));
        for(var reload=Reload();reload.MoveNext();)yield return reload.Current;Assert.AreEqual(FinalBattlePhase.Completed,Final.State.phase);Assert.IsTrue(Final.State.endingSeen);
        Assert.IsFalse(Final.CanStart(out _));Assert.IsFalse(GameSaveController.CanRetryFinal(out _));
    }
    private static PointerEventData Pointer(Vector2 point)
    {
        var e = new PointerEventData(EventSystem.current) { position = point };
        var hits = new System.Collections.Generic.List<RaycastResult>();
        EventSystem.current.RaycastAll(e, hits);
        if (hits.Count != 0) e.pointerCurrentRaycast = hits[0];
        return e;
    }

    internal static void DrawCard(Vector2 destination)
    {
        var stall = MerchantStall.Instance;
        var e = Pointer(stall.Deck.position);
        Assert.AreEqual(stall.gameObject, e.pointerCurrentRaycast.gameObject);
        ExecuteEvents.Execute(stall.gameObject, e, ExecuteEvents.pointerDownHandler);
        e = Pointer(destination);
        ExecuteEvents.Execute(stall.gameObject, e, ExecuteEvents.beginDragHandler);
        ExecuteEvents.Execute(stall.gameObject, e, ExecuteEvents.dragHandler);
        ExecuteEvents.Execute(stall.gameObject, e, ExecuteEvents.pointerUpHandler);
        ExecuteEvents.Execute(stall.gameObject, e, ExecuteEvents.endDragHandler);
    }

    [UnityTest] public IEnumerator MerchantDrawAndUpgrade()
    {
        var stall = MerchantStall.Instance;
        Assert.IsNotNull(stall);
        var stand = (RectTransform)stall.transform;
        Assert.AreEqual(288f * .85f, stand.rect.width * stand.localScale.x, .01f);
        Assert.AreEqual(16f, stand.anchoredPosition.x + stand.rect.xMin * stand.localScale.x, .01f);
        Assert.IsNull(GameObject.Find("CardBuy"));
        Assert.IsNull(GameObject.Find("SellBtn"));
        Assert.IsNull(GameObject.Find("Upgrade"));
        var press = Pointer(stall.transform.Find("Merchant").position);
        ExecuteEvents.Execute(stall.gameObject, press, ExecuteEvents.pointerDownHandler);
        ExecuteEvents.Execute(stall.gameObject, press, ExecuteEvents.pointerUpHandler);
        Assert.AreEqual(0, Data.storeUpgrade);
        var pos = new Vector3(-2.5f, .8f, 0f);
        var point = Camera.main.WorldToScreenPoint(pos);
        var random = GameplayRandom.State;
        DrawCard(stall.Basket.position);
        Assert.AreEqual(random, GameplayRandom.State);
        Assert.AreEqual(10, Data.gold);
        Data.SetGold(2);
        DrawCard(point);
        Assert.AreEqual(random, GameplayRandom.State);
        Assert.AreEqual(1, Data.Card.Count);
        Data.SetGold(73);
        ExecuteEvents.Execute(stall.gameObject, press, ExecuteEvents.pointerDownHandler);
        ExecuteEvents.Execute(stall.gameObject, press, ExecuteEvents.pointerUpHandler);
        Assert.AreEqual(0, Data.storeUpgrade);
        DrawCard(point);
        Assert.AreEqual(70, Data.gold);
        Assert.AreEqual(2, Data.Card.Count);
        Assert.Less(Vector3.Distance(pos, Data.Card.Last().transform.position), .01f);
        Spawn(CardId.Tree); Spawn(CardId.Rock); Spawn(CardId.Wood); Spawn(CardId.Banana);
        yield return new WaitForSecondsRealtime(1.6f);
        Assert.AreEqual(1.38f, Data.Card[1].transform.localScale.x, .001f);
        CaptureScreen("merchant-0");
        for (int tier = 1; tier <= 2; tier++)
        {
            var e = Pointer(stall.transform.Find("Merchant").position);
            Assert.AreSame(stall.gameObject, e.pointerCurrentRaycast.gameObject);
            ExecuteEvents.Execute(stall.gameObject, e, ExecuteEvents.pointerDownHandler);
            yield return new WaitForSecondsRealtime(1.1f);
            ExecuteEvents.Execute(stall.gameObject, e, ExecuteEvents.pointerUpHandler);
            Assert.AreEqual(tier, Data.storeUpgrade);
            Assert.AreEqual(tier == 1 ? 50 : 0, Data.gold);
            Assert.AreEqual("Stand" + tier, stall.GetComponent<Image>().sprite.name);
            CaptureScreen("merchant-" + tier);
        }
        Assert.IsFalse(EndingInventory.TryUpgradeShop());
        for (var reload = Reload(); reload.MoveNext();) yield return reload.Current;
        Assert.AreEqual(2, Data.storeUpgrade);
        Assert.AreEqual("Stand2", MerchantStall.Instance.GetComponent<Image>().sprite.name);
    }

    private static void CheckWorkerFront(GameObject worker, int expected)
    {
        var stack = CardStackService.GetCards(worker);
        Assert.AreEqual(expected, stack.Count);
        Assert.AreSame(worker, stack[0]);
        CheckStackCount(worker, expected);
        for (int i = 1; i < stack.Count; i++)
        {
            var step = stack[i].transform.position - stack[i - 1].transform.position;
            Assert.AreEqual(0f, step.x, .001f);
            Assert.That(step.y, Is.InRange(.1f, .3f));
            Assert.Greater(step.z, 0f);
            CheckStackCount(stack[i], 0);
        }
        var meter = worker.transform.Find("WorkProgressCanvas/WorkProgressSlider");
        Assert.IsTrue(meter.gameObject.activeInHierarchy);
        Assert.Greater(meter.position.y, stack.Last().transform.position.y + .93f);
        Assert.Less(Camera.main.WorldToViewportPoint(meter.position).y, 1f);
        Assert.IsTrue(meter.Find("Work tool").GetComponent<Image>().sprite);
    }

    private void DropRecipe(EndingRecipe recipe, GameObject worker)
    {
        var inputs = recipe.Materials.SelectMany(p => EndingInventory.Cards(p.Key, true).Take(p.Value)).ToList();
        if (recipe.Station.HasValue) inputs.Insert(0, EndingInventory.Cards(recipe.Station.Value, true).First());
        inputs[0].transform.position = Vector3.zero;
        if (inputs.Count > 1) CardStackService.RestoreStack(inputs);
        worker.transform.position = Vector3.right * 5;
        DropOn(worker, inputs.Last());
    }

    private static void MoveAssignedWorker(GameObject worker, Vector3 destination)
    {
        var drag = BeginCardDrag(worker);
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        Assert.IsTrue((bool)typeof(MouseDrag).GetField("_dragging", flags).GetValue(drag));
        typeof(MouseDrag).GetMethod("MoveStack", flags).Invoke(drag, new object[] { destination - worker.transform.position });
        typeof(MouseDrag).GetMethod("ReleaseAt", flags).Invoke(drag,
            new object[] { (Vector2)Camera.main.WorldToScreenPoint(destination) });
    }

    [UnityTest] public IEnumerator BuildBothStationsAndMoveTheWorkerBetweenThem()
    {
        var worker = Resident().gameObject;
        foreach (string key in new[] { "LoggingCamp", "Quarry" })
        {
            var recipe = EndingCatalog.Find("Expansion:" + key);
            Assert.AreEqual(20, recipe.Duration);
            Spawn(key == "LoggingCamp" ? CardId.Wood : CardId.Stone, 3);
            Spawn(CardId.Branch, 2);
            DropRecipe(recipe, worker);
            Assert.IsFalse(worker.GetComponent<MouseDrag>().enabled, "Building construction stays locked.");
            Time.timeScale = 20;
            float end = Time.realtimeSinceStartup + 5;
            while (Data.Woker == 0 && Time.realtimeSinceStartup < end) yield return null;
            Assert.AreEqual(1, Data.Woker);
            Assert.AreEqual(0, Data.BranchCard + Data.WoodCard + Data.StoneCard);
            yield return new WaitForSecondsRealtime(.5f);
            var building = EndingInventory.Cards(recipe.Output).Single();
            building.transform.position = Vector3.right * (key == "LoggingCamp" ? -3 : 3);
        }
        var camp = EndingInventory.Cards(CardId.LoggingCamp).Single();
        var quarry = EndingInventory.Cards(CardId.Quarry).Single();
        Assert.AreEqual(2, Data.CardCount);
        DropOn(worker, camp);
        CheckWorkerFront(worker, 2);
        Assert.AreEqual(0, Data.Woker);
        Assert.IsTrue(worker.GetComponent<MouseDrag>().enabled);
        Assert.IsFalse(camp.GetComponent<MouseDrag>().enabled);
        var job = WorkExecution.Instance.CaptureState().Single();
        Assert.AreEqual(8, job.remaining);
        float deadline = Time.realtimeSinceStartup + 6;
        while (Data.WoodCard < 2 && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.AreEqual(2, Data.WoodCard);
        var secondCycle = WorkExecution.Instance.CaptureState().Single();
        Assert.AreEqual(job.id, secondCycle.id);
        MoveAssignedWorker(worker, worker.transform.position);
        Assert.AreEqual(secondCycle.remaining, WorkExecution.Instance.CaptureState().Single().remaining);
        var campPosition = (Vector2)camp.transform.position;
        MoveAssignedWorker(worker, quarry.transform.position);
        Assert.AreEqual(campPosition, (Vector2)camp.transform.position);
        Assert.IsFalse(CardWorkService.IsLocked(camp));
        Assert.IsTrue(CardWorkService.IsLocked(quarry));
        Assert.AreEqual("Expansion:Quarrying", WorkExecution.Instance.CaptureState().Single().action);
        while (Data.StoneCard < 2 && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.AreEqual(2, Data.StoneCard);
        var quarryPosition = (Vector2)quarry.transform.position;
        MoveAssignedWorker(worker, Vector3.up * 3);
        Assert.AreEqual(quarryPosition, (Vector2)quarry.transform.position);
        Assert.IsEmpty(WorkExecution.Instance.CaptureState());
        Assert.AreEqual(1, Data.Woker);
        Assert.AreEqual(0, CardWorkService.ActiveWorkCardCount);
        Assert.IsFalse(worker.transform.Find("WorkProgressCanvas/WorkProgressSlider").gameObject.activeSelf);
        float time = Time.time + 12;
        while (Time.time < time && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.GreaterOrEqual(Time.time, time);
        Assert.AreEqual(2, Data.WoodCard);
        Assert.AreEqual(2, Data.StoneCard);
        DropOn(worker, camp);
        Assert.IsTrue(CardWorkService.TryCancelWork(worker));
        Assert.AreEqual(1, Data.Woker);
    }

    [UnityTest] public IEnumerator ContinuousProductionPausesAtCapacityAndRestoresThePartialCycle()
    {
        Spawn(CardId.Quarry);
        var worker = Resident().gameObject;
        var quarry = EndingInventory.Cards(CardId.Quarry).Single();
        quarry.transform.position = Vector3.left * 2;
        DropOn(worker, quarry);
        Data.SetCardLimit(2);
        Time.timeScale = 10;
        float deadline = Time.realtimeSinceStartup + 6;
        while (Data.StoneCard < 1 && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.AreEqual(2, Data.CardCount);
        var state = WorkExecution.Instance.CaptureState().Single();
        Assert.IsTrue(state.canCancel);
        Assert.AreEqual(0, state.produced);
        Assert.AreEqual(8, state.remaining);
        var invalid = SaveCopy.Of(state);
        invalid.produced = 1;
        Assert.Throws<InvalidDataException>(() => WorkExecution.ValidateDefinition(invalid));
        yield return new WaitForSecondsRealtime(1.15f);
        Assert.AreEqual(1, Data.StoneCard);
        Assert.AreEqual(state.remaining, WorkExecution.Instance.CaptureState().Single().remaining);
        Assert.IsTrue(DayNightManager.Instance.TryToggleManualSale());
        Assert.IsTrue(Cards.TrySellCard(EndingInventory.Cards(CardId.Stone).Single()));
        Assert.IsTrue(DayNightManager.Instance.TryToggleManualSale());
        while (WorkExecution.Instance.CaptureState().Single().remaining > 6 && Time.realtimeSinceStartup < deadline)
            yield return null;
        GameTimeController.RestorePaused(5);
        var partial = WorkExecution.Instance.CaptureState().Single();
        Assert.That(partial.remaining, Is.InRange(5f, 6f));
        for (var reload = Reload(); reload.MoveNext();) yield return reload.Current;
        Assert.AreEqual(partial.remaining, WorkExecution.Instance.CaptureState().Single().remaining);
        Assert.AreEqual(0, Data.Woker);
        Assert.AreEqual(0, Data.StoneCard);
        worker = Resident().gameObject;
        CheckWorkerFront(worker, 2);
        GameTimeController.ResumeSelectedSpeed();
        deadline = Time.realtimeSinceStartup + 5;
        while (Data.StoneCard == 0 && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.AreEqual(1, Data.StoneCard);
        MoveAssignedWorker(worker, Vector3.up * 3);
        Assert.AreEqual(1, Data.Woker);
        Assert.IsEmpty(WorkExecution.Instance.CaptureState());
        Assert.AreEqual(1, EndingInventory.Count(CardId.Quarry));
    }

    [UnityTest] public IEnumerator ParallelStationsShareLastSlotAndWaitThroughNight()
    {
        Spawn(CardId.Player);
        Spawn(CardId.LoggingCamp);
        Spawn(CardId.Quarry);
        Spawn(CardId.Banana, 2);
        var workers = EndingInventory.Cards(CardId.Player).ToArray();
        var camp = EndingInventory.Cards(CardId.LoggingCamp).Single();
        var quarry = EndingInventory.Cards(CardId.Quarry).Single();
        camp.transform.position = Vector3.left * 3;
        quarry.transform.position = Vector3.right * 3;
        foreach (var food in EndingInventory.Cards(CardId.Banana)) food.transform.position = Vector3.down * 3;
        workers[0].transform.position = Vector3.left;
        workers[1].transform.position = Vector3.right;
        DropOn(workers[0], camp);
        DropOn(workers[1], quarry);
        Assert.AreEqual(0, Data.Woker);
        Data.SetCardLimit(5);
        GameTimeController.RestorePaused(5);
        GameTimeController.ResumeSelectedSpeed();
        float deadline = Time.realtimeSinceStartup + 9;
        while (Data.CardCount < 5 && Time.realtimeSinceStartup < deadline) yield return null;
        yield return null;
        Assert.AreEqual(5, Data.CardCount);
        Assert.AreEqual(1, Data.WoodCard + Data.StoneCard);
        var beforeNight = WorkExecution.Instance.CaptureState();
        var night = DayNightManager.Instance;
        night.StartNight();
        while (night.IsNightRoutineRunning && Time.realtimeSinceStartup < deadline)
        {
            Assert.AreEqual(1, Data.WoodCard + Data.StoneCard);
            CollectionAssert.AreEqual(beforeNight.Select(w => w.remaining),
                WorkExecution.Instance.CaptureState().Select(w => w.remaining));
            yield return null;
        }
        Assert.AreEqual(GamePhase.Daytime, night.Phase);
        while (Data.WoodCard + Data.StoneCard < 3 && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.AreEqual(3, Data.WoodCard + Data.StoneCard);
        Assert.GreaterOrEqual(Data.StoneCard, 1);
        Assert.GreaterOrEqual(Data.WoodCard, 1);
        Assert.AreEqual(0, Data.Woker);
        Assert.AreEqual(2, WorkExecution.Instance.CaptureState().Count);
    }

    [UnityTest] public IEnumerator EveryBuildingProductionAndGearRecipeStartsFromItsOwnPile()
    {
        var worker = Resident().gameObject;
        int choices = 0;
        foreach (var recipe in EndingCatalog.StackRecipes)
        {
            Data.storeUpgrade = 0;
            Final.State.firstBattleWon = recipe.Key == "Beacon";
            if (recipe.Key == "Infirmary")
            {
                Spawn(CardId.Kitchen);
                EndingInventory.Cards(CardId.Kitchen).Single().transform.position = Vector3.left * 4;
            }
            if (recipe.Station.HasValue) Spawn(recipe.Station.Value);
            foreach (var pair in recipe.Materials) Spawn(pair.Key, pair.Value);
            DropRecipe(recipe, worker);
            var option = GameObject.Find("Choose " + recipe.Key);
            if (option)
            {
                choices++;
                Assert.IsEmpty(WorkExecution.Instance.CaptureState(), recipe.Key);
                Assert.AreEqual(1, Data.Woker);
                Assert.IsFalse(CardWorkService.IsAnyLocked(Data.Card));
                option.GetComponent<Button>().onClick.Invoke();
            }
            var jobs = WorkExecution.Instance.CaptureState();
            Assert.AreEqual(1, jobs.Count, recipe.Key);
            var job = jobs.Single();
            Assert.AreEqual(recipe.Duration, job.duration);
            CollectionAssert.AreEqual(recipe.Outputs, job.outputs, recipe.Key);
            Assert.AreEqual(recipe.Materials.Values.Sum(), job.materials.Count);
            Assert.AreEqual(recipe.Station.HasValue, !string.IsNullOrEmpty(job.target));
            Assert.AreEqual(0, Data.Woker);
            CheckWorkerFront(worker, 1 + job.materials.Count + (recipe.Station.HasValue ? 1 : 0));
            Assert.IsTrue(CardWorkService.TryCancelWork(worker), recipe.Key);
            Assert.AreEqual(1, Data.Woker);
            Assert.IsEmpty(WorkExecution.Instance.CaptureState());
            foreach (var card in Data.Card.Where(c => c != worker).ToArray())
                Assert.IsTrue(EndingInventory.Remove(card));
        }
        Assert.AreEqual(6, choices);
        yield return null;
    }

    [UnityTest] public IEnumerator KitchenConsumesOnlyDroppedCardsAndSurvivesReload()
    {
        var other = Resident().gameObject;
        other.transform.position = Vector3.left * 5;
        Spawn(CardId.Player);
        var worker = EndingInventory.Cards(CardId.Player).Last();
        Spawn(CardId.Wood, 3);
        Spawn(CardId.Stone, 2);
        Spawn(CardId.IronIngot, 2);
        var spare = EndingInventory.Cards(CardId.Wood).First();
        spare.transform.position = Vector3.up * 3;
        var inputs = Data.Card.Where(c => c != worker && c != other && c != spare).ToList();
        var ids = inputs.Select(c => c.GetComponent<CardIdentity>().UniqueId).ToArray();
        inputs[0].transform.position = Vector3.zero;
        CardStackService.RestoreStack(inputs);
        worker.transform.position = Vector3.right * 4;
        DropOn(worker, inputs.Last());
        var job = WorkExecution.Instance.CaptureState().Single();
        Assert.AreEqual("Expansion:Kitchen", job.action);
        Assert.AreEqual(30, job.duration);
        Assert.AreEqual(worker.GetComponent<CardIdentity>().UniqueId, job.residents.Single());
        CollectionAssert.AreEquivalent(ids, job.materials);
        Assert.IsFalse(CardWorkService.IsLocked(other));
        Assert.IsFalse(CardWorkService.IsLocked(spare));
        Assert.AreEqual(1, Data.Woker);
        CheckWorkerFront(worker, 7);
        for (var reload = Reload(); reload.MoveNext();) yield return reload.Current;
        CollectionAssert.AreEquivalent(ids, WorkExecution.Instance.CaptureState().Single().materials);
        GameTimeController.ResumeSelectedSpeed();
        Time.timeScale = 20;
        float deadline = Time.realtimeSinceStartup + 6;
        while (Data.KitchenCard == 0 && Time.realtimeSinceStartup < deadline) yield return null;
        Time.timeScale = 1;
        Assert.AreEqual(1, Data.KitchenCard);
        Assert.AreEqual(1, Data.WoodCard);
        Assert.AreEqual(0, Data.StoneCard + Data.IronIngotCard);
        Assert.AreEqual(2, Data.Woker);
        var kitchen = EndingInventory.Cards(CardId.Kitchen).Single();
        Assert.IsTrue(kitchen.GetComponent<CardOutputFlight>());
        yield return new WaitForSecondsRealtime(1.1f);
        Spawn(CardId.Grain, 2);
        DropRecipe(EndingCatalog.Find("Expansion:Bread"), Resident().gameObject);
        Assert.AreEqual("Expansion:Bread", WorkExecution.Instance.CaptureState().Single().action);
        Time.timeScale = 10;
        deadline = Time.realtimeSinceStartup + 6;
        while (Data.Woker < 2 && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.AreEqual(3, EndingInventory.Count(CardId.Bread));
        Assert.AreEqual(0, EndingInventory.Count(CardId.Grain));
        Assert.IsTrue(kitchen.activeSelf);
        Assert.IsFalse(CardWorkService.IsLocked(kitchen));
    }

    [UnityTest] public IEnumerator RecipeChoiceRechecksPileAndBrickFactoryOnlyTakesStone()
    {
        var worker = Resident().gameObject;
        Spawn(CardId.Armory);
        Spawn(CardId.Wood, 2);
        Spawn(CardId.Branch);
        var recipe = EndingCatalog.Find("Expansion:WoodSword");
        DropRecipe(recipe, worker);
        var button = GameObject.Find("Choose WoodSword").GetComponent<Button>();
        var branch = EndingInventory.Cards(CardId.Branch).Single();
        CardStackService.Detach(branch);
        branch.transform.position = Vector3.right * 4;
        button.onClick.Invoke();
        Assert.IsEmpty(WorkExecution.Instance.CaptureState());
        Assert.AreEqual(1, Data.BranchCard);
        DropOn(branch, worker);
        var choice = Object.FindObjectOfType<StackRecipeChoice>();
        choice.Close();
        Assert.IsFalse(CardWorkService.IsLocked(worker));
        Assert.IsTrue(CardStackService.TryMergeWithMatchingCard(worker));
        var shield = GameObject.Find("Choose WoodArmor").GetComponent<Button>();
        shield.onClick.Invoke();
        shield.onClick.Invoke();
        Assert.AreEqual("Expansion:WoodArmor", WorkExecution.Instance.CaptureState().Single().action);
        Time.timeScale = 5;
        float deadline = Time.realtimeSinceStartup + 5;
        while (Data.Woker == 0 && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.AreEqual(1, EndingInventory.Count(CardId.WoodShield));
        Assert.AreEqual(0, EndingInventory.Count(CardId.WoodSword));
        Assert.AreEqual(0, Data.WoodCard + Data.BranchCard);
        Assert.IsFalse(GameObject.Find("Recipe choice"));
        CardStackService.Detach(worker);
        EndingInventory.Cards(CardId.Armory).Single().transform.position = Vector3.left * 4;
        Spawn(CardId.Mine);
        Data.storeUpgrade = 0;
        var factory = EndingInventory.Cards(CardId.Mine).Single();
        factory.transform.position = Vector3.zero;
        worker.transform.position = Vector3.right * 4;
        DropOn(worker, factory);
        Assert.AreEqual(2, CardStackService.GetCards(worker).Count);
        Assert.IsEmpty(WorkExecution.Instance.CaptureState());
        Data.storeUpgrade = 2;
        CardStackService.TryMergeWithMatchingCard(worker);
        Assert.IsFalse(GameObject.Find("Recipe choice"));
        Assert.IsEmpty(WorkExecution.Instance.CaptureState());
        Spawn(CardId.Stone, 2);
        var stones = EndingInventory.Cards(CardId.Stone).ToList();
        stones[0].transform.position = Vector3.right * 4;
        CardStackService.RestoreStack(stones);
        DropOn(stones.Last(), worker);
        Assert.AreEqual(nameof(MineToBrickCommand), WorkExecution.Instance.CaptureState().Single().action);
        deadline = Time.realtimeSinceStartup + 5;
        while (Data.BrickCard == 0 && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.AreEqual(1, Data.BrickCard);
        Assert.AreEqual(0, Data.StoneCard);
        Assert.AreEqual(1, Data.MineCard);
        Assert.AreEqual(0, Data.IronCard + Data.GoldCard);
    }

    [UnityTest] public IEnumerator GuidesListKitchenAndNeverStartWork()
    {
        var guide = Object.FindObjectOfType<UImanager>();
        guide.CraftUiBtn();
        yield return null;
        var list = GameObject.Find("RuntimeRecipeList");
        Assert.IsNotNull(list);
        int recipes = 0;
        foreach (string tab in new[] { "기본", "건설", "생산", "장비" })
        {
            list.GetComponentsInChildren<Button>().Single(b => b.name == tab).onClick.Invoke();
            var entries = list.GetComponentsInChildren<Button>().Where(b => b.name.EndsWith("Button") &&
                b.name != "RecipeCloseButton").ToArray();
            recipes += entries.Length;
            foreach (var entry in entries) entry.onClick.Invoke();
            if (tab == "건설") Assert.IsTrue(entries.Any(b => b.name == "주방Button"));
        }
        Assert.AreEqual(42, recipes);
        guide.CraftUiCloseBtn();
        var workshop = Object.FindObjectOfType<EndingUI>();
        for (int i = 0; i <= 1; i++)
        {
            workshop.Open(i);
            yield return null;
            Assert.IsFalse(workshop.GetComponentsInChildren<Button>().Any(b => b.name == "제작"));
            Assert.IsFalse(workshop.GetComponentsInChildren<TMPro.TextMeshProUGUI>().Any(t => t.text == "제작 시작"));
        }
        Assert.IsEmpty(WorkExecution.Instance.CaptureState());
    }

    [UnityTest] public IEnumerator BasicGuideRecipesStillStartByDroppingTheWorker()
    {
        var worker = Resident().gameObject;
        Data.SetGold(30);
        void Check(string action, params CardId[] inputs)
        {
            foreach (var kind in inputs) Spawn(kind);
            var pile = Data.Card.Where(c => c != worker).ToList();
            pile[0].transform.position = Vector3.zero;
            if (pile.Count > 1) CardStackService.RestoreStack(pile);
            worker.transform.position = Vector3.right * 4;
            DropOn(worker, pile.Last());
            var jobs = WorkExecution.Instance.CaptureState();
            Assert.AreEqual(1, jobs.Count, action);
            Assert.AreEqual(action, jobs.Single().action);
            // End this test case without advancing the day or granting outputs.
            CardWorkService.ResetSession();
            CardStackService.ResetSession();
            foreach (var card in pile) Assert.IsTrue(EndingInventory.Remove(card));
            WorkExecution.RefreshWorkers();
        }
        Check(nameof(TreeToWoodCommand), CardId.Tree);
        Check(nameof(RockToStoneCommand), CardId.Rock);
        Check(nameof(IronVeinToIronCommand), CardId.IronVein);
        Check(nameof(GoldVeinToGoldCommand), CardId.GoldVein);
        Check(nameof(WoodToBranchCommand), CardId.Wood);
        Check(nameof(BananaTreeToBananaCommand), CardId.BananaTree);
        Check(nameof(StrawberryTreeToStrawberryCommand), CardId.StrawBerryTree);
        Check(nameof(TimberToPanelCommand), CardId.Timber, CardId.Wood, CardId.Wood, CardId.Branch);
        Check(nameof(MineToBrickCommand), CardId.Mine, CardId.Stone, CardId.Stone);
        Check(nameof(ForgeIronCommand), CardId.Forge, CardId.Wood, CardId.Wood, CardId.Branch, CardId.Branch, CardId.Iron);
        Check(nameof(ForgeGoldCommand), CardId.Forge, CardId.Wood, CardId.Wood, CardId.Branch, CardId.Gold);
        Check(nameof(HouseSpawnPlayerCommand), CardId.House, CardId.Player);
        Assert.AreEqual(24, Data.gold);
        yield return null;
    }

    [UnityTest] public IEnumerator StackRecipesRejectSpareCardsAndRespectConstructionRequirements()
    {
        var craft = Object.FindObjectOfType<CraftManager>();
        var worker = Resident().gameObject;
        Spawn(CardId.Wood, 3);
        Spawn(CardId.Stone, 2);
        Spawn(CardId.IronIngot, 2);
        var all = Data.Card.ToList();
        Assert.IsFalse(craft.TryStartWorkFromStack(all), "Spare wood must prevent a kitchen.");
        all.Remove(EndingInventory.Cards(CardId.Wood).First());
        var iron = EndingInventory.Cards(CardId.IronIngot).First();
        Assert.IsFalse(craft.TryStartWorkFromStack(all.Where(c => c != iron).ToList()));
        CardWorkService.Lock(iron);
        Assert.IsFalse(craft.TryStartWorkFromStack(all));
        CardWorkService.Unlock(iron);
        Assert.IsEmpty(WorkExecution.Instance.CaptureState());
        Assert.AreEqual(1, Data.Woker);
        foreach (var card in Data.Card.Where(c => c != worker).ToArray()) EndingInventory.Remove(card);

        foreach (string key in new[] { "Infirmary", "Beacon" })
        {
            var recipe = EndingCatalog.Find("Expansion:" + key);
            foreach (var material in recipe.Materials) Spawn(material.Key, material.Value);
            DropRecipe(recipe, worker);
            Assert.IsEmpty(WorkExecution.Instance.CaptureState(), key);
            Assert.IsFalse(CardWorkService.IsLocked(worker));
            if (key == "Infirmary")
            {
                Spawn(CardId.Kitchen);
                EndingInventory.Cards(CardId.Kitchen).Single().transform.position = Vector3.left * 4;
            }
            else Final.State.firstBattleWon = true;
            Assert.IsTrue(CardStackService.TryMergeWithMatchingCard(worker));
            Assert.AreEqual("Expansion:" + key, WorkExecution.Instance.CaptureState().Single().action);
            Assert.IsTrue(CardWorkService.TryCancelWork(worker));
            foreach (var card in Data.Card.Where(c => c != worker).ToArray()) EndingInventory.Remove(card);
        }
        yield return null;
    }

    [UnityTest] public IEnumerator CraftStackKeepsWorkerInFrontAfterReload()
    {
        Spawn(CardId.Wood, 3);
        Spawn(CardId.Stone);
        var worker = Resident().gameObject;
        worker.transform.position = Vector3.up * Camera.main.orthographicSize;
        Assert.IsTrue(Object.FindObjectOfType<CraftManager>().TryStartWorkFromStack(Data.Card.ToArray()));
        CheckWorkerFront(worker, 5);
        Time.timeScale = 5;
        float deadline = Time.realtimeSinceStartup + 3;
        float stop = Time.time + 1.5f;
        while (Time.time < stop && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.GreaterOrEqual(Time.time, stop);
        Time.timeScale = 1;
        for (var reload = Reload(); reload.MoveNext();) yield return reload.Current;
        worker = Resident().gameObject;
        CheckWorkerFront(worker, 5);
        Assert.IsFalse(worker.GetComponent<CardWorkEffects>().enabled, "Reload must not replay a tool strike.");
        GameTimeController.ResumeSelectedSpeed();
        Assert.IsTrue(CardWorkService.TryCancelWork(worker));
        Assert.IsFalse(worker.transform.Find("WorkProgressCanvas/WorkProgressSlider").gameObject.activeSelf);
        Assert.IsFalse(CardWorkService.IsLocked(worker));
    }

    [UnityTest] public IEnumerator HarvestFliesFromWorkerAndStacksAtLanding()
    {
        Spawn(CardId.Tree);
        var tree = EndingInventory.Cards(CardId.Tree).Single();
        var worker = Resident().gameObject;
        tree.transform.position = Vector3.left;
        worker.transform.position = Vector3.right * 3;
        DropOn(worker, tree);
        CheckWorkerFront(worker, 2);
        var origin = worker.transform.position;
        Time.timeScale = 2;
        float deadline = Time.realtimeSinceStartup + 5;
        while (Data.WoodCard == 0 && Time.realtimeSinceStartup < deadline) yield return null;
        var wood = EndingInventory.Cards(CardId.Wood).Single();
        var face = wood.transform.Find("Card_Alt1_Front");
        Assert.IsTrue(wood.GetComponent<CardOutputFlight>().isActiveAndEnabled);
        Assert.Less(Vector2.Distance(origin, face.position), 1f);
        Assert.That(Vector2.Distance(origin, wood.transform.position), Is.InRange(1.38f, 3f));
        Assert.AreEqual(1, WorkExecution.Instance.CaptureState().Single().produced);
        Assert.IsTrue(GameSaveController.Instance.SaveNow());
        while (Data.WoodCard < 2 && Time.realtimeSinceStartup < deadline) yield return null;
        Time.timeScale = 1;
        yield return new WaitForSecondsRealtime(1.1f);
        Assert.AreEqual(2, Data.WoodCard);
        Assert.AreEqual(Vector3.zero, face.localPosition);
        var pile = CardStackService.GetCards(wood);
        Assert.AreEqual(2, pile.Count);
        CheckStackCount(pile.Last(), 2);
        Assert.IsFalse(CardWorkService.IsLocked(worker));
    }

    [UnityTest] public IEnumerator DroppingTreesDuringHarvestExtendsTheSameJobAcrossReload()
    {
        Spawn(CardId.Tree);
        var worker = Resident().gameObject;
        var tree = EndingInventory.Cards(CardId.Tree).Single();
        tree.transform.position = Vector3.left;
        DropOn(worker, tree);
        Time.timeScale = 5;
        float deadline = Time.realtimeSinceStartup + 5;
        while (Data.WoodCard < 1 && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.AreEqual(1, Data.WoodCard);
        var before = WorkExecution.Instance.CaptureState().Single();
        var slider = worker.GetComponentInChildren<Slider>();
        float progress = slider.value;
        Spawn(CardId.Tree);
        var extra = EndingInventory.Cards(CardId.Tree).Last();
        var extraId = extra.GetComponent<CardIdentity>().UniqueId;
        extra.transform.position = Vector3.right * 4;
        DropOn(extra, worker);
        var after = WorkExecution.Instance.CaptureState().Single();
        CollectionAssert.AreEqual(new[] { extraId }, after.queuedTargets);
        Assert.AreEqual(before.id, after.id);
        Assert.AreEqual(before.target, after.target);
        Assert.AreEqual(before.remaining, after.remaining);
        Assert.AreEqual(1, after.produced);
        Assert.AreEqual(progress, slider.value);
        Assert.AreEqual(0, Data.Woker);
        Assert.IsTrue(CardWorkService.IsLocked(extra));
        CheckWorkerFront(worker, 3);

        GameTimeController.RestorePaused(5);
        for (var reload = Reload(); reload.MoveNext();) yield return reload.Current;
        worker = Resident().gameObject;
        CheckWorkerFront(worker, 3);
        extra = CardStackService.GetCards(worker).Last();
        Assert.AreEqual(extraId, extra.GetComponent<CardIdentity>().UniqueId);
        Spawn(CardId.Tree, 2);
        var pair = EndingInventory.Cards(CardId.Tree, true).ToList();
        pair[0].transform.position = Vector3.right * 4;
        CardStackService.RestoreStack(pair);
        DropOn(pair.Last(), extra);
        CheckWorkerFront(worker, 5);
        var extended = WorkExecution.Instance.CaptureState().Single();
        CollectionAssert.AreEqual(new[] { extraId }.Concat(pair.Select(c => c.GetComponent<CardIdentity>().UniqueId)),
            extended.queuedTargets);
        Assert.AreEqual(before.remaining, extended.remaining);
        Assert.IsTrue(pair.All(CardWorkService.IsLocked));
        Assert.IsTrue(GameSaveController.Instance.SaveNow());
        GameTimeController.ResumeSelectedSpeed();
        deadline = Time.realtimeSinceStartup + 7;
        while (Data.TreeCard == 4 && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.AreEqual(extraId, WorkExecution.Instance.CaptureState().Single().target);
        Assert.AreEqual(2, Data.WoodCard);
        while (Data.TreeCard > 1 && Time.realtimeSinceStartup < deadline) yield return null;
        // Undoing a partly consumed pile must not pull the last tree away from its worker.
        var history = Object.FindObjectOfType<CommandManager>();
        Assert.IsTrue(history.CanUndo);
        history.Undo();
        CheckWorkerFront(worker, 2);
        history.Redo();
        CheckWorkerFront(worker, 2);
        while (Data.TreeCard > 0 && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.AreEqual(0, Data.TreeCard);
        Assert.AreEqual(8, Data.WoodCard);
        Assert.AreEqual(1, Data.Woker);
        Assert.AreEqual(0, CardWorkService.ActiveWorkCardCount);
        Assert.IsEmpty(WorkExecution.Instance.CaptureState());
    }

    [UnityTest] public IEnumerator HarvestExtensionRequiresDirectDropOfMatchingSources()
    {
        Spawn(CardId.Player);
        Spawn(CardId.Tree, 2);
        Spawn(CardId.Wood, 2);
        Spawn(CardId.Rock);
        var workers = EndingInventory.Cards(CardId.Player).ToArray();
        var trees = EndingInventory.Cards(CardId.Tree).ToArray();
        var wood = EndingInventory.Cards(CardId.Wood).ToArray();
        var rock = EndingInventory.Cards(CardId.Rock).Single();
        workers[0].transform.position = Vector3.left * 2;
        workers[1].transform.position = Vector3.right * 2;
        Assert.IsTrue(Cards.TryStartCommandFromStack(new[] { workers[0], trees[0] }));
        Assert.IsTrue(Cards.TryStartCommandFromStack(new[] { workers[1], wood[0] }));
        trees[1].transform.position = workers[0].transform.position + Vector3.left * 1.1f;
        wood[1].transform.position = Vector3.right * 5;
        rock.transform.position = Vector3.up * 3;
        yield return new WaitForSecondsRealtime(.35f);
        Assert.IsFalse(CardWorkService.IsLocked(trees[1]));
        DropOn(wood[1], workers[1]);
        Assert.IsFalse(CardWorkService.IsLocked(wood[1]));
        DropOn(rock, workers[0]);
        Assert.IsFalse(CardWorkService.IsLocked(rock));
        CardStackService.RestoreStack(new System.Collections.Generic.List<GameObject> { trees[1], rock });
        DropOn(trees[1], trees[0]);
        Assert.AreEqual(2, CardStackService.GetCards(rock).Count);
        Assert.IsTrue(WorkExecution.Instance.CaptureState().All(j => j.queuedTargets.Count == 0));
        CheckWorkerFront(workers[0], 2);
        CheckWorkerFront(workers[1], 2);

        CardStackService.Detach(rock);
        Spawn(CardId.Player);
        Spawn(CardId.Rock);
        var miner = EndingInventory.Cards(CardId.Player, true).Single();
        miner.transform.position = new Vector3(4, 2, 0);
        var deposit = EndingInventory.Cards(CardId.Rock).Single(c => c != rock);
        Assert.IsTrue(Cards.TryStartCommandFromStack(new[] { miner, deposit }));
        DropOn(rock, miner);
        var updated = WorkExecution.Instance.CaptureState().Single(j => j.queuedTargets.Count > 0);
        Assert.AreEqual(nameof(RockToStoneCommand), updated.action);
        Assert.AreEqual(rock.GetComponent<CardIdentity>().UniqueId, updated.queuedTargets.Single());
        CheckWorkerFront(miner, 3);
    }

    [UnityTest] public IEnumerator OldProductionTimersResumeAtTheSameFraction()
    {
        Spawn(CardId.Player, 2);
        Spawn(CardId.IronVein, 2);
        Spawn(CardId.Quarry);
        Spawn(CardId.House);
        Spawn(CardId.Player);
        var workers = EndingInventory.Cards(CardId.Player).ToArray();
        var iron = EndingInventory.Cards(CardId.IronVein).ToArray();
        var quarry = EndingInventory.Cards(CardId.Quarry).Single();
        var house = EndingInventory.Cards(CardId.House).Single();
        Assert.IsTrue(Cards.TryStartCommandFromStack(new[] { workers[0], iron[0], iron[1] }));
        Assert.IsTrue(EndingInventory.TryStartFromStack(EndingCatalog.Find("Expansion:Quarrying"),
            new[] { workers[1], quarry }, out _));
        Data.SetGold(5);
        var family = new[] { workers[2], workers[3], house };
        Assert.IsFalse(Cards.TryStartCommandFromStack(family));
        Data.SetGold(6);
        Assert.IsTrue(Cards.TryStartCommandFromStack(family));
        Assert.AreEqual(0, Data.gold);
        GameTimeController.RestorePaused(5);
        var snapshot = GameSaveController.Instance.CaptureState();
        var mine = snapshot.works.Single(w => w.action == nameof(IronVeinToIronCommand));
        mine.duration = 12; mine.interval = 4; mine.remaining = 2;
        var stone = snapshot.works.Single(w => w.action == "Expansion:Quarrying");
        stone.duration = stone.interval = 10; stone.remaining = 2.5f;
        var familyWork = snapshot.works.Single(w => w.action == nameof(HouseSpawnPlayerCommand));
        familyWork.duration = familyWork.interval = 60; familyWork.remaining = 24;
        var invalid = SaveCopy.Of(mine);
        invalid.interval = 3;
        Assert.Throws<InvalidDataException>(() => WorkExecution.ValidateDefinition(invalid));
        GameSaveController.Store.Write(snapshot);
        GameSessionLauncher.ContinueGame();
        for (int frame = 0; frame < 10; frame++) yield return null;
        Assert.IsTrue(GameTimeController.IsPlayerPaused);
        var restored = WorkExecution.Instance.CaptureState();
        var ironWork = restored.Single(w => w.id == mine.id);
        Assert.AreEqual(9, ironWork.duration);
        Assert.AreEqual(3, ironWork.interval);
        Assert.AreEqual(1.5f, ironWork.remaining);
        CollectionAssert.AreEqual(mine.queuedTargets, ironWork.queuedTargets);
        Assert.AreEqual(2, restored.Single(w => w.id == stone.id).remaining);
        Assert.AreEqual(6, restored.Single(w => w.id == familyWork.id).remaining, .001f);
        Assert.AreEqual(0, Data.gold);
        for (var reload = Reload(); reload.MoveNext();) yield return reload.Current;
        Assert.AreEqual(1.5f, WorkExecution.Instance.CaptureState().Single(w => w.id == mine.id).remaining);
    }

    [UnityTest] public IEnumerator VeinsQueueByKindAcceptMoreAndResumeMidHarvest()
    {
        Spawn(CardId.Player);
        Spawn(CardId.IronVein, 2);
        Spawn(CardId.GoldVein, 2);
        var workers = EndingInventory.Cards(CardId.Player).ToArray();
        var iron = EndingInventory.Cards(CardId.IronVein).ToList();
        var gold = EndingInventory.Cards(CardId.GoldVein).ToList();
        iron[0].transform.position = Vector3.left * 3;
        gold[0].transform.position = Vector3.right * 2;
        CardStackService.RestoreStack(iron);
        CardStackService.RestoreStack(gold);
        Assert.IsFalse(Cards.TryStartCommandFromStack(new[] { workers[0], iron[0], gold[0] }));
        workers[0].transform.position = Vector3.up * 3;
        workers[1].transform.position = Vector3.down * 3;
        DropOn(workers[0], iron.Last());
        DropOn(workers[1], gold.Last());
        var jobs = WorkExecution.Instance.CaptureState();
        Assert.AreEqual(2, jobs.Count);
        Assert.AreEqual(9, jobs.Single(j => j.outputs[0] == CardId.Iron).duration);
        Assert.AreEqual(12, jobs.Single(j => j.outputs[0] == CardId.Gold).duration);
        Assert.IsTrue(jobs.All(j => j.queuedTargets.Count == 1));
        Assert.AreEqual(0, Data.Woker);
        Time.timeScale = 10;
        float deadline = Time.realtimeSinceStartup + 5;
        while (Data.GoldCard == 0 && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.AreEqual(1, Data.GoldCard);
        var before = WorkExecution.Instance.CaptureState();
        Spawn(CardId.GoldVein);
        var moreGold = EndingInventory.Cards(CardId.GoldVein, true).Single();
        moreGold.transform.position = Vector3.up * 3;
        DropOn(moreGold, workers[0]);
        Assert.IsFalse(CardWorkService.IsLocked(moreGold));
        DropOn(moreGold, workers[1]);
        Spawn(CardId.IronVein);
        var moreIron = EndingInventory.Cards(CardId.IronVein, true).Single();
        moreIron.transform.position = Vector3.down * 3;
        DropOn(moreIron, iron.Last());
        CheckWorkerFront(workers[0], 4);
        CheckWorkerFront(workers[1], 4);
        GameTimeController.RestorePaused(5);
        for (var reload = Reload(); reload.MoveNext();) yield return reload.Current;
        var restored = WorkExecution.Instance.CaptureState();
        Assert.AreEqual(2, restored.Count);
        foreach (var job in restored)
        {
            var original = before.Single(j => j.id == job.id);
            Assert.AreEqual(original.remaining, job.remaining);
            Assert.AreEqual(original.produced, job.produced);
            Assert.AreEqual(2, job.queuedTargets.Count);
            Assert.AreEqual(original.queuedTargets[0], job.queuedTargets[0]);
        }
        GameTimeController.ResumeSelectedSpeed();
        Time.timeScale = 20;
        deadline = Time.realtimeSinceStartup + 7;
        while (Data.Woker < 2 && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.AreEqual(9, Data.IronCard);
        Assert.AreEqual(6, Data.GoldCard);
        Assert.AreEqual(0, EndingInventory.Count(CardId.IronVein) + EndingInventory.Count(CardId.GoldVein));
        Assert.AreEqual(2, Data.Woker);
        Assert.AreEqual(0, CardWorkService.ActiveWorkCardCount);
        Assert.IsEmpty(WorkExecution.Instance.CaptureState());
    }

    [UnityTest] public IEnumerator BrickFactoryReplacesMineAndFinishesOldOrdersOnlyOnce()
    {
        Assert.AreEqual(12, (int)CardId.Mine);
        Assert.IsNull(EndingCatalog.Find("Expansion:MineIron"));
        Assert.IsNull(EndingCatalog.Find("Expansion:MineGold"));
        Spawn(CardId.Player);
        Spawn(CardId.Mine, 2);
        var workers = EndingInventory.Cards(CardId.Player).ToArray();
        var factories = EndingInventory.Cards(CardId.Mine).ToArray();
        var old = new System.Collections.Generic.List<SavedWork>();
        for (int i = 0; i < 2; i++)
        {
            workers[i].transform.position = Vector3.right * (i == 0 ? -3 : 3);
            float duration = i == 0 ? 30 : 60;
            old.Add(new SavedWork {
                id = Guid.NewGuid().ToString("N"), action = i == 0 ? "Expansion:MineIron" : "Expansion:MineGold",
                residents = { workers[i].GetComponent<CardIdentity>().UniqueId },
                target = factories[i].GetComponent<CardIdentity>().UniqueId, canCancel = true,
                duration = duration, interval = duration, remaining = 1f,
                outputs = { i == 0 ? CardId.Iron : CardId.Gold }
            });
        }
        WorkExecution.Instance.RestoreState(old, Data.Card.ToDictionary(c => c.GetComponent<CardIdentity>().UniqueId));
        WorkExecution.RefreshWorkers();
        for (var reload = Reload(); reload.MoveNext();) yield return reload.Current;
        GameTimeController.ResumeSelectedSpeed();
        Time.timeScale = 5;
        float deadline = Time.realtimeSinceStartup + 4;
        while (Data.Woker < 2 && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.AreEqual(1, Data.IronCard);
        Assert.AreEqual(1, Data.GoldCard);
        Assert.IsEmpty(WorkExecution.Instance.CaptureState());
        Assert.AreEqual(2, Data.MineCard);
        foreach (var factory in EndingInventory.Cards(CardId.Mine))
            Assert.AreEqual("벽돌공장", factory.transform.Find("Card_Alt1_Front/Card name").GetComponent<TMPro.TextMeshPro>().text);
    }

    private static void ClickStall(Transform target)
    {
        var e = Pointer(target.position);
        Assert.NotNull(e.pointerCurrentRaycast.gameObject, target.name + " " + target.position);
        Assert.IsTrue(e.pointerCurrentRaycast.gameObject.transform.IsChildOf(MerchantStall.Instance.transform));
        ExecuteEvents.ExecuteHierarchy(e.pointerCurrentRaycast.gameObject, e, ExecuteEvents.pointerDownHandler);
        ExecuteEvents.Execute(MerchantStall.Instance.gameObject, e, ExecuteEvents.pointerUpHandler);
    }

    private static void ClickPack(GameObject card)
    {
        var drag = BeginCardDrag(card);
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var point = (Vector2)Camera.main.WorldToScreenPoint(card.transform.position);
        typeof(MouseDrag).GetField("_pressedAt", flags).SetValue(drag, point);
        typeof(MouseDrag).GetField("blockWhenPointerOverUI", flags).SetValue(drag, false);
        typeof(MouseDrag).GetMethod("ReleaseAt", flags).Invoke(drag, new object[] { point });
        typeof(MouseDrag).GetField("blockWhenPointerOverUI", flags).SetValue(drag, true);
    }

    [UnityTest] public IEnumerator PackShelfDragCancelSaveAndOpenExactlyOnce()
    {
        var stall = MerchantStall.Instance;
        ClickStall(stall.Deck); yield return null;
        Canvas.ForceUpdateCanvases();
        var shelf = stall.transform.Find("Pack shelf");
        Assert.IsTrue(shelf.gameObject.activeSelf);
        ClickStall(shelf.Find("DepthsPack"));
        Assert.AreEqual(10, Data.gold);
        Assert.IsTrue(shelf.gameObject.activeSelf);
        Assert.IsFalse(Cards.TryBuyPackAt(CardId.DepthsPack, null, out _));
        ClickStall(shelf.Find("NaturePack"));
        Assert.IsFalse(shelf.gameObject.activeSelf);
        DrawCard(stall.Basket.position);
        DrawCard(new Vector2(-1, -1));
        Assert.AreEqual(10, Data.gold);
        Assert.AreEqual(1, Data.Card.Count);
        var point = Camera.main.WorldToScreenPoint(Vector3.right * 3);
        DrawCard(point);
        Assert.AreEqual(4, Data.gold);
        DrawCard(point);
        Assert.AreEqual(4, Data.gold);
        var pack = EndingInventory.Cards(CardId.NaturePack).Single();
        Assert.AreEqual(1, Data.CardCount);
        string id = pack.GetComponent<CardIdentity>().UniqueId;
        var move = BeginCardDrag(pack);
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        typeof(MouseDrag).GetMethod("MoveStack", flags).Invoke(move, new object[] { Vector3.left * 2 });
        typeof(MouseDrag).GetMethod("ReleaseAt", flags).Invoke(move, new object[] { (Vector2)Camera.main.WorldToScreenPoint(pack.transform.position) });
        Assert.IsTrue(pack.activeSelf);
        for (var reload = Reload(); reload.MoveNext();) yield return reload.Current;
        pack = EndingInventory.Cards(CardId.NaturePack).Single();
        Assert.AreEqual(id, pack.GetComponent<CardIdentity>().UniqueId);
        ClickPack(pack);
        Assert.IsFalse(Cards.TryOpenPack(pack));
        Assert.AreEqual(4, Data.gold);
        Assert.AreEqual(3, Data.CardCount);
        Assert.AreEqual(1, Data.BananaTreeCard);
        Assert.AreEqual(1, Data.StrawBerryTreeCard);
        Assert.AreEqual(1, Data.TreeCard + Data.RockCard);
        Assert.AreEqual(3, Data.Card.Count(c => c.GetComponent<CardOutputFlight>()?.enabled == true));
        for (var reload = Reload(); reload.MoveNext();) yield return reload.Current;
        Assert.AreEqual(0, EndingInventory.Count(CardId.NaturePack));
        Assert.AreEqual(3, Data.CardCount);
        Assert.AreEqual(4, Data.gold);
        Assert.AreEqual(4, Data.Card.Count);
    }

    [UnityTest] public IEnumerator AllSixPacksRespectTierPriceAndPayOncePerStackMember()
    {
        Data.SetGold(500);
        var stall = MerchantStall.Instance;
        Assert.AreEqual(6, CardPackCatalog.All.Count);
        foreach (var pack in CardPackCatalog.All)
        {
            int before = Data.gold;
            if (pack.Tier > 0)
            {
                Data.storeUpgrade = pack.Tier - 1;
                Assert.IsFalse(Cards.TryBuyPackAt(pack.Id, null, out _));
                Assert.AreEqual(before, Data.gold);
            }
            Data.storeUpgrade = pack.Tier;
            yield return null;
            ClickStall(stall.Deck); yield return null;
            Canvas.ForceUpdateCanvases();
            var tile = stall.transform.Find("Pack shelf/" + pack.Id);
            var e = Pointer(tile.position);
            Assert.NotNull(e.pointerCurrentRaycast.gameObject, tile.name + " " + tile.position);
            ExecuteEvents.ExecuteHierarchy(e.pointerCurrentRaycast.gameObject, e, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(stall.gameObject, e, ExecuteEvents.beginDragHandler);
            var destination = Pointer(Camera.main.WorldToScreenPoint(Vector3.left * 2));
            ExecuteEvents.Execute(stall.gameObject, destination, ExecuteEvents.dragHandler);
            ExecuteEvents.Execute(stall.gameObject, destination, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(stall.gameObject, destination, ExecuteEvents.endDragHandler);
            Assert.AreEqual(before - pack.Price, Data.gold, pack.Title);
            DrawCard(destination.position);
            var packs = EndingInventory.Cards(pack.Id).ToArray();
            Assert.AreEqual(2, packs.Length);
            Assert.AreEqual(2, CardStackService.GetCards(packs[0]).Count);
            int count = Data.Card.Count;
            ClickPack(packs[0]);
            Assert.AreEqual(count + pack.Count - 1, Data.Card.Count);
            Assert.IsFalse(Cards.TryOpenPack(packs[0]));
            Assert.AreEqual(1, EndingInventory.Count(pack.Id));
            Assert.IsTrue(Cards.TrySellCard(packs[1]));
            Assert.AreEqual(before - pack.Price - 1, Data.gold);
            Assert.AreEqual(0, EndingInventory.Count(pack.Id));
        }
        Assert.GreaterOrEqual(EndingInventory.Count(CardId.IronVein), 1);
        Assert.GreaterOrEqual(EndingInventory.Count(CardId.GoldVein), 1);
        Assert.AreEqual(2, Data.PlayerCount);
        Assert.AreEqual(1, EndingInventory.Count(CardId.Medicine));
        Assert.AreEqual(1, Data.GoldIngotCard);
    }

    [UnityTest] public IEnumerator TreePileHarvestsInOrderAndResumesInTheMiddleOfATree()
    {
        Spawn(CardId.Tree, 3);
        var trees = EndingInventory.Cards(CardId.Tree).ToList();
        var worker = Resident().gameObject;
        trees[0].transform.position = Vector3.left;
        CardStackService.RestoreStack(trees);
        worker.transform.position = Vector3.right * 3;
        DropOn(worker, trees.Last());
        CheckWorkerFront(worker, 4);
        Assert.AreEqual(0, Data.Woker);
        Assert.IsTrue(trees.All(CardWorkService.IsLocked));
        var ids = trees.Select(t => t.GetComponent<CardIdentity>().UniqueId).ToArray();
        var job = WorkExecution.Instance.CaptureState().Single();
        Assert.AreEqual(ids[0], job.target);
        CollectionAssert.AreEqual(ids.Skip(1), job.queuedTargets);

        Time.timeScale = 5;
        float deadline = Time.realtimeSinceStartup + 6;
        while (Data.WoodCard < 2 && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.AreEqual(2, Data.TreeCard);
        Assert.AreEqual(2, Data.WoodCard);
        Assert.AreEqual(0, Data.Woker);
        CheckWorkerFront(worker, 3);
        Assert.AreEqual(3, CardWorkService.ActiveWorkCardCount);
        Assert.IsFalse(trees[0].activeSelf);
        while (Data.WoodCard < 3 && Time.realtimeSinceStartup < deadline) yield return null;
        GameTimeController.RestorePaused(5);
        job = WorkExecution.Instance.CaptureState().Single();
        Assert.AreEqual(ids[1], job.target);
        Assert.AreEqual(1, job.produced);
        CollectionAssert.AreEqual(new[] { ids[2] }, job.queuedTargets);
        var invalid = GameSaveController.Instance.CaptureState();
        invalid.works.Single().queuedTargets[0] = job.target;
        Assert.Throws<InvalidDataException>(() => GameSaveStore.Validate(invalid));

        for (var reload = Reload(); reload.MoveNext();) yield return reload.Current;
        worker = Resident().gameObject;
        CheckWorkerFront(worker, 3);
        Assert.AreEqual(3, Data.WoodCard);
        Assert.AreEqual(job.remaining, WorkExecution.Instance.CaptureState().Single().remaining);
        GameTimeController.ResumeSelectedSpeed();
        deadline = Time.realtimeSinceStartup + 6;
        while (Data.TreeCard > 0 && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.AreEqual(0, Data.TreeCard);
        Assert.AreEqual(6, Data.WoodCard);
        Assert.AreEqual(1, Data.Woker);
        Assert.AreEqual(0, CardWorkService.ActiveWorkCardCount);
        Assert.IsEmpty(WorkExecution.Instance.CaptureState());
        CheckStackCount(worker, 0);
    }

    [UnityTest] public IEnumerator WoodPileWaitsForAnExactRecipeInsteadOfMakingBranches()
    {
        Spawn(CardId.Wood, 2);
        var logs = EndingInventory.Cards(CardId.Wood).ToList();
        logs[0].transform.position = Vector3.left;
        CardStackService.RestoreStack(logs);
        var worker = Resident().gameObject;
        worker.transform.position = Vector3.right * 3;
        DropOn(worker, logs.Last());
        yield return null;
        Assert.AreEqual(3, CardStackService.GetCards(worker).Count);
        Assert.AreEqual(1, Data.Woker);
        Assert.IsFalse(CardWorkService.IsLocked(worker));
        Assert.IsEmpty(WorkExecution.Instance.CaptureState());
        Spawn(CardId.Wood);
        var third = EndingInventory.Cards(CardId.Wood).Last();
        third.transform.position = Vector3.right * 3;
        DropOn(third, worker);
        Spawn(CardId.Stone);
        var stone = EndingInventory.Cards(CardId.Stone).Single();
        stone.transform.position = Vector3.right * 3;
        DropOn(stone, third);
        CheckWorkerFront(worker, 5);
        Assert.AreEqual("Craft:Timber", WorkExecution.Instance.CaptureState().Single().action);
        Assert.AreEqual(0, Data.BranchCard);
    }

    [UnityTest] public IEnumerator HarvestPilesOnlyAcceptMatchingSourcesAndOneResident()
    {
        Spawn(CardId.Player, 2);
        Spawn(CardId.Rock, 2);
        Spawn(CardId.BananaTree, 2);
        Spawn(CardId.StrawBerryTree, 2);
        var workers = EndingInventory.Cards(CardId.Player).ToArray();
        var rocks = EndingInventory.Cards(CardId.Rock).ToArray();
        var bananas = EndingInventory.Cards(CardId.BananaTree).ToArray();
        var berries = EndingInventory.Cards(CardId.StrawBerryTree).ToArray();
        Assert.IsFalse(Cards.TryStartCommandFromStack(new[] { workers[0], rocks[0], rocks[1], berries[0] }));
        Assert.IsFalse(Cards.TryStartCommandFromStack(new[] { workers[0], workers[1], rocks[0], rocks[1] }));
        CardWorkService.Lock(rocks[1]);
        Assert.IsFalse(Cards.TryStartCommandFromStack(new[] { workers[0], rocks[0], rocks[1] }));
        CardWorkService.Unlock(rocks[1]);
        for (int i = 0; i < workers.Length; i++) workers[i].transform.position = Vector3.right * (i - 1) * 4;
        Assert.IsTrue(Cards.TryStartCommandFromStack(new[] { workers[0], rocks[0], rocks[1] }));
        Assert.IsTrue(Cards.TryStartCommandFromStack(new[] { bananas[0], workers[1], bananas[1] }));
        Assert.IsTrue(Cards.TryStartCommandFromStack(new[] { berries[0], berries[1], workers[2] }));
        Time.timeScale = 5;
        float deadline = Time.realtimeSinceStartup + 6;
        while (Data.Woker < 3 && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.AreEqual(3, Data.Woker);
        Assert.AreEqual(4, Data.StoneCard);
        Assert.AreEqual(6, Data.BananaCard);
        Assert.AreEqual(6, Data.StrawBerryCard);
        Assert.AreEqual(0, Data.RockCard + Data.BananaTreeCard + Data.StrawBerryTreeCard);
        Spawn(CardId.Wood);
        Assert.IsTrue(Cards.TryStartCommandFromStack(new[] { workers[0], EndingInventory.Cards(CardId.Wood).Single() }));
        Assert.AreEqual(nameof(WoodToBranchCommand), WorkExecution.Instance.CaptureState().Single().action);
    }

    [UnityTest] public IEnumerator FastHarvestUsesNearbyPileAndClearsFlightOnReuse()
    {
        Spawn(CardId.Wood, 2);
        Spawn(CardId.Tree);
        var worker = Resident().gameObject;
        var tree = EndingInventory.Cards(CardId.Tree).Single();
        var existing = EndingInventory.Cards(CardId.Wood).ToArray();
        worker.transform.position = Vector3.zero;
        existing[0].transform.position = Vector3.left * 2;
        existing[1].transform.position = Vector3.right * 5;
        DropOn(tree, worker);
        CheckWorkerFront(worker, 2);
        Time.timeScale = 5;
        float deadline = Time.realtimeSinceStartup + 5;
        while (Data.WoodCard < 4 && Time.realtimeSinceStartup < deadline) yield return null;
        Time.timeScale = 1;
        Assert.AreEqual(4, Data.WoodCard);
        var incoming = EndingInventory.Cards(CardId.Wood).Except(existing).ToArray();
        foreach (var card in incoming)
            Assert.AreEqual(-2f, card.transform.position.x, .01f);
        var last = incoming.Last(c => c.GetComponent<CardOutputFlight>().isActiveAndEnabled);
        Assert.IsTrue(Cards.RemoveSpecificCard(last, 0));
        Spawn(CardId.Wood);
        Assert.IsTrue(last.activeInHierarchy);
        Assert.IsFalse(last.GetComponent<CardOutputFlight>().enabled);
        Assert.AreEqual(Vector3.zero, last.transform.Find("Card_Alt1_Front").localPosition);
        Assert.IsFalse(last.transform.Find("Output shadow").GetComponent<SpriteRenderer>().enabled);
    }

    private static void CheckStackCount(GameObject card, int expected)
    {
        var badge = card.transform.Find("Card_Alt1_Front/Stack count");
        if (expected < 2)
        {
            Assert.IsFalse(badge && badge.gameObject.activeSelf, card.name);
            return;
        }
        Assert.IsTrue(badge && badge.gameObject.activeInHierarchy, card.name);
        Assert.AreEqual(expected.ToString(), badge.GetComponentInChildren<TMPro.TextMeshPro>().text);
    }

    [UnityTest] public IEnumerator StackCountsFollowTheFrontCardAndClearOnReuse()
    {
        Spawn(CardId.Wood, 4);
        var cards = EndingInventory.Cards(CardId.Wood).ToList();
        CardStackService.RestoreStack(cards);
        CheckStackCount(cards[3], 4);
        var split = CardStackService.SplitForDrag(cards[2], 2);
        CheckStackCount(cards[1], 2);
        CheckStackCount(split[1], 2);

        Assert.IsTrue(CardStackService.TryMergeWithMatchingCard(split[0]));
        CheckStackCount(cards[1], 0);
        CheckStackCount(cards[3], 4);
        Assert.IsTrue(Cards.RemoveSpecificCard(cards[3], 0));
        CheckStackCount(cards[2], 3);
        Spawn(CardId.Wood);
        Assert.IsTrue(cards[3].activeInHierarchy);
        CheckStackCount(cards[3], 0);
        CardStackService.Detach(cards[1]);
        CheckStackCount(cards[2], 2);
        CardStackService.SplitForDrag(cards[2], 1);
        CheckStackCount(cards[0], 0);
        CheckStackCount(cards[2], 0);

        var resident = Resident().gameObject;
        CardStackService.CreateWorkStack(resident, new[] { resident, cards[0] });
        CheckStackCount(resident, 2);
        CheckStackCount(cards[0], 0);
        CardStackService.Detach(cards[0]);
        CheckStackCount(resident, 0);
        yield return null;
    }

    [UnityTest] public IEnumerator NearbyDropStacksWithClosestMatchAndSupportsUndo()
    {
        GameTimeController.RestorePaused(1);
        Spawn(CardId.Wood, 3);
        var wood = EndingInventory.Cards(CardId.Wood).ToArray();
        var origin = new Vector3(5, -2, 0);
        wood[0].transform.position = origin;
        wood[1].transform.position = new Vector3(1, 2, 0);
        wood[2].transform.position = new Vector3(3.9f, 2, 0);

        var drag = BeginCardDrag(wood[0]);
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var drop = new Vector3(2.49f, 2, 0);
        typeof(MouseDrag).GetMethod("MoveStack", flags).Invoke(drag, new object[] { drop - origin });
        yield return new WaitForSecondsRealtime(.35f);
        Assert.AreEqual(1, CardStackService.GetCards(wood[0]).Count, "A held card must stay free.");
        typeof(MouseDrag).GetMethod("ReleaseAt", flags).Invoke(drag,
            new object[] { (Vector2)Camera.main.WorldToScreenPoint(drop) });

        CollectionAssert.AreEqual(new[] { wood[2], wood[0] }, CardStackService.GetCards(wood[0]));
        Assert.AreEqual(1, CardStackService.GetCards(wood[1]).Count);
        var history = Object.FindObjectOfType<CommandManager>();
        history.Undo();
        Assert.AreEqual(origin, wood[0].transform.position);
        Assert.AreEqual(1, CardStackService.GetCards(wood[0]).Count);
        history.Redo();
        yield return new WaitForSecondsRealtime(.35f);
        CollectionAssert.AreEqual(new[] { wood[2], wood[0] }, CardStackService.GetCards(wood[2]));
    }

    [UnityTest] public IEnumerator NearbyIdleStacksRespectTypeLocksRangeAndSave()
    {
        GameTimeController.RestorePaused(1);
        Spawn(CardId.Wood, 4);
        Spawn(CardId.Stone);
        var wood = EndingInventory.Cards(CardId.Wood).ToArray();
        var stone = EndingInventory.Cards(CardId.Stone).Single();
        wood[0].transform.position = new Vector3(-4, 2, 0);
        wood[1].transform.position = new Vector3(-4, 0, 0);
        wood[2].transform.position = new Vector3(-2.3f, 2, 0);
        wood[3].transform.position = new Vector3(-4, -1, 0);
        stone.transform.position = new Vector3(-4, 2.1f, 0);
        CardWorkService.Lock(wood[3]);
        yield return new WaitForSecondsRealtime(.4f);
        CollectionAssert.AreEqual(new[] { wood[0], wood[1] }, CardStackService.GetCards(wood[0]));
        Assert.AreEqual(1, CardStackService.GetCards(wood[2]).Count);
        Assert.AreEqual(1, CardStackService.GetCards(wood[3]).Count);
        Assert.AreEqual(1, CardStackService.GetCards(stone).Count);
        CardWorkService.Unlock(wood[3]);
        CardStackService.RestoreStack(new System.Collections.Generic.List<GameObject> { stone, wood[3] });
        yield return new WaitForSecondsRealtime(.35f);
        CollectionAssert.AreEqual(new[] { stone, wood[3] }, CardStackService.GetCards(wood[3]));
        var anchorId = wood[0].GetComponent<CardIdentity>().UniqueId;
        var topId = wood[1].GetComponent<CardIdentity>().UniqueId;
        for (var reload = Reload(); reload.MoveNext();) yield return reload.Current;
        var anchor = EndingInventory.Cards(CardId.Wood).Single(c => c.GetComponent<CardIdentity>().UniqueId == anchorId);
        var restored = CardStackService.GetCards(anchor);
        Assert.AreEqual(topId, restored[1].GetComponent<CardIdentity>().UniqueId);
        CheckStackCount(restored[0], 0);
        CheckStackCount(restored[1], 2);
        Assert.AreEqual(4, Data.WoodCard);
    }

    [UnityTest] public IEnumerator NearbyPurchaseKeepsStackOnBoardAndDirectWorkTakesPriority()
    {
        Spawn(CardId.Wood);
        var wood = EndingInventory.Cards(CardId.Wood).Single();
        wood.transform.position = new Vector3(1, -4.4f, 0);
        var guidance = CardPurchasePolicy.Guidance;
        try
        {
            CardPurchasePolicy.Guidance = new GuidedPurchaseSequence(new[] { CardId.Wood });
            DrawCard(Camera.main.WorldToScreenPoint(wood.transform.position + Vector3.right * 2.4f));
            ClickPack(EndingInventory.Cards(CardId.ForestPack).Single());
            yield return new WaitForSecondsRealtime(1.2f);
        }
        finally { CardPurchasePolicy.Guidance = guidance; }
        var stack = CardStackService.GetCards(wood);
        Assert.AreEqual(2, stack.Count);
        Assert.GreaterOrEqual(stack[1].transform.Find("Card_Alt1_Front").GetComponent<SpriteRenderer>().bounds.min.y,
            -Camera.main.orthographicSize - .001f);

        Spawn(CardId.Tree, 2);
        var trees = EndingInventory.Cards(CardId.Tree).ToArray();
        trees[0].transform.position = Vector3.left * 4;
        trees[1].transform.position = Vector3.right * 1.4f;
        DropOn(trees[0], Resident().gameObject);
        Assert.IsTrue(CardWorkService.IsLocked(trees[0]));
        yield return new WaitForSecondsRealtime(.35f);
        Assert.AreEqual(1, CardStackService.GetCards(trees[1]).Count);
        Assert.IsFalse(CardWorkService.IsLocked(trees[1]));
    }

    private static MouseDrag BeginCardDrag(GameObject card)
    {
        var drag = card.GetComponent<MouseDrag>();
        var blocking = typeof(MouseDrag).GetField("blockWhenPointerOverUI", BindingFlags.Instance | BindingFlags.NonPublic);
        blocking.SetValue(drag, false);
        drag.SendMessage("OnMouseDown");
        blocking.SetValue(drag, true);
        return drag;
    }

    private static void ReleaseOverBasket(MouseDrag drag)
    {
        var method = typeof(MouseDrag).GetMethod("ReleaseAt", BindingFlags.Instance | BindingFlags.NonPublic);
        method.Invoke(drag, new object[] { (Vector2)MerchantStall.Instance.Basket.position });
    }

    private static void ReleaseAtMerchant(MouseDrag drag, Vector2 position)
    {
        typeof(MouseDrag).GetMethod("ReleaseAt", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(drag, new object[] { position });
    }

    private static void PreviewRequest(MouseDrag drag, Vector2 position)
    {
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
        var cards = typeof(MouseDrag).GetField("_draggedCards", flags).GetValue(drag);
        typeof(MerchantStall).GetMethod("Preview", flags).Invoke(MerchantStall.Instance, new[] { cards, (object)position });
    }

    [UnityTest] public IEnumerator SawmillUnlocksCartAndThreePlanksPayOnce()
    {
        var stall = MerchantStall.Instance;
        var badge = stall.transform.Find("Request badge");
        var sheet = stall.transform.Find("Merchant request");
        Assert.IsFalse(badge.gameObject.activeSelf);
        Spawn(CardId.Wood, 3);
        Spawn(CardId.Stone);
        Assert.IsTrue(Object.FindObjectOfType<CraftManager>().TryStartWorkFromStack(Data.Card.ToList()));
        Assert.AreEqual(MerchantRequestStage.Locked, Data.merchantRequest);
        Time.timeScale = 20;
        float deadline = Time.realtimeSinceStartup + 5;
        while (Data.TimberCard == 0 && Time.realtimeSinceStartup < deadline) yield return null;
        Time.timeScale = 1;
        yield return null;
        yield return null;
        Assert.IsTrue(badge.gameObject.activeSelf);
        Assert.AreEqual(1, Data.CardCount);
        Data.SetGold(0);
        ClickStall(badge);
        yield return null;
        Assert.IsTrue(sheet.gameObject.activeSelf);
        var hint = sheet.Find("Drop hint").GetComponent<TMPro.TMP_Text>();
        StringAssert.Contains("과일", hint.text);
        Assert.AreEqual("BrokenCart", sheet.Find("Cart").GetComponent<Image>().sprite.name);
        Spawn(CardId.Panel, 3);
        var planks = EndingInventory.Cards(CardId.Panel).ToList();
        planks[0].transform.position = Vector3.right * 3;
        CardStackService.RestoreStack(planks);
        var drag = BeginCardDrag(planks.Last());
        PreviewRequest(drag, sheet.position);
        StringAssert.Contains("2장", stall.transform.Find("Merchant speech/Message").GetComponent<TMPro.TMP_Text>().text);
        Assert.AreEqual(0, Data.gold);
        int sales = 0;
        Action<TradeResult> sold = _ => sales++;
        GameplayEvents.Sold += sold;
        try { ReleaseAtMerchant(drag, sheet.position); }
        finally { GameplayEvents.Sold -= sold; }
        Assert.AreEqual(0, sales);
        Assert.AreEqual(MerchantRequestStage.CartRepaired, Data.merchantRequest);
        Assert.AreEqual(8, Data.gold);
        Assert.AreEqual(3, Data.CardCount);
        Assert.AreEqual(2, Data.PanelCard);
        Assert.AreEqual(2, CardStackService.GetCards(planks[0]).Count);
        Assert.AreEqual("RepairedCart", sheet.Find("Cart").GetComponent<Image>().sprite.name);
        Assert.IsFalse(badge.gameObject.activeSelf);
        ReleaseAtMerchant(BeginCardDrag(planks[0]), sheet.position);
        Assert.AreEqual(8, Data.gold);
        Assert.AreEqual(2, Data.PanelCard);
        for (var reload = Reload(); reload.MoveNext();) yield return reload.Current;
        Assert.AreEqual(MerchantRequestStage.CartRepaired, Data.merchantRequest);
        Assert.AreEqual(8, Data.gold);
        Assert.AreEqual(2, Data.PanelCard);
        Spawn(CardId.Timber);
        yield return null;
        Assert.IsFalse(MerchantStall.Instance.transform.Find("Request badge").gameObject.activeSelf);
    }

    [UnityTest] public IEnumerator CartRejectsMixedCoveredAndCancelledDropsWithoutChangingSales()
    {
        Spawn(CardId.Timber);
        Spawn(CardId.Panel, 2);
        Spawn(CardId.Wood);
        var stall = MerchantStall.Instance;
        var badge = stall.transform.Find("Request badge");
        var sheet = stall.transform.Find("Merchant request");
        var planks = EndingInventory.Cards(CardId.Panel).ToArray();
        var log = EndingInventory.Cards(CardId.Wood).Single();
        planks[0].transform.position = Vector3.right * 4;
        planks[1].transform.position = Vector3.down * 3;
        yield return null;
        yield return null;
        ClickStall(badge);
        yield return null;
        ReleaseAtMerchant(BeginCardDrag(log), sheet.position);
        var mixed = new System.Collections.Generic.List<GameObject> { planks[0], log };
        CardStackService.RestoreStack(mixed);
        ReleaseAtMerchant(BeginCardDrag(planks[0]), sheet.position);
        Assert.AreEqual(2, CardStackService.GetCards(log).Count);
        Assert.AreEqual(1, Data.WoodCard);
        var cancel = BeginCardDrag(planks[1]);
        PreviewRequest(cancel, sheet.position);
        ReleaseAtMerchant(cancel, stall.Deck.position);
        var cover = new GameObject("Cover request", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        cover.transform.SetParent(stall.transform.parent, false);
        cover.rectTransform.sizeDelta = Vector2.one * 200;
        cover.transform.position = sheet.position;
        yield return null;
        Assert.AreSame(cover.gameObject, Pointer(sheet.position).pointerCurrentRaycast.gameObject);
        ReleaseAtMerchant(BeginCardDrag(planks[1]), sheet.position);
        Object.Destroy(cover.gameObject);
        Assert.AreEqual(2, Data.PanelCard);
        Assert.AreEqual(10, Data.gold);
        Assert.AreEqual(MerchantRequestStage.BrokenCart, Data.merchantRequest);
        var sale = BeginCardDrag(planks[1]);
        PreviewRequest(sale, sheet.position);
        ReleaseOverBasket(sale);
        Assert.AreEqual(16, Data.gold);
        Assert.AreEqual(1, Data.PanelCard);
        Assert.AreEqual(MerchantRequestStage.BrokenCart, Data.merchantRequest);
        yield return null;
        ClickStall(sheet.Find("Close"));
        Assert.IsFalse(sheet.gameObject.activeSelf);
        CardStackService.Detach(log);
        ReleaseAtMerchant(BeginCardDrag(planks[0]), badge.position);
        Assert.AreEqual(24, Data.gold);
        Assert.AreEqual(0, Data.PanelCard);
        Assert.AreEqual(MerchantRequestStage.CartRepaired, Data.merchantRequest);
    }

    [UnityTest] public IEnumerator OlderSawmillSaveKeepsRequestThroughNightAndSale()
    {
        Spawn(CardId.Timber);
        var legacy = GameSaveController.Instance.CaptureState();
        legacy.economy.merchantRequest = MerchantRequestStage.Locked;
        GameSaveController.Store.Write(legacy);
        GameSessionLauncher.ContinueGame();
        for (int i = 0; i < 10; i++) yield return null;
        Assert.AreEqual(MerchantRequestStage.BrokenCart, Data.merchantRequest);
        GameTimeController.ResumeSelectedSpeed();
        Assert.IsTrue(Cards.TrySellCard(EndingInventory.Cards(CardId.Timber).Single()));
        Spawn(CardId.Wood);
        Spawn(CardId.Banana);
        Spawn(CardId.Panel);
        var stall = MerchantStall.Instance;
        var badge = stall.transform.Find("Request badge");
        var sheet = stall.transform.Find("Merchant request");
        ClickStall(badge);
        Assert.IsTrue(sheet.gameObject.activeSelf);
        Data.SetCardLimit(2);
        var day = DayNightManager.Instance;
        day.StartNight();
        float deadline = Time.realtimeSinceStartup + 10;
        while (!day.IsSelling && Time.realtimeSinceStartup < deadline) yield return null;
        yield return null;
        Assert.AreEqual(GamePhase.AwaitingSale, day.Phase);
        Assert.IsFalse(badge.gameObject.activeSelf);
        Assert.IsFalse(sheet.gameObject.activeSelf);
        ReleaseOverBasket(BeginCardDrag(EndingInventory.Cards(CardId.Wood).Single()));
        while (day.IsNightRoutineRunning && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.AreEqual(GamePhase.Daytime, day.Phase);
        Assert.AreEqual(MerchantRequestStage.BrokenCart, Data.merchantRequest);
        for (var reload = Reload(); reload.MoveNext();) yield return reload.Current;
        Assert.AreEqual(0, Data.TimberCard);
        Assert.IsTrue(MerchantStall.Instance.transform.Find("Request badge").gameObject.activeSelf);
        Assert.AreEqual(1, Data.PanelCard);
        GameManager.Instance.resetForNewGame();
        yield return null;
        Assert.AreEqual(MerchantRequestStage.Locked, Data.merchantRequest);
        Assert.IsFalse(MerchantStall.Instance.transform.Find("Request badge").gameObject.activeSelf);
    }

    [UnityTest] public IEnumerator MerchantSalesAndNightLimit()
    {
        var stall = MerchantStall.Instance;
        Spawn(CardId.Wood, 2);
        Spawn(CardId.Banana);
        var wood = EndingInventory.Cards(CardId.Wood).ToList();
        CardStackService.RestoreStack(wood);
        int gold = Data.gold;
        var drag = BeginCardDrag(wood[1]);
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var cards = typeof(MouseDrag).GetField("_draggedCards", flags).GetValue(drag);
        var preview = typeof(MerchantStall).GetMethod("Preview", flags);
        preview.Invoke(stall, new[] { cards, (object)(Vector2)stall.Basket.position });
        yield return null;
        Assert.AreEqual("2장  ·  +4골드", stall.transform.Find("Merchant speech/Message").GetComponent<TMPro.TMP_Text>().text);
        CaptureScreen("merchant-offer");
        ReleaseOverBasket(drag);
        Assert.AreEqual(gold + 4, Data.gold);
        Assert.AreEqual(0, Data.WoodCard);
        Assert.AreEqual(0, EndingInventory.Count(CardId.Wood));
        Assert.IsFalse(DayNightManager.Instance.IsSelling);
        var banana = EndingInventory.Cards(CardId.Banana).First();
        ReleaseOverBasket(BeginCardDrag(banana));
        Assert.AreEqual(1, Data.FoodCount, "A quick drop must not sell the last meal.");
        ReleaseOverBasket(BeginCardDrag(Resident().gameObject));
        Assert.AreEqual(1, Data.PlayerCount);
        var meal = BeginCardDrag(banana);
        var mealCards = typeof(MouseDrag).GetField("_draggedCards", flags).GetValue(meal);
        preview.Invoke(stall, new[] { mealCards, (object)(Vector2)stall.Basket.position });
        yield return new WaitForSecondsRealtime(.9f);
        ReleaseOverBasket(meal);
        Assert.AreEqual(0, Data.FoodCount);
        Assert.AreEqual(gold + 5, Data.gold);
        gold++;
        Spawn(CardId.Banana);
        Spawn(CardId.Wood);
        Spawn(CardId.Beacon);
        var mixed = new System.Collections.Generic.List<GameObject> {
            EndingInventory.Cards(CardId.Wood).First(), EndingInventory.Cards(CardId.Beacon).First() };
        CardStackService.RestoreStack(mixed);
        ReleaseOverBasket(BeginCardDrag(mixed[1]));
        Assert.AreEqual(gold + 4, Data.gold);
        Assert.AreEqual(1, Data.WoodCard, "A pile with an unsellable card must remain intact.");
        CardStackService.SplitForDrag(mixed[0], 1);
        Data.SetCardLimit(2);
        var day = DayNightManager.Instance;
        day.StartNight();
        float deadline = Time.realtimeSinceStartup + 8;
        while (!day.IsSelling && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.AreEqual(GamePhase.AwaitingSale, day.Phase);
        yield return new WaitForSecondsRealtime(1f);
        CaptureScreen("merchant-night");
        DrawCard(Camera.main.WorldToScreenPoint(Vector3.right * 2));
        Assert.AreEqual(gold + 4, Data.gold);
        ReleaseOverBasket(BeginCardDrag(mixed[0]));
        Assert.AreEqual(gold + 6, Data.gold);
        Assert.AreEqual(0, Data.WoodCard);
        while (day.IsNightRoutineRunning && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.AreEqual(GamePhase.Daytime, day.Phase);
        Assert.AreEqual(1, Data.Day);
        Assert.AreEqual(0, Data.FoodCount);
    }
    [UnityTest] public IEnumerator CaptureWorkshopIntermissionBossAndEndingScreens()
    {
        PrepareBattle();Spawn(CardId.Medicine,2);Spawn(CardId.Farm);Spawn(CardId.Grain,2);Spawn(CardId.Warehouse);
        Spawn(CardId.SteelSword);Spawn(CardId.SteelArmor);
        var ui=Object.FindObjectOfType<EndingUI>();ui.Open(0);for(int frame=0;frame<3;frame++)yield return null;CaptureScreen("workshop");
        ui.Open(2);for(int frame=0;frame<3;frame++)yield return null;CaptureScreen("equipment");
        Assert.IsTrue(Final.TryStart(out var reason),reason);for(int frame=0;frame<5;frame++)yield return null;CaptureScreen("guards");
        foreach(var enemy in Object.FindObjectsOfType<EnemyCombatStats>())enemy.TakeDamage(1000);
        for(int frame=0;frame<5;frame++)yield return null;
        foreach(var enemy in Object.FindObjectsOfType<EnemyCombatStats>().Where(e=>e.IsDead))Object.Destroy(enemy.gameObject);
        for(int frame=0;frame<2;frame++)yield return null;CaptureScreen("intermission");
        Assert.IsTrue(Final.StartBoss());for(int frame=0;frame<5;frame++)yield return null;CaptureScreen("boss");
        foreach(var enemy in Object.FindObjectsOfType<EnemyCombatStats>())enemy.TakeDamage(1000);
        for(int frame=0;frame<5;frame++)yield return null;CaptureScreen("ending");
        Assert.AreEqual(FinalBattlePhase.Completed,Final.State.phase);
    }
    private static void CaptureScreen(string name)
    {
        // Render the real scene and runtime canvases at the shipping 16:9 layout in batch tests.
        var camera=Camera.main;Assert.IsNotNull(camera);
        var canvases=Object.FindObjectsOfType<Canvas>().Where(c=>c.isRootCanvas && c.renderMode==RenderMode.ScreenSpaceOverlay).ToArray();
        var previous=camera.targetTexture;
        var target=new RenderTexture(1280,720,24);camera.targetTexture=target;
        foreach(var canvas in canvases){canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=camera.nearClipPlane+.5f;}
        Canvas.ForceUpdateCanvases();camera.Render();
        var active=RenderTexture.active;RenderTexture.active=target;
        var image=new Texture2D(1280,720,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1280,720),0,0);image.Apply();
        string directory=Path.GetFullPath(Path.Combine(Application.dataPath,"../Library/EndingImplementation/screens"));
        Directory.CreateDirectory(directory);
        string path=Path.Combine(directory,name+".png");
        File.WriteAllBytes(path,image.EncodeToPNG());
        Assert.Greater(new FileInfo(path).Length,1000);Debug.Log("Captured screen: "+path);
        RenderTexture.active=active;camera.targetTexture=previous;
        foreach(var canvas in canvases){canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.worldCamera=null;}
        Object.DestroyImmediate(image);target.Release();Object.DestroyImmediate(target);
    }
}

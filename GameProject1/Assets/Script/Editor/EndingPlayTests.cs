using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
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
        foreach(CardId id in Enum.GetValues(typeof(CardId)))if(EndingCatalog.IsExpansion(id))Spawn(id);
        Assert.AreEqual(30,Data.CardLimit);int count=Data.CardCount;
        GameManager.Instance.RecalculateTotals();Assert.AreEqual(30,Data.CardLimit);
        for(var reload=Reload();reload.MoveNext();)yield return reload.Current;Assert.AreEqual(30,Data.CardLimit);Assert.AreEqual(count,Data.CardCount);
        EndingInventory.Remove(EndingInventory.Cards(CardId.Warehouse).First());Assert.AreEqual(15,Data.CardLimit);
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
            Assert.IsTrue(EndingInventory.TryStart(recipe, out var reason), reason);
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
        Data.SetGold(90);Assert.IsTrue(EndingInventory.TryUpgradeShop());Assert.AreEqual(1,Data.storeUpgrade);Assert.AreEqual(60,Data.gold);
        Assert.IsTrue(EndingInventory.TryUpgradeShop());Assert.AreEqual(2,Data.storeUpgrade);Assert.AreEqual(0,Data.gold);
        for(var reload=Reload();reload.MoveNext();)yield return reload.Current;Assert.AreEqual(14,Resident().AttackPower);Assert.AreEqual(15,Resident().CurrentHealth);Assert.AreEqual(20,Resident().ArmorDurability);
    }
    [UnityTest] public IEnumerator PartialBreadProductionResumesWithoutDuplicateAndCannotRefundIngredients()
    {
        Spawn(CardId.Kitchen);Spawn(CardId.Grain,2);
        Assert.IsTrue(EndingInventory.TryStart(EndingCatalog.Find("Expansion:Bread"),out var reason),reason);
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
        for(int frame=0;frame<80 && Data.Day==0;frame++)
        {
            yield return null;
            if(EndingInventory.Count(CardId.Banana)==0 && EndingInventory.Count(CardId.StrawBerry)==1)
            {sawFirst=true;Assert.AreEqual(2,EndingInventory.Count(CardId.Bread));}
            if(EndingInventory.Count(CardId.StrawBerry)==0 && EndingInventory.Count(CardId.Bread)==2)sawSecond=true;
        }
        Assert.IsTrue(sawFirst);Assert.IsTrue(sawSecond);Assert.AreEqual(1,Data.Day);Assert.AreEqual(3,Data.PlayerCount);
        Assert.AreEqual(1,EndingInventory.Count(CardId.Bread));Assert.AreEqual(1,EndingInventory.Count(CardId.Grain));Assert.AreEqual(1,EndingInventory.Count(CardId.Herb));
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

using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public static class EndingInventory
{
    public static IEnumerable<GameObject> Cards(CardId id, bool available = false)
    {
        var data = DataController.instance.gameData; data.EnsureRuntimeDefaults();
        return data.Card.Where(c => c != null && c.activeInHierarchy && c.TryGetComponent<CardIdentity>(out var identity) &&
            identity.cardId == id && (!available || !CardWorkService.IsLocked(c)));
    }
    public static int Count(CardId id) => Cards(id).Count();
    public static bool Remove(GameObject card)
    {
        var manager = Object.FindObjectOfType<CardManager>();
        if (manager == null || card == null) return false;
        if (manager.TryGetCardIndexForCard(card, out int index)) return manager.RemoveSpecificCard(card, index);
        if (!DataController.instance.gameData.Card.Remove(card)) return false;
        Object.FindObjectOfType<CardSpawner>()?.Despawn(card);
        GameManager.Instance?.RecalculateTotals();
        GameEvents.OnInventoryChanged?.Invoke();
        GameSaveController.RequestSave();
        return true;
    }
    public static bool TryUpgradeShop()
    {
        if (!GameplayAccess.CanStartDayAction) return false;
        var data = DataController.instance.gameData;
        int cost = CardPurchasePolicy.UpgradeCost(data.storeUpgrade);
        if (cost == 0 || data.gold < cost) return false;
        data.storeUpgrade++; data.AddGold(-cost); GameSaveController.RequestSave(); return true;
    }
    public static bool CanStart(EndingRecipe recipe, out string reason)
    {
        reason = "";
        if (!GameTimeController.CanStartWork || TurnBattleManager.IsBattleRunning) reason = "지금은 제작할 수 없습니다.";
        else if (!Cards(CardId.Player, true).Any()) reason = "일할 수 있는 주민이 없습니다.";
        else if (recipe.Key == "Infirmary" && Count(CardId.Kitchen) == 0) reason = "주방을 먼저 건설하세요.";
        else if (recipe.Key == "Beacon" && !FinalBattleController.Ensure().State.firstBattleWon) reason = "첫 일반 전투에서 승리하세요.";
        else if (recipe.Key == "Beacon" && (Count(CardId.Beacon) > 0 || WorkExecution.Instance.CaptureState().Any(w => w.action == "Expansion:Beacon"))) reason = "봉화대는 하나만 건설할 수 있습니다.";
        else if (recipe.Station.HasValue && !Cards(recipe.Station.Value, true).Any()) reason = EndingCatalog.Name(recipe.Station.Value) + "이(가) 없거나 사용 중입니다.";
        else foreach (var material in recipe.Materials)
            if (Cards(material.Key, true).Count() < material.Value) { reason = EndingCatalog.Name(material.Key) + " 부족"; break; }
        return reason.Length == 0;
    }
    public static bool TryStartFromStack(EndingRecipe recipe, IList<GameObject> cards, out string reason)
    {
        reason = "주민과 필요한 카드를 정확히 겹쳐 주세요.";
        if (!EndingCatalog.StackRecipes.Contains(recipe) ||
            !CraftManager.TryCountStack(cards, out var counts) || !recipe.Matches(counts)) return false;
        if (!CanStart(recipe, out reason)) return false;

        GameObject worker = null, station = null;
        var materials = new List<GameObject>();
        foreach (var card in cards)
        {
            var kind = card.GetComponent<CardIdentity>().cardId;
            if (kind == CardId.Player) worker = card;
            else if (kind == recipe.Station) station = card;
            else materials.Add(card);
        }

        var participants = new List<GameObject>(materials);
        if (station) participants.Insert(0, station);
        if (!CardWorkService.TryBeginStackWork(new[] { worker }, participants, recipe.Duration,
            true, null, out var handle))
        {
            reason = "작업을 예약할 수 없습니다.";
            return false;
        }

        if (EndingCatalog.BasicBuildings.Contains(recipe))
            WorkExecution.Instance.BeginCraft(recipe.Output, recipe.Duration, handle, materials);
        else
            WorkExecution.Instance.BeginExpansion(recipe, handle, station, materials);
        WorkExecution.RefreshWorkers();
        return true;
    }

    // On a loose card, the armor type marks stored wear. Legacy fresh cards have both fields zero.
    private static int ArmorDurability(CardIdentity card, ArmorType armor)
    {
        int maximum = ResidentCombatStats.GetArmorMaxDurability(armor);
        var wear = card.Data.combat;
        if (wear == null || (wear.armorType == ArmorType.None && wear.armorDurability == 0)) return maximum;
        return Mathf.Clamp(wear.armorDurability, 0, maximum);
    }

    private static void StoreArmor(CardIdentity card, ArmorType armor, int remaining)
    {
        var wear = card.Data.combat ?? (card.Data.combat = new CardCombatData());
        wear.armorType = armor;
        wear.armorDurability = remaining;
    }

    public readonly struct ArmorStatus
    {
        public readonly EquipmentDefinition Gear;
        public readonly int Remaining, Maximum;
        public int Cost => (Maximum - Remaining + 3) / 4;
        public string Name => EndingCatalog.Name(Gear.Card);
        public ArmorStatus(EquipmentDefinition gear, int remaining)
        {
            Gear = gear;
            Maximum = ResidentCombatStats.GetArmorMaxDurability(gear.Armor);
            Remaining = Mathf.Clamp(remaining, 0, Maximum);
        }
    }

    public static bool TryGetArmor(GameObject target, out ArmorStatus status)
    {
        status = default;
        if (!target || !target.activeInHierarchy || !target.TryGetComponent<CardIdentity>(out var id)) return false;
        if (id.cardId == CardId.Player)
        {
            if (!target.TryGetComponent<ResidentCombatStats>(out var resident) || !resident.isActiveAndEnabled ||
                !resident.IsInitialized || resident.IsDead || resident.ArmorType == ArmorType.None) return false;
            status = new ArmorStatus(EquipmentCatalog.Find(resident.ArmorType), resident.ArmorDurability);
        }
        else
        {
            var gear = EquipmentCatalog.Find(id.cardId);
            if (gear == null || gear.Armor == ArmorType.None) return false;
            status = new ArmorStatus(gear, ArmorDurability(id, gear.Armor));
        }
        return true;
    }

    private static bool CanManageGear => !GameSaveController.IsRestoring && !GameplayAccess.IsGameOver &&
        !TurnBattleManager.IsBattleRunning && (FinalBattleController.IsIntermission || GameplayAccess.CanStartDayAction);

    public static bool CanRepair(GameObject target, out ArmorStatus status, out string reason)
    {
        reason = "";
        if (!TryGetArmor(target, out status) || !DataController.instance.gameData.Card.Contains(target))
            reason = "방어구가 없습니다.";
        else if (status.Cost == 0) reason = "수리 불필요";
        else if (!CanManageGear) reason = "지금은 수리할 수 없습니다.";
        else if (!FinalBattleController.IsIntermission && DayNightManager.Instance?.IsSelling == true) reason = "판매 모드를 종료하세요.";
        else if (CardWorkService.IsLocked(target)) reason = "작업 중";
        else if (DataController.instance.gameData.gold < status.Cost) reason = $"골드 부족 · {status.Cost}골드 필요";
        return reason.Length == 0;
    }

    public static bool TryRepair(GameObject target, out string message)
    {
        if (!CanRepair(target, out var status, out message)) return false;
        if (target.TryGetComponent<ResidentCombatStats>(out var resident))
            resident.EquipArmor(status.Gear.Armor);
        else
            StoreArmor(target.GetComponent<CardIdentity>(), status.Gear.Armor, status.Maximum);
        DataController.instance.gameData.AddGold(-status.Cost);
        GameEvents.OnInventoryChanged?.Invoke();
        GameSaveController.RequestSave();
        message = $"{status.Name} 수리 완료   ·   내구도 {status.Remaining} → {status.Maximum}   ·   {status.Cost}골드 사용";
        return true;
    }

    public static string ArmorDescription(ResidentCombatStats resident)
    {
        if (!TryGetArmor(resident.gameObject, out var armor)) return "방어구 없음";
        return armor.Name + (armor.Remaining == 0 ? " 파손" : $" {armor.Remaining}/{armor.Maximum}");
    }

    public static string EquipmentEffect(EquipmentDefinition gear, GameObject card)
    {
        if (gear.Armor == ArmorType.None || !card) return gear.Effect;
        int remaining = ArmorDurability(card.GetComponent<CardIdentity>(), gear.Armor);
        return remaining == 0 ? "파손 · 수리 필요" : $"내구도 {remaining}/{ResidentCombatStats.GetArmorMaxDurability(gear.Armor)}";
    }

    public static GameObject AvailableCard(CardId item)
    {
        var gear = EquipmentCatalog.Find(item);
        var cards = Cards(item, true);
        if (gear == null || gear.Armor == ArmorType.None) return cards.FirstOrDefault();
        return cards.OrderByDescending(c => ArmorDurability(c.GetComponent<CardIdentity>(), gear.Armor)).FirstOrDefault();
    }

    public static bool TryUse(CardId item, ResidentCombatStats resident, out string reason)
    {
        return TryUseCard(AvailableCard(item), resident, out reason);
    }

    public static bool TryUseCard(GameObject card, ResidentCombatStats resident, out string reason)
    {
        reason = "";
        if (!CanManageGear)
            reason = "지금은 사용할 수 없습니다.";
        else if (!resident || !resident.isActiveAndEnabled || !resident.IsInitialized || resident.IsDead ||
                 CardWorkService.IsLocked(resident.gameObject))
            reason = "사용 가능한 주민을 선택하세요.";
        else if (!card || !card.activeInHierarchy || CardWorkService.IsLocked(card))
            reason = "사용할 카드가 없습니다.";
        if (reason.Length != 0) return false;

        var cards = DataController.instance.gameData.Card;
        if (!cards.Contains(resident.gameObject) || !cards.Contains(card) || !card.TryGetComponent<CardIdentity>(out var identity))
        { reason = "마을에 있는 카드를 선택하세요."; return false; }
        if (identity.cardId == CardId.Medicine)
        {
            if (resident.CurrentHealth == resident.MaxHealth) { reason = "이미 최대 체력입니다."; return false; }
            if (!Remove(card)) { reason = "치료약을 사용할 수 없습니다."; return false; }
            resident.Heal(12);
            return true;
        }
        var gear = EquipmentCatalog.Find(identity.cardId);
        if (gear == null) { reason = "장비가 아닙니다."; return false; }
        int durability = ArmorDurability(identity, gear.Armor);
        if (gear.Armor != ArmorType.None && durability == 0)
        { reason = "파손된 방어구입니다. 공방에서 먼저 수리하세요."; return false; }
        if (gear.Weapon != WeaponType.None ? resident.WeaponType == gear.Weapon :
            resident.EquippedArmor == gear.Armor && resident.ArmorDurability >= durability)
        { reason = "이미 같은 장비를 착용 중입니다."; return false; }
        if (!ExchangeEquipment(resident, gear, durability, card))
        { reason = "장비를 교체할 수 없습니다."; return false; }
        return true;
    }

    // The original armory stack recipe equips its output directly without a loose input card.
    public static bool TryWearCraftedArmor(ResidentCombatStats resident, ArmorType armor)
    {
        var gear = EquipmentCatalog.Find(armor);
        return gear != null && resident && resident.IsInitialized &&
            ExchangeEquipment(resident, gear, ResidentCombatStats.GetArmorMaxDurability(armor), null);
    }

    private static bool ExchangeEquipment(ResidentCombatStats resident, EquipmentDefinition next, int durability, GameObject card)
    {
        var cards = DataController.instance.gameData.Card;
        var spawner = Object.FindObjectOfType<CardSpawner>();
        if (!spawner) return false;
        var previous = next.Weapon != WeaponType.None
            ? EquipmentCatalog.Find(resident.WeaponType) : EquipmentCatalog.Find(resident.ArmorType);

        // Spawn first so a missing prefab cannot consume an item or overwrite the equipped slot.
        GameObject returned = null;
        if (previous != null)
        {
            Vector3 position = card ? card.transform.position : resident.transform.position;
            if (!card || cards.Any(c => c && c != card && c.activeInHierarchy &&
                Mathf.Abs(c.transform.position.x - position.x) < 1.45f &&
                Mathf.Abs(c.transform.position.y - position.y) < 1.95f))
                position = CardSpawnPositionFinder.FindAvailablePosition(cards);
            returned = spawner.Spawn((int)previous.Card);
            if (!returned) return false;
            returned.name = previous.Card.ToString();
            returned.transform.SetPositionAndRotation(position, Quaternion.identity);
            if (previous.Armor != ArmorType.None)
                StoreArmor(returned.GetComponent<CardIdentity>(), previous.Armor, resident.ArmorDurability);
        }

        resident.WearEquipment(next, durability);
        if (card)
        {
            if (returned) cards[cards.IndexOf(card)] = returned;
            else cards.Remove(card);
            spawner.Despawn(card);
        }
        else if (returned) cards.Add(returned);
        GameManager.Instance?.RecalculateTotals();
        GameEvents.OnInventoryChanged?.Invoke();
        GameSaveController.RequestSave();
        return true;
    }
}

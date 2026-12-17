using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

public sealed class GameSaveStore
{
    [Serializable] private sealed class Envelope { public string payload, checksum; }
    public readonly string Path;
    public GameSaveStore(string path) { Path = path; }
    public bool Exists => File.Exists(Path) || File.Exists(Path + ".bak");
    public void Write(GameSaveData data)
    {
        Validate(data);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path));
        if (data.defeated) MarkDefeated(data.runId);
        string payload = JsonUtility.ToJson(data);
        string json = JsonUtility.ToJson(new Envelope { payload = payload, checksum = Hash(payload) });
        WriteDurable(Path + ".tmp", json);
        ReadFile(Path + ".tmp");
        if (File.Exists(Path)) File.Replace(Path + ".tmp", Path, Path + ".bak");
        else File.Move(Path + ".tmp", Path);
    }
    private void MarkDefeated(string id)
    {
        string marker = Path + ".ended";
        string[] ended = File.Exists(marker) ? File.ReadAllLines(marker) : Array.Empty<string>();
        if (ended.Contains(id)) return;
        WriteDurable(marker + ".tmp", string.Join("\n", ended.Concat(new[] { id })));
        if (File.Exists(marker)) File.Replace(marker + ".tmp", marker, null);
        else File.Move(marker + ".tmp", marker);
    }
    public bool TryRead(out GameSaveData data, out string message)
    {
        if (!TryReadSnapshot(out data, out message)) return false;
        if (data.defeated) { message = "종료된 게임입니다. 새 게임을 시작하세요."; return false; }
        return true;
    }
    public bool TryReadSnapshot(out GameSaveData data, out string message)
    {
        data = null; message = "";
        if (!Exists) { message = "저장된 진행이 없습니다."; return false; }
        try { data = ReadFile(Path); }
        catch (NotSupportedException e) { message = e.Message; return false; }
        catch (Exception)
        {
            try { data = ReadFile(Path + ".bak"); message = "저장 파일이 손상되어 직전 정상 백업을 불러왔습니다."; }
            catch (Exception e) { message = "저장 파일을 읽을 수 없습니다: " + e.Message; return false; }
        }
        try
        {
            if (File.Exists(Path + ".ended") && File.ReadAllLines(Path + ".ended").Contains(data.runId))
                data.defeated = true;
        }
        catch (Exception e) { data = null; message = "패배 기록을 확인할 수 없습니다: " + e.Message; return false; }
        return true;
    }
    private static GameSaveData ReadFile(string path)
    {
        var envelope = JsonUtility.FromJson<Envelope>(File.ReadAllText(path));
        if (envelope == null || string.IsNullOrEmpty(envelope.payload) || Hash(envelope.payload) != envelope.checksum)
            throw new InvalidDataException("저장 무결성 검사 실패");
        var data = JsonUtility.FromJson<GameSaveData>(envelope.payload);
        Validate(data);
        return data;
    }
    private static string Hash(string value)
    {
        using (var sha = SHA256.Create()) return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(value)));
    }
    private static void WriteDurable(string path, string value)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(value);
        using (var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None))
        { stream.Write(bytes, 0, bytes.Length); stream.Flush(true); }
    }
    public static void Validate(GameSaveData data)
    {
        if (data == null) throw new InvalidDataException("빈 저장 데이터");
        if (data.version != 1 && data.version != 2) throw new NotSupportedException("지원하지 않는 저장 버전입니다. 원본을 보존합니다.");
        if (string.IsNullOrEmpty(data.runId) || data.economy == null || data.day == null || data.battle == null ||
            data.cards == null || data.enemies == null || data.stacks == null || data.works == null ||
            data.economy.gold < 0 || data.economy.Day < 0 || !Finite(data.day.remaining) || data.day.remaining < 0 ||
            !Enum.IsDefined(typeof(MerchantRequestStage), data.economy.merchantRequest) ||
            data.economy.CardLimit < 0 || data.economy.storeUpgrade < 0 || data.savedUtcTicks < DateTime.MinValue.Ticks ||
            data.savedUtcTicks > DateTime.MaxValue.Ticks || data.defeated != (data.day.phase == GamePhase.GameOver) ||
            double.IsNaN(data.elapsedSeconds) || double.IsInfinity(data.elapsedSeconds) || data.elapsedSeconds < 0 ||
            !new[] { 1f, 2f, 5f }.Contains(data.speed) || !Enum.IsDefined(typeof(GamePhase), data.day.phase))
            throw new InvalidDataException("게임 상태 검사 실패");
        if (data.version == 2 && (string.IsNullOrEmpty(data.campaignId) || data.ending == null ||
            !Enum.IsDefined(typeof(FinalBattlePhase), data.ending.phase) || data.ending.enemiesDefeated < 0 ||
            data.ending.clearDay < 0 || data.ending.clearResidents < 0 || data.ending.clearKills < 0 ||
            data.economy.warehouseBonus < 0 || data.economy.warehouseBonus > 45 || data.economy.warehouseBonus % 15 != 0))
            throw new InvalidDataException("최종전 진행 상태 검사 실패");
        var ids = new HashSet<string>();
        foreach (var card in data.cards)
        {
            if (card == null || string.IsNullOrEmpty(card.id) || !ids.Add(card.id) || !Enum.IsDefined(typeof(CardId), card.kind))
                throw new InvalidDataException("카드 ID 검사 실패");
            if (card.kind == CardId.Player && (card.combat == null || !card.combat.enabled || card.combat.maxHealth < 1 ||
                card.combat.currentHealth < 0 || card.combat.currentHealth > card.combat.maxHealth || card.combat.attackPower < 0 ||
                card.combat.armorDurability < 0 || !Enum.IsDefined(typeof(WeaponType), card.combat.weaponType) ||
                !Enum.IsDefined(typeof(ArmorType), card.combat.armorType))) throw new InvalidDataException("주민 능력치 검사 실패");
        }
        var grouped = new HashSet<string>();
        foreach (var stack in data.stacks)
        {
            if (stack == null || stack.cards == null || stack.cards.Count == 0) throw new InvalidDataException("빈 카드 묶음");
            foreach (string id in stack.cards)
                if (!ids.Contains(id) || !grouped.Add(id)) throw new InvalidDataException("카드 묶음 검사 실패");
        }
        if (!grouped.SetEquals(ids)) throw new InvalidDataException("묶음에 누락된 카드");
        var reserved = new HashSet<string>();
        var workIds = new HashSet<string>();
        foreach (var work in data.works)
        {
            if (work == null || string.IsNullOrEmpty(work.id) || !workIds.Add(work.id) || string.IsNullOrEmpty(work.action) ||
                work.outputs == null || work.produced < 0 || work.produced > work.outputs.Count ||
                !Finite(work.remaining) || work.remaining < 0 || !Finite(work.interval) || work.interval <= 0 ||
                !Finite(work.duration) || work.duration <= 0 || work.remaining > work.interval ||
                !Enum.IsDefined(typeof(ArmorType), work.armor) || work.residents == null || work.residents.Count == 0 || work.materials == null ||
                work.outputs.Any(c => !Enum.IsDefined(typeof(CardId), c)))
                throw new InvalidDataException("작업 검사 실패");
            WorkExecution.ValidateDefinition(work);
            var kind = CardCommandRegistry.HarvestTarget(work.action);
            if (kind.HasValue || work.queuedTargets?.Count > 0)
            {
                if (!kind.HasValue || work.materials.Count != 0 || work.canCancel ||
                    !data.cards.Any(c => c.id == work.target && c.kind == kind.Value))
                    throw new InvalidDataException("연속 채집 대상 검사 실패");
                foreach (string id in work.queuedTargets ?? Enumerable.Empty<string>())
                    if (!reserved.Add(id) || !data.cards.Any(c => c.id == id && c.kind == kind.Value))
                        throw new InvalidDataException("연속 채집 대기 카드 검사 실패");
            }
            var expansion = EndingCatalog.FindForSavedWork(work.action);
            if (expansion != null) {
                var actual = work.materials.Select(id => data.cards.FirstOrDefault(c => c.id == id)).ToArray();
                if (actual.Any(c => c == null) || actual.Length != expansion.Materials.Values.Sum() ||
                    expansion.Materials.Any(p => actual.Count(c => c.kind == p.Key) != p.Value) ||
                    (expansion.Station.HasValue && !data.cards.Any(c => c.id == work.target && c.kind == expansion.Station.Value)))
                    throw new InvalidDataException("제작 재료 또는 작업장 검사 실패");
            }
            foreach (string id in work.residents.Concat(work.materials).Concat(string.IsNullOrEmpty(work.target) ? Array.Empty<string>() : new[] { work.target }))
                if (!ids.Contains(id) || !reserved.Add(id)) throw new InvalidDataException("작업 참여 카드 검사 실패");
            foreach (string id in work.residents)
                if (!data.cards.Any(c => c.id == id && c.kind == CardId.Player)) throw new InvalidDataException("작업 주민 검사 실패");
        }
        foreach (var enemy in data.enemies)
            if (enemy == null || string.IsNullOrEmpty(enemy.id) || !ids.Add(enemy.id) || string.IsNullOrEmpty(enemy.kind) ||
                enemy.attacksMade < 0 || enemy.maximumHealth < 1 || enemy.health < 0 || enemy.health > enemy.maximumHealth || enemy.attack < 0)
                throw new InvalidDataException("적 검사 실패");
        if (data.day.step < 0 || data.day.step > 10 || data.day.consumed < 0 || data.day.deaths < 0 ||
            data.day.residents < data.day.consumed + data.day.deaths) throw new InvalidDataException("정산 검사 실패");
        if (data.battle.running && (data.battle.stage < 0 || data.battle.stage > 3 || data.battle.index < 0 ||
            !Finite(data.battle.remaining) || data.battle.remaining < 0 || data.battle.damage < 0 ||
            data.battle.residents == null || data.battle.enemies == null)) throw new InvalidDataException("전투 검사 실패");
        if (data.battle.running)
        {
            var battle = data.battle;
            var residentIds = new HashSet<string>(battle.residents);
            var enemyIds = new HashSet<string>(battle.enemies);
            if (residentIds.Count != battle.residents.Count || enemyIds.Count != battle.enemies.Count || residentIds.Overlaps(enemyIds) ||
                residentIds.Any(string.IsNullOrEmpty) || enemyIds.Any(string.IsNullOrEmpty) ||
                data.cards.Any(c => enemyIds.Contains(c.id) || (residentIds.Contains(c.id) && c.kind != CardId.Player)) ||
                data.enemies.Any(e => residentIds.Contains(e.id)) ||
                battle.index > (battle.enemyTurn ? battle.enemies.Count : battle.residents.Count) ||
                (battle.stage != 0 && (!(battle.enemyTurn ? enemyIds : residentIds).Contains(battle.attacker) ||
                (!(battle.enemyTurn ? residentIds : enemyIds).Contains(battle.target) &&
                !(battle.enemyTurn ? data.cards.Any(c => c.id == battle.target && c.kind == CardId.Player) : data.enemies.Any(e => e.id == battle.target))))))
                throw new InvalidDataException("전투 참여자 검사 실패");
        }
        if (data.hasTutorial)
        {
            var tutorial = data.tutorial;
            if (tutorial == null || tutorial.history == null || tutorial.purchaseIndex < 0 || tutorial.queued == null ||
                (tutorial.hasNotice && tutorial.notice == null)) throw new InvalidDataException("안내 검사 실패");
            var history = tutorial.history;
            if (history.purchases == null || history.sales == null || history.work == null ||
                history.purchases.Concat(history.sales).Any(c => !Enum.IsDefined(typeof(CardId), c)) ||
                history.work.Any(w => w == null || string.IsNullOrEmpty(w.action) || w.outputs == null || w.outputs.Any(c => !Enum.IsDefined(typeof(CardId), c))))
                throw new InvalidDataException("안내 기록 검사 실패");
            foreach (var notice in tutorial.queued.Concat(tutorial.hasNotice ? new[] { tutorial.notice } : Array.Empty<SavedNotice>()))
                if (notice == null || string.IsNullOrEmpty(notice.Title) || !Enum.IsDefined(typeof(TutorialTarget), notice.Target))
                    throw new InvalidDataException("안내창 검사 실패");
        }
    }
    private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
}

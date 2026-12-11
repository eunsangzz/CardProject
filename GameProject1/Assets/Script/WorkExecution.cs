using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// One serializable clock per job. Unity coroutines are not part of saved progress.
public sealed class WorkExecution : MonoBehaviour
{
    public static void ValidateDefinition(SavedWork state)
    {
        var expansion = EndingCatalog.Find(state.action);
        if (expansion != null) {
            if (!expansion.Outputs.SequenceEqual(state.outputs) || state.duration != expansion.Duration ||
                !Mathf.Approximately(state.interval, expansion.Duration / expansion.Quantity) || state.residents.Count != 1 ||
                state.armor != ArmorType.None || state.consumeTarget ||
                expansion.Station.HasValue == string.IsNullOrEmpty(state.target))
                throw new System.IO.InvalidDataException("확장 제작 정의가 변경되었습니다.");
            return;
        }
        ICardCommand[] commands = { new TreeToWoodCommand(), new RockToStoneCommand(), new BananaTreeToBananaCommand(),
            new StrawberryTreeToStrawberryCommand(), new WoodToBranchCommand(), new ForgeGoldCommand(), new ForgeIronCommand(),
            new HouseSpawnPlayerCommand(), new MineToBrickCommand(), new TimberToPanelCommand(), new WoodArmorCommand(), new IronArmorCommand() };
        var command = commands.FirstOrDefault(c => c.GetType().Name == state.action);
        if (command != null)
        {
            var armor = command is IronArmorCommand ? ArmorType.Iron : command is WoodArmorCommand ? ArmorType.Wood : ArmorType.None;
            if (string.IsNullOrEmpty(state.target) || !command.Outputs.SequenceEqual(state.outputs) ||
                state.duration != command.Duration || state.residents.Count != command.WorkerCost || state.armor != armor ||
                state.consumeTarget != command.ConsumeTarget || state.interval != command.Duration / Mathf.Max(1, state.outputs.Count))
                throw new System.IO.InvalidDataException("작업 정의가 변경되었습니다.");
            return;
        }
        var recipes = new Dictionary<CardId, float> { { CardId.House, 60 }, { CardId.Mine, 15 }, { CardId.Forge, 30 }, { CardId.Timber, 15 }, { CardId.Armory, 45 } };
        if (state.outputs.Count != 1 || !recipes.TryGetValue(state.outputs[0], out float duration) ||
            state.action != "Craft:" + state.outputs[0] || state.duration != duration || state.interval != duration ||
            state.residents.Count != 1 || !string.IsNullOrEmpty(state.target) || state.armor != ArmorType.None || state.consumeTarget)
            throw new System.IO.InvalidDataException("알 수 없는 제작 작업입니다.");
    }
    private sealed class Job { public SavedWork State; public CardWorkService.WorkHandle Handle; }
    private readonly List<Job> _jobs = new List<Job>();
    public static WorkExecution Instance
    {
        get
        {
            var found = FindObjectOfType<WorkExecution>();
            return found != null ? found : new GameObject("WorkExecution").AddComponent<WorkExecution>();
        }
    }
    public static void ResetSession()
    {
        var found = FindObjectOfType<WorkExecution>();
        if (found != null) found._jobs.Clear();
    }
    public List<SavedWork> CaptureState()
    {
        // A participant may have died after this frame's work Update.
        RemoveInvalidJobs();
        return _jobs.Select(j => SaveCopy.Of(j.State)).ToList();
    }
    private void RemoveInvalidJobs()
    {
        foreach (var job in _jobs.ToArray())
        {
            var expected = new HashSet<string>(job.State.residents.Concat(job.State.materials));
            if (!string.IsNullOrEmpty(job.State.target)) expected.Add(job.State.target);
            if (!job.Handle.Participants.Any(c => c == null || !c.activeInHierarchy ||
                !c.TryGetComponent<CardIdentity>(out var id) || !expected.Contains(id.UniqueId))) continue;
            _jobs.Remove(job);
            CardWorkService.EndResidentWork(job.Handle, false);
            RefreshWorkers();
            GameSaveController.RequestSave();
        }
    }
    public void BeginCommand(ICardCommand command, CardWorkService.WorkHandle handle, GameObject target, List<GameObject> materials)
    {
        var state = BaseState(handle, materials, command.Duration);
        state.action = command.GetType().Name;
        state.target = target.GetComponent<CardIdentity>().UniqueId;
        state.consumeTarget = command.ConsumeTarget;
        state.outputs.AddRange(command.Outputs);
        state.armor = command is IronArmorCommand ? ArmorType.Iron : command is WoodArmorCommand ? ArmorType.Wood : ArmorType.None;
        state.interval = command.Duration / Mathf.Max(1, state.outputs.Count);
        state.remaining = state.interval;
        if (command.GoldCost > 0) DataController.instance.gameData.AddGold(-command.GoldCost);
        Add(state, handle);
    }
    public void BeginCraft(CardId output, float duration, CardWorkService.WorkHandle handle, List<GameObject> materials)
    {
        var state = BaseState(handle, materials, duration);
        state.action = "Craft:" + output;
        state.outputs.Add(output);
        Add(state, handle);
    }
    public void BeginExpansion(EndingRecipe recipe, CardWorkService.WorkHandle handle, GameObject station, List<GameObject> materials)
    {
        var state = BaseState(handle, materials, recipe.Duration);
        state.action = "Expansion:" + recipe.Key;
        state.target = station != null ? station.GetComponent<CardIdentity>().UniqueId : null;
        state.outputs.AddRange(recipe.Outputs);
        state.interval = recipe.Duration / recipe.Quantity; state.remaining = state.interval;
        Add(state, handle);
    }
    private static SavedWork BaseState(CardWorkService.WorkHandle handle, List<GameObject> materials, float duration) => new SavedWork
    {
        id = Guid.NewGuid().ToString("N"), duration = duration, remaining = duration, interval = duration,
        residents = handle.Residents.Select(c => c.GetComponent<CardIdentity>().UniqueId).ToList(),
        materials = materials.Select(c => c.GetComponent<CardIdentity>().UniqueId).ToList(), canCancel = handle.CanCancel
    };
    private void Add(SavedWork state, CardWorkService.WorkHandle handle)
    {
        var job = new Job { State = state, Handle = handle };
        handle.OnCancel = () => Cancel(job);
        _jobs.Add(job);
        GameSaveController.RequestSave();
    }
    public void RestoreState(List<SavedWork> states, Dictionary<string, GameObject> cards)
    {
        _jobs.Clear();
        foreach (var original in states)
        {
            var state = SaveCopy.Of(original);
            var participants = state.materials.Select(id => cards[id]).ToList();
            if (!string.IsNullOrEmpty(state.target)) participants.Insert(0, cards[state.target]);
            var handle = CardWorkService.RestoreWork(state.residents.Select(id => cards[id]).ToList(), participants, state.canCancel);
            handle.Progress.ShowRemaining(state.duration, state.remaining + Mathf.Max(0, state.outputs.Count - state.produced - 1) * state.interval);
            Add(state, handle);
        }
    }
    private void Cancel(Job job)
    {
        if (!_jobs.Remove(job)) return;
        RefreshWorkers();
        GameSaveController.RequestSave();
    }
    private void Update()
    {
        RemoveInvalidJobs();
        if (GameTimeController.IsSimulationPaused || GameplayAccess.IsGameOver || GameSaveController.IsRestoring || FinalBattleController.FreezesVillage) return;
        var manager = FindObjectOfType<CardManager>();
        if (manager == null) return;
        foreach (var job in _jobs.ToArray())
        {
            var s = job.State;
            if (job.Handle.Participants.Any(c => c == null || !c.activeInHierarchy))
            {
                _jobs.Remove(job);
                CardWorkService.EndResidentWork(job.Handle, false);
                RefreshWorkers();
                GameSaveController.RequestSave();
                continue;
            }
            s.remaining = Mathf.Max(0, s.remaining - Time.deltaTime);
            float remainingTotal = s.remaining + Mathf.Max(0, s.outputs.Count - s.produced - 1) * s.interval;
            job.Handle.Progress?.ShowRemaining(s.duration, remainingTotal);
            if (s.remaining > 0) continue;
            if (s.produced < s.outputs.Count)
            {
                if (!manager.TrySpawnInventoryCard(s.outputs[s.produced])) continue;
                s.produced++;
                if (EndingCatalog.Find(s.action) != null) { s.canCancel = false; job.Handle.CanCancel = false; }
                GameSaveController.RequestSave();
                if (s.produced < s.outputs.Count) { s.remaining = s.interval; continue; }
            }
            if (s.armor != ArmorType.None &&
                !EndingInventory.TryWearCraftedArmor(job.Handle.Residents[0].GetComponent<ResidentCombatStats>(), s.armor))
                continue;
            foreach (var card in job.Handle.Participants.ToArray())
            {
                string id = card.GetComponent<CardIdentity>().UniqueId;
                if (s.materials.Contains(id) || (s.consumeTarget && s.target == id))
                    EndingInventory.Remove(card);
            }
            _jobs.Remove(job);
            CardWorkService.EndResidentWork(job.Handle, false);
            RefreshWorkers();
            GameManager.Instance?.RecalculateTotals();
            // Preserve the existing post-work stacking/automatic work behavior.
            foreach (var resident in job.Handle.Residents)
                if (resident != null && resident.activeInHierarchy) CardStackService.TryMergeWithMatchingCard(resident);
            GameplayEvents.RaiseWorkCompleted(new WorkResult(s.action, s.outputs.ToArray()));
        }
    }
    public static void RefreshWorkers()
    {
        var gd = DataController.instance.gameData;
        gd.SetWorker(gd.Card.Count(c => c != null && c.activeInHierarchy && c.TryGetComponent<CardIdentity>(out var identity) &&
            identity.cardId == CardId.Player && !CardWorkService.IsLocked(c)));
    }
}

public static class SaveCopy
{
    public static T Of<T>(T value) => JsonUtility.FromJson<T>(JsonUtility.ToJson(value));
}

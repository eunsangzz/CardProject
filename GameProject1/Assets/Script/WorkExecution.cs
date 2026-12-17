using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// One serializable clock per job. Unity coroutines are not part of saved progress.
public sealed class WorkExecution : MonoBehaviour
{
    private static readonly Dictionary<string, ICardCommand> CommandDefinitions =
        CardCommandRegistry.Bulid().Values.ToDictionary(command => command.GetType().Name);

    // Each previous save must match both the old duration and its per-output interval.
    private static float PreviousDuration(string action) => action switch
    {
        "Craft:Forge" => 30,
        "Craft:House" or nameof(HouseSpawnPlayerCommand) => 60,
        "Craft:Armory" or "Expansion:Infirmary" => 45,
        "Expansion:Warehouse" => 30,
        "Expansion:Logging" or "Expansion:Quarrying" => 10,
        "Expansion:Grain" or "Expansion:Herb" => 40,
        "Expansion:Bread" or "Expansion:Charcoal" or "Expansion:Medicine" => 15,
        "Expansion:Steel" => 20,
        nameof(IronVeinToIronCommand) => 12,
        nameof(GoldVeinToGoldCommand) => 16,
        _ => -1
    };

    private static bool TimingMatches(SavedWork state, float seconds)
    {
        return state.duration > 0 && (state.duration == seconds || state.duration == PreviousDuration(state.action)) &&
            Mathf.Approximately(state.interval, state.duration / Mathf.Max(1, state.outputs.Count));
    }

    public static void ValidateDefinition(SavedWork state) => ValidatedDuration(state);

    private static float ValidatedDuration(SavedWork state)
    {
        var expansion = EndingCatalog.FindForSavedWork(state.action);
        if (expansion != null) {
            if (!expansion.Outputs.SequenceEqual(state.outputs) || !TimingMatches(state, expansion.Duration) ||
                state.residents.Count != 1 ||
                state.armor != ArmorType.None || state.consumeTarget ||
                (expansion.IsContinuous && state.produced != 0) ||
                expansion.Station.HasValue == string.IsNullOrEmpty(state.target))
                throw new System.IO.InvalidDataException("확장 제작 정의가 변경되었습니다.");
            return expansion.Duration;
        }
        if (CommandDefinitions.TryGetValue(state.action, out var command))
        {
            var armor = command is IronArmorCommand ? ArmorType.Iron : command is WoodArmorCommand ? ArmorType.Wood : ArmorType.None;
            if (string.IsNullOrEmpty(state.target) || !command.Outputs.SequenceEqual(state.outputs) ||
                !TimingMatches(state, command.Duration) || state.residents.Count != command.WorkerCost || state.armor != armor ||
                state.consumeTarget != command.ConsumeTarget)
                throw new System.IO.InvalidDataException("작업 정의가 변경되었습니다.");
            return command.Duration;
        }
        var building = EndingCatalog.BasicBuildings.FirstOrDefault(r => state.action == "Craft:" + r.Output);
        if (building == null || state.outputs.Count != 1 || state.outputs[0] != building.Output ||
            !TimingMatches(state, building.Duration) ||
            state.residents.Count != 1 || !string.IsNullOrEmpty(state.target) || state.armor != ArmorType.None || state.consumeTarget)
            throw new System.IO.InvalidDataException("알 수 없는 제작 작업입니다.");
        return building.Duration;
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
            expected.UnionWith(job.State.queuedTargets);
            if (!job.Handle.Participants.Any(c => c == null || !c.activeInHierarchy ||
                !c.TryGetComponent<CardIdentity>(out var id) || !expected.Contains(id.UniqueId))) continue;
            _jobs.Remove(job);
            CardWorkService.EndResidentWork(job.Handle, false);
            RefreshWorkers();
            GameSaveController.RequestSave();
        }
    }
    public void BeginCommand(ICardCommand command, CardWorkService.WorkHandle handle, GameObject target,
        List<GameObject> materials, List<GameObject> queuedTargets = null)
    {
        var state = BaseState(handle, materials, command.Duration);
        state.action = command.GetType().Name;
        state.target = target.GetComponent<CardIdentity>().UniqueId;
        state.consumeTarget = command.ConsumeTarget;
        if (queuedTargets != null)
            state.queuedTargets.AddRange(queuedTargets.Select(c => c.GetComponent<CardIdentity>().UniqueId));
        state.outputs.AddRange(command.Outputs);
        state.armor = command is IronArmorCommand ? ArmorType.Iron : command is WoodArmorCommand ? ArmorType.Wood : ArmorType.None;
        state.interval = command.Duration / Mathf.Max(1, state.outputs.Count);
        state.remaining = state.interval;
        if (command.GoldCost > 0) DataController.instance.gameData.AddGold(-command.GoldCost);
        Add(state, handle);
    }
    internal bool TryAppendHarvest(GameObject target, CardId kind, List<GameObject> incoming)
    {
        if (!GameplayAccess.CanStartDayAction || TurnBattleManager.IsBattleRunning) return false;
        var job = _jobs.Find(j => j.Handle.Participants.Contains(target));
        if (job == null || CardCommandRegistry.HarvestTarget(job.State.action) != kind) return false;

        // Keep the active target, output count and clock intact, including on player pause.
        CardWorkService.AppendHarvestTargets(job.Handle, incoming);
        foreach (var card in incoming)
            job.State.queuedTargets.Add(card.GetComponent<CardIdentity>().UniqueId);
        GameSaveController.RequestSave();
        return true;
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
        // Show the actual result over a recipe pile, also when resuming a saved choice.
        if (state.outputs.Count > 0 && (state.action.StartsWith("Craft:") || state.action.StartsWith("Expansion:")))
            handle.Progress.ShowProduct(state.outputs[0]);
        if (EndingCatalog.Find(state.action)?.IsContinuous == true)
        {
            CardWorkService.EnableWorkerRemoval(handle);
            handle.Progress.ShowRemaining(state.duration, state.remaining);
            handle.Progress.ShowProductionState(AtCapacity());
        }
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
            float seconds = ValidatedDuration(state);
            if (state.duration != seconds)
            {
                // Keep completed outputs, queued sources and progress toward the next card.
                float fractionLeft = Mathf.Clamp01(state.remaining / state.interval);
                state.duration = seconds;
                state.interval = seconds / Mathf.Max(1, state.outputs.Count);
                state.remaining = state.interval * fractionLeft;
            }
            state.queuedTargets ??= new List<string>(); // Saves from before sequential harvesting.
            var participants = state.materials.Concat(state.queuedTargets).Select(id => cards[id]).ToList();
            if (!string.IsNullOrEmpty(state.target)) participants.Insert(0, cards[state.target]);
            // Repeating jobs are always interruptible, even if the save omitted the flag.
            if (EndingCatalog.Find(state.action)?.IsContinuous == true) state.canCancel = true;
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
    private static bool AtCapacity()
    {
        var data = DataController.instance.gameData;
        return data.CardCount >= data.CardLimit;
    }

    private void Update()
    {
        RemoveInvalidJobs();
        if (!GameplayAccess.IsDaytime || GameTimeController.IsSimulationPaused || GameSaveController.IsRestoring || FinalBattleController.FreezesVillage) return;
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
            if (job.Handle.IsContinuous)
            {
                // A preceding station may just have filled the last slot this frame.
                bool full = AtCapacity();
                job.Handle.Progress.ShowProductionState(full);
                if (full) continue;
            }
            s.remaining = Mathf.Max(0, s.remaining - Time.deltaTime);
            float remainingTotal = s.remaining + Mathf.Max(0, s.outputs.Count - s.produced - 1) * s.interval;
            job.Handle.Progress?.ShowRemaining(s.duration, remainingTotal);
            if (s.remaining > 0) continue;
            if (s.produced < s.outputs.Count)
            {
                if (!manager.TrySpawnWorkOutput(s.outputs[s.produced], job.Handle.AnchorPosition, s.produced)) continue;
                if (job.Handle.IsContinuous)
                {
                    // Only the current cycle is saved. The worker and station stay assigned.
                    s.remaining = s.interval;
                    job.Handle.Progress.ShowRemaining(s.duration, s.remaining);
                    job.Handle.Progress.ShowProductionState(AtCapacity());
                    GameSaveController.RequestSave();
                    GameplayEvents.RaiseWorkCompleted(new WorkResult(s.action, s.outputs.ToArray()));
                    continue;
                }
                s.produced++;
                if (EndingCatalog.Find(s.action) != null) { s.canCancel = false; job.Handle.CanCancel = false; }
                GameSaveController.RequestSave();
                if (s.produced < s.outputs.Count) { s.remaining = s.interval; continue; }
            }
            if (s.queuedTargets.Count > 0)
            {
                // Finish this source only. Keep the same worker, position and remaining cards locked.
                var consumed = job.Handle.Participants[job.Handle.Residents.Count];
                if (!EndingInventory.Remove(consumed)) continue;
                s.target = s.queuedTargets[0];
                s.queuedTargets.RemoveAt(0);
                s.produced = 0;
                s.remaining = s.interval;
                CardWorkService.AdvanceHarvest(job.Handle, consumed, s.duration);
                GameManager.Instance?.RecalculateTotals();
                GameSaveController.RequestSave();
                GameplayEvents.RaiseWorkCompleted(new WorkResult(s.action, s.outputs.ToArray()));
                continue;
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
                if (resident != null && resident.activeInHierarchy) CardStackService.TryMergeWithMatchingCard(resident, manualDrop: false);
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

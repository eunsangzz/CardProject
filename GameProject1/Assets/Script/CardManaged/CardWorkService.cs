using System.Collections.Generic;
using UnityEngine;

public static class CardWorkService
{
    public sealed class WorkHandle
    {
        internal readonly List<GameObject> Residents = new List<GameObject>();
        internal readonly List<GameObject> Participants = new List<GameObject>();
        internal readonly Dictionary<GameObject, Vector3> OriginalPositions =
            new Dictionary<GameObject, Vector3>();
        internal CardWorkProgress Progress;
        internal bool CanCancel;
        internal bool IsContinuous;
        internal bool IsCanceled;
        internal System.Action OnCancel;

        public Vector3 AnchorPosition => Residents[0].transform.position;
    }

    private static readonly HashSet<GameObject> _lockedCards =
        new HashSet<GameObject>();
    private static readonly Dictionary<GameObject, WorkHandle> _workByCard =
        new Dictionary<GameObject, WorkHandle>();

    public static void ResetSession()
    {
        WorkExecution.ResetSession();
        foreach (WorkHandle handle in new HashSet<WorkHandle>(_workByCard.Values))
        {
            handle.IsCanceled = true;
            if (handle.Progress != null) handle.Progress.Finish();
            foreach (GameObject card in handle.Participants)
                if (card != null) SetDragEnabled(card, true);
        }
        _workByCard.Clear();
        _lockedCards.Clear();
    }

    public static bool IsLocked(GameObject card)
    {
        return card != null && _lockedCards.Contains(card);
    }

    public static bool IsAnyLocked(IList<GameObject> cards)
    {
        if (cards == null) return false;

        for (int i = 0; i < cards.Count; i++)
        {
            if (IsLocked(cards[i]))
                return true;
        }

        return false;
    }

    public static int LockedCardCount => _lockedCards.Count;
    public static int ActiveWorkCardCount => _workByCard.Count;

    public static void Lock(GameObject card)
    {
        if (!card) return;
        CardOutputFlight.Settle(card);
        _lockedCards.Add(card);
    }

    public static void Unlock(GameObject card)
    {
        if (card != null)
            _lockedCards.Remove(card);
    }

    public static bool TryBeginResidentWork(
        GameObject target,
        int residentCount,
        out WorkHandle handle)
    {
        var participants = new List<GameObject>();
        if (target != null)
            participants.Add(target);

        return TryBeginWork(
            participants,
            residentCount,
            0f,
            out handle);
    }

    public static bool TryBeginWork(
        IList<GameObject> workCards,
        int residentCount,
        float duration,
        out WorkHandle handle)
    {
        handle = new WorkHandle();
        if (!GameTimeController.CanStartWork)
            return false;

        if (residentCount <= 0)
            return false;

        if (workCards != null)
        {
            for (int i = 0; i < workCards.Count; i++)
            {
                if (IsLocked(workCards[i]))
                    return false;
            }
        }

        var gameData = DataController.instance != null
            ? DataController.instance.gameData
            : null;

        if (gameData == null || gameData.Card == null)
            return false;

        AddMissingResidentsToRuntimeList(gameData);

        for (int i = 0; i < gameData.Card.Count; i++)
        {
            GameObject card = gameData.Card[i];
            if (card == null ||
                !card.activeInHierarchy ||
                IsLocked(card) ||
                !card.TryGetComponent(out CardIdentity identity) ||
                identity.cardId != CardId.Player)
            {
                continue;
            }

            CardStackService.Detach(card);
            handle.Residents.Add(card);
            handle.Participants.Add(card);
            handle.OriginalPositions[card] = card.transform.position;

            _workByCard[card] = handle;
            Lock(card);
            SetDragEnabled(card, false);

            if (handle.Residents.Count >= residentCount)
                break;
        }

        if (handle.Residents.Count < residentCount)
        {
            EndResidentWork(handle);
            handle = null;
            return false;
        }

        if (workCards != null)
        {
            for (int i = 0; i < workCards.Count; i++)
            {
                GameObject card = workCards[i];
                if (card == null || handle.Participants.Contains(card))
                    continue;

                CardStackService.Detach(card);
                handle.Participants.Add(card);
                handle.OriginalPositions[card] = card.transform.position;
                _workByCard[card] = handle;
                Lock(card);
                SetDragEnabled(card, false);
            }
        }

        ArrangeWork(handle, duration);
        return true;
    }

    public static bool TryBeginStackWork(
        IList<GameObject> residents,
        IList<GameObject> workCards,
        float duration,
        bool canCancel,
        System.Action onCancel,
        out WorkHandle handle)
    {
        handle = new WorkHandle
        {
            CanCancel = canCancel,
            OnCancel = onCancel
        };
        if (!GameTimeController.CanStartWork)
            return false;

        if (residents == null || residents.Count == 0)
            return false;

        for (int i = 0; i < residents.Count; i++)
        {
            GameObject resident = residents[i];
            if (resident == null ||
                IsLocked(resident) ||
                !resident.TryGetComponent(out CardIdentity identity) ||
                identity.cardId != CardId.Player)
            {
                return false;
            }
        }

        if (workCards != null)
        {
            for (int i = 0; i < workCards.Count; i++)
            {
                if (IsLocked(workCards[i]))
                    return false;
            }
        }

        for (int i = 0; i < residents.Count; i++)
            AddParticipant(handle, residents[i], isResident: true);

        if (workCards != null)
        {
            for (int i = 0; i < workCards.Count; i++)
                AddParticipant(handle, workCards[i], isResident: false);
        }

        ArrangeWork(handle, duration);
        return true;
    }

    private static void ArrangeWork(WorkHandle handle, float duration)
    {
        var resident = handle.Residents[0];
        CardStackService.CreateWorkStack(resident, handle.Participants);
        handle.Progress = resident.GetComponent<CardWorkProgress>() ?? resident.AddComponent<CardWorkProgress>();
        handle.Progress.Configure(handle.Participants, handle.Residents.Count);
        if (duration > 0f) handle.Progress.Begin(duration);
    }

    // The job keeps both cards reserved, but the resident alone can be pulled off.
    internal static void EnableWorkerRemoval(WorkHandle handle)
    {
        handle.IsContinuous = true;
        SetDragEnabled(handle.Residents[0], true);
    }

    internal static bool CanPullWorker(GameObject card) =>
        _workByCard.TryGetValue(card, out var handle) && handle.IsContinuous &&
        handle.Residents[0] == card && !handle.IsCanceled;

    public static bool TryCancelWork(GameObject card)
    {
        if (!GameplayAccess.CanInteract) return false;
        if (card == null ||
            !_workByCard.TryGetValue(card, out WorkHandle handle) ||
            handle == null ||
            !handle.CanCancel ||
            handle.IsCanceled)
        {
            return false;
        }

        if (handle.IsContinuous)
        {
            var worker = handle.Residents[0];
            var station = handle.Participants[1];
            // Preserve the actual board position even after a reload or a map resize.
            var position = station.transform.position;
            position.z = 0;
            handle.OriginalPositions[station] = position;
            handle.OriginalPositions[worker] = worker.TryGetComponent<MouseDrag>(out var drag) && drag.IsDragging
                ? worker.transform.position
                : CardSpawnPositionFinder.FindWorkOutputPosition(DataController.instance.gameData.Card, CardId.Player, position);
        }
        handle.IsCanceled = true;
        EndResidentWork(handle, false);
        handle.OnCancel?.Invoke();
        return true;
    }

    private static void AddMissingResidentsToRuntimeList(GameData gameData)
    {
        CardIdentity[] identities = Object.FindObjectsOfType<CardIdentity>();
        for (int i = 0; i < identities.Length; i++)
        {
            CardIdentity identity = identities[i];
            if (identity == null ||
                !identity.gameObject.activeInHierarchy ||
                identity.cardId != CardId.Player ||
                gameData.Card.Contains(identity.gameObject))
            {
                continue;
            }

            gameData.Card.Add(identity.gameObject);
        }
    }

    public static WorkHandle RestoreWork(List<GameObject> residents, List<GameObject> materials, bool canCancel)
    {
        var handle = new WorkHandle { CanCancel = canCancel };
        foreach (var resident in residents) AddParticipant(handle, resident, true);
        foreach (var material in materials) AddParticipant(handle, material, false);
        ArrangeWork(handle, 0f);
        return handle;
    }

    internal static void AppendHarvestTargets(WorkHandle handle, List<GameObject> incoming)
    {
        foreach (var card in incoming) AddParticipant(handle, card, false);
        CardStackService.AppendWorkCards(handle.Residents[0], incoming);
        handle.Progress.PositionAbove(incoming[incoming.Count - 1].transform);
    }

    internal static void AdvanceHarvest(WorkHandle handle, GameObject consumed, float duration)
    {
        // The pool may reuse this card before the rest of the pile is finished.
        handle.Participants.Remove(consumed);
        handle.OriginalPositions.Remove(consumed);
        ReleaseParticipant(handle, consumed);
        handle.Progress.Configure(handle.Participants, handle.Residents.Count);
        handle.Progress.ShowRemaining(duration, duration);
    }

    private static void ReleaseParticipant(WorkHandle handle, GameObject card)
    {
        if (!card) return;
        // A pooled object can already belong to a different, newly started job.
        if (_workByCard.TryGetValue(card, out var current) && current != handle) return;

        CardStackService.Detach(card);
        _workByCard.Remove(card);
        if (handle.OriginalPositions.TryGetValue(card, out var position))
            card.transform.position = CardStackService.ClampToView(position, Camera.main);

        SetDragEnabled(card, true);
        Unlock(card);
    }

    public static void EndResidentWork(WorkHandle handle, bool merge = true)
    {
        if (handle == null)
            return;

        if (handle.Progress != null)
            handle.Progress.Finish();

        foreach (var card in handle.Participants) ReleaseParticipant(handle, card);

        for (int i = 0; merge && i < handle.Residents.Count; i++)
        {
            GameObject resident = handle.Residents[i];
            if (resident != null)
                CardStackService.TryMergeWithMatchingCard(resident, manualDrop: false);
        }
    }

    private static void SetDragEnabled(GameObject card, bool enabled)
    {
        if (card != null && card.TryGetComponent(out MouseDrag drag))
            drag.enabled = enabled;
    }

    private static void AddParticipant(
        WorkHandle handle,
        GameObject card,
        bool isResident)
    {
        if (handle == null ||
            card == null ||
            handle.Participants.Contains(card))
        {
            return;
        }

        CardStackService.Detach(card);
        handle.Participants.Add(card);
        if (isResident)
            handle.Residents.Add(card);

        handle.OriginalPositions[card] = card.transform.position;
        _workByCard[card] = handle;
        Lock(card);
        SetDragEnabled(card, false);

        if (handle.CanCancel && card.GetComponent<CardWorkCancelClick>() == null)
            card.AddComponent<CardWorkCancelClick>();
    }
}

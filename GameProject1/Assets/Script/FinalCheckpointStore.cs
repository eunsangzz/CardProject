using System;
using System.IO;

// A checkpoint has its own backup and never shares the ordinary run's defeat marker.
public sealed class FinalCheckpointStore
{
    private readonly GameSaveStore _store;
    public FinalCheckpointStore(string path) { _store = new GameSaveStore(path); }
    public void Invalidate()
    {
        // Remove the fallback first. A completed main save is already durable before this is called.
        if (File.Exists(_store.Path + ".bak")) File.Delete(_store.Path + ".bak");
        if (File.Exists(_store.Path)) File.Delete(_store.Path);
    }
    public void Write(GameSaveData state)
    {
        if (state.version != 2 || state.defeated || state.ending == null || state.ending.phase != FinalBattlePhase.Preparation ||
            state.battle.running || state.enemies.Count != 0 || state.works.Count != 0 || state.day.phase != GamePhase.Daytime)
            throw new InvalidDataException("안전한 전투 준비 상태만 저장할 수 있습니다.");
        _store.Write(state);
    }
    public bool TryBranch(GameSaveData current, out GameSaveData branch, out string message)
    {
        branch = null; message = "다시 시작할 최종전 저장이 없습니다.";
        if (current == null || current.ending == null) return false;
        var phase = current.ending.phase;
        bool endedEncounter = current.defeated && (phase == FinalBattlePhase.Guards || phase == FinalBattlePhase.Boss);
        if (phase != FinalBattlePhase.Defeated && phase != FinalBattlePhase.Intermission && !endedEncounter) return false;
        if (!_store.TryRead(out var snapshot, out message)) return false;
        if (snapshot.version != 2 || snapshot.ending == null || snapshot.ending.phase != FinalBattlePhase.Preparation ||
            snapshot.campaignId != current.campaignId || string.IsNullOrEmpty(snapshot.campaignId)) {
            message = "현재 여정과 일치하는 전투 전 저장이 없습니다."; return false;
        }
        branch = SaveCopy.Of(snapshot); branch.runId = Guid.NewGuid().ToString("N"); branch.savedUtcTicks = DateTime.UtcNow.Ticks;
        return true;
    }
}

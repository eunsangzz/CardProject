using System;
using System.IO;
using NUnit.Framework;

public class EndingSaveTests
{
    private string _directory;
    private GameSaveStore _ordinary;
    private FinalCheckpointStore _checkpoint;
    [SetUp] public void Setup() {
        _directory=Path.Combine(Path.GetTempPath(),"Ending-"+Guid.NewGuid().ToString("N"));
        _ordinary=new GameSaveStore(Path.Combine(_directory,"progress.json"));
        _checkpoint=new FinalCheckpointStore(Path.Combine(_directory,"checkpoint.json"));
    }
    [TearDown] public void Cleanup(){if(Directory.Exists(_directory))Directory.Delete(_directory,true);}
    public static GameSaveData Sample() => new GameSaveData {
        version=2,runId="attempt",campaignId="campaign",savedUtcTicks=DateTime.UtcNow.Ticks,
        economy=new SavedEconomy { Day=7,gold=20,CardLimit=15 },ending=new SavedEnding {firstBattleWon=true},
        day=new SavedDay {phase=GamePhase.Daytime,remaining=42},randomState=123,
        cards={new SavedCard {id="bread",kind=CardId.Bread}},stacks={new SavedStack {cards={"bread"}}}
    };
    [Test] public void DefeatDoesNotPoisonProtectedCheckpointAndRetryBranchesRunId() {
        var state=Sample();_checkpoint.Write(state);
        state.defeated=true;state.day.phase=GamePhase.GameOver;state.ending.phase=FinalBattlePhase.Defeated;
        _ordinary.Write(state);Assert.IsFalse(_ordinary.TryRead(out _,out _));
        Assert.IsTrue(_checkpoint.TryBranch(state,out var retry,out var message),message);
        Assert.AreNotEqual(state.runId,retry.runId);Assert.AreEqual(state.campaignId,retry.campaignId);
        Assert.AreEqual(42,retry.day.remaining);Assert.AreEqual(CardId.Bread,retry.cards[0].kind);Assert.IsFalse(retry.defeated);
        _ordinary.Write(retry);Assert.IsTrue(_ordinary.TryRead(out _,out _));
    }
    [Test] public void OtherCampaignAndCompletedRunCannotLoadCheckpoint() {
        var state=Sample();_checkpoint.Write(state);state.ending.phase=FinalBattlePhase.Intermission;
        state.campaignId="other";Assert.IsFalse(_checkpoint.TryBranch(state,out _,out _));
        state.campaignId="campaign";state.ending.phase=FinalBattlePhase.Completed;Assert.IsFalse(_checkpoint.TryBranch(state,out _,out _));
    }
    [Test] public void DefeatMarkerOnCombatBackupStillAllowsProtectedRetry() {
        var state=Sample();_checkpoint.Write(state);state.ending.phase=FinalBattlePhase.Boss;_ordinary.Write(state);
        state.defeated=true;state.day.phase=GamePhase.GameOver;state.ending.phase=FinalBattlePhase.Defeated;_ordinary.Write(state);
        File.WriteAllText(_ordinary.Path,"corrupted primary");
        Assert.IsTrue(_ordinary.TryReadSnapshot(out var recovered,out _));Assert.IsTrue(recovered.defeated);
        Assert.IsTrue(_checkpoint.TryBranch(recovered,out var branch,out var message),message);
        Assert.IsFalse(branch.defeated);Assert.AreEqual(FinalBattlePhase.Preparation,branch.ending.phase);
    }
    [Test] public void CheckpointCannotBeOverwrittenByCombatOrDefeat() {
        var state=Sample();_checkpoint.Write(state);state.ending.phase=FinalBattlePhase.Guards;
        Assert.Throws<InvalidDataException>(()=>_checkpoint.Write(state));
        state.ending.phase=FinalBattlePhase.Intermission;Assert.IsTrue(_checkpoint.TryBranch(state,out var retry,out _));Assert.AreEqual(42,retry.day.remaining);
    }
    [Test] public void RecipeDefinitionsRoundTripAndRejectForgedMaterials() {
        foreach(var recipe in EndingCatalog.Recipes) {
            var state=new SavedWork {action="Expansion:"+recipe.Key,duration=recipe.Duration,interval=recipe.Duration/recipe.Quantity,
                residents={"worker"},outputs=new System.Collections.Generic.List<CardId>(recipe.Outputs),target=recipe.Station.HasValue?"station":null};
            Assert.DoesNotThrow(()=>WorkExecution.ValidateDefinition(state),recipe.Key);
            state.duration+=1;Assert.Throws<InvalidDataException>(()=>WorkExecution.ValidateDefinition(state));
        }
    }
    [Test] public void SaveContainsBossAttackCountAndIntermission() {
        var state=Sample();state.ending.phase=FinalBattlePhase.Boss;
        state.enemies.Add(new SavedEnemy {id="boss",kind=FinalEnemyView.BossKind,attack=12,maximumHealth=200,health=150,attacksMade=2});
        _ordinary.Write(state);Assert.IsTrue(_ordinary.TryRead(out var restored,out var message),message);
        Assert.AreEqual(2,restored.enemies[0].attacksMade);Assert.AreEqual(FinalBattlePhase.Boss,restored.ending.phase);
    }
}

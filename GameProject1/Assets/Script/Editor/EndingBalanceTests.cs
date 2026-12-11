using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public class EndingBalanceTests
{
    [UnityTest] public IEnumerator ActualTurnEngineMeetsPreparedAndUnpreparedWinRateTargets()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        yield return new EnterPlayMode();
        var battle = TurnBattleManager.Instance;
        var final = FinalBattleController.Ensure();
        var tick = (Action<float, bool>)Delegate.CreateDelegate(typeof(Action<float, bool>), battle,
            typeof(TurnBattleManager).GetMethod("Tick", BindingFlags.Instance | BindingFlags.NonPublic));
        var owned = new List<GameObject>();
        var report = new List<string>();
        int[] wins = new int[3];
        for (int team = 0; team < 3; team++)
        {
            for (int seed = 1; seed <= 1000; seed++)
            {
                TurnBattleManager.ResetSession(); FinalBattleController.ResetSession(); GameTimeController.ResetForNewGame();
                foreach (var go in owned) if (go != null) Object.DestroyImmediate(go);
                owned.Clear();
                var residents = new List<ResidentCombatStats>();
                int count = team == 0 ? 4 : team == 1 ? 3 : 2;
                for (int i = 0; i < count; i++)
                {
                    var go = new GameObject("Resident"); owned.Add(go);
                    var identity = go.AddComponent<CardIdentity>(); identity.InitializeNew(CardId.Player);
                    identity.Data.uniqueId = "resident-" + i;
                    var resident = go.AddComponent<ResidentCombatStats>(); resident.Initialize(identity);
                    if (team < 2)
                    {
                        bool steel = team == 1 && i < 2;
                        resident.TryEquipWeapon(steel ? WeaponType.SteelSword : WeaponType.IronSword);
                        resident.EquipArmor(steel ? ArmorType.Steel : ArmorType.Iron);
                    }
                    residents.Add(resident);
                }
                final.Restore(new SavedEnding { phase = FinalBattlePhase.Guards, firstBattleWon = true });
                for (int i = 0; i < 3; i++)
                {
                    var go = new GameObject("Guard"); owned.Add(go);
                    go.AddComponent<EnemyCombatStats>().RestoreState(new SavedEnemy {
                        id = "guard-" + i, kind = FinalEnemyView.GuardKind, maximumHealth = 20, health = 20, attack = 4 });
                }
                // Well-spaced seeds avoid correlated first xorshift samples.
                GameplayRandom.State = unchecked((uint)seed * 2654435761u);
                battle.StartBattle();
                Drive(battle, tick);
                if (final.State.phase == FinalBattlePhase.Intermission)
                {
                    // Prepared loadouts carry two medicines; spend on the most injured living residents.
                    if (team < 2) for (int medicine = 0; medicine < 2; medicine++)
                    {
                        var patient = residents.Where(r => !r.IsDead && r.CurrentHealth < r.MaxHealth)
                            .OrderBy(r => r.CurrentHealth).FirstOrDefault();
                        if (patient == null) break;
                        patient.Heal(12);
                    }
                    Assert.IsTrue(final.StartBoss());
                    owned.AddRange(Object.FindObjectsOfType<EnemyCombatStats>().Where(e => e.SaveKind == FinalEnemyView.BossKind).Select(e => e.gameObject));
                    Drive(battle, tick);
                    if (final.State.phase == FinalBattlePhase.Completed) wins[team]++;
                }
                // Release any pause before letting a frame run and clear destroyed combatants.
                final.Restore(new SavedEnding());
                if (seed % 50 == 0) yield return null;
            }
            report.Add(new[] { "4 iron + 2 medicine", "2 steel / 1 iron + 2 medicine", "2 unarmed" }[team] + ": " + wins[team] + "/1000");
        }
        foreach (var go in owned) if (go != null) Object.DestroyImmediate(go);
        Directory.CreateDirectory("Library/EndingImplementation");
        File.WriteAllLines("Library/EndingImplementation/balance.txt", report);
        Debug.Log(string.Join("\n", report));
        Object.DestroyImmediate(final.gameObject); Object.DestroyImmediate(battle.gameObject);
        Object.DestroyImmediate(DataController.instance.gameObject);
        yield return new ExitPlayMode();
        Assert.GreaterOrEqual(wins[0], 850); Assert.GreaterOrEqual(wins[1], 850); Assert.LessOrEqual(wins[2], 200);
    }
    private static void Drive(TurnBattleManager battle, Action<float, bool> tick)
    {
        for (int step = 0; step < 10000 && TurnBattleManager.IsBattleRunning; step++) tick(1f, false);
        Assert.IsFalse(TurnBattleManager.IsBattleRunning, "Battle state machine did not terminate.");
    }
}

using System;
using System.IO;
using System.Linq;
using System.Reflection;
using FloodFill.ThreeD;
using FloodFill.ThreeD.Achievements;
using FloodFill.ThreeD.Economy;
using FloodFill.ThreeD.PowerUps;
using FloodFill.ThreeD.Solver;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace FloodFill.Development.AutoSolver
{
    public static class DevelopmentAchievementVerification
    {
        private static string root;
        private static int stage,checks,move;
        private static double deadline;
        private static FloodFillMobileUI3D ui;
        private static FloodFillGameManager3D game;
        private static FloodAchievementService service;
        private static FloodFillSolverResult plan;
        private static int[] representatives;
        private static long coins,diamonds;
        private static double normalMoves,wins;
        private static void Check(bool ok,string message){checks++;if(!ok)throw new Exception(message+" (stage "+stage+")");}
        public static void BeginBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Use isolated /tmp project.");
            root=Path.Combine(FloodProfilePaths3D.TestBase,"development-achievements-"+Guid.NewGuid().ToString("N"));FloodProfilePaths3D.SetEditorTestRoot(root);FloodPowerUpInventory3D.ResetCacheForVerification();FloodLevelProgression3D.Reload();
            for(int level=1;level<=26;level++)FloodLevelProgression3D.RecordRestrictedCompletion(0,2,level,true);
            var settings=Resources.Load<FloodAchievementSettings>("FloodAchievements");var engine=new AchievementEngine(settings.database.Load(),new AchievementSaveData());
            engine.Import(Enumerable.Range(1,4).Select(l=>new AchievementLevelRecord{key=AchievementEngine.NumberedKey(0,2,l),mode=0,difficulty=2,level=l,completed=true,size=6,legacy=true}));engine.Data.importVersion=2;
            Check(new AchievementPersistence(Path.Combine(FloodProfilePaths3D.PersistentPath,settings.saveFileName)).Save(engine.Data),"Save old profile with only four credited Hard levels");
            EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
            EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");deadline=EditorApplication.timeSinceStartup+180;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
        }
        private static bool Ready=>game!=null&&game.CanSolverStep&&Time.time>=game.BoardManager.VisualsSettledAt;
        private static void CachePlan()
        {
            Check(game.BoardManager.TryCreateSolverSnapshot(out var snapshot),"Board snapshot");Check(FloodFillRegionGraph3D.TryBuild(snapshot,out var graph),"Region graph");
            representatives=graph.RepresentativeLogicalIndices;plan=game.LastSolverResult;move=0;Check(plan!=null&&plan.BestMoveCount>0,"Playable solver plan");
        }
        private static void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Timeout at stage "+stage);
                if(!Application.isPlaying)return;
                ui=UnityEngine.Object.FindAnyObjectByType<FloodFillMobileUI3D>();game=UnityEngine.Object.FindAnyObjectByType<FloodFillGameManager3D>();service=FloodAchievementService.Instance;
                if(ui==null||!ui.IsBuilt||service==null||!service.Ready)return;
                if(stage==0)
                {
                    var tough=service.Engine.Catalog.achievements.Single(d=>d.id=="ff3d.009");
                    Check(service.Engine.Data.importVersion==3,"Upgrade historical import policy");Check(service.Engine.Progress(tough,tough.tiers[0]).value==26&&service.Engine.Progress(tough,tough.tiers[1]).completed,"Recover all 26 Hard clears and unlock their milestones");
                    Check(FloodEconomyService3D.Reward(tough.tiers[1].id)!=null,"Recovered milestone exposes its pending reward");
                    int rewards=FloodEconomyService3D.Rewards.Count;service.ReconcileDevelopmentCompletions();Check(FloodEconomyService3D.Rewards.Count==rewards&&service.Engine.Progress(tough,tough.tiers[0]).value==26,"Migration is idempotent");
                    coins=FloodEconomyService3D.Coins;diamonds=FloodEconomyService3D.Diamonds;ui.StartSelectedLevel(0,0,1);stage=1;return;
                }
                if(stage==1&&Ready){ui.StartDevelopmentSolver();stage=2;return;}
                if(stage==2)
                {
                    if(game.State!=FloodFillGameManager3D.GameState.Won||!game.IsResultReady)return;
                    var record=service.Engine.Level(AchievementEngine.NumberedKey(0,0,1));
                    Check(game.EconomyAttempt.achievementTesting&&game.CurrentAchievementAttempt.eligible,"Development Tools enables achievement testing");
                    Check(record.completed&&record.stars==FloodLevelProgression3D.Stars(game.CapturePowerUpCheckpoint(),true)&&record.stars>1&&record.bestMoves==game.MoveCount,"Development Tools achievement records use the actual star rating and moves, without the consumable-solver cap");
                    Check(!game.CurrentAchievementAttempt.assisted,"Testing solver alone does not simulate power-up use");
                    Check(service.Engine.Statistics().normalMoves>0&&service.Engine.Statistics().capturedCubes>0,"Development Tools records actual move and capture events");
                    Check(FloodEconomyService3D.Coins==coins&&FloodEconomyService3D.Diamonds==diamonds,"Development completion does not auto-grant level currency");
                    Check(FloodAutoSolverInventory3D.Count==0,"Development solver does not consume player solver stock");
                    ui.OpenLevelSelection();ui.StartSelectedLevel(0,0,2);stage=3;return;
                }
                if(stage==3&&Ready)
                {
                    var adapter=AutoSolverAdapter.FindActive();Check(adapter!=null&&adapter.TryCaptureSnapshot(out _,out _),"Editor solver snapshot available");
                    Check(!game.EconomyAttempt.achievementTesting,"Reading a solver snapshot does not alter achievement eligibility");
                    CachePlan();normalMoves=service.Engine.Statistics().normalMoves;wins=service.Engine.Statistics().wins;stage=4;return;
                }
                if(stage==4)
                {
                    if(game.State==FloodFillGameManager3D.GameState.Won)
                    {
                        if(!game.IsResultReady)return;
                        Check(game.EconomyAttempt.achievementTesting&&service.Engine.Level(AchievementEngine.NumberedKey(0,0,2)).completed,"Editor solver commits completion achievements");
                        Check(service.Engine.Statistics().normalMoves>normalMoves&&service.Engine.Statistics().wins==wins+1,"Editor solver records moves and wins normally");
                        var saved=game.CapturePowerUpCheckpoint();double actualWins=service.Engine.Statistics().wins,actualMoves=service.Engine.Statistics().normalMoves;
                        FloodAchievementService.RecoverCheckpoint(saved);FloodAchievementService.RecoverCheckpoint(saved);
                        Check(service.Engine.Statistics().wins==actualWins&&service.Engine.Statistics().normalMoves==actualMoves,"Checkpoint recovery does not count a test completion twice");
                        Check(FloodEconomyService3D.Coins==coins&&FloodEconomyService3D.Diamonds==diamonds,"Editor solver remains isolated from automatic level currency");
                        ui.OpenLevelSelection();ui.StartSelectedLevel(0,0,3);stage=5;return;
                    }
                    if(!Ready)return;Check(move<plan.BestMoveCount,"Editor plan stays in bounds");
                    var adapter=AutoSolverAdapter.FindActive();Check(adapter.TryInvokeMove(game.BoardManager.CellAtLogical(representatives[plan.BestRegionSequence[move]]),plan.BestColorSequence[move],out var error),"Editor solver move: "+error);move++;return;
                }
                if(stage==5&&Ready)
                {
                    CachePlan();var stock=FloodPowerUpInventory3D.ReadIsolatedTestProfile(root);stock.stock[4]=1;Check(FloodPowerUpInventory3D.SaveIsolatedTestProfile(root,stock.economy,stock.stock,out _),"Grant legitimate consumable solver for policy regression");
                    normalMoves=service.Engine.Statistics().normalMoves;typeof(FloodFillMobileUI3D).GetMethod("StartPlayerAutoSolver",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(ui,null);stage=6;return;
                }
                if(stage==6)
                {
                    if(game.State==FloodFillGameManager3D.GameState.Won)
                    {
                        if(!game.IsResultReady)return;
                        Check(!game.EconomyAttempt.achievementTesting&&service.Engine.Level(AchievementEngine.NumberedKey(0,0,3)).completed,"Consumable player solver retains completion-only credit");
                        Check(service.Engine.Statistics().normalMoves==normalMoves,"Consumable player solver does not gain testing-only skill credit");
                        Check(FloodAutoSolverInventory3D.Count==0,"Player solver still consumes one unit");
                        service.Flush();File.WriteAllText("/tmp/FloodDevelopmentAchievementVerification.txt","PASS: "+checks+" checks; backfilled 26 Hard clears from old four-level achievement profile, pending milestone rewards, idempotent migration; actual Development Tools and Editor adapter playback records achievements; repeat checkpoint recovery deduplicates; currency isolation and player consumable policy preserved.\n");
                        EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();EditorApplication.delayCall+=()=>EditorApplication.Exit(0);return;
                    }
                    return;
                }
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText("/tmp/FloodDevelopmentAchievementVerification.txt","FAIL: "+e);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
        }
    }
}

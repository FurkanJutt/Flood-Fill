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
        private static bool checkedPlayerPrecedence;
        private static double deadline;
        private static MobileUI ui;
        private static GameManager game;
        private static AchievementService service;
        private static SolverResult plan;
        private static int[] representatives;
        private static long coins,diamonds;
        private static double normalMoves,wins;
        private static void Check(bool ok,string message){checks++;if(!ok)throw new Exception(message+" (stage "+stage+")");}
        public static void BeginBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Use isolated /tmp project.");
            root=Path.Combine(ProfilePaths.TestBase,"development-achievements-"+Guid.NewGuid().ToString("N"));ProfilePaths.SetEditorTestRoot(root);PowerUpInventory.ResetCacheForVerification();LevelProgression.Reload();
            for(int level=1;level<=26;level++)LevelProgression.RecordRestrictedCompletion(0,2,level,true);
            var settings=Resources.Load<AchievementSettings>("FloodAchievements");var engine=new AchievementEngine(settings.database.Load(),new AchievementSaveData());
            engine.Import(Enumerable.Range(1,4).Select(l=>new AchievementLevelRecord{key=AchievementEngine.NumberedKey(0,2,l),mode=0,difficulty=2,level=l,completed=true,size=6,legacy=true}));engine.Data.importVersion=2;
            Check(new AchievementPersistence(Path.Combine(ProfilePaths.PersistentPath,settings.saveFileName)).Save(engine.Data),"Save old profile with only four credited Hard levels");
            EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
            EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");deadline=EditorApplication.timeSinceStartup+180;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
        }
        private static bool Ready=>game!=null&&game.CanSolverStep&&Time.time>=game.BoardManager.VisualsSettledAt;
        private static void CachePlan()
        {
            Check(game.BoardManager.TryCreateSolverSnapshot(out var snapshot),"Board snapshot");Check(RegionGraph.TryBuild(snapshot,out var graph),"Region graph");
            representatives=graph.RepresentativeLogicalIndices;plan=game.LastSolverResult;move=0;Check(plan!=null&&plan.BestMoveCount>0,"Playable solver plan");
        }
        private static void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Timeout at stage "+stage);
                if(!Application.isPlaying)return;
                ui=UnityEngine.Object.FindAnyObjectByType<MobileUI>();game=UnityEngine.Object.FindAnyObjectByType<GameManager>();service=AchievementService.Instance;
                if(ui==null||!ui.IsBuilt||service==null||!service.Ready)return;
                if(stage==0)
                {
                    var tough=service.Engine.Catalog.achievements.Single(d=>d.id=="ff3d.009");
                    Check(service.Engine.Data.importVersion==3,"Upgrade historical import policy");Check(service.Engine.Progress(tough,tough.tiers[0]).value==26&&service.Engine.Progress(tough,tough.tiers[1]).completed,"Recover all 26 Hard clears and unlock their milestones");
                    Check(EconomyService.Reward(tough.tiers[1].id)!=null,"Recovered milestone exposes its pending reward");
                    int rewards=EconomyService.Rewards.Count;service.ReconcileDevelopmentCompletions();Check(EconomyService.Rewards.Count==rewards&&service.Engine.Progress(tough,tough.tiers[0]).value==26,"Migration is idempotent");
                    LevelProgression.RecordRestrictedCompletion(0,2,27,true);
                    var oldResult=service.Engine.Level(AchievementEngine.NumberedKey(0,2,27));oldResult.mode=0;oldResult.difficulty=2;oldResult.level=27;oldResult.completed=true;oldResult.stars=3;oldResult.bestMoves=12;oldResult.earnedGoals.Add("saved.testing.goal");oldResult.hasTime=true;oldResult.bestSeconds=20;
                    service.RestoreTestingLevelResults();var repaired=LevelProgression.Get(0,2,27);
                    Check(repaired.stars==3&&repaired.bestMoves==12&&repaired.earnedGoalIds.Contains("saved.testing.goal")&&repaired.bestCompletionSeconds==20,"Repair earlier one-star test clears from their durable achievement results");
                    coins=EconomyService.Coins;diamonds=EconomyService.Diamonds;ui.StartSelectedLevel(0,0,1);stage=1;return;
                }
                if(stage==1&&Ready){ui.StartDevelopmentSolver();stage=2;return;}
                if(stage==2)
                {
                    if(game.State!=GameManager.GameState.Won||!game.IsResultReady)return;
                    var record=service.Engine.Level(AchievementEngine.NumberedKey(0,0,1));
                    Check(game.EconomyAttempt.achievementTesting&&game.CurrentAchievementAttempt.eligible,"Development Tools enables achievement testing");
                    Check(record.completed&&record.stars==LevelProgression.Stars(game.CapturePowerUpCheckpoint(),true)&&record.stars>1&&record.bestMoves==game.MoveCount,"Development Tools achievement records use the actual star rating and moves, without the consumable-solver cap");
                    Check(!game.CurrentAchievementAttempt.assisted&&!game.ScoringAttempt.assisted,"Testing solver alone does not simulate power-up use or assisted scoring");
                    var progress=LevelProgression.Get(0,0,1);
                    Check(game.EarnedStars==record.stars&&progress.stars==record.stars&&progress.stars>1&&progress.bestMoves==game.MoveCount,"Development Tools popup, level grid and achievements preserve the normal star rating and moves");
                    Check(progress.earnedGoalIds!=null&&progress.earnedGoalIds.Length>0&&progress.earnedGoalIds.OrderBy(x=>x).SequenceEqual(record.earnedGoals.OrderBy(x=>x))&&progress.hasCompletionTime,"Development Tools persists actual completed goals and elapsed time");
                    Check(service.Engine.Statistics().normalMoves>0&&service.Engine.Statistics().capturedCubes>0,"Development Tools records actual move and capture events");
                    Check(EconomyService.Coins==coins&&EconomyService.Diamonds==diamonds,"Development completion does not auto-grant level currency");
                    Check(AutoSolverInventory.Count==0,"Development solver does not consume player solver stock");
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
                    if(game.State==GameManager.GameState.Won)
                    {
                        if(!game.IsResultReady)return;
                        Check(game.EconomyAttempt.achievementTesting&&service.Engine.Level(AchievementEngine.NumberedKey(0,0,2)).completed,"Editor solver commits completion achievements");
                        Check(service.Engine.Statistics().normalMoves>normalMoves&&service.Engine.Statistics().wins==wins+1,"Editor solver records moves and wins normally");
                        var saved=game.CapturePowerUpCheckpoint();double actualWins=service.Engine.Statistics().wins,actualMoves=service.Engine.Statistics().normalMoves;
                        AchievementService.RecoverCheckpoint(saved);AchievementService.RecoverCheckpoint(saved);
                        Check(service.Engine.Statistics().wins==actualWins&&service.Engine.Statistics().normalMoves==actualMoves,"Checkpoint recovery does not count a test completion twice");
                        var expectedRecoveryRecord=service.Engine.Level(AchievementEngine.NumberedKey(0,0,2));var beforeRecovery=LevelProgression.Get(0,0,2);beforeRecovery.stars=1;beforeRecovery.bestMoves=0;beforeRecovery.earnedGoalIds=Array.Empty<string>();beforeRecovery.hasCompletionTime=false;
                        Check(PowerUpInventory.Commit(PowerUpKind.ColorMerge,saved,true),"Persist terminal testing checkpoint through inventory recovery");
                        var afterRecovery=LevelProgression.Get(0,0,2);
                        Check(afterRecovery.stars==expectedRecoveryRecord.stars&&afterRecovery.bestMoves==saved.moveCount&&afterRecovery.earnedGoalIds.OrderBy(x=>x).SequenceEqual(expectedRecoveryRecord.earnedGoals.OrderBy(x=>x))&&afterRecovery.hasCompletionTime,"Journal recovery restores full testing stars, moves, goals and time");
                        Check(EconomyService.Coins==coins&&EconomyService.Diamonds==diamonds,"Editor solver remains isolated from automatic level currency");
                        var editorProgress=LevelProgression.Get(0,0,2);var editorRecord=service.Engine.Level(AchievementEngine.NumberedKey(0,0,2));
                        Check(editorProgress.stars==game.EarnedStars&&editorProgress.stars==editorRecord.stars&&editorProgress.stars>1&&editorProgress.bestMoves==game.MoveCount,"Editor Auto Solver saves the same normal star rating shown by the result popup");
                        Check(editorProgress.earnedGoalIds.OrderBy(x=>x).SequenceEqual(editorRecord.earnedGoals.OrderBy(x=>x)),"Editor Auto Solver persists completed secondary goals");
                        ui.OpenLevelSelection();ui.StartSelectedLevel(0,0,3);stage=5;return;
                    }
                    if(!Ready)return;Check(move<plan.BestMoveCount,"Editor plan stays in bounds");
                    var adapter=AutoSolverAdapter.FindActive();Check(adapter.TryInvokeMove(game.BoardManager.CellAtLogical(representatives[plan.BestRegionSequence[move]]),plan.BestColorSequence[move],out var error),"Editor solver move: "+error);move++;return;
                }
                if(stage==5&&Ready)
                {
                    CachePlan();ui.AddDevelopmentAutoSolver();
                    Check(AutoSolverInventory.Count==1&&game.EconomyAttempt.achievementTesting,"Grant through actual Development Tools button marks testing context before using the in-game solver");
                    normalMoves=service.Engine.Statistics().normalMoves;typeof(MobileUI).GetMethod("StartPlayerAutoSolver",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(ui,null);stage=6;return;
                }
                if(stage==6)
                {
                    if(game.EconomyAttempt.autoSolverUsed&&!checkedPlayerPrecedence)
                    {
                        checkedPlayerPrecedence=true;
                        Check(!game.EconomyAttempt.achievementTesting&&!game.NormalCompletionEligible,"In-game solver clears the prior testing flag and forces restricted completion");
                        game.MarkDevelopmentEconomy();
                        Check(!game.EconomyAttempt.achievementTesting&&!game.NormalCompletionEligible&&!game.CurrentAchievementAttempt.eligible,"Later developer actions cannot remove the in-game solver restriction");
                        game.EconomyAttempt.achievementTesting=true;
                        Check(!game.NormalCompletionEligible,"Legacy mixed flags cannot bypass in-game solver restrictions");
                    }
                    if(game.State==GameManager.GameState.Won)
                    {
                        if(!game.IsResultReady)return;
                        Check(game.EconomyAttempt.autoSolverUsed&&!game.NormalCompletionEligible&&service.Engine.Level(AchievementEngine.NumberedKey(0,0,3)).completed,"Consumable player solver retains completion-only credit");
                        Check(service.Engine.Statistics().normalMoves==normalMoves,"Consumable player solver does not gain testing-only skill credit");
                        Check(AutoSolverInventory.Count==0,"Player solver still consumes one unit");
                        Check(game.EarnedStars==1&&LevelProgression.Get(0,0,3).stars==1&&(LevelProgression.Get(0,0,3).earnedGoalIds?.Length??0)==0,"Only consumable in-game solver retains the one-star and goal restrictions");
                        Check(LevelProgression.Stars(game.CapturePowerUpCheckpoint(),true)==1,"Persisted mixed flags and testing callers cannot bypass the one-star rating");
                        var reloaded=JsonUtility.FromJson<SessionSaveData>(JsonUtility.ToJson(game.CapturePowerUpCheckpoint()));
                        Check(reloaded.economyAttempt.autoSolverUsed&&!reloaded.economyAttempt.NormalCompletionEligible&&LevelProgression.Stars(reloaded)==1,"Serialized legacy mixed flags preserve in-game solver precedence");
                        AchievementService.RecoverCheckpoint(game.CapturePowerUpCheckpoint());Check(service.Engine.Statistics().normalMoves==normalMoves,"Recovered in-game solver cannot gain development skill credit");
                        long wallet=EconomyService.Coins;
                        LevelProgression.RecordTestingCompletion(2,3,99,5,3,new[]{"debug.goal"},10);EconomyService.ReconcileProgressionRewards();
                        Check(EconomyService.Coins==wallet,"Full testing records cannot create automatic currency during progression recovery");
                        LevelProgression.RecordSecondaryGoals(2,3,99,new[]{new FloodFill.ThreeD.Goals.SecondaryGoalDefinition{id="manual.goal"}},new[]{true},30);
                        LevelProgression.Record(2,3,99,20,1);EconomyService.ReconcileProgressionRewards();
                        var paid=PowerUpInventory.ReadIsolatedTestProfile(root).economy.levels.Single(r=>r.id==SessionPersistence.LevelId(2,3,99));
                        Check(paid.stars==1&&paid.goals.SequenceEqual(new[]{"manual.goal"}),"Later manual currency credit uses actual manual stars/goals rather than testing high scores");
                        LevelProgression.Reload();Check(LevelProgression.Get(0,0,1).stars>1&&LevelProgression.Get(0,0,1).earnedGoalIds.Length>0&&LevelProgression.Get(0,0,3).stars==1,"Testing stars/goals and consumable restrictions survive progression reload");
                        service.Flush();File.WriteAllText("/tmp/FloodDevelopmentAchievementVerification.txt","PASS: "+checks+" checks; backfilled 26 Hard clears from old four-level achievement profile, pending milestone rewards, idempotent migration; actual Development Tools and Editor adapter playback records achievements; repeat checkpoint recovery deduplicates; full live and recovered level stars, moves, goals and time; repaired earlier capped records; progression reload; manual currency provenance and player consumable policy preserved.\n");
                        EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();EditorApplication.delayCall+=()=>EditorApplication.Exit(0);return;
                    }
                    return;
                }
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText("/tmp/FloodDevelopmentAchievementVerification.txt","FAIL: "+e);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
        }
    }
}

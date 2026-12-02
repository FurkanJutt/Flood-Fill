using System;
using System.IO;
using System.Linq;
using System.Reflection;
using FloodFill.ThreeD;
using FloodFill.ThreeD.Economy;
using FloodFill.ThreeD.PowerUps;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.EditorTools
{
    public static class SolverResumeVerification
    {
        [Serializable] private sealed class Checkpoint {public string root,activation,boardHash,plan;public int moves,total;}
        private static Checkpoint checkpoint;
        private static int stage,checks,technicalMove,lastObservedMove=-1;
        private static bool cold;
        private static double timeout;
        private static MobileUI ui;
        private static GameManager game;
        private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        private const string Descriptor="/tmp/FloodSolverResumeCheckpoint.json";
        private static bool Ready=>!game.IsLoading&&game.State==GameManager.GameState.Playing&&Time.time>=game.BoardManager.VisualsSettledAt;
        private static void Check(bool ok,string label){checks++;if(!ok)throw new Exception(label+" [stage "+stage+"]");}
        public static void BeginBatch(){cold=false;checkpoint=new Checkpoint{root=Path.Combine(ProfilePaths.TestBase,"solver-resume-"+Guid.NewGuid().ToString("N"))};Begin();}
        public static void BeginColdBatch(){cold=true;checkpoint=JsonUtility.FromJson<Checkpoint>(File.ReadAllText(Descriptor));Begin();}
        private static void Begin()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Use an isolated /tmp project.");
            ProfilePaths.SetEditorTestRoot(checkpoint.root);PowerUpInventory.ResetCacheForVerification();LevelProgression.Reload();
            EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
            EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");timeout=EditorApplication.timeSinceStartup+130;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
        }
        private static SolverActivation Activation=>PowerUpInventory.ReadIsolatedTestProfile(checkpoint.root).economy.solver;
        private static void StartSolver()
        {ui.ExecuteAuthoredAction(UIAction.PromptAutoSolver,0);ui.ExecuteAuthoredAction(UIAction.ConfirmAutoSolver,0);}
        private static void AssertManualBlocked()
        {
            Check(!game.CanChooseColor&&!game.CanInteract&&!game.PowerUps.CanSelect,"Interrupted/resumed solver keeps manual input locked");
            int moves=game.MoveCount,color=game.SelectedColorIndex;game.SelectColor((color+1)%6);Check(game.SelectedColorIndex==color,"Manual palette selection rejected");
            var a=Activation;var cell=game.BoardManager.CellAtLogical(a.logicalTargets[Math.Min(a.logicalTargets.Length-1,game.MoveCount-a.startMoveCount)]);
            game.ExecuteHintMove(cell,(cell.ColorIndex+1)%6);Check(game.MoveCount==moves,"Manual board move rejected");
        }
        private static void AssertPaid()
        {
            var a=Activation;Check(AutoSolverInventory.Count==0,"Paid solver is not refunded or charged again");
            Check(a.active&&!a.refunded&&a.id==checkpoint.activation,"Same paid activation remains pending");
            Check(JsonUtility.ToJson(new Plan{targets=a.logicalTargets,colors=a.colorSequence})==checkpoint.plan,"Validated plan remains frozen across interruption");
        }
        [Serializable]private sealed class Plan{public int[] targets,colors;}
        private static void Finish(string message)
        {
            File.WriteAllText(cold?"/tmp/FloodSolverResumeColdVerification.txt":"/tmp/FloodSolverResumeVerification.txt","PASS: "+checks+" checks; "+message+"\n");
            EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();EditorApplication.delayCall+=()=>EditorApplication.Exit(0);
        }
        private static void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>timeout)throw new Exception("Solver-resume test timed out.");if(!Application.isPlaying)return;
                ui=UnityEngine.Object.FindAnyObjectByType<MobileUI>();game=UnityEngine.Object.FindAnyObjectByType<GameManager>();if(ui==null||!ui.IsBuilt||game==null)return;
                if(stage==0)
                {
                    if(cold)
                    {
                        AssertPaid();Check(game.MoveCount==checkpoint.moves,"Cold startup retains saved move offset");
                        game.BoardManager.TryCapturePersistentState(out var board);Check(SessionPersistence.BoardHash(board)==checkpoint.boardHash,"Cold startup retains exact saved board");
                        SessionPersistence.TryLoad(out var saved);EconomyService.RecoverInterruptedSolver(saved);EconomyService.RecoverInterruptedSolver(saved);AssertPaid();
                        ui.ExecuteAuthoredAction(UIAction.Continue,0);stage=5;return;
                    }
                    var p=PowerUpInventory.ReadIsolatedTestProfile(checkpoint.root);p.stock[4]=1;Check(PowerUpInventory.SaveIsolatedTestProfile(checkpoint.root,p.economy,p.stock,out _),"Legitimate isolated solver fixture");ui.StartSelectedLevel(0,0,1);stage=1;return;
                }
                if(stage==1)
                {
                    var button=ui.GetComponentsInChildren<UIActionBinding>(true).Single(a=>a.action==UIAction.PromptAutoSolver).GetComponent<Button>();if(!Ready||!button.interactable)return;StartSolver();stage=2;return;
                }
                if(stage==2)
                {
                    if(game.MoveCount<1)return;var a=Activation;checkpoint.activation=a.id;checkpoint.total=a.startMoveCount+a.logicalTargets.Length;checkpoint.plan=JsonUtility.ToJson(new Plan{targets=a.logicalTargets,colors=a.colorSequence});Check(checkpoint.total>2,"Plan supports interruption before completion");AssertPaid();AssertManualBlocked();
                    checkpoint.moves=game.MoveCount;ui.ExecuteAuthoredAction(UIAction.Home,0);ui.ExecuteAuthoredAction(UIAction.ConfirmHome,0);
                    AssertPaid();Check(!ui.PowerUpGameplayVisible,"Home confirmation returns to menu");
                    SessionPersistence.TryLoad(out var saved);Check(saved.moveCount==checkpoint.moves&&saved.economyAttempt.autoSolverUsed,"Partial checkpoint preserves assisted state");
                    ui.ExecuteAuthoredAction(UIAction.Continue,0);stage=3;return;
                }
                if(stage==3)
                {
                    if(game.IsLoading||game.State!=GameManager.GameState.Playing)return;AssertManualBlocked();if(game.MoveCount<=checkpoint.moves)return;
                    AssertPaid();Check(game.EconomyAttempt.solverActivationId==checkpoint.activation,"Menu Continue resumes original activation");
                    // Exercise real quit handlers, then stop the Editor process. The next entry point is a fresh process.
                    ui.SendMessage("OnApplicationQuit");game.SendMessage("OnApplicationQuit");
                    SessionPersistence.TryLoad(out var saved);checkpoint.moves=saved.moveCount;checkpoint.boardHash=SessionPersistence.BoardHash(saved.board);Check(saved.economyAttempt.autoSolverUsed&&saved.scoring.assisted,"Quit checkpoint preserves assistance");AssertPaid();
                    File.WriteAllText(Descriptor,JsonUtility.ToJson(checkpoint));Finish("home/menu Continue resumes the paid plan with zero stock and manual input locked; quitting retains the active plan and charge for a cold process");return;
                }
                if(stage==5)
                {
                    if(game.State==GameManager.GameState.Won){stage=6;return;}if(game.IsLoading||game.State!=GameManager.GameState.Playing||game.MoveCount==lastObservedMove)return;lastObservedMove=game.MoveCount;AssertManualBlocked();AssertPaid();return;
                }
                if(stage==6)
                {
                    if(!game.IsResultReady)return;Check(game.MoveCount==checkpoint.total,"Cold Continue plays exactly the remaining saved moves");Check(AutoSolverInventory.Count==0&&!Activation.active&&!Activation.refunded,"Completed solver stays consumed");
                    Check(game.EconomyAttempt.autoSolverUsed&&!game.EconomyEligible,"Solver assistance survives all interruptions");var progress=LevelProgression.Get(0,0,1);Check(progress.completed&&progress.stars==1&&(progress.earnedGoalIds==null||progress.earnedGoalIds.Length==0),"Resumed clear retains one-star/no-goal policy");
                    Check(EconomyService.Coins==200&&EconomyService.Diamonds==5,"Resumed clear grants no ordinary currency");
                    var p=PowerUpInventory.ReadIsolatedTestProfile(checkpoint.root);p.stock[4]=1;Check(PowerUpInventory.SaveIsolatedTestProfile(checkpoint.root,p.economy,p.stock,out _),"Technical-failure stock fixture");ui.StartSelectedLevel(0,0,2);stage=7;return;
                }
                if(stage==7)
                {
                    var b=ui.GetComponentsInChildren<UIActionBinding>(true).Single(a=>a.action==UIAction.PromptAutoSolver).GetComponent<Button>();if(!Ready||!b.interactable)return;StartSolver();stage=8;return;
                }
                if(stage==8)
                {
                    if(game.MoveCount<1)return;Check(AutoSolverInventory.Count==0,"Technical fixture consumed once");checkpoint.activation=Activation.id;technicalMove=game.MoveCount;
                    typeof(GameManager).GetField("<MoveCount>k__BackingField",Private).SetValue(game,technicalMove+1);stage=9;return;
                }
                if(stage==9)
                {
                    if(!Activation.refunded)return;Check(AutoSolverInventory.Count==1&&!Activation.active,"Actual playback mismatch refunds exactly once");Check(!EconomyService.EndSolver(checkpoint.activation,true)&&AutoSolverInventory.Count==1,"Repeated technical refund rejected");
                    Finish("fresh-process Continue resumes paid plan without refund/recharge; manual input remains locked; exact move count and assisted win restrictions persist; genuine technical playback failure still refunds once");
                }
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText(cold?"/tmp/FloodSolverResumeColdVerification.txt":"/tmp/FloodSolverResumeVerification.txt","FAIL: "+e);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
        }
    }
}

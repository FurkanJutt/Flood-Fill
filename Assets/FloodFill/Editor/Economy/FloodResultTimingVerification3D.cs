using System;
using System.IO;
using System.Linq;
using System.Reflection;
using DG.Tweening;
using FloodFill.ThreeD;
using FloodFill.ThreeD.PowerUps;
using FloodFill.ThreeD.Solver;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.EditorTools
{
    public static class FloodResultTimingVerification3D
    {
        private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        private static FloodFillMobileUI3D ui;
        private static FloodFillGameManager3D game;
        private static int stage,checks,run,move;
        private static double timeout;
        private static float introMidpoint,earliestReveal;
        private static Vector3 initialScale;
        private static FloodFillSolverResult plan;
        private static int[] representatives;
        private static Transform Root=>(Transform)typeof(VoxelBoardManager3D).GetField("boardRoot",Private).GetValue(game.BoardManager);
        private static GameObject Screen(string field)=>(GameObject)typeof(FloodFillMobileUI3D).GetField(field,Private).GetValue(ui);
        private static bool Popup=>Screen("results").activeSelf||ui.GetComponentInChildren<FloodVictoryPopup3D>(true).gameObject.activeSelf;
        private static bool Ready=>!game.IsLoading&&game.CanChooseColor&&Time.time>=game.BoardManager.VisualsSettledAt;
        private static void Check(bool ok,string label){checks++;if(!ok)throw new Exception(label+" [stage "+stage+"]");}
        private static void Refresh()=>typeof(FloodFillMobileUI3D).GetMethod("Refresh",Private).Invoke(ui,null);
        public static void BeginBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Use an isolated /tmp project.");
            string profile=Path.Combine(FloodProfilePaths3D.TestBase,"result-timing-"+Guid.NewGuid().ToString("N"));FloodProfilePaths3D.SetEditorTestRoot(profile);FloodPowerUpInventory3D.ResetCacheForVerification();FloodLevelProgression3D.Reload();
            EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
            EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");timeout=EditorApplication.timeSinceStartup+150;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
        }
        private static void ObserveWin()
        {
            Check(!game.IsResultReady&&!Popup,"Terminal state does not reveal popup before animations");
            Check(Root.gameObject.activeInHierarchy,"Board stays visible for final wave and celebration");
            Check(game.BoardManager.LastRecolorAnimationDuration>0,"Final recolor animation is scheduled");
            Check(game.BoardManager.LastWinCelebrationDuration>game.BoardManager.LastRecolorAnimationDuration,"Celebration follows the final recolor");
            Check(typeof(VoxelBoardManager3D).GetField("winIntroSequence",Private).GetValue(game.BoardManager) is Sequence,"Win intro tween is running");
            initialScale=Root.localScale;
            float zoom=(float)typeof(VoxelBoardManager3D).GetField("winZoomDuration",Private).GetValue(game.BoardManager);
            float delay=(float)typeof(FloodFillGameManager3D).GetField("resultRevealDelay",Private).GetValue(game);
            introMidpoint=game.BoardManager.VisualsSettledAt+zoom*.55f;earliestReveal=game.BoardManager.VisualsSettledAt+zoom+delay;
            Refresh();Check(!Popup,"Forced mobile refresh cannot bypass result delay");stage=3;
        }
        private static void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>timeout)throw new Exception("Result timing verification timed out.");
                if(!Application.isPlaying)return;ui=UnityEngine.Object.FindAnyObjectByType<FloodFillMobileUI3D>();game=UnityEngine.Object.FindAnyObjectByType<FloodFillGameManager3D>();if(ui==null||!ui.IsBuilt||game==null)return;
                if(stage==0)
                {
                    var profile=FloodPowerUpInventory3D.ReadIsolatedTestProfile(FloodProfilePaths3D.EditorTestRoot);profile.stock[4]=1;Check(FloodPowerUpInventory3D.SaveIsolatedTestProfile(FloodProfilePaths3D.EditorTestRoot,profile.economy,profile.stock,out _),"Player solver stock fixture");
                    ui.StartSelectedLevel(0,0,1);stage=1;return;
                }
                if(stage==1)
                {
                    var button=ui.GetComponentsInChildren<FloodFillUIAction3D>(true).Single(a=>a.action==FloodFillUIAction.PromptAutoSolver).GetComponent<Button>();if(!Ready||!button.interactable)return;
                    ui.ExecuteAuthoredAction(FloodFillUIAction.PromptAutoSolver,0);ui.ExecuteAuthoredAction(FloodFillUIAction.ConfirmAutoSolver,0);stage=2;return;
                }
                if(stage==2){if(game.State==FloodFillGameManager3D.GameState.Lost)throw new Exception("Solver failed its valid plan.");if(game.State==FloodFillGameManager3D.GameState.Won)ObserveWin();return;}
                if(stage==3)
                {
                    if(Time.time<introMidpoint){if(Popup)throw new Exception("Popup appeared during the final wave/win intro.");return;}
                    Check(!game.IsResultReady&&!Popup,"Popup waits through celebration midpoint");
                    Check(Root.gameObject.activeInHierarchy&&Vector3.Distance(Root.localScale,initialScale)>.001f,"Win celebration visibly scales the board before results");Refresh();Check(!Popup,"Repeated refresh still preserves celebration");stage=4;return;
                }
                if(stage==4)
                {
                    if(!game.IsResultReady){if(Popup)throw new Exception("UI bypassed result readiness.");return;}
                    Check(Time.time+.02f>=earliestReveal,"Reveal follows wave, win intro and configured delay");Check(Popup,"Win popup opens after readiness");
                    Check(typeof(VoxelBoardManager3D).GetField("winIntroSequence",Private).GetValue(game.BoardManager)==null,"Win intro completed before popup");
                    if(run==0){Check(FloodAutoSolverInventory3D.Count==0,"Solver consumed only once");run=1;ui.StartSelectedLevel(0,0,2);stage=5;return;}
                    ui.StartSelectedLevel(0,0,3);stage=7;return;
                }
                if(stage==5)
                {
                    if(!Ready)return;Check(!game.IsResultReady&&!Popup,"New level resets result readiness and popup");
                    Check(game.BoardManager.TryCreateSolverSnapshot(out var snapshot)&&FloodFillRegionGraph3D.TryBuild(snapshot,out _),"Manual-play snapshot");FloodFillRegionGraph3D.TryBuild(snapshot,out var graph);representatives=graph.RepresentativeLogicalIndices;plan=game.LastSolverResult;move=0;stage=6;return;
                }
                if(stage==6)
                {
                    if(game.State==FloodFillGameManager3D.GameState.Won){ObserveWin();return;}if(!Ready)return;
                    Check(move<plan.BestMoveCount,"Manual plan remains valid");game.ExecuteHintMove(game.BoardManager.CellAtLogical(representatives[plan.BestRegionSequence[move]]),plan.BestColorSequence[move]);move++;return;
                }
                if(stage==7)
                {
                    if(!Ready)return;Check(!game.IsResultReady,"Readiness resets before a losing attempt");
                    game.BoardManager.TryCreateSolverSnapshot(out var snapshot);FloodFillRegionGraph3D.TryBuild(snapshot,out var graph);var result=game.LastSolverResult;Check(result.BestMoveCount>1,"Loss fixture needs more than one move");
                    typeof(FloodFillGameManager3D).GetField("currentMoveBudget",Private).SetValue(game,1);
                    game.ExecuteHintMove(game.BoardManager.CellAtLogical(graph.RepresentativeLogicalIndices[result.BestRegionSequence[0]]),result.BestColorSequence[0]);Check(game.State==FloodFillGameManager3D.GameState.Lost,"Actual final-budget move loses");
                    Refresh();Check(!game.IsResultReady&&!Popup,"Loss refresh cannot bypass the final wave");earliestReveal=game.BoardManager.VisualsSettledAt+(float)typeof(FloodFillGameManager3D).GetField("resultRevealDelay",Private).GetValue(game);stage=8;return;
                }
                if(stage==8)
                {
                    if(!game.IsResultReady){if(Popup)throw new Exception("Loss popup appeared before final wave completed.");return;}
                    Check(Time.time+.02f>=earliestReveal&&Screen("results").activeSelf,"Loss popup waits for final wave and delay");
                    File.WriteAllText("/tmp/FloodResultTimingVerification.txt","PASS: "+checks+" checks; actual player Auto Solver and manual wins preserve the final recolor, visible win celebration and configured reveal delay; forced early UI refreshes do not open results; new-level readiness resets; loss also waits for final wave.\n");EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();EditorApplication.delayCall+=()=>EditorApplication.Exit(0);
                }
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText("/tmp/FloodResultTimingVerification.txt","FAIL: "+e);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
        }
    }
}

using System;
using System.IO;
using System.Linq;
using System.Reflection;
using FloodFill.ThreeD;
using FloodFill.ThreeD.Goals;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.EditorTools
{
    public static class FloodGameplayAutoSolverVerification3D
    {
        private static double deadline;
        private static int stage,checks;
        private static FloodFillMobileUI3D ui;
        private static FloodFillGameManager3D game;
        private static GameObject prompt;
        private static int moves,score;
        private static string checkpoint;
        private static readonly BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        private static void Check(bool condition,string message){checks++;if(!condition)throw new Exception(message);}
        public static void BeginBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Use isolated project.");
            var profile="FloodGameplaySolver_"+Guid.NewGuid().ToString("N");PlayerSettings.companyName=profile;PlayerSettings.productName=profile;
            FloodLevelProgression3D.Reload();FloodAutoSolverInventory3D.Add(1);FloodGameplayAutoSolverSetup3D.Install();
            EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
            EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");deadline=EditorApplication.timeSinceStartup+120;
            EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
        }
        private static void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Auto Solver verification timeout at "+stage);
                if(!Application.isPlaying)return;
                ui=UnityEngine.Object.FindAnyObjectByType<FloodFillMobileUI3D>();game=UnityEngine.Object.FindAnyObjectByType<FloodFillGameManager3D>();if(ui==null||game==null||!ui.IsBuilt)return;
                if(!string.IsNullOrEmpty(game.LoadingError))throw new Exception(game.LoadingError);
                prompt=(GameObject)typeof(FloodFillMobileUI3D).GetField("autoSolverConfirmation",Private).GetValue(ui);
                if(stage==0)
                {
                    Check(prompt!=null&&!prompt.activeSelf,"Authored prompt assigned and initially hidden");
                    ui.ExecuteAuthoredAction(FloodFillUIAction.PromptAutoSolver,0);Check(!prompt.activeSelf,"Cannot open from main menu");
                    ui.StartSelectedLevel(0,0,1);stage=1;return;
                }
                if(stage==1)
                {
                    if(!game.CanInteract||Time.time<game.BoardManager.VisualsSettledAt)return;
                    var actions=ui.GetComponentsInChildren<FloodFillUIAction3D>(true).Where(a=>a.action==FloodFillUIAction.PromptAutoSolver).ToArray();
                    if(actions.Length==1&&!actions[0].GetComponent<Button>().interactable)return;
                    Check(actions.Length==1,"Exactly one gameplay Auto Solver button");
                    var button=(RectTransform)actions[0].transform;var goals=ui.GetComponentInChildren<FloodSecondaryGoalsUI3D>();
                    Check(button.position.x>goals.trigger.transform.position.x&&Mathf.Abs(button.position.y-goals.trigger.transform.position.y)<.1f,"Button sits to the right of goals on same row");
                    moves=game.MoveCount;score=game.Score;checkpoint=File.ReadAllText(FloodFillSessionPersistence3D.SavePath);
                    actions[0].GetComponent<Button>().onClick.Invoke();actions[0].GetComponent<Button>().onClick.Invoke();
                    Check(prompt.activeInHierarchy&&!game.CanInteract,"Prompt pauses board interaction");
                    Check(prompt.GetComponentsInChildren<TMP_Text>(true).Any(t=>t.text=="This will use autosolver to solve the level do you wish to continue?"),"Requested warning text");
                    Check(prompt.GetComponentsInChildren<TMP_Text>(true).Any(t=>t.text=="CANCEL"),"Correct Cancel label");
                    Check(typeof(FloodFillMobileUI3D).GetField("developmentSolver",Private).GetValue(ui)==null,"No solving before confirmation");
                    prompt.GetComponentsInChildren<FloodFillUIAction3D>(true).Single(a=>a.action==FloodFillUIAction.CancelAutoSolver).GetComponent<Button>().onClick.Invoke();
                    Check(!prompt.activeSelf&&game.CanInteract,"Cancel returns to playable level");
                    Check(game.MoveCount==moves&&game.Score==score&&File.ReadAllText(FloodFillSessionPersistence3D.SavePath)==checkpoint,"Cancel preserves moves, score and checkpoint");
                    actions[0].GetComponent<Button>().onClick.Invoke();
                    var confirm=prompt.GetComponentsInChildren<FloodFillUIAction3D>(true).Single(a=>a.action==FloodFillUIAction.ConfirmAutoSolver).GetComponent<Button>();
                    confirm.onClick.Invoke();confirm.onClick.Invoke();
                    Check(!prompt.activeSelf&&typeof(FloodFillMobileUI3D).GetField("developmentSolver",Private).GetValue(ui)!=null,"Confirm starts one runtime solver and closes prompt");stage=2;return;
                }
                if(stage==2)
                {
                    if(game.State==FloodFillGameManager3D.GameState.Lost)throw new Exception("Confirmed solver lost the level.");
                    if(game.State!=FloodFillGameManager3D.GameState.Won)return;
                    Check(game.NumberedLevel==1&&game.NumberedMode==0&&game.BoardManager.IsFullyCaptured,"Confirmed solver completes the current level");
                    File.WriteAllText("/tmp/FloodGameplayAutoSolverVerification.txt","PASS: "+checks+" checks. Authored button placement; modal text and actions; menu guard; no solver before confirmation; Cancel preserves board/checkpoint; double taps do not duplicate the solver; Confirm solves the current level through existing runtime solver.\n");
                    EditorApplication.update-=Tick;EditorApplication.Exit(0);
                }
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText("/tmp/FloodGameplayAutoSolverVerification.txt","FAIL: "+e);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
        }
    }
}

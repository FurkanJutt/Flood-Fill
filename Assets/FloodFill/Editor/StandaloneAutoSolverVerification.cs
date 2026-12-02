using System;
using System.IO;
using System.Linq;
using System.Reflection;
using FloodFill.ThreeD;
using FloodFill.ThreeD.Solver;
using FloodFill.ThreeD.PowerUps;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
namespace FloodFill.EditorTools
{
    public static class StandaloneAutoSolverVerification
    {
        private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        private static MobileUI ui;
        private static GameManager game;
        private static Button solver;
        private static GameObject prompt;
        private static int stage,checks,budget;
        private static string powerUpBytes;
        private static double deadline;
        private static void Check(bool value,string message){checks++;if(!value)throw new Exception(message+" [stage "+stage+"]");}
        private static object Field(string name)=>typeof(MobileUI).GetField(name,Private).GetValue(ui);
        private static void Refresh()=>typeof(MobileUI).GetMethod("Refresh",Private).Invoke(ui,null);
        private static void Confirm(){ui.ExecuteAuthoredAction(UIAction.PromptAutoSolver,0);Check(prompt.activeSelf,"Owned in-budget solver opens confirmation");ui.ExecuteAuthoredAction(UIAction.ConfirmAutoSolver,0);}
        private static void AddFromPanel(int amount)
        {
            ui.OpenDevelopmentTools();
            var panel=(GameObject)Field("developmentTools");
            var add=panel.GetComponentsInChildren<Button>(true).Single(b=>Enumerable.Range(0,b.onClick.GetPersistentEventCount()).Any(i=>b.onClick.GetPersistentMethodName(i)=="AddDevelopmentAutoSolver"));
            Check(add.GetComponentInChildren<TMP_Text>(true).text=="ADD AUTO SOLVER","Authored Add Auto Solver button label");
            for(int i=0;i<amount;i++)add.onClick.Invoke();
            ui.CloseDevelopmentTools();ui.ExecuteAuthoredAction(UIAction.Resume,0);
        }
        public static void BeginBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Use isolated project.");
            var profile="FloodStandaloneSolver_"+Guid.NewGuid().ToString("N");PlayerSettings.companyName=profile;PlayerSettings.productName=profile;
            File.WriteAllText("/tmp/FloodStandaloneAutoSolverProfile.txt",profile);LevelProgression.Reload();
            DevelopmentToolsSetup.Install();
            EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
            EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");deadline=EditorApplication.timeSinceStartup+150;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
        }
        public static void VerifyColdBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Use isolated project.");
            string profile=File.ReadAllText("/tmp/FloodStandaloneAutoSolverProfile.txt");PlayerSettings.companyName=profile;PlayerSettings.productName=profile;
            if(AutoSolverInventory.Count!=2)throw new Exception("Separate-process Auto Solver stock did not persist.");
            File.AppendAllText("/tmp/FloodStandaloneAutoSolverVerification.txt","PASS: separate Unity process restored the two remaining Auto Solvers from the independent saved count.\n");
        }
        public static void VerifyColdAndCompileBatch()
        {
            VerifyColdBatch();
            foreach(var target in new[]{BuildTarget.Android,BuildTarget.iOS})
            {
                string output="/tmp/FloodStandaloneAutoSolverPlayerScripts/"+target;Directory.CreateDirectory(output);
                var settings=new UnityEditor.Build.Player.ScriptCompilationSettings {group=BuildPipeline.GetBuildTargetGroup(target),target=target,options=UnityEditor.Build.Player.ScriptCompilationOptions.None};
                var result=UnityEditor.Build.Player.PlayerBuildInterface.CompilePlayerScripts(settings,output);
                if(result.assemblies==null||result.assemblies.Count==0)throw new Exception(target+" scripts did not compile.");
                File.AppendAllText("/tmp/FloodStandaloneAutoSolverPlayerCompilation.txt","PASS: "+target+" production player scripts compiled ("+result.assemblies.Count+" assemblies). No device build/testing.\n");
            }
        }
        private static void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Standalone solver test timeout at "+stage);
                if(!Application.isPlaying)return;
                ui=UnityEngine.Object.FindAnyObjectByType<MobileUI>();game=UnityEngine.Object.FindAnyObjectByType<GameManager>();if(ui==null||game==null||!ui.IsBuilt)return;
                if(!string.IsNullOrEmpty(game.LoadingError))throw new Exception(game.LoadingError);
                solver=ui.GetComponentsInChildren<UIActionBinding>(true).Single(a=>a.action==UIAction.PromptAutoSolver).GetComponent<Button>();prompt=(GameObject)Field("autoSolverConfirmation");
                if(stage==0){Check(ui.AutoSolverCount==0,"Fresh independent stock starts empty");ui.StartSelectedLevel(0,0,1);stage=1;return;}
                if(stage==1)
                {
                    if(!game.CanInteract||Time.time<game.BoardManager.VisualsSettledAt)return;
                    Check(!solver.gameObject.activeSelf,"Gameplay button hidden with zero stock");
                    solver.onClick.Invoke();Check(!prompt.activeSelf,"Hidden button callback cannot start without ownership");
                    ui.StartDevelopmentSolver();Check(Field("developmentSolver")==null,"Development solver also requires ownership");
                    powerUpBytes=File.ReadAllText(PowerUpInventory.StorePath);
                    AddFromPanel(2);Check(ui.AutoSolverCount==2&&solver.gameObject.activeSelf,"Two grants reveal the existing gameplay button");
                    Check(solver.GetComponentsInChildren<TMP_Text>(true).Length==0,"Gameplay icon has no quantity text");
                    Check(File.ReadAllText(PowerUpInventory.StorePath)==powerUpBytes,"Grants do not modify power-up inventory");stage=2;return;
                }
                if(stage==2)
                {
                    if(!solver.interactable||!game.CanInteract)return;
                    budget=game.CurrentMoveBudget;
                    ui.ExecuteAuthoredAction(UIAction.PromptAutoSolver,0);ui.ExecuteAuthoredAction(UIAction.CancelAutoSolver,0);
                    Check(ui.AutoSolverCount==2&&game.MoveCount==0,"Cancel consumes nothing");
                    ui.ExecuteAuthoredAction(UIAction.PromptAutoSolver,0);
                    var plan=(SolverResult)Field("autoSolverPlan");
                    typeof(GameManager).GetField("currentMoveBudget",Private).SetValue(game,plan.BestMoveCount-1);Refresh();
                    ui.ExecuteAuthoredAction(UIAction.ConfirmAutoSolver,0);
                    Check(ui.AutoSolverCount==2&&Field("developmentSolver")==null,"Invalid budget consumes nothing");
                    typeof(GameManager).GetField("currentMoveBudget",Private).SetValue(game,budget);Refresh();
                    Confirm();ui.ExecuteAuthoredAction(UIAction.ConfirmAutoSolver,0);stage=3;return;
                }
                if(stage==3)
                {
                    if(game.State==GameManager.GameState.Lost)throw new Exception("First solver lost.");
                    if(game.State!=GameManager.GameState.Won)return;
                    Check(ui.AutoSolverCount==1,"First completed playback consumed exactly one item despite repeated confirmation");
                    Check(solver.gameObject.activeSelf,"Spare stock keeps the button available for future levels");
                    ui.NextDevelopmentLevel();stage=4;return;
                }
                if(stage==4)
                {
                    if(!game.CanInteract||!solver.interactable)return;
                    Check(game.NumberedLevel==2&&ui.AutoSolverCount==1&&solver.gameObject.activeInHierarchy,"Next level retains remaining owned item");Confirm();stage=5;return;
                }
                if(stage==5)
                {
                    if(game.State==GameManager.GameState.Lost)throw new Exception("Second solver lost.");
                    if(game.State!=GameManager.GameState.Won)return;
                    Check(ui.AutoSolverCount==0&&!solver.gameObject.activeSelf,"Last use hides the button while playback still completes");
                    Check(File.ReadAllText(PowerUpInventory.StorePath)==powerUpBytes,"Both solver uses leave all power-up stock unchanged");
                    ui.NextDevelopmentLevel();stage=6;return;
                }
                if(stage==6)
                {
                    if(!game.CanInteract)return;
                    Check(game.NumberedLevel==3&&!solver.gameObject.activeSelf,"Following level keeps button hidden after stock is exhausted");
                    Check(ui.AutoSolverCount==AutoSolverInventory.Count,"Editor-facing count matches saved standalone stock");
                    AddFromPanel(2);Check(ui.AutoSolverCount==2,"Development grants work again after depletion");
                    File.WriteAllText("/tmp/FloodStandaloneAutoSolverVerification.txt","PASS: "+checks+" checks. Fresh zero stock hides icon; actual Development Tools grants; no quantity on icon; confirmation/cancel/budget handling; one item per playback; remaining stock carries to next level; last item depletion hides following-level icon; standalone inventory does not modify power-up inventory.\n");
                    EditorApplication.update-=Tick;EditorApplication.Exit(0);
                }
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText("/tmp/FloodStandaloneAutoSolverVerification.txt","FAIL: "+e);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
        }
    }
}

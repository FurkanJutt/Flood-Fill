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
namespace FloodFill.EditorTools
{
    public static class AutoSolverBudgetVerification
    {
        private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        private static MobileUI ui;
        private static GameManager game;
        private static Button button;
        private static GameObject prompt;
        private static int stage,checks,budget,undoStock;
        private static long revision;
        private static double deadline;
        private static object Field(string name)=>typeof(MobileUI).GetField(name,Private).GetValue(ui);
        private static void Refresh()=>typeof(MobileUI).GetMethod("Refresh",Private).Invoke(ui,null);
        private static void SetBudget(int value){typeof(GameManager).GetField("currentMoveBudget",Private).SetValue(game,value);Refresh();}
        private static void Check(bool condition,string message){checks++;if(!condition)throw new Exception(message+" [stage "+stage+"]");}
        private static bool PlanReady()=>Field("autoSolverBudgetCheck")==null&&Field("autoSolverPlan") is SolverResult&&
            (long)Field("autoSolverPlanRevision")==game.BoardManager.PowerUpRevision&&(int)Field("autoSolverPlanMoves")==game.MoveCount;
        private static SolverResult Plan=>(SolverResult)Field("autoSolverPlan");
        public static void BeginBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Use an isolated project.");
            string profile="FloodSolverBudget_"+Guid.NewGuid().ToString("N");PlayerSettings.companyName=profile;PlayerSettings.productName=profile;
            LevelProgression.Reload();AutoSolverInventory.Add(1);
            EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
            EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");deadline=EditorApplication.timeSinceStartup+150;
            EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
        }
        private static void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Budget test timeout at "+stage);
                if(!Application.isPlaying)return;
                ui=UnityEngine.Object.FindAnyObjectByType<MobileUI>();game=UnityEngine.Object.FindAnyObjectByType<GameManager>();if(ui==null||game==null||!ui.IsBuilt)return;
                if(!string.IsNullOrEmpty(game.LoadingError))throw new Exception(game.LoadingError);
                if(stage==0){ui.StartSelectedLevel(0,0,1);stage=1;return;}
                if(stage==4)
                {
                    if(game.State==GameManager.GameState.Lost)throw new Exception("Solver lost after budget validation.");
                    if(game.State!=GameManager.GameState.Won)return;
                    Check(game.BoardManager.IsFullyCaptured,"Budget-approved cached plan completes actual board");
                    File.WriteAllText("/tmp/FloodAutoSolverBudgetVerification.txt","PASS: "+checks+" checks: insufficient and exact-fit budgets; callback and confirmation gates; current-board recalculation after a move; Undo refresh; duplicate-start prevention; actual cached-plan victory.\n");
                    EditorApplication.update-=Tick;EditorApplication.Exit(0);return;
                }
                if(!game.CanInteract||Time.time<game.BoardManager.VisualsSettledAt)return;
                button=ui.GetComponentsInChildren<UIActionBinding>(true).Single(a=>a.action==UIAction.PromptAutoSolver).GetComponent<Button>();
                prompt=(GameObject)Field("autoSolverConfirmation");
                if(stage==1)
                {
                    if(!PlanReady())return;
                    Check(button.interactable,"Fresh solvable board enables Auto Solver");budget=game.CurrentMoveBudget;revision=game.BoardManager.PowerUpRevision;
                    SetBudget(Plan.BestMoveCount-1);Check(!button.interactable,"One move short disables button");
                    button.onClick.Invoke();Check(!prompt.activeSelf,"Direct callback cannot bypass budget gate");
                    SetBudget(Plan.BestMoveCount);Check(button.interactable,"Exactly enough moves enables button");
                    button.onClick.Invoke();Check(prompt.activeSelf,"Sufficient budget opens confirmation");
                    SetBudget(Plan.BestMoveCount-1);ui.ExecuteAuthoredAction(UIAction.ConfirmAutoSolver,0);
                    Check(!prompt.activeSelf&&Field("developmentSolver")==null&&game.MoveCount==0,"Confirmation rechecks budget without playing a move");
                    SetBudget(budget);
                    Check(Plan.BestMoveCount>1,"Fixture supports a nonterminal first move");
                    var graph=(RegionGraph)Field("autoSolverPlanGraph");
                    game.ExecuteHintMove(game.BoardManager.CellAtLogical(graph.RepresentativeLogicalIndices[Plan.BestRegionSequence[0]]),Plan.BestColorSequence[0]);
                    Check(!button.interactable,"Board change disables stale plan immediately");stage=2;return;
                }
                if(stage==2)
                {
                    if(!PlanReady())return;
                    Check(game.MoveCount==1&&game.BoardManager.PowerUpRevision!=revision,"Actual move produces a new analyzed board revision");
                    SetBudget(game.MoveCount+Plan.BestMoveCount-1);Check(!button.interactable,"Uses remaining budget after a move, not total allowance");
                    undoStock=PowerUpInventory.Quantity(PowerUpKind.Undo);
                    Check(game.PowerUps.TryUndo(),"Undo is available while Auto Solver is disabled");stage=3;return;
                }
                if(stage==3)
                {
                    if(!PlanReady())return;
                    Check(game.MoveCount==0&&PowerUpInventory.Quantity(PowerUpKind.Undo)==undoStock-1,"Undo returns a move and updates the plan");
                    SetBudget(Plan.BestMoveCount);Check(button.interactable,"Restored board re-enables when enough moves remain");SetBudget(budget);
                    ui.ExecuteAuthoredAction(UIAction.PromptAutoSolver,0);ui.ExecuteAuthoredAction(UIAction.ConfirmAutoSolver,0);
                    Check(!button.interactable&&Field("developmentSolver")!=null,"Solver playback disables repeated starts");stage=4;return;
                }
            }
            catch(Exception e){Fail(e);}
        }
        private static void Fail(Exception e){Debug.LogException(e);File.WriteAllText("/tmp/FloodAutoSolverBudgetVerification.txt","FAIL: "+e);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
    }
}

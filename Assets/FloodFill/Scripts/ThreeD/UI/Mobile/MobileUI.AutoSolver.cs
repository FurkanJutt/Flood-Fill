using System;
using System.Collections;
using System.Threading;
using System.Threading.Tasks;
using FloodFill.ThreeD.Solver;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.ThreeD
{
    public sealed partial class MobileUI
    {
        [Header("Gameplay Auto Solver")]
        [SerializeField] private GameObject autoSolverConfirmation;
        public int AutoSolverCount=>AutoSolverInventory.Count;
        private void InitializeAutoSolverInventory()=>AutoSolverInventory.Changed+=OnAutoSolverInventoryChanged;
        private void OnAutoSolverInventoryChanged(){RefreshAutoSolverAvailability();RefreshDevelopmentStatus();}
        private Button gameplayAutoSolverButton;
        private Coroutine autoSolverBudgetCheck;
        private CancellationTokenSource autoSolverBudgetCancellation;
        private bool autoSolverPlaybackActive,autoSolverBudgetDisposed;
        private long autoSolverPlanRevision=-1,autoSolverCheckingRevision=-1;
        private int autoSolverPlanMoves,autoSolverCheckingMoves;
        private string autoSolverPlanAttempt,autoSolverCheckingAttempt;
        private RegionGraph autoSolverPlanGraph;
        private SolverResult autoSolverPlan;

        private bool SameAutoSolverBoard(long revision,int moves,string attempt)=>manager!=null&&started&&!autoSolverBudgetDisposed&&
            !manager.IsLoading&&manager.State==GameManager.GameState.Playing&&
            manager.BoardManager.HasActiveBoard&&manager.BoardManager.PowerUpRevision==revision&&
            manager.MoveCount==moves&&manager.CurrentAchievementAttempt?.id==attempt;
        private bool TryGetAutoSolverPlan(out RegionGraph graph,out SolverResult result)
        {
            graph=autoSolverPlanGraph;result=autoSolverPlan;
            return SameAutoSolverBoard(autoSolverPlanRevision,autoSolverPlanMoves,autoSolverPlanAttempt)&&
                graph!=null&&result!=null&&result.SolutionValidated;
        }
        private bool AutoSolverFitsBudget()=>TryGetAutoSolverPlan(out _,out var plan)&&
            plan.BestMoveCount<=manager.CurrentMoveBudget-manager.MoveCount;
        private void RefreshAutoSolverAvailability()
        {
            if(gameplayAutoSolverButton==null)
                foreach(var action in GetComponentsInChildren<UIActionBinding>(true))
                    if(action.action==UIAction.PromptAutoSolver){gameplayAutoSolverButton=action.GetComponent<Button>();break;}
            if(gameplayAutoSolverButton==null)return;
            bool preview=Tutorial.TutorialPolicy.Active&&Tutorial.TutorialPolicy.Owner.State.level==6;
            bool hasStock=Tutorial.TutorialPolicy.SolverVisible&&(AutoSolverCount>0||preview);
            if(gameplayAutoSolverButton.gameObject.activeSelf!=hasStock)gameplayAutoSolverButton.gameObject.SetActive(hasStock);
            if(preview&&(AutoSolverCount==0||Tutorial.TutorialPolicy.Practice||Tutorial.TutorialPolicy.Mandatory)){gameplayAutoSolverButton.interactable=manager.CanChooseColor&&!Tutorial.TutorialPolicy.Mandatory;CancelAutoSolverBudgetCheck();return;}
            if(!hasStock){gameplayAutoSolverButton.interactable=false;CancelAutoSolverBudgetCheck();return;}
            gameplayAutoSolverButton.interactable=false;
            if(!hasStock||autoSolverBudgetDisposed||!started||manager==null||manager.IsLoading||
                manager.State!=GameManager.GameState.Playing||!manager.BoardManager.HasActiveBoard||autoSolverPlaybackActive)
            {CancelAutoSolverBudgetCheck();return;}
            long revision=manager.BoardManager.PowerUpRevision;int moves=manager.MoveCount;string attempt=manager.CurrentAchievementAttempt?.id;
            if(SameAutoSolverBoard(autoSolverPlanRevision,autoSolverPlanMoves,autoSolverPlanAttempt))
            {gameplayAutoSolverButton.interactable=AutoSolverFitsBudget()&&manager.CanChooseColor;return;}
            if(autoSolverBudgetCheck!=null&&revision==autoSolverCheckingRevision&&moves==autoSolverCheckingMoves&&attempt==autoSolverCheckingAttempt)return;
            CancelAutoSolverBudgetCheck();autoSolverCheckingRevision=revision;autoSolverCheckingMoves=moves;autoSolverCheckingAttempt=attempt;
            autoSolverBudgetCheck=StartCoroutine(CheckAutoSolverBudget(revision,moves,attempt));
        }
        private IEnumerator CheckAutoSolverBudget(long revision,int moves,string attempt)
        {
            // Coalesce rapid taps/moves; solving runs off the main thread and never spends a move.
            yield return new WaitForSecondsRealtime(.12f);
            if(!SameAutoSolverBoard(revision,moves,attempt)){autoSolverBudgetCheck=null;RefreshAutoSolverAvailability();yield break;}
            if(!manager.BoardManager.TryCreateSolverSnapshot(out var snapshot)){autoSolverBudgetCheck=null;yield break;}
            var original=moves==0?manager.LastSolverResult:null;
            var cancellation=new CancellationTokenSource();autoSolverBudgetCancellation=cancellation;var token=cancellation.Token;
            var task=Task.Run(()=>
            {
                try
                {
                    if(!RegionGraph.TryBuild(snapshot,out var graph,token))return ((RegionGraph)null,(SolverResult)null);
                    if(original!=null&&original.SolutionValidated&&original.BestRegionSequence!=null&&original.BestColorSequence!=null&&original.BestRegionSequence.Length==original.BestMoveCount&&original.BestColorSequence.Length==original.BestMoveCount)
                    {
                        var sequence=new SolverMove[original.BestMoveCount];
                        for(int i=0;i<sequence.Length;i++)sequence[i]=new SolverMove(original.BestRegionSequence[i],original.BestColorSequence[i]);
                        if(SolverValidator.Validate(graph,sequence,out _))return (graph,original);
                    }
                    return (graph,MoveSolver.Solve(graph,new MoveSolverSettings(),true,token));
                }
                finally{cancellation.Dispose();}
            });
            _=task.ContinueWith(t=>{var ignored=t.Exception;},TaskContinuationOptions.OnlyOnFaulted);
            while(!task.IsCompleted)yield return null;
            autoSolverBudgetCancellation=null;autoSolverBudgetCheck=null;
            if(!SameAutoSolverBoard(revision,moves,attempt)){RefreshAutoSolverAvailability();yield break;}
            autoSolverPlanRevision=revision;autoSolverPlanMoves=moves;autoSolverPlanAttempt=attempt;
            autoSolverPlanGraph=null;autoSolverPlan=null;
            if(!task.IsFaulted&&!task.IsCanceled)(autoSolverPlanGraph,autoSolverPlan)=task.Result;
            RefreshAutoSolverAvailability();
        }
        private void CancelAutoSolverBudgetCheck()
        {
            if(autoSolverBudgetCancellation!=null){try{autoSolverBudgetCancellation.Cancel();}catch(ObjectDisposedException){}autoSolverBudgetCancellation=null;}
            if(autoSolverBudgetCheck!=null){StopCoroutine(autoSolverBudgetCheck);autoSolverBudgetCheck=null;}
        }
        private void DisposeAutoSolverBudgetCheck(){AutoSolverInventory.Changed-=OnAutoSolverInventoryChanged;autoSolverBudgetDisposed=true;CancelAutoSolverBudgetCheck();}
        private void OpenAutoSolverConfirmation()
        {
            if(AutoSolverCount<=0)return;
            if(autoSolverConfirmation==null||!hud.activeInHierarchy||manager.IsLoading||
                manager.State!=GameManager.GameState.Playing||!manager.BoardManager.HasActiveBoard||developmentSolver!=null||!manager.CanChooseColor||!AutoSolverFitsBudget())return;
            manager.PowerUps?.CancelActivePowerUp();
            manager.PauseGame();
            Show(autoSolverConfirmation);
        }
        private void ConfirmAutoSolver()
        {
            if(autoSolverConfirmation==null||!autoSolverConfirmation.activeInHierarchy)return;
            AnimatePanelClose(autoSolverConfirmation,()=>{
                Show(hud);
                if(AutoSolverCount>0&&AutoSolverFitsBudget())StartPlayerAutoSolver();
            });
        }
        private void CancelAutoSolver()
        {
            if(autoSolverConfirmation==null||!autoSolverConfirmation.activeInHierarchy)return;
            AnimatePanelClose(autoSolverConfirmation,()=>Show(hud));
        }
    }
}

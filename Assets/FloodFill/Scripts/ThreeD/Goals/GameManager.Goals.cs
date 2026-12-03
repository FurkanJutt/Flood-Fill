using System;
using System.Threading;
using FloodFill.ThreeD.Goals;
using FloodFill.ThreeD.Solver;
using UnityEngine;
namespace FloodFill.ThreeD
{
    public sealed partial class GameManager
    {
        [Header("Optional Secondary Goals")]
        [SerializeField] private SecondaryGoalSettings secondaryGoalSettings;
        private SecondaryGoalSettings fallbackGoalSettings;
        public SecondaryGoalSettings GoalSettings
        {
            get
            {
                if(secondaryGoalSettings!=null)return secondaryGoalSettings;
                secondaryGoalSettings=Resources.Load<SecondaryGoalSettings>("FloodSecondaryGoals");
                if(secondaryGoalSettings!=null)return secondaryGoalSettings;
                if(fallbackGoalSettings==null)fallbackGoalSettings=ScriptableObject.CreateInstance<SecondaryGoalSettings>();
                return fallbackGoalSettings;
            }
        }
        public NumberedLevelDefinition ActiveLevelDefinition { get; private set; }
        public SecondaryGoalTracker SecondaryGoals { get; private set; }
        private SecondarySolutionTrace preparedGoalTrace;
        private static SolverPreparation PrepareGoalTrace(RegionGraph graph,SolverResult result,int goalDifficulty,int limit,CancellationToken token)
        {
            return new SolverPreparation { Result=result, GoalTrace=goalDifficulty<0?null:SecondaryGoalGenerator.Trace(graph,result.BestRegionSequence,result.BestColorSequence,result.BudgetProfile.GetMoves((Difficulty)goalDifficulty),limit,token) };
        }
        private bool PublishNumberedDefinition(SolverResult result)
        {
            if(preparedGoalTrace==null||result.BestMoveCount>currentMoveBudget||!boardManager.TryCapturePersistentState(out var snapshot))
            { FailLoading("The level has no validated within-budget solution. Please retry.");return false; }
            try
            {
                SecondaryGoalDefinition[] goals; double milliseconds=0;
                try { goals=SecondaryGoalGenerator.Generate(preparedGoalTrace,currentMoveBudget,NumberedMode,(int)difficulty,boardManager.LastGenerationSeed,GoalSettings,solverCancellation.Token,out milliseconds); }
                catch(OperationCanceledException){throw;}
                catch(Exception generationError){Debug.LogWarning("Optional goal generation returned no goals: "+generationError.Message);goals=Array.Empty<SecondaryGoalDefinition>();}
                var definition=new NumberedLevelDefinition {progressionVersion=LevelProgression.Rules.configurationVersion,id=SessionPersistence.LevelId(NumberedMode,(int)difficulty,NumberedLevel),mode=NumberedMode,difficulty=(int)difficulty,level=NumberedLevel,seed=boardManager.LastGenerationSeed,moveBudget=currentMoveBudget,palette=(Color[])colors.Clone(),board=snapshot,budgetProfile=CurrentMoveBudgetProfile,witnessRegions=(int[])result.BestRegionSequence.Clone(),witnessColors=(int[])result.BestColorSequence.Clone(),goals=goals,regionCount=preparedGoalTrace.regions,initialCaptured=preparedGoalTrace.initialCaptured,goalGenerationMilliseconds=milliseconds,itemIdentifier=NumberedMode==2?ItemShape.Identifier(boardManager.LastGenerationSeed,SelectedBoardSize):null,generationParameters=JsonUtility.ToJson(boardManager.ProceduralSettings)};
                if(!SessionPersistence.SaveLevel(definition,out string error)){FailLoading(error);return false;}
                ActiveLevelDefinition=definition;SecondaryGoals=new SecondaryGoalTracker(definition.id,goals,definition.initialCaptured,colors.Length);
                return true;
            }
            catch(Exception e){FailLoading("Goals could not be prepared: "+e.Message);return false;}
        }
        private bool RestoreNumberedDefinition(NumberedLevelDefinition definition)
        {
            colors=(Color[])definition.palette.Clone();
            if(!boardManager.RestorePersistentState(definition.board,colors))return false;
            SelectedBoardSize=definition.board.width;
            if(boardSizeDropdown!=null)boardSizeDropdown.SetValueWithoutNotify(Array.IndexOf(BoardSizeOptions,SelectedBoardSize));
            AuthorizeSessionRestart();
            ActiveLevelDefinition=definition;LastSolverResult=definition.SolverResult();CurrentMoveBudgetProfile=MoveBudgetCalculator.Calculate(definition.budgetProfile.bestSolutionMoves>0?definition.budgetProfile.bestSolutionMoves:definition.witnessColors.Length,definition.regionCount,definition.budgetProfile.isProvenOptimal,new MoveSolverSettings{balance=GameBalance.Snapshot()});currentMoveBudget=CurrentMoveBudgetProfile.GetMoves(difficulty);
            SecondaryGoals=new SecondaryGoalTracker(definition.id,definition.goals,definition.initialCaptured,colors.Length);
            State=GameState.Playing;BeginScoreAttempt();
            if(boardManager.TryGetWorldBounds(out Bounds bounds))orbitCamera.FrameBounds(bounds);
            SaveSession();return true;
        }
        private void RestoreSecondaryAttempt(SessionSaveData saved)
        {
            ActiveLevelDefinition=null;SecondaryGoals=null;
            if(NumberedLevel<=0)return;
            if(saved.tutorial?.context==Tutorial.TutorialContext.Onboarding&&Tutorial.TutorialPolicy.Active)
            {ActiveLevelDefinition=Tutorial.TutorialPolicy.Owner.Definition();SecondaryGoals=new SecondaryGoalTracker(ActiveLevelDefinition.id,ActiveLevelDefinition.goals,ActiveLevelDefinition.initialCaptured,colors.Length,saved.secondaryGoalAttempt);return;}
            if(SessionPersistence.TryLoadLevel(NumberedMode,(int)difficulty,NumberedLevel,out var definition,out var error))
            {
                ActiveLevelDefinition=definition;
                SecondaryGoals=new SecondaryGoalTracker(definition.id,definition.goals,definition.initialCaptured,colors.Length,saved.secondaryGoalAttempt);
                // Older checkpoints cannot reconstruct historical goals, so don't grant partial-attempt rewards.
                if(saved.moveCount>0&&(saved.secondaryGoalAttempt==null||saved.secondaryGoalAttempt.lastMove!=saved.moveCount||!ReferenceEquals(SecondaryGoals.Attempt,saved.secondaryGoalAttempt)))SecondaryGoals=null;
            }
            else if(error!=null)Debug.LogWarning(error);
        }
    }
}

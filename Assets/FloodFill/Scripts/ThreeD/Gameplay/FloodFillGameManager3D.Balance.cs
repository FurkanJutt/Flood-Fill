using System;
using FloodFill.ThreeD.Solver;
using UnityEngine;
namespace FloodFill.ThreeD
{
    public sealed partial class FloodFillGameManager3D
    {
        private FloodScoreAttempt3D scoreAttempt;
        public FloodScoreAttempt3D ScoringAttempt=>scoreAttempt;
        public int ScoreFormulaVersion=>scoreAttempt?.scoringVersion??1;
        public int EarnedStars=>NormalCompletionEligible?AttemptStars(State==GameState.Won):Mathf.Min(1,AttemptStars(State==GameState.Won));
        private void BeginScoreAttempt()
        {
            if(scoreAttempt!=null){EnsureEconomyAttempt();return;}
            if(CurrentMoveBudgetProfile.bestSolutionMoves<1)throw new InvalidOperationException("A validated reference solution is required for a new scoring attempt.");
            var balance=CurrentMoveBudgetProfile.balanceSnapshot?.Clone()??FloodGameBalance3D.Snapshot();
            string puzzle=ActiveLevelDefinition?.boardHash;
            if(puzzle==null&&boardManager.TryCapturePersistentState(out var original))puzzle=FloodFillSessionPersistence3D.BoardHash(original);
            scoreAttempt=new FloodScoreAttempt3D{puzzleKey=puzzle,scoringVersion=balance.scoringVersion,configurationVersion=balance.configurationVersion,id=Guid.NewGuid().ToString("N"),balance=balance,
                initialRegionCount=boardManager.ScoreRegionCount,lowestRegionCount=boardManager.ScoreRegionCount,referenceSolution=CurrentMoveBudgetProfile.bestSolutionMoves,moveAllowance=currentMoveBudget,difficulty=(int)difficulty};
            EnsureEconomyAttempt();
        }
        private void RestoreScoreAttempt(FloodFillSessionSaveData3D saved)
        {
            scoreAttempt=saved.scoring;
            // Unity serializes a null inline class as an empty/default object. Missing IDs identify legacy checkpoints.
            if(scoreAttempt==null||string.IsNullOrEmpty(scoreAttempt.id))
            {
                var rules=Resources.Load<FloodLevelRules3D>("FloodLevelRules");
                scoreAttempt=new FloodScoreAttempt3D{assisted=saved.achievementAttempt?.assisted==true||saved.powerUpAttempt?.used!=null&&Array.Exists(saved.powerUpAttempt.used,n=>n>0),scoringVersion=1,configurationVersion=1,id=saved.achievementAttempt?.id??Guid.NewGuid().ToString("N"),accumulated=saved.score,referenceSolution=saved.moveBudgetProfile.bestSolutionMoves,moveAllowance=saved.currentMoveBudget,difficulty=saved.difficulty,legacyThree=rules!=null?rules.threeStarBudgetRatio:.7,legacyTwo=rules!=null?rules.twoStarBudgetRatio:.9};
            }
            if(scoreAttempt.scoringVersion>=2&&(scoreAttempt.balance==null||scoreAttempt.balance.Validate().Count>0||scoreAttempt.referenceSolution<1||scoreAttempt.initialRegionCount<1||scoreAttempt.lowestRegionCount<1||scoreAttempt.lowestRegionCount>scoreAttempt.initialRegionCount||scoreAttempt.accumulated<0||scoreAttempt.moveAllowance!=saved.currentMoveBudget))throw new InvalidOperationException("Saved scoring state is inconsistent; the checkpoint has been preserved.");
        }
        private int AttemptStars(bool won)
        {
            if(!won)return 0;
            if(scoreAttempt==null||scoreAttempt.scoringVersion<2)
            {
                float ratio=MoveCount/(float)Math.Max(1,currentMoveBudget);double three=scoreAttempt?.legacyThree??.7,two=scoreAttempt?.legacyTwo??.9;
                return ratio<=(float)Math.Min(three,two)?3:ratio<=(float)Math.Max(three,two)?2:1;
            }
            return FloodGameBalanceMath3D.Stars(true,MoveCount,scoreAttempt.referenceSolution,currentMoveBudget,scoreAttempt.balance);
        }
        private int ScoreRegionsBeforeAction()=>scoreAttempt!=null&&scoreAttempt.scoringVersion>=2?boardManager.ScoreRegionCount:0;
        private void ScoreNormalAction(int before)
        {
            if(scoreAttempt==null||scoreAttempt.scoringVersion<2){AwardLegacyScore(PowerUpScoreCount(boardManager.LastNewlyCapturedCount));return;}
            Score=scoreAttempt.Apply(before,boardManager.ScoreRegionCount,false);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if(scoreAttempt.balance.developmentLogging)Debug.Log($"Scoring v{scoreAttempt.scoringVersion}: regions {before} -> {boardManager.ScoreRegionCount}, qualifying {scoreAttempt.lastQualifyingReduction}, accumulated {scoreAttempt.accumulated}.",this);
#endif
        }
        private void ScoreDirectPowerAction(int before)
        {
            if(scoreAttempt==null||scoreAttempt.scoringVersion<2)return;
            Score=scoreAttempt.Apply(before,boardManager.ScoreRegionCount,true);
        }
        private void MarkScoreAssisted(){if(scoreAttempt!=null)scoreAttempt.assisted=true;}
        private void FinalizeAttemptScore(bool won)
        {
            if(scoreAttempt==null||scoreAttempt.scoringVersion<2)return;
            if(!scoreAttempt.finalized)
            {
                scoreAttempt.finalScore=FloodGameBalanceMath3D.FinalScore(scoreAttempt.accumulated,won,(int)difficulty,MoveCount,scoreAttempt.referenceSolution,currentMoveBudget,scoreAttempt.balance);
                scoreAttempt.finalized=true;
            }
            Score=scoreAttempt.finalScore;
        }
        private void RecordSuccessfulScore()
        {
            string key=NumberedLevel>0?FloodFillSessionPersistence3D.LevelId(NumberedMode,(int)difficulty,NumberedLevel):"custom:"+(scoreAttempt?.puzzleKey??CurrentAchievementAttempt?.puzzleHash??scoreAttempt?.id);
            bool assisted=scoreAttempt?.assisted==true;
            FloodLevelProgression3D.RecordScore(key,ScoreFormulaVersion,assisted&&scoreAttempt?.balance?.separateAssistedRecords!=false,Score);
        }
    }
}

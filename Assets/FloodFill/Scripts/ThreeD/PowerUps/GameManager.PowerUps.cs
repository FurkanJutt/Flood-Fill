using System;
using System.Collections.Generic;
using FloodFill.ThreeD.PowerUps;
using UnityEngine;
namespace FloodFill.ThreeD
{
    public sealed partial class GameManager
    {
        private PowerUpController powerUps;
        public PowerUpController PowerUps=>powerUps!=null?powerUps:(powerUps=GetComponent<PowerUpController>());
        public OrbitCameraController PowerUpCamera=>orbitCamera;
        public int PowerUpColorCount=>colors.Length;
        public void RefreshPowerUpUI()=>RefreshUI();
        private PowerUpAttempt powerUpAttempt=new PowerUpAttempt();
        private readonly HashSet<int> powerRewardLedger=new HashSet<int>();
        public bool ColorMergeUsed=>powerUpAttempt.mergeUsed;
        public int PowerUpsUsed(PowerUpKind kind)=>(int)kind<powerUpAttempt.used.Length?powerUpAttempt.used[(int)kind]:0;
        public bool ResetDevelopmentColorMergeUse()
        {
            if(!powerUpAttempt.mergeUsed)return true;
            powerUpAttempt.mergeUsed=false;
            if(gameSessionActive&&!SaveSession()){powerUpAttempt.mergeUsed=true;RefreshUI();return false;}
            RefreshUI();return true;
        }
        private void ResetPowerUpAttempt(){PowerUps?.CancelActivePowerUp();powerUpAttempt=new PowerUpAttempt();powerRewardLedger.Clear();}
        private PowerUpAttempt CapturePowerUpAttempt()
        {
            if(powerUpAttempt.used==null)powerUpAttempt.used=new int[PowerUpSettings.KindCount];
            else if(powerUpAttempt.used.Length<PowerUpSettings.KindCount)Array.Resize(ref powerUpAttempt.used,PowerUpSettings.KindCount);
            powerUpAttempt.rewardedCubeIndices=new int[powerRewardLedger.Count];powerRewardLedger.CopyTo(powerUpAttempt.rewardedCubeIndices);return powerUpAttempt;
        }
        private void RestorePowerUpAttempt(PowerUpAttempt saved)
        {
            powerUpAttempt=saved??new PowerUpAttempt();if(powerUpAttempt.used==null)powerUpAttempt.used=new int[PowerUpSettings.KindCount];else if(powerUpAttempt.used.Length<PowerUpSettings.KindCount)Array.Resize(ref powerUpAttempt.used,PowerUpSettings.KindCount);
            powerRewardLedger.Clear();if(powerUpAttempt.rewardedCubeIndices!=null)foreach(int i in powerUpAttempt.rewardedCubeIndices)powerRewardLedger.Add(i);
        }
        private int PowerUpScoreCount(int originalNewCount)
        {
            int fresh=0;var cells=boardManager.CapturedCells;for(int i=0;i<cells.Count;i++)if(powerRewardLedger.Add(boardManager.LogicalIndex(cells[i])))fresh++;
            return powerUpAttempt.scoreGuardActive?fresh:originalNewCount;
        }
        public void SelectPowerUpColor(int color)
        {
            if(!Tutorial.TutorialPolicy.AllowColor(color)||color<0||color>=colors.Length||!CanInteract)return;
            if(color!=SelectedColorIndex){SelectedColorIndex=color;SecondaryGoals?.SelectColor(color);FloodFill.ThreeD.Audio.AudioSignals.SelectColor();}
            RefreshUI();QueueSelectionSave();
        }
        public bool CommitPowerUpRecolor(PowerUpKind kind,VoxelCell target,int color,PowerUpSettings settings)
        {
            return kind==PowerUpKind.ColorBlast&&CommitDirectPower(kind,target,color,settings);
        }
        public bool CommitColorMerge(int source,int destination,PowerUpSettings settings)
        {
            if(ColorMergeUsed||source==destination||!boardManager.HasColor(source)||!boardManager.HasColor(destination))return false;
            VoxelCell origin=null;foreach(var cell in boardManager.ActiveCells)if(cell.ColorIndex==source){origin=cell;break;}
            return CommitDirectPower(PowerUpKind.ColorMerge,origin,destination,settings,source);
        }
        private bool CommitDirectPower(PowerUpKind kind,VoxelCell target,int color,PowerUpSettings settings,int mergeSource=-1)
        {
            bool merge=kind==PowerUpKind.ColorMerge;
            if(!Tutorial.TutorialPolicy.AllowPower(kind)||!Tutorial.TutorialPolicy.AllowColor(color)||!merge&&!Tutorial.TutorialPolicy.AllowTarget(target))return false;
            bool tutorialFree=Tutorial.TutorialPolicy.Free(kind);
            if(settings==null||!settings.enablePowerUpSystem||(kind!=PowerUpKind.ColorMerge&&kind!=PowerUpKind.ColorBlast)||!settings.Definition(kind).enabled)return false;
            if(!CanInteract||State!=GameState.Playing||Time.time<boardManager.VisualsSettledAt||!Tutorial.TutorialPolicy.Stock(kind))return false;
            var definition=settings.Definition(kind);int cost=merge?0:Mathf.Max(0,definition.moveCost);
            if(cost>currentMoveBudget-MoveCount)return false;
            #if UNITY_EDITOR || DEVELOPMENT_BUILD
            if(settings.Unlimited&&!tutorialFree)MarkDevelopmentEconomy();
#endif
            var before=CapturePowerUpCheckpoint();if(before==null)return false;
            // Clone only at a paid transaction boundary, not on every frame or every cube.
            var rollback=JsonUtility.FromJson<SessionSaveData>(JsonUtility.ToJson(before));var randomState=UnityEngine.Random.state;var previousSolver=LastSolverResult;
            int regionsBefore=ScoreRegionsBeforeAction();int mergeRegionsBefore=merge?boardManager.ScoreRegionCount:0;
            var previousUndo=undoMove;var moveUndo=CaptureMoveUndo(target);
            var achievementProbe=merge?BeforeMergeAchievementAction(target,color):BeforeDirectAchievementAction(target,color,true);
            if(!(merge?boardManager.TryMergeColors(mergeSource,color,settings):boardManager.TryPowerRecolor(target,color,true,settings)))return false;
            if(merge){powerUpAttempt.mergeUsed=true;if(achievementProbe!=null)achievementProbe.rawMerged=Math.Max(0,mergeRegionsBefore-boardManager.ScoreRegionCount);}
            MoveCount+=cost;CommitMoveUndo(moveUndo);powerUpAttempt.scoreGuardActive=true;
            int fresh=PowerUpScoreCount(boardManager.LastNewlyCapturedCount);
            if(ScoreFormulaVersion>=2)ScoreDirectPowerAction(regionsBefore);
            else if(!merge&&settings.awardScoreForPowerUpCaptures)AwardLegacyScore(fresh);
            if(settings.trackPowerUpUsage&&!tutorialFree)powerUpAttempt.used[(int)kind]++;
            SecondaryGoals?.PowerUpChange(MoveCount,boardManager.LastNewlyCapturedCount,boardManager.CapturedVoxelCount,settings.allowCompatibleGoalProgressFromPowerUps);
            RecordAchievementAction(achievementProbe,(int)kind,tutorialFree);
            if(tutorialFree)MarkScoreAssisted();
            TutorialAction((int)kind,target,color);
            LastSolverResult=null;var after=CapturePowerUpCheckpoint();
            if(boardManager.IsFullyCaptured){FinalizeAttemptScore(true);after=CapturePowerUpCheckpoint();after.gameState=(int)GameState.Won;}
            else if(MoveCount>=currentMoveBudget)after.gameState=(int)GameState.Lost;
            if(!PowerUpInventory.Commit(kind,after,tutorialFree))
            {
                if(merge)boardManager.ResetPowerVisuals();
                TutorialState=rollback.tutorial;undoMove=previousUndo;boardManager.RestorePersistentState(rollback.board,colors);MoveCount=rollback.moveCount;Score=rollback.score;RestoreScoreAttempt(rollback);RestorePowerUpAttempt(rollback.powerUpAttempt);RestoreSecondaryAttempt(rollback);achievementAttempt=rollback.achievementAttempt;RestoreAchievementConnections();UnityEngine.Random.state=randomState;LastSolverResult=previousSolver;
                RefreshUI();return false;
            }
            if(boardManager.IsFullyCaptured)ScheduleResult(GameState.Won);
            else if(MoveCount>=currentMoveBudget)ScheduleResult(GameState.Lost);
            else {RefreshUI();SaveSession();}
            return true;
        }
        public bool CommitHintUse(PowerUpSettings settings)
        {
            if(!CanInteract||State!=GameState.Playing)return false;
            bool tutorialFree=Tutorial.TutorialPolicy.Free(PowerUpKind.SmartHint);
            #if UNITY_EDITOR || DEVELOPMENT_BUILD
            if(settings.Unlimited&&!tutorialFree)MarkDevelopmentEconomy();
#endif
            var previousAchievement=achievementAttempt!=null?JsonUtility.FromJson<Achievements.AchievementAttempt>(JsonUtility.ToJson(achievementAttempt)):null;
            var previousScoring=CopyUndo(scoreAttempt);MarkScoreAssisted();
            var previousTutorial=TutorialState?.Copy();
            if(!tutorialFree)RecordAchievementHint();
            else {if(achievementAttempt!=null)achievementAttempt.assisted=true;Tutorial.TutorialPolicy.Owner?.PracticeUse(PowerUpKind.SmartHint);Tutorial.TutorialPolicy.Owner?.HintPresented(PowerUps.CurrentHint);}
            if(settings.trackPowerUpUsage&&!tutorialFree)powerUpAttempt.used[(int)PowerUpKind.SmartHint]++;
            if(PowerUpInventory.Commit(PowerUpKind.SmartHint,CapturePowerUpCheckpoint(),tutorialFree))return true;
            TutorialState=previousTutorial;achievementAttempt=previousAchievement;scoreAttempt=previousScoring;
            if(settings.trackPowerUpUsage&&!tutorialFree)powerUpAttempt.used[(int)PowerUpKind.SmartHint]--;return false;
        }
        public void ExecuteHintMove(VoxelCell cube,int color){SelectColor(color);HandleVoxelClicked(cube);}
    }
}

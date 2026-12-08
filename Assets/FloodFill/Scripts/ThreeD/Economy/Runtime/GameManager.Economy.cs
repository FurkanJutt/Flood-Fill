using FloodFill.ThreeD.Economy;
using UnityEngine;
namespace FloodFill.ThreeD
{
    public sealed partial class GameManager
    {
        private EconomyAttempt economyAttempt;
        private bool solverInputLocked,solverDriving;
        private int economyPauseHolds;
        private bool economyWasPaused;
        private long pauseRevision,economyPauseRevision;
        public bool CheckpointBeforeAdvertisement()=>!gameSessionActive||State!=GameState.Playing||SaveSession();
        public void AcquireEconomyPause()
        {
            if(economyPauseHolds++==0){economyWasPaused=audioPaused;PauseGame();economyPauseRevision=pauseRevision;}
        }
        public void ReleaseEconomyPause(bool resume)
        {
            if(economyPauseHolds<=0)return;
            if(--economyPauseHolds==0&&resume&&!economyWasPaused&&pauseRevision==economyPauseRevision)ResumeGame();
        }
        public EconomyAttempt EconomyAttempt=>economyAttempt;
        public bool NormalCompletionEligible=>economyAttempt==null||economyAttempt.NormalCompletionEligible;
        public bool EconomyEligible=>economyAttempt==null||economyAttempt.Eligible;
        public bool IsGamePaused=>audioPaused;
        public bool CanSolverStep=>!undoInProgress&&!IsLoading&&string.IsNullOrEmpty(LoadingError)&&State==GameState.Playing&&!audioPaused&&boardManager!=null&&boardManager.HasActiveBoard&&!boardManager.IsStartAnimationPlaying;
        private void EnsureEconomyAttempt()
        {
            EconomyService.Ensure();
            if(economyAttempt==null||string.IsNullOrEmpty(economyAttempt.id))economyAttempt=new EconomyAttempt{id=scoreAttempt?.id??CurrentAchievementAttempt?.id??System.Guid.NewGuid().ToString("N")};
        }
        private void RestoreEconomyAttempt(SessionSaveData saved)
        {economyAttempt=saved.economyAttempt;EnsureEconomyAttempt();if(economyAttempt.autoSolverUsed)economyAttempt.achievementTesting=false;solverInputLocked=EconomyService.HasPendingSolver(economyAttempt);solverDriving=false;}
        public bool BeginEconomicSolver(bool development,out string error,int[] targets=null,int[] colors=null)
        {
            if(!CanSolverStep){error="The level is not ready for Auto Solver.";return false;}
            EnsureEconomyAttempt();
            var saved=JsonUtility.FromJson<SessionSaveData>(JsonUtility.ToJson(CapturePowerUpCheckpoint()));
            if(!EconomyService.BeginSolver(saved,development,out error,targets,colors))return false;
            economyAttempt=saved.economyAttempt;if(scoreAttempt!=null&&!development)scoreAttempt.assisted=true;
            achievementAttempt=saved.achievementAttempt;RefreshUI();return true;
        }
        public void SetSolverInputLocked(bool value){solverInputLocked=value;RefreshUI();}
        public void ExecuteEconomicSolverMove(VoxelCell cell,int color)
        {solverDriving=true;try{ExecuteHintMove(cell,color);}finally{solverDriving=false;}}
        public void MarkDevelopmentEconomy()
        {
            EnsureEconomyAttempt();bool testing=!economyAttempt.autoSolverUsed;
            bool changed=!economyAttempt.development||economyAttempt.achievementTesting!=testing;
            economyAttempt.development=true;economyAttempt.achievementTesting=testing;
            if(achievementAttempt!=null){changed|=achievementAttempt.eligible!=economyAttempt.NormalCompletionEligible;achievementAttempt.eligible=economyAttempt.NormalCompletionEligible;achievementAttempt.ineligibleReason=achievementAttempt.eligible?null:"Player Auto Solver";}
            if(changed)SaveSession();
        }
    }
}

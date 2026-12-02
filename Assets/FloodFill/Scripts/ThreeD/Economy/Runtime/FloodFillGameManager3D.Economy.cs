using FloodFill.ThreeD.Economy;
using UnityEngine;
namespace FloodFill.ThreeD
{
    public sealed partial class FloodFillGameManager3D
    {
        private FloodEconomyAttempt3D economyAttempt;
        private bool solverInputLocked,solverDriving;
        private int economyPauseHolds;
        private bool economyWasPaused;
        private long pauseRevision,economyPauseRevision;
        public void AcquireEconomyPause()
        {
            if(economyPauseHolds++==0){economyWasPaused=audioPaused;PauseGame();economyPauseRevision=pauseRevision;}
        }
        public void ReleaseEconomyPause(bool resume)
        {
            if(economyPauseHolds<=0)return;
            if(--economyPauseHolds==0&&resume&&!economyWasPaused&&pauseRevision==economyPauseRevision)ResumeGame();
        }
        public FloodEconomyAttempt3D EconomyAttempt=>economyAttempt;
        public bool NormalCompletionEligible=>economyAttempt==null||economyAttempt.NormalCompletionEligible;
        public bool EconomyEligible=>economyAttempt==null||economyAttempt.Eligible;
        public bool IsGamePaused=>audioPaused;
        public bool CanSolverStep=>!undoInProgress&&!IsLoading&&string.IsNullOrEmpty(LoadingError)&&State==GameState.Playing&&!audioPaused&&boardManager!=null&&boardManager.HasActiveBoard&&!boardManager.IsStartAnimationPlaying;
        private void EnsureEconomyAttempt()
        {
            FloodEconomyService3D.Ensure();
            if(economyAttempt==null||string.IsNullOrEmpty(economyAttempt.id))economyAttempt=new FloodEconomyAttempt3D{id=scoreAttempt?.id??CurrentAchievementAttempt?.id??System.Guid.NewGuid().ToString("N")};
        }
        private void RestoreEconomyAttempt(FloodFillSessionSaveData3D saved)
        {economyAttempt=saved.economyAttempt;EnsureEconomyAttempt();if(economyAttempt.autoSolverUsed)economyAttempt.achievementTesting=false;solverInputLocked=FloodEconomyService3D.HasPendingSolver(economyAttempt);solverDriving=false;}
        public bool BeginEconomicSolver(bool development,out string error,int[] targets=null,int[] colors=null)
        {
            if(!CanSolverStep){error="The level is not ready for Auto Solver.";return false;}
            EnsureEconomyAttempt();
            var saved=JsonUtility.FromJson<FloodFillSessionSaveData3D>(JsonUtility.ToJson(CapturePowerUpCheckpoint()));
            if(!FloodEconomyService3D.BeginSolver(saved,development,out error,targets,colors))return false;
            economyAttempt=saved.economyAttempt;if(scoreAttempt!=null&&!development)scoreAttempt.assisted=true;
            achievementAttempt=saved.achievementAttempt;RefreshUI();return true;
        }
        public void SetSolverInputLocked(bool value){solverInputLocked=value;RefreshUI();}
        public void ExecuteEconomicSolverMove(VoxelCell3D cell,int color)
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

using FloodFill.ThreeD.PowerUps;
namespace FloodFill.ThreeD
{
    public sealed partial class GameManager
    {
        Goals.SecondaryGoalAttempt goalsBeforeLoss;
        int rewardedResumeCount;
        public bool CanRewardMoreMoves=>rewardedResumeCount==0&&State==GameState.Lost&&IsResultReady&&!IsLoading&&boardManager!=null&&!boardManager.IsFullyCaptured&&!Tutorial.TutorialPolicy.Active;
        public bool CheckpointForMoreMovesAdvertisement()=>CanRewardMoreMoves&&SaveSession();
        public bool ResumeRewardedMoves()
        {
            if(!CanRewardMoreMoves)return false;
            PowerUpInventory.RecoverPendingSession();
            if(!SessionPersistence.TryLoad(out var saved)||saved.economyAttempt?.id!=economyAttempt?.id||saved.gameState!=(int)GameState.Playing||saved.currentMoveBudget<=currentMoveBudget)return false;
            rewardedResumeCount=saved.rewardedResumeCount;
            currentMoveBudget=saved.currentMoveBudget;RestoreScoreAttempt(saved);Score=saved.score;RestoreSecondaryAttempt(saved);
            State=GameState.Playing;IsResultReady=false;LastSolverResult=null;
            if(resultCoroutine!=null){StopCoroutine(resultCoroutine);resultCoroutine=null;}
            if(resultPanel!=null)resultPanel.SetActive(false);
            SetColorInputEnabled(true);SaveSession();RefreshUI();return true;
        }
    }
}

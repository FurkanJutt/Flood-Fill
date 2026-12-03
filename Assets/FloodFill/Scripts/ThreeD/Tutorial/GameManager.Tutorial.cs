using FloodFill.ThreeD.Tutorial;
using FloodFill.ThreeD.PowerUps;
namespace FloodFill.ThreeD
{
    public sealed partial class GameManager
    {
        public UnityEngine.Color[] TutorialPalette=>(UnityEngine.Color[])colors.Clone();
        private Goals.SecondaryGoalsUI tutorialGoalsUI;
        public bool GoalsPanelOpen
        {get{if(tutorialGoalsUI==null&&PowerUps?.ui!=null)tutorialGoalsUI=PowerUps.ui.GetComponentInChildren<Goals.SecondaryGoalsUI>(true);return tutorialGoalsUI!=null&&tutorialGoalsUI.IsOpen;}}
        public bool IsReady {get;private set;}
        public TutorialState TutorialState {get;internal set;}
        public bool TutorialReading {get;internal set;}
        public bool TutorialClockHeld=>TutorialReading||TutorialPolicy.Active&&(TutorialPolicy.Owner.PresentationActive||TutorialPolicy.Mandatory&&(orbitCamera.IsHintFocusMoving||PowerUps!=null&&(PowerUps.State==PowerUpState.Calculating||PowerUps.State==PowerUpState.FocusingHint)));
        public TutorialContext GameplayContext=>TutorialState?.context==TutorialContext.Onboarding?TutorialContext.Onboarding:IsPractice?TutorialContext.Practice:economyAttempt?.development==true?TutorialContext.DevelopmentTesting:NumberedLevel>0?TutorialContext.OrdinaryNumbered:TutorialContext.Custom;
        public bool IsPractice=>TutorialState?.context==TutorialContext.Practice;
        public void CheckpointTutorial()=>SaveSession();
        public void HoldTutorialRecovery()
        {gameSessionActive=false;elapsedTimerActive=false;State=GameState.Calculating;boardManager.SetInputEnabled(false);boardManager.SetBoardVisible(false);}
        public void EndPracticeSession()
        {
            if(!IsPractice)return;
            ReturnToMenu();gameSessionActive=false;TutorialState=null;continueCacheReady=false;
        }
        public void TutorialColorSelected(int color){if(TutorialPolicy.Active)TutorialPolicy.Owner.ColorSelected(color);}
        public void TutorialAction(int kind,VoxelCell cell,int color){if(TutorialPolicy.Active)TutorialPolicy.Owner.ActionCommitted(kind,cell,color);}
        public bool StartTutorialLevel(int level,TutorialState state)
        {
            TutorialState=state;
            NumberedLevel=level;NumberedMode=0;authorizedSessionRestart=true;
            StartGame(1,System.Array.IndexOf(BoardSizeOptions,4),0,false);return true;
        }

    }
}

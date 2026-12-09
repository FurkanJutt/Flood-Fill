using FloodFill.ThreeD.Tutorial;
using FloodFill.ThreeD.PowerUps;
using TMPro;
using UnityEngine;
namespace FloodFill.ThreeD
{
    public sealed partial class MobileUI
    {
        public void EnterTutorialHUD(){started=true;Show(hud);Refresh();}
        public void RestartTutorial(){Restart();}
        public void TutorialReturn(bool practice)
        {
            if(practice)manager.EndPracticeSession();else {manager.ReturnToMenu();manager.TutorialState=null;}started=false;
            // Practice never wrote the ordinary checkpoint; make Continue re-read it.
            manager.RefreshContinueAvailability();Show(practice?howTo:menu);
        }
        public RectTransform TutorialColorTarget(int i)=>i>=0&&i<colorButtons.Count?(RectTransform)colorButtons[i].transform:null;
        public RectTransform TutorialPowerTarget(int i)
        {
            if(i==3)return GetComponentInChildren<UndoButton>(true)?.transform as RectTransform;
            var bar=GetComponentInChildren<PowerUpBar>(true);return bar!=null&&i>=0&&i<bar.buttons.Length?(RectTransform)bar.buttons[i].transform:null;
        }
        public RectTransform TutorialSolverTarget=>gameplayAutoSolverButton!=null?(RectTransform)gameplayAutoSolverButton.transform:null;
        public RectTransform TutorialMovesTarget=>moves!=null?moves.transform.parent as RectTransform:null;
        public RectTransform TutorialTimeTarget=>captured!=null?captured.transform.parent as RectTransform:null;
        public RectTransform TutorialScoreTarget=>score!=null?score.transform.parent as RectTransform:null;
        public RectTransform TutorialProgressTarget=>progress!=null?progress.transform.parent as RectTransform:null;
        public bool TutorialSolverBusy=>developmentSolver!=null||autoSolverPlaybackActive||autoSolverBudgetCheck!=null;
        public void LaunchTutorialPractice(int level)
        {
            var tutorial=TutorialManager.Instance;if(tutorial==null)return;
            if(TutorialPolicy.Active&&tutorial.State.context==TutorialContext.Onboarding)return;
            System.Action launch=()=>{
                if(started)manager.ReturnToMenu();
                tutorial.Launch(Mathf.Clamp(level,1,6),TutorialContext.Practice);
            };
            if(howTo!=null&&howTo.activeInHierarchy)AnimatePanelClose(howTo,launch);else launch();
        }
    }
}

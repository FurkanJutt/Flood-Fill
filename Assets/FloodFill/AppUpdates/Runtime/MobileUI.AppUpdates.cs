using UnityEngine;
using FloodFill.AppUpdates;
namespace FloodFill.ThreeD
{
    public sealed partial class MobileUI
    {
        public bool AppUpdateBlocking=>GetComponentInChildren<AppUpdateUI>(true)?.IsOpen==true||GooglePlayUpdateManager.Instance?.CriticalOperation==true;
        public bool AppUpdateSafePoint
        {
            get
            {
                if(FirebaseBlocking||!IsBuilt||manager==null||manager.IsLoading||Tutorial.TutorialPolicy.Active||Tutorial.TutorialStartup.Profile?.completed!=true||autoSolverPlaybackActive||solverTransitioning||economyUI?.IsOpen==true||Advertisements.AdvertisementService.Instance?.CloudRewardTransactionPending==true)return false;
                if(UnityEngine.SceneManagement.SceneManager.GetSceneByName("SplashScreen").isLoaded)return false;
                var cloud=FloodFill.CloudSave.CloudSaveService.Instance;if(cloud!=null&&(cloud.State==FloodFill.CloudSave.CloudSyncState.SwitchingProfile||cloud.Busy&&GooglePlayUpdateManager.Instance?.CriticalOperation!=true||cloud.StartupDecisionPending||cloud.PendingDecision))return false;
                if(!(menu.activeInHierarchy||settings.activeInHierarchy||levelSelection!=null&&levelSelection.gameObject.activeInHierarchy||developmentTools!=null&&developmentTools.activeInHierarchy))return false;
                foreach(var motion in GetComponentsInChildren<PromptMotion>())
                    if(motion.gameObject!=settings&&(developmentTools==null||motion.gameObject!=developmentTools))return false;
                if(achievementNotifications!=null&&achievementNotifications.panel!=null&&achievementNotifications.panel.gameObject.activeInHierarchy&&achievementNotifications.panel.alpha>.01f)return false;
                return true;
            }
        }
        public void PreviewUpdateAvailablePopup()=>GetComponentInChildren<AppUpdateUI>(true)?.PreviewAvailable();
        public void PreviewUpdateReadyPopup()=>GetComponentInChildren<AppUpdateUI>(true)?.PreviewReady();
    }
}

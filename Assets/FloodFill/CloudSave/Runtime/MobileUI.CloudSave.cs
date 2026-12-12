using FloodFill.CloudSave;
using FloodFill.ThreeD.Tutorial;
namespace FloodFill.ThreeD
{
    public sealed partial class MobileUI
    {
        public bool CloudSafePoint=>!FirebaseBlocking&&!AppUpdateBlocking&&IsBuilt&&!TutorialPolicy.Mandatory&&Advertisements.AdvertisementService.Instance?.CloudRewardTransactionPending!=true&&economyUI?.IsOpen!=true&&!solverTransitioning&&!autoSolverPlaybackActive&&!manager.IsLoading&&
            (menu.activeInHierarchy||settings.activeInHierarchy||developmentTools!=null&&developmentTools.activeInHierarchy||AdvertisementResultPresented||!started&&TutorialStartup.Profile?.completed==false);
        public void OpenCloudSave()=>settings.GetComponent<SettingsPanel>()?.OpenCloud();
        public void OpenCloudDiagnostics()=>GetComponentInChildren<CloudSaveUI>(true)?.OpenDiagnostics();
        public void PreviewCloudSavePanel()
        {
            if(UnityEngine.Application.isPlaying)OpenSettings();
#if UNITY_EDITOR
            else foreach(var screen in EditorScreens)if(screen!=null)screen.SetActive(screen==settings);
#endif
            settings.GetComponent<SettingsPanel>()?.PreviewPage(SettingsPanel.Page.Cloud);
        }
        public void PreviewCloudRestorePopup()=>GetComponentInChildren<CloudSaveUI>(true)?.Preview(CloudPreview.Restore);
        public void PreviewCloudConflictPopup()=>GetComponentInChildren<CloudSaveUI>(true)?.Preview(CloudPreview.Conflict);
        public void PreviewCloudConfirmationPopup()=>GetComponentInChildren<CloudSaveUI>(true)?.Preview(CloudPreview.Confirmation);
    }
}

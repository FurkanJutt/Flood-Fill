using FloodFill.CloudSave;
using FloodFill.ThreeD.Tutorial;
namespace FloodFill.ThreeD
{
    public sealed partial class MobileUI
    {
        public bool CloudSafePoint=>IsBuilt&&!TutorialPolicy.Mandatory&&Advertisements.AdvertisementService.Instance?.CloudRewardTransactionPending!=true&&economyUI?.IsOpen!=true&&!solverTransitioning&&!autoSolverPlaybackActive&&!manager.IsLoading&&
            (menu.activeInHierarchy||settings.activeInHierarchy||developmentTools!=null&&developmentTools.activeInHierarchy||AdvertisementResultPresented||!started&&TutorialStartup.Profile?.completed==false);
        public void OpenCloudSave()=>GetComponentInChildren<CloudSaveUI>(true)?.OpenSettings();
        public void OpenCloudDiagnostics()=>GetComponentInChildren<CloudSaveUI>(true)?.OpenDiagnostics();
        public void PreviewCloudSavePanel()=>GetComponentInChildren<CloudSaveUI>(true)?.Preview(CloudPreview.Settings);
        public void PreviewCloudRestorePopup()=>GetComponentInChildren<CloudSaveUI>(true)?.Preview(CloudPreview.Restore);
        public void PreviewCloudConflictPopup()=>GetComponentInChildren<CloudSaveUI>(true)?.Preview(CloudPreview.Conflict);
        public void PreviewCloudConfirmationPopup()=>GetComponentInChildren<CloudSaveUI>(true)?.Preview(CloudPreview.Confirmation);
    }
}

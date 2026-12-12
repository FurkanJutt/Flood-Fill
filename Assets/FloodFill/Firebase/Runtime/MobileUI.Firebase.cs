using UnityEngine;
using FloodFill.RemoteServices;
namespace FloodFill.ThreeD
{
    public sealed partial class MobileUI
    {
        public bool FirebaseBlocking=>GetComponentInChildren<FloodFill.RemoteServices.Announcements.AnnouncementsUI>(true)?.IsOpen==true||GetComponentInChildren<RewardInboxUI>(true)?.IsOpen==true||FirebasePlayerService.Instance?.ClaimBusy==true;
        public bool RemoteRewardsRefreshAllowed=>IsBuilt&&menu.activeInHierarchy&&!AppUpdateBlocking&&!Tutorial.TutorialPolicy.Active&&Advertisements.AdvertisementService.Instance?.FullScreenActive!=true;
        public bool RemoteInboxCanOpen=>IsBuilt&&AppUpdateSafePoint&&menu.activeInHierarchy&&!FirebaseBlocking&&!AppUpdateBlocking&&!Tutorial.TutorialPolicy.Active&&economyUI?.IsOpen!=true&&Advertisements.AdvertisementService.Instance?.FullScreenActive!=true&&FloodFill.CloudSave.CloudSaveService.Instance?.PendingDecision!=true;
        public void OpenRewardInbox()=>GetComponentInChildren<RewardInboxUI>(true)?.Open();
        public void PreviewRewardInbox()=>GetComponentInChildren<RewardInboxUI>(true)?.PreviewInbox();
        public void PreviewRemoteRewardClaimPopup()=>GetComponentInChildren<RewardInboxUI>(true)?.PreviewClaim();
        public void PreviewRemoteRewardResultPopup()=>GetComponentInChildren<RewardInboxUI>(true)?.PreviewResult();
    }
}

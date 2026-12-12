using System.Linq;
using UnityEngine;
using FloodFill.RemoteServices.Announcements;
namespace FloodFill.ThreeD
{
    public sealed partial class MobileUI
    {
        public bool AnnouncementsSafePoint=>MessagingMainMenuSafePoint&&!AnnouncementOtherNoticeVisible;
        bool AnnouncementOtherNoticeVisible=>GetComponentsInChildren<FloodFill.RemoteServices.Messaging.MessagingNotificationView>(true).Any(v=>v.panel!=null&&v.panel.gameObject.activeInHierarchy);
        public bool AnnouncementPresentationStable
        {
            get
            {
                if(!IsBuilt||!menu.activeInHierarchy||manager==null||manager.IsLoading||Tutorial.TutorialPolicy.Active||Tutorial.TutorialStartup.Profile?.completed!=true||AppUpdateBlocking||autoSolverPlaybackActive||solverTransitioning||economyUI?.IsOpen==true||Advertisements.AdvertisementService.Instance?.FullScreenActive==true||Advertisements.AdvertisementService.Instance?.CloudRewardTransactionPending==true||AnnouncementOtherNoticeVisible)return false;
                var cloud=FloodFill.CloudSave.CloudSaveService.Instance;if(cloud!=null&&(cloud.Busy||cloud.StartupDecisionPending||cloud.PendingDecision))return false;
                if(achievementNotifications?.panel!=null&&achievementNotifications.panel.gameObject.activeInHierarchy&&achievementNotifications.panel.alpha>.01f)return false;
                return !GetComponentsInChildren<PromptMotion>().Any(m=>m.GetComponentInParent<AnnouncementsUI>()==null);
            }
        }

        public void OpenAnnouncements()=>GetComponentInChildren<AnnouncementsUI>(true)?.Open();
        public void PreviewAnnouncementsScreen()=>GetComponentInChildren<AnnouncementsUI>(true)?.PreviewScreen();
        public void PreviewAnnouncementPopup()=>GetComponentInChildren<AnnouncementsUI>(true)?.PreviewPopup();
        public void PreviewAnnouncementResetPopup()=>GetComponentInChildren<AnnouncementsUI>(true)?.PreviewReset();
        public void ResetAnnouncementReadHistory()=>GetComponentInChildren<AnnouncementsUI>(true)?.AskReset();
    }
}

using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.RemoteServices
{
    public sealed class FirebaseDevelopment:MonoBehaviour
    {
        public TMP_Text diagnostics;double next;
        void OnEnable(){if(Application.isPlaying&&!FirebasePlayerService.DevelopmentAllowed)gameObject.SetActive(false);}
        void Update()
        {
            if(!FirebasePlayerService.DevelopmentAllowed||Time.realtimeSinceStartupAsDouble<next)return;next=Time.realtimeSinceStartupAsDouble+1;
            var messaging=Messaging.MessagingService.Instance;
            if(diagnostics!=null)
            {
                diagnostics.text=(FirebasePlayerService.Instance?.Diagnostics()??"FIREBASE\nNot initialized")+"\n\n"+(messaging?.Diagnostics()??"MESSAGING\nWaiting for startup")+"\n\n"+(Announcements.AnnouncementService.Instance?.Diagnostics()??"ANNOUNCEMENTS\nWaiting for startup");
                var sizing=diagnostics.GetComponent<LayoutElement>();if(sizing!=null)sizing.preferredHeight=Mathf.Max(1250,diagnostics.preferredHeight+20);
            }
            var copy=transform.Find("CopyMessagingIdentifier");if(copy!=null)copy.GetComponent<Button>().interactable=messaging?.HasRegistration==true;
            var retry=transform.Find("RetryMessaging");if(retry!=null)retry.GetComponent<Button>().interactable=messaging?.CanRetryRegistration==true;
        }
        public void RefreshAnnouncements(){if(FirebasePlayerService.DevelopmentAllowed)Announcements.AnnouncementService.Instance?.Refresh();}
        public void PreviewAnnouncements(){if(FirebasePlayerService.DevelopmentAllowed)GetComponentInParent<FloodFill.ThreeD.MobileUI>()?.PreviewAnnouncementsScreen();}
        public void PreviewAnnouncement(){if(FirebasePlayerService.DevelopmentAllowed)GetComponentInParent<FloodFill.ThreeD.MobileUI>()?.PreviewAnnouncementPopup();}
        public void ResetAnnouncements(){if(FirebasePlayerService.DevelopmentAllowed)GetComponentInParent<FloodFill.ThreeD.MobileUI>()?.ResetAnnouncementReadHistory();}
        public void CopyMessagingIdentifier()=>Messaging.MessagingService.Instance?.CopyRegistrationIdentifier();
        public void RetryMessaging()=>Messaging.MessagingService.Instance?.RetryRegistration();
        public void PreviewMessaging()=>Messaging.MessagingService.Instance?.PreviewNotification();
        public void Retry(){if(FirebasePlayerService.DevelopmentAllowed)FirebasePlayerService.Instance?.RetryAuthentication();}
        public void Synchronize(){if(FirebasePlayerService.DevelopmentAllowed)FirebasePlayerService.Instance?.SynchronizeProfile();}
        public void RefreshInbox(){if(FirebasePlayerService.DevelopmentAllowed)FirebasePlayerService.Instance?.RefreshInbox();}
    }
}

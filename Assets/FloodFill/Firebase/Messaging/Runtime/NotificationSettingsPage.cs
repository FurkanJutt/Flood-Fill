using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.RemoteServices.Messaging
{
    public sealed class NotificationSettingsPage:MonoBehaviour
    {
        public TMP_Text status;public Button enable,manage;
        float next;
        void OnEnable(){next=0;MessagingService.Instance?.RefreshPermission();}
        void Update()
        {
            if(Time.unscaledTime<next)return;next=Time.unscaledTime+.5f;
            var service=MessagingService.Instance;
            status.text=service==null?"Notifications are unavailable.":"ANDROID NOTIFICATION PERMISSION\n"+service.PermissionStatus+"\n\nYou can play normally without notifications. Android controls whether notifications appear in the system tray.";
            enable.interactable=service!=null&&service.configuration.integrationEnabled&&service.configuration.messagingEnabled&&service.configuration.notificationPermissionRequestEnabled&&!service.PermissionRequestPending&&service.PermissionStatus==NotificationPermissionState.NotRequested;
            manage.interactable=Application.platform==RuntimePlatform.Android;
        }
        public void Enable()=>MessagingService.Instance?.RequestPermission();
        public void Manage()=>MessagingService.Instance?.ManagePermission();
    }
}

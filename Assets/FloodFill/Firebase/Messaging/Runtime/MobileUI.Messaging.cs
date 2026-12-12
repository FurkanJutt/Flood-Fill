using FloodFill.ThreeD;
namespace FloodFill.ThreeD
{
    public sealed partial class MobileUI
    {
        // Reuse the existing modal/ad/cloud/startup gates. Push never opens gameplay UI.
        public bool MessagingMainMenuSafePoint=>(UnityEngine.Application.isFocused||UnityEngine.Application.isBatchMode)&&RemoteRewardsRefreshAllowed&&AppUpdateSafePoint&&NotificationsAllowed&&menu.activeInHierarchy;
        public void PreviewMessagingNotification()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            FloodFill.RemoteServices.Messaging.MessagingService.Instance?.PreviewNotification();
#endif
        }
    }
}

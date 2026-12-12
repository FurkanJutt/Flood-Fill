using System;
using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif
namespace FloodFill.RemoteServices.Messaging
{
    public enum NotificationPermissionState{Unsupported,Unknown,NotRequested,Denied,SystemBlocked,Allowed}
    public interface INotificationPermission
    {
        NotificationPermissionState Read(bool requested);
        void Request(Action completed);
        void Manage();
        void ConfigureChannel();
    }
    internal sealed class AndroidNotificationPermission:INotificationPermission
    {
        internal const string PermissionName="android.permission.POST_NOTIFICATIONS",ChannelId="flood_fill_messages";
#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject Activity(){using(var unity=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))return unity.GetStatic<AndroidJavaObject>("currentActivity");}
        static int Api{get{using(var version=new AndroidJavaClass("android.os.Build$VERSION"))return version.GetStatic<int>("SDK_INT");}}
#endif
        public NotificationPermissionState Read(bool requested)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                if(Api>=33&&!Permission.HasUserAuthorizedPermission(PermissionName))return requested?NotificationPermissionState.Denied:NotificationPermissionState.NotRequested;
                using(var activity=Activity())using(var manager=activity.Call<AndroidJavaObject>("getSystemService","notification"))
                {
                    if(!manager.Call<bool>("areNotificationsEnabled"))return NotificationPermissionState.SystemBlocked;
                    if(Api>=26)using(var channel=manager.Call<AndroidJavaObject>("getNotificationChannel",ChannelId))
                        if(channel!=null&&channel.Call<int>("getImportance")==0)return NotificationPermissionState.SystemBlocked;
                }
                return NotificationPermissionState.Allowed;
            }
            catch{return NotificationPermissionState.Unknown;}
#else
            return NotificationPermissionState.Unsupported;
#endif
        }
        public void ConfigureChannel()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            using(var activity=Activity())using(var manager=activity.Call<AndroidJavaObject>("getSystemService","notification"))
            {
                if(Api>=26)using(var channel=new AndroidJavaObject("android.app.NotificationChannel",ChannelId,"Flood Fill notifications",3))
                    manager.Call("createNotificationChannel",channel);
            }
#endif
        }
        public void Request(Action completed)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if(Api<33){completed();return;}
            var callbacks=new PermissionCallbacks();bool done=false;
            Action<string> finish=_=>{if(done)return;done=true;completed();};
            callbacks.PermissionGranted+=finish;callbacks.PermissionDenied+=finish;
#pragma warning disable CS0618
            callbacks.PermissionDeniedAndDontAskAgain+=finish;
#pragma warning restore CS0618
            Permission.RequestUserPermission(PermissionName,callbacks);
#else
            completed();
#endif
        }
        public void Manage()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            using(var activity=Activity())using(var intent=new AndroidJavaObject("android.content.Intent","android.settings.APP_NOTIFICATION_SETTINGS"))
            {intent.Call<AndroidJavaObject>("putExtra","android.provider.extra.APP_PACKAGE",Application.identifier)?.Dispose();activity.Call("startActivity",intent);}
#endif
        }
    }
}

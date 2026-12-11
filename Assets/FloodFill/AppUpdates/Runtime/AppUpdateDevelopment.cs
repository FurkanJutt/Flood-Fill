using TMPro;
using UnityEngine;
namespace FloodFill.AppUpdates
{
    public sealed class AppUpdateDevelopment:MonoBehaviour
    {
        public TMP_Text diagnostics;double next,simulationStarted;string simulation;bool downloading;
        void Update(){if(!AppUpdateUI.DevelopmentAllowed)return;if(Time.realtimeSinceStartupAsDouble<next)return;next=Time.realtimeSinceStartupAsDouble+.5;if(downloading){int percent=Mathf.Clamp((int)((Time.realtimeSinceStartupAsDouble-simulationStarted)*20),0,100);simulation="APPLICATION UPDATES — SIMULATION ONLY\n"+(percent<100?"Downloading update... "+percent+"%":"Update ready to install (simulation).")+"\nNo SDK request or player data changes.";if(percent==100)downloading=false;}diagnostics.text=simulation??GooglePlayUpdateManager.Instance?.Diagnostics()??"Application Updates unavailable.";}
        public void Check(){if(AppUpdateUI.DevelopmentAllowed){simulation=null;downloading=false;GooglePlayUpdateManager.Instance?.CheckForUpdates();}}
        public void Refresh(){if(AppUpdateUI.DevelopmentAllowed){simulation=null;downloading=false;next=0;}}
        public void PreviewAvailable(){if(AppUpdateUI.DevelopmentAllowed)GetComponentInParent<FloodFill.ThreeD.MobileUI>()?.PreviewUpdateAvailablePopup();}
        public void PreviewReady(){if(AppUpdateUI.DevelopmentAllowed)GetComponentInParent<FloodFill.ThreeD.MobileUI>()?.PreviewUpdateReadyPopup();}
        public void SimulateDownload(){if(AppUpdateUI.DevelopmentAllowed){simulationStarted=Time.realtimeSinceStartupAsDouble;downloading=true;next=0;}}
        public void SimulateFailure(){if(AppUpdateUI.DevelopmentAllowed){downloading=false;simulation="APPLICATION UPDATES — SIMULATION ONLY\nUpdate failed: ErrorDownloadNotPresent\nNo SDK request or player data changes.";next=0;}}
    }
}

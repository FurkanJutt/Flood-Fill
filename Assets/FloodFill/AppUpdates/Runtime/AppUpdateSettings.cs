using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.AppUpdates
{
    // Authored once on Settings. No runtime UI allocation and no progress overlays.
    public sealed class AppUpdateSettings:MonoBehaviour
    {
        public TMP_Text status;public Button check;double next;
        void OnEnable(){next=0;}
        void Update(){if(Time.realtimeSinceStartupAsDouble<next)return;next=Time.realtimeSinceStartupAsDouble+.25;var s=GooglePlayUpdateManager.Instance?.Session;status.text="VERSION "+Application.version+"\n"+(s?.Status??"Google Play updates unavailable.");check.interactable=s!=null&&!s.Busy;}
        public void Check()=>GooglePlayUpdateManager.Instance?.CheckForUpdates();
    }
}

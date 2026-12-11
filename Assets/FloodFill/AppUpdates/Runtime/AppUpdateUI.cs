using FloodFill.ThreeD;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.AppUpdates
{
    public sealed class AppUpdateUI:MonoBehaviour
    {
        public GameObject availablePopup,readyPopup;
        public TMP_Text availableMessage,readyMessage;
        public bool IsOpen=>availablePopup!=null&&availablePopup.activeInHierarchy||readyPopup!=null&&readyPopup.activeInHierarchy;
        bool preview;double nextRefresh;MobileUI owner;
        void Awake()=>owner=GetComponentInParent<MobileUI>();
        void Update()
        {
            if(Time.realtimeSinceStartupAsDouble<nextRefresh)return;nextRefresh=Time.realtimeSinceStartupAsDouble+.25;
            var manager=GooglePlayUpdateManager.Instance;var session=manager?.Session;
            if(IsOpen||session==null||owner==null||!session.CanPresent(owner.AppUpdateSafePoint))return;
            if(session.ResumeImmediate){manager.Proceed();return;}
            preview=false;Open(session.State==UpdateState.Ready);
        }
        void Open(bool ready)
        {
            availablePopup.SetActive(false);readyPopup.SetActive(false);
            (ready?readyPopup:availablePopup).SetActive(true);transform.SetAsLastSibling();
        }
        public void Accept()
        {
            bool simulated=preview;Close(()=>{if(!simulated)GooglePlayUpdateManager.Instance?.Proceed();});
        }
        public void Later(){if(!preview)GooglePlayUpdateManager.Instance?.Session?.Postpone();Close(null);}
        void Close(System.Action completed)
        {
            var active=readyPopup.activeSelf?readyPopup:availablePopup;
            System.Action finish=()=>{active.SetActive(false);preview=false;completed?.Invoke();};
            if(Application.isPlaying)active.GetComponent<PromptMotion>().Close(finish);else finish();
        }
        public void PreviewAvailable(){if(!DevelopmentAllowed)return;preview=true;Open(false);}
        public void PreviewReady(){if(!DevelopmentAllowed)return;preview=true;Open(true);}
        public static bool DevelopmentAllowed
        {
            get
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                return true;
#else
                return false;
#endif
            }
        }
    }
}

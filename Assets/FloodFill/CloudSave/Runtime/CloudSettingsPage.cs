using FloodFill.PlatformServices;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.CloudSave
{
    // Presentation of the existing cloud service within Settings; no separate save authority.
    public sealed class CloudSettingsPage:MonoBehaviour
    {
        public TMP_Text status;
        public Button sync,retry,review;
        double nextRefresh;
        void OnEnable(){nextRefresh=0;Refresh();}
        void Update(){if(Time.realtimeSinceStartupAsDouble<nextRefresh)return;Refresh();}
        void Refresh()
        {
            nextRefresh=Time.realtimeSinceStartupAsDouble+.5;
            var service=CloudSaveService.Instance;
            status.text=CloudSaveUI.SettingsSummary(service);
            sync.interactable=service!=null&&service.Available&&!service.Busy;
            retry.interactable=GooglePlayGamesManager.Instance?.CanManuallyAuthenticate==true;
            review.gameObject.SetActive(service?.PendingDecision==true);
            review.interactable=service!=null&&!service.Busy;
        }
        public void Synchronize()=>CloudSaveService.Instance?.RequestSynchronization();
        public void RetryAuthentication()=>CloudSaveService.Instance?.RetryAuthentication();
        public void ReviewProgress()
        {
            var service=CloudSaveService.Instance;if(service==null||!service.PendingDecision)return;
            service.ReopenDecision();GetComponentInParent<FloodFill.ThreeD.MobileUI>()?.GetComponentInChildren<CloudSaveUI>(true)?.ShowDecision();
        }
    }
}

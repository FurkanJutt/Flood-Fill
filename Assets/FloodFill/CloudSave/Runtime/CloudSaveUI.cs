using System;
using FloodFill.PlatformServices;
using FloodFill.ThreeD;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.CloudSave
{
    public enum CloudPreview {Settings,Restore,Conflict,Confirmation}
    public sealed class CloudSaveUI:MonoBehaviour
    {
        public GameObject settingsPanel,restorePopup,conflictPopup,confirmationPopup;
        public TMP_Text settingsStatus,restoreSummary,deviceSummary,cloudSummary,confirmationText,selectionLabel;
        public TMP_Text restoreCoins,restoreDiamonds,deviceCoins,deviceDiamonds,cloudCoins,cloudDiamonds;
        public Button syncButton,retryButton,reopenButton,keepButton,restoreButton,confirmButton,deviceButton,cloudButton,cycleButton;
        public GameObject diagnosticsActions;
        public TMP_Text diagnosticsText;
        CloudSaveService service;GameManager heldGame;bool held,preview,diagnostics,device=true;int remoteIndex;
        string displayedLocal,displayedRemote;double nextRefresh;bool refreshing;
        void OnEnable(){if(Application.isPlaying)Attach();}
        void Attach()
        {
            if(service==CloudSaveService.Instance)return;if(service!=null)service.Changed-=Refresh;
            service=CloudSaveService.Instance;if(service!=null)service.Changed+=Refresh;
        }
        void Update()
        {
            if(!Application.isPlaying)return;Attach();if(Time.realtimeSinceStartupAsDouble<nextRefresh)return;nextRefresh=Time.realtimeSinceStartupAsDouble+.5;
            Refresh();
            if(!preview&&service!=null&&service.DecisionMayShow&&service.SafeToApply()&&!settingsPanel.activeSelf&&!restorePopup.activeSelf&&!conflictPopup.activeSelf&&!confirmationPopup.activeSelf)ShowDecision();
        }
        public GameObject[] PreviewScreens=>new[]{settingsPanel,restorePopup,conflictPopup,confirmationPopup};
        public void OpenProfileChange(){preview=false;diagnostics=false;Open(settingsPanel);Refresh();}
        public void CloseForNavigation(){if(service?.State!=CloudSyncState.SwitchingProfile)ClosePanels(false);}
        public void OpenSettings(){preview=false;diagnostics=false;Open(settingsPanel);Refresh();}
        public void OpenDiagnostics(){if(service?.DeveloperAllowed!=true)return;preview=false;diagnostics=true;Open(settingsPanel);Refresh();}
        public void Synchronize(){if(!preview)service?.RequestSynchronization();}
        public void RetryAuthentication(){if(!preview)service?.RetryAuthentication();}
        public void ReopenPending(){if(preview)return;service?.ReopenDecision();ShowDecision();}
        public void ShowDecision()
        {
            if(service==null||!service.PendingDecision||service.RemoteVersions.Length==0||!service.SafeToApply())return;
            preview=false;device=service.Local!=null;remoteIndex=0;RefreshSummary();Open(service.Metadata.conflictPending?conflictPopup:restorePopup);
        }
        public void SelectDevice(){device=true;RefreshSelection();}
        public void SelectCloud(){device=false;RefreshSelection();}
        public void CycleCloud(){if(preview)return;remoteIndex=(remoteIndex+1)%Math.Max(1,service?.RemoteVersions.Length??0);RefreshSummary();}
        public void AskKeep(){if(preview)return;if(service?.SafeToApply()!=true)return;RefreshSummary();confirmationText.text=device?"Keep this device's complete progress and replace the cloud save?\nThe cloud version will be preserved in a local recovery backup.":"Keep the selected cloud save and replace this device's progress?\nThis device's current progress will be preserved in a recovery backup.";Open(confirmationPopup);}
        public void AskRestore(){device=false;AskKeep();}
        public void ConfirmKeep()
        {
            if(preview)return;if(service?.SafeToApply()!=true)return;
            service.ConfirmSelection(device,remoteIndex,displayedLocal,displayedRemote);ClosePanels(false);
        }
        public void CancelConfirmation(){if(preview){Close();return;}ShowDecision();}
        public void NotNow(){if(!preview)service?.DecideLater();Close();}
        public void Close(){if(Application.isPlaying&&service?.State==CloudSyncState.SwitchingProfile)return;ClosePanels(true);}
        void ClosePanels(bool animate)
        {
            var active=confirmationPopup.activeSelf?confirmationPopup:conflictPopup.activeSelf?conflictPopup:restorePopup.activeSelf?restorePopup:settingsPanel;
            Action close=()=>{HidePanels();if(held&&heldGame!=null)heldGame.ReleaseEconomyPause(false);held=false;preview=false;};
            var motion=active.GetComponent<PromptMotion>();if(animate&&Application.isPlaying&&motion!=null)motion.Close(close);else close();
        }
        void Open(GameObject panel)
        {
            if(Application.isPlaying&&!held&&!preview){heldGame=FindAnyObjectByType<GameManager>();if(heldGame!=null){heldGame.AcquireEconomyPause();held=true;}}
            HidePanels();panel.SetActive(true);transform.SetAsLastSibling();
        }
        void HidePanels(){settingsPanel.SetActive(false);restorePopup.SetActive(false);conflictPopup.SetActive(false);confirmationPopup.SetActive(false);}
        void Refresh()
        {
            if(preview||refreshing||service==null)return;refreshing=true;
            try
            {
                var auth=GooglePlayGamesManager.Instance;var meta=service.Metadata;
                settingsStatus.text=SettingsSummary(service);
                deviceButton.interactable=!service.Busy&&service.Local!=null;cloudButton.interactable=cycleButton.interactable=!service.Busy;
                foreach(var button in settingsPanel.GetComponentsInChildren<Button>(true))if(button.name=="Close")button.interactable=service.State!=CloudSyncState.SwitchingProfile;
                syncButton.interactable=!service.Busy&&service.Available;retryButton.interactable=auth?.CanManuallyAuthenticate==true;
                retryButton.gameObject.SetActive(!diagnostics);
                reopenButton.gameObject.SetActive(!diagnostics&&service.PendingDecision);reopenButton.interactable=!service.Busy;
                diagnosticsActions.SetActive(diagnostics&&service.DeveloperAllowed);diagnosticsText.gameObject.SetActive(diagnostics&&service.DeveloperAllowed);
                if(diagnostics&&service.DeveloperAllowed)diagnosticsText.text=service.Diagnostics();
                settingsStatus.gameObject.SetActive(!diagnostics);keepButton.interactable=confirmButton.interactable=restoreButton.interactable=!service.Busy&&service.SafeToApply();
                if(restorePopup.activeSelf||conflictPopup.activeSelf)RefreshSummary();
            }
            finally{refreshing=false;}
        }
        void RefreshSummary()
        {
            if(service==null||service.RemoteVersions.Length==0)return;remoteIndex=Mathf.Clamp(remoteIndex,0,service.RemoteVersions.Length-1);
            var remote=service.RemoteVersions[remoteIndex];restoreSummary.text=remote.summary.Display(false);cloudSummary.text="CLOUD SAVE"+(service.RemoteVersions.Length>1?" "+(remoteIndex+1):"")+"\n"+remote.summary.Display(false);deviceSummary.text="THIS DEVICE\n"+(service.Local?.summary.Display(false)??"Progress saved on this device.");
            SetCurrencies(remote.summary,restoreCoins,restoreDiamonds);SetCurrencies(remote.summary,cloudCoins,cloudDiamonds);SetCurrencies(service.Local?.summary,deviceCoins,deviceDiamonds);
            displayedLocal=service.Local?.contentHash;displayedRemote=remote.contentHash;cycleButton.gameObject.SetActive(service.RemoteVersions.Length>1);
            RefreshSelection();
        }
        void RefreshSelection()
        {
            selectionLabel.text=device?"SELECTED: THIS DEVICE":"SELECTED: CLOUD SAVE";
            keepButton.GetComponentInChildren<TMP_Text>(true).text=device?"KEEP DEVICE SAVE":"KEEP CLOUD SAVE";
            deviceButton.GetComponent<UIState>()?.Apply(device);cloudButton.GetComponent<UIState>()?.Apply(!device);
        }
        static void SetCurrencies(CloudSummary summary,TMP_Text coins,TMP_Text diamonds)
        {if(coins!=null)coins.text=(summary?.coins??0).ToString("N0");if(diamonds!=null)diamonds.text=(summary?.diamonds??0).ToString("N0");}
        public static string SettingsSummary(CloudSaveService service)
        {
            if(service==null)return "Progress is saved on this device. Cloud backup is currently unavailable.";
            var auth=GooglePlayGamesManager.Instance;var meta=service.Metadata;
            return "Google Play Games: "+(auth?.IsAuthenticated==true?"Connected":"Not connected")+"\n"+(auth?.IsAuthenticated==true?auth.DisplayName+"\n":"")+PlayerStatus(service)+
                    "\nLast sync: "+DateLabel(LatestUtc(meta?.lastUploadUtc,meta?.lastDownloadUtc))+"\nAutomatic backup: "+(service.Configuration?.automaticSynchronization==true?"On":"Off")+"\nChanges waiting: "+(meta?.dirty==true?"Yes":"No")+"\nDecision required: "+(service.PendingDecision?"Yes":"No");
        }
        static string LatestUtc(string a,string b)
        {DateTime.TryParse(a,out var first);DateTime.TryParse(b,out var second);return first>=second?a:b;}
        static string PlayerStatus(CloudSaveService service)
        {
            if(service.State!=CloudSyncState.Error)return service.Status;
            string error=service.Metadata?.lastError??service.Status;
            if(error.IndexOf("newer",StringComparison.OrdinalIgnoreCase)>=0||error.IndexOf("unsupported",StringComparison.OrdinalIgnoreCase)>=0)return "This backup could not be opened. A game update may be required. Your progress was preserved.";
            if(error.StartsWith("Play Games account changed",StringComparison.Ordinal))return "Your Play Games account changed. Close and reopen the game before synchronizing.";
            return "Unable to synchronize. Your progress remains saved on this device.";
        }
        static string DateLabel(string utc)=>DateTime.TryParse(utc,out var value)?value.ToLocalTime().ToString("g"):"Not yet";
        public void ValidateLocal(){if(!preview&&service?.DeveloperAllowed==true)service.ValidateLocal();}
        public void InspectMetadata(){if(!preview&&service?.DeveloperAllowed==true)service.InspectMetadata();}
        public void ExportBackup(){if(!preview&&service?.DeveloperAllowed==true)service.ExportDiagnosticBackup();}
        public void RefreshDiagnostics(){Refresh();}
        public void PreviewRestore(){Preview(CloudPreview.Restore);}
        public void PreviewConflict(){Preview(CloudPreview.Conflict);}
        public void Preview(CloudPreview mode)
        {
            if(Application.isPlaying&&service?.DeveloperAllowed!=true)return;
            preview=true;diagnostics=false;var summary=new CloudSummary{completedLevels=37,earnedStars=92,coins=1450,diamonds=18,completedAchievements=12,modifiedUtc="2026-01-01T12:00:00Z"};
            settingsStatus.text="PREVIEW — isolated sample data\nGoogle Play Games: Connected\nProgress backed up.\nAutomatic backup: On";
            restoreSummary.text=summary.Display(false);cloudSummary.text="CLOUD SAVE\n"+summary.Display(false);
            var deviceSummaryValue=new CloudSummary{completedLevels=12,earnedStars=28,coins=500,diamonds=9,completedAchievements=4,modifiedUtc=summary.modifiedUtc};deviceSummary.text="THIS DEVICE\n"+deviceSummaryValue.Display(false);
            SetCurrencies(summary,restoreCoins,restoreDiamonds);SetCurrencies(summary,cloudCoins,cloudDiamonds);SetCurrencies(deviceSummaryValue,deviceCoins,deviceDiamonds);
            device=true;RefreshSelection();
            confirmationText.text="PREVIEW — Keep the selected complete save?\nNo player data will be changed.";selectionLabel.text="SELECTED: THIS DEVICE";
            foreach(var button in new[]{syncButton,retryButton,reopenButton,keepButton,restoreButton,confirmButton,deviceButton,cloudButton,cycleButton})button.interactable=false;
            diagnosticsActions.SetActive(false);diagnosticsText.gameObject.SetActive(false);settingsStatus.gameObject.SetActive(true);
            Open(mode==CloudPreview.Settings?settingsPanel:mode==CloudPreview.Restore?restorePopup:mode==CloudPreview.Conflict?conflictPopup:confirmationPopup);
        }
        void OnDestroy(){if(service!=null)service.Changed-=Refresh;if(held&&heldGame!=null)heldGame.ReleaseEconomyPause(false);}
    }
}

#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using FloodFill.CloudSave;
using FloodFill.ThreeD;
using FloodFill.ThreeD.Economy;
using FloodFill.ThreeD.PowerUps;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.Account
{
    public static class AccountVerification
    {
        static int stage,checks;static double deadline,wait;static MobileUI ui;static SettingsPanel settings;static AccountSettingsPage account;static Vector2 backPosition;static RectTransform back;
        static void Check(bool value,string message){if(!value)throw new Exception(message);checks++;}
        public static void BeginBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new InvalidOperationException("Isolated verification project required.");
            string root=Path.Combine(ProfilePaths.TestBase,"account-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);ProfilePaths.SetEditorTestRoot(root);PowerUpInventory.ResetCacheForVerification();LevelProgression.ClearProfileCache();EconomyService.Ensure();FloodFill.ThreeD.Tutorial.TutorialStartup.Store(new FloodFill.ThreeD.Tutorial.TutorialProfile{completed=true,migrated=true});
            EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;EditorSceneManager.playModeStartScene=null;EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");deadline=EditorApplication.timeSinceStartup+100;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
        }
        static void StorageChecks()
        {
            Check(AccountProfile.Normalize("  Captain_7  ",out var clean,out _)&&clean=="Captain_7","Username normalization");
            Check(AccountProfile.Normalize("Rene\u0301e",out clean,out _)&&clean=="Renée","Unicode canonical normalization");
            Check(!AccountProfile.Normalize("ab",out _,out _)&&!AccountProfile.Normalize(new string('a',25),out _,out _),"Name length boundaries");
            Check(!AccountProfile.Normalize("<b>Name</b>",out _,out _)&&!AccountProfile.Normalize("---",out _,out _)&&!AccountProfile.Normalize("A\nB",out _,out _),"Markup, punctuation-only and control characters rejected");
            Check(CloudProfileStorage.IsGameplayPreference(AccountProfile.UsernameKey)&&!CloudSnapshotCodec.IntegerPreference(AccountProfile.UsernameKey),"Username uses existing cloud-routed string preference");
            var service=CloudSaveService.Instance;service.Metadata.dirty=false;
            Check(AccountProfile.TrySave("Local Captain",AccountProfile.EditContext,out _)&&AccountProfile.Username=="Local Captain","Offline local persistence");
            Check(service.Metadata.dirty,"Successful name change marks existing cloud profile dirty");
            string context=AccountProfile.EditContext;Check(!AccountProfile.TrySave("Wrong Captain",context+"stale",out _)&&AccountProfile.Username=="Local Captain","Stale account editor cannot write a different profile");
            var metadata=new CloudSyncMetadata{ownerId="account-fixture-a",saveId=Guid.NewGuid().ToString("N"),installationId="account-fixture-device",createdUtc=DateTime.UtcNow.ToString("O")};
            var snapshot=CloudSnapshotCodec.Capture(metadata,metadata.ownerId,Application.version);CloudSnapshotCodec.Validate(snapshot,metadata.ownerId);
            var bytes=CloudSnapshotCodec.Encode(snapshot,true,32000000,3000000,out _);var decoded=CloudSnapshotCodec.Decode(bytes,metadata.ownerId,32000000,3000000);
            Check(decoded.payload.preferences.Single(p=>p.key==AccountProfile.UsernameKey).value=="Local Captain","Username survives complete compressed cloud serialization/read-back");
            var older=JsonUtility.FromJson<CloudSnapshot>(JsonUtility.ToJson(decoded));older.payload.preferences.RemoveAll(p=>p.key==AccountProfile.UsernameKey);older.contentHash=CloudSnapshotCodec.ContentHash(older.payload);CloudSnapshotCodec.Seal(older);CloudSnapshotCodec.Validate(older,metadata.ownerId);Check(true,"Existing snapshots without username remain valid");
            var corrupt=JsonUtility.FromJson<CloudSnapshot>(JsonUtility.ToJson(decoded));corrupt.payload.preferences.Single(p=>p.key==AccountProfile.UsernameKey).value="<color=red>Bad</color>";bool rejected=false;try{CloudSnapshotCodec.ValidatePayload(corrupt.payload);}catch(InvalidDataException){rejected=true;}Check(rejected,"Invalid cloud username is rejected before restoration");
            string original=CloudProfileStorage.DirectoryId;
            try
            {
                string first=CloudProfileStorage.Stage(decoded,metadata,true);CloudProfileStorage.Activate(first);Check(AccountProfile.Username=="Local Captain","Atomic restore includes custom username");
                var second=JsonUtility.FromJson<CloudSnapshot>(JsonUtility.ToJson(decoded));second.ownerId="account-fixture-b";second.payload.preferences.Single(p=>p.key==AccountProfile.UsernameKey).value="Other Captain";second.contentHash=CloudSnapshotCodec.ContentHash(second.payload);CloudSnapshotCodec.Seal(second);
                string next=CloudProfileStorage.Stage(second,new CloudSyncMetadata{ownerId=second.ownerId},true);CloudProfileStorage.Activate(next);Check(AccountProfile.Username=="Other Captain","Account profiles keep independent usernames");
                Check(!AccountProfile.TrySave("Leaked Draft",context,out _),"Account change rejects an earlier edit context");
                CloudProfileStorage.Activate(first);Check(AccountProfile.Username=="Local Captain","Returning to first profile restores its username");
                string old=CloudProfileStorage.Stage(older,metadata,true);CloudProfileStorage.Activate(old);Check(AccountProfile.Username=="","Restoring an older save cannot leak another generation's username");
            }
            finally{CloudProfileStorage.Activate(original);PowerUpInventory.ReloadCloudCache();LevelProgression.ClearProfileCache();}
        }
        static void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Account verification timed out");if(!Application.isPlaying)return;EditorApplication.QueuePlayerLoopUpdate();
                if(stage==0)
                {
                    ui=UnityEngine.Object.FindAnyObjectByType<MobileUI>();var game=UnityEngine.Object.FindAnyObjectByType<GameManager>();if(ui==null||!ui.IsBuilt||game?.IsReady!=true)return;
                    stage=10;wait=EditorApplication.timeSinceStartup+.7;return;
                }
                if(EditorApplication.timeSinceStartup<wait)return;
                if(stage==10)
                {
                    StorageChecks();ui.ExecuteAuthoredAction(UIAction.Settings,0);settings=ui.GetComponentInChildren<SettingsPanel>(true);account=settings.accountPage.GetComponent<AccountSettingsPage>();back=(RectTransform)settings.transform.Find("Content/Card/BACKButton");backPosition=back.anchoredPosition;stage=1;wait=EditorApplication.timeSinceStartup+.6;return;
                }
                if(EditorApplication.timeSinceStartup<wait)return;
                if(stage==1)
                {
                    Check(settings.isActiveAndEnabled,"Settings is active before clicking Account");
                    var button=settings.generalRows.Single(t=>t.name=="Account").GetComponent<Button>();Check(button.GetComponent<UIActionBinding>().action==UIAction.AccountSettings,"Existing Account button has its own action");button.onClick.Invoke();stage=2;wait=EditorApplication.timeSinceStartup+1;return;
                }
                if(stage==2)
                {
                    Check(settings.CurrentPage==SettingsPanel.Page.Account&&settings.accountPage.gameObject.activeSelf&&!settings.generalPage.gameObject.activeSelf&&!settings.IsTransitioning,"Account page uses completed Settings slide transition");
                    Check(account.username.text=="Local Captain"&&!account.save.interactable,"Account input loads persisted name and avoids unchanged saves; input="+account.username.text+" stored="+AccountProfile.Username+" save="+account.save.interactable);
                    Check(account.information.text.Contains("Not connected")&&!account.information.richText&&!account.username.richText,"Offline account information and safe literal username rendering");
                    account.username.text="New Captain";Check(account.save.interactable,"Valid edits enable Save");account.save.onClick.Invoke();Check(AccountProfile.Username=="New Captain"&&account.feedback.text.Contains("Username saved"),"Authored Save button persists input and acknowledges local success");
                    account.username.text="ab";Check(!account.save.interactable,"Invalid edits cannot be saved");
                    Check(Vector2.Distance(backPosition,back.anchoredPosition)<.001f,"Back stays fixed on Account page");settings.Back();stage=3;wait=EditorApplication.timeSinceStartup+1;return;
                }
                Check(settings.CurrentPage==SettingsPanel.Page.General&&settings.generalPage.gameObject.activeSelf&&!settings.accountPage.gameObject.activeSelf&&!settings.IsTransitioning,"Back reverses the page slide");
                Check(Vector2.Distance(backPosition,back.anchoredPosition)<.001f&&AccountProfile.Username=="New Captain","Leaving Account preserves saved username and Back placement");
                File.WriteAllText("/tmp/AccountVerification.txt","PASS: "+checks+" username, cloud serialization, atomic restore, account isolation, validation, UI binding and Settings animation checks.");EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();EditorApplication.delayCall+=()=>EditorApplication.Exit(0);
            }
            catch(Exception error){Debug.LogException(error);File.WriteAllText("/tmp/AccountVerification.txt","FAIL after "+checks+": "+error);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
        }
    }
}
#endif

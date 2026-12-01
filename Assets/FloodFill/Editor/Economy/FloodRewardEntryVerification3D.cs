using System;
using System.IO;
using System.Linq;
using FloodFill.ThreeD;
using FloodFill.ThreeD.Achievements;
using FloodFill.ThreeD.Economy;
using FloodFill.ThreeD.PowerUps;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace FloodFill.EditorTools
{
    public static class FloodRewardEntryVerification3D
    {
        private static string root;
        private static bool cold;
        private static int checks;
        private static double timeout;
        private static void Check(bool ok,string label){checks++;if(!ok)throw new Exception(label);}
        public static void BeginBatch(){cold=false;root=Path.Combine(FloodProfilePaths3D.TestBase,"reward-entry-"+Guid.NewGuid().ToString("N"));File.WriteAllText("/tmp/FloodRewardEntryProfile.txt",root);Begin();}
        public static void BeginColdBatch(){cold=true;root=File.ReadAllText("/tmp/FloodRewardEntryProfile.txt");Begin();}
        private static void Begin()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Use isolated /tmp project.");
            FloodProfilePaths3D.SetEditorTestRoot(root);FloodPowerUpInventory3D.ResetCacheForVerification();FloodLevelProgression3D.Reload();
            EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
            EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");timeout=EditorApplication.timeSinceStartup+80;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
        }
        private static void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>timeout)throw new Exception("Reward entry verification timed out.");if(!Application.isPlaying)return;
                var ui=UnityEngine.Object.FindAnyObjectByType<FloodFillMobileUI3D>();var service=FloodAchievementService.Instance;if(ui==null||!ui.IsBuilt||service==null||!service.Ready)return;
                var view=ui.GetComponentInChildren<FloodEconomyUI3D>(true);var screen=ui.GetComponentInChildren<FloodAchievementScreen>(true);
                var first=service.Engine.Catalog.achievements.Single(d=>d.id=="ff3d.001");var second=service.Engine.Catalog.achievements.Single(d=>d.id=="ff3d.007");
                Check(!view.rewardPopup.activeSelf,"Startup does not open reward popup");
                if(!cold)
                {
                    var retired=service.Engine.Catalog.achievements.First(d=>!d.enabled);service.Engine.Progress(retired,retired.tiers[0]).completed=true;
                    service.Engine.Progress(first,first.tiers[0]).completed=true;service.Engine.Progress(second,second.tiers[0]).completed=true;service.EconomyRewardsChanged();FloodEconomyService3D.ReconcileAchievements(service);
                    Check(FloodEconomyService3D.Reward(first.tiers[0].id)!=null&&FloodEconomyService3D.Reward(second.tiers[0].id)!=null,"Completed tiers persist pending rewards");
                    Check(!view.rewardPopup.activeSelf,"Eligibility events do not auto-open rewards");
                }
                else Check(FloodEconomyService3D.Reward(first.tiers[0].id).claimed&&!FloodEconomyService3D.Reward(second.tiers[0].id).claimed,"Cold restart retains claimed and pending rewards");
                ui.OpenPendingEconomyRewards();Check(!view.rewardPopup.activeSelf,"Reward entry is restricted to achievements screen");
                ui.OpenLevelSelection();Check(!view.rewardPopup.activeSelf,"Levels do not auto-open pending reward");ui.LevelSelectionHome();Check(!view.rewardPopup.activeSelf,"Returning home does not auto-open pending reward");
                ui.OpenAchievements();Check(!view.rewardPopup.activeSelf,"Opening achievements shows list without modal");
                Check(screen.GetComponentsInChildren<FloodAchievementCard>(true).Any(c=>c.gameObject.activeSelf&&c.Definition!=null&&!c.Definition.enabled&&c.rewardState.GetComponent<UnityEngine.UI.Image>().sprite==c.rewardState.selectedSprite),"Retired achievement remains visible and highlighted while its saved reward is pending");
                var definition=cold?second:first;var card=screen.GetComponentsInChildren<FloodAchievementCard>(true).First();card.Bind(definition,service,screen.OpenDetail);
                Check(card.rewardState!=null&&card.rewardState.GetComponent<UnityEngine.UI.Image>().sprite==card.rewardState.selectedSprite,"Pending card uses authored selected sprite");
                Check(card.rewardText.text=="","No reward status labels");
                var top=screen.GetComponentsInChildren<FloodAchievementCard>(true).Where(c=>c.gameObject.activeSelf).OrderByDescending(c=>((RectTransform)c.transform).anchoredPosition.y).First();Check(top.Definition==definition,"Unclaimed achievement sorts before catalog entries");
                var state=card.rewardState;state.selectedOverrideSize=true;state.selectedSize=new Vector2(900,205);state.Apply(true);Check(((RectTransform)card.transform).rect.size==state.selectedSize,"Selected sprite size is independently configurable");state.selectedOverrideSize=false;state.Apply(true);
                var normal=service.Engine.Catalog.achievements.First(d=>d.id!=first.id&&d.id!=second.id&&!d.hidden);
                card.Bind(normal,service,screen.OpenDetail);Check(card.rewardState.GetComponent<UnityEngine.UI.Image>().sprite==card.rewardState.normalSprite,"Pooled card clears old reward highlight");card.Bind(definition,service,screen.OpenDetail);Check(card.rewardState.GetComponent<UnityEngine.UI.Image>().sprite==card.rewardState.selectedSprite,"Rebinding pending card restores highlight");
                card.button.onClick.Invoke();Check(screen.detailPanel.activeSelf&&!view.rewardPopup.activeSelf,"Card opens achievement details without auto reward modal");
                Check(screen.claimButtons[0].gameObject.activeSelf,"Completed tier exposes explicit claim button");screen.claimButtons[0].onClick.Invoke();Check(view.rewardPopup.activeSelf,"Explicit tier claim opens reward popup");
                view.closeReward.onClick.Invoke();Check(!view.rewardPopup.activeSelf&&!FloodEconomyService3D.Reward(definition.tiers[0].id).claimed,"Dismiss leaves pending reward without opening another");
                screen.OpenDetail(definition);screen.claimButtons[0].onClick.Invoke();view.claim.onClick.Invoke();Check(FloodEconomyService3D.Reward(definition.tiers[0].id).claimed&&!view.rewardPopup.activeSelf,"Explicit claim grants once and does not chain another popup");
                var claimedCard=screen.GetComponentsInChildren<FloodAchievementCard>(true).First();claimedCard.Bind(definition,service,screen.OpenDetail);Check(claimedCard.rewardState.GetComponent<UnityEngine.UI.Image>().sprite==claimedCard.rewardState.normalSprite&&claimedCard.rewardText.text=="","Claiming clears list highlight immediately");
                if(!cold)
                {
                    var other=claimedCard;other.Bind(second,service,screen.OpenDetail);Check(other.rewardState.GetComponent<UnityEngine.UI.Image>().sprite==other.rewardState.selectedSprite,"Other pending tiers remain highlighted");
                    Check(!FloodEconomyService3D.Reward(second.tiers[0].id).claimed,"Other pending reward not silently claimed");
                }
                ui.CloseAchievements();Check(!view.rewardPopup.activeSelf,"Home stays clear after closing achievements");
                File.WriteAllText(cold?"/tmp/FloodRewardEntryColdVerification.txt":"/tmp/FloodRewardEntryVerification.txt","PASS: "+checks+" checks; no startup/screen-change/event/claim-chain modal; persistent pending rewards; selected card sprite, reward-first sorting, configurable size and pooled reset; explicit list/detail claim; highlight clears only after claim.\n");
                EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();EditorApplication.delayCall+=()=>EditorApplication.Exit(0);
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText(cold?"/tmp/FloodRewardEntryColdVerification.txt":"/tmp/FloodRewardEntryVerification.txt","FAIL: "+e);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
        }
    }
}

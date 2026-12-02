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
        private static void Capture(FloodFillMobileUI3D ui,FloodEconomyUI3D view)
        {
            DG.Tweening.DOTween.CompleteAll();view.rewardPanel.localScale=Vector3.one;
            var canvas=ui.GetComponent<Canvas>();var mode=canvas.renderMode;var oldCamera=canvas.worldCamera;
            var go=new GameObject("Reward preview camera");var camera=go.AddComponent<Camera>();camera.orthographic=true;camera.orthographicSize=10;camera.cullingMask=1<<5;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.01f,.02f,.04f);
            var target=new RenderTexture(540,960,24);camera.targetTexture=target;canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
            Canvas.ForceUpdateCanvases();foreach(var fit in ui.GetComponentsInChildren<FloodFillUIFit3D>())fit.SendMessage("LateUpdate");Canvas.ForceUpdateCanvases();camera.Render();
            var active=RenderTexture.active;RenderTexture.active=target;var texture=new Texture2D(540,960,TextureFormat.RGB24,false);texture.ReadPixels(new Rect(0,0,540,960),0,0);texture.Apply();File.WriteAllBytes("/tmp/FloodRewardPopup.png",texture.EncodeToPNG());
            RenderTexture.active=active;canvas.renderMode=mode;canvas.worldCamera=oldCamera;camera.targetTexture=null;UnityEngine.Object.DestroyImmediate(go);target.Release();UnityEngine.Object.DestroyImmediate(target);UnityEngine.Object.DestroyImmediate(texture);
        }
        private static bool ownerTargets(FloodFillMobileUI3D ui)=>ui.EconomyCurrencyTarget(0)!=null&&ui.EconomyCurrencyTarget(1)!=null;
        private static double flightDeadline;
        private static void FinishFlights()
        {
            if(EditorApplication.timeSinceStartup<flightDeadline)return;
            EditorApplication.update-=FinishFlights;
            if(GameObject.Find("ClaimedRewardFlight")!=null){File.WriteAllText(cold?"/tmp/FloodRewardEntryColdVerification.txt":"/tmp/FloodRewardEntryVerification.txt","FAIL: reward animation did not clean up");EditorApplication.Exit(1);return;}
            EditorApplication.ExitPlaymode();EditorApplication.delayCall+=()=>EditorApplication.Exit(0);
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
                var definition=cold?second:first;var card=screen.GetComponentsInChildren<FloodAchievementCard>(true).First();card.Bind(definition,service,screen.OpenReward);
                Check(card.rewardState!=null&&card.rewardState.GetComponent<UnityEngine.UI.Image>().sprite==card.rewardState.selectedSprite,"Pending card uses authored selected sprite");
                Check(card.rewardText.text=="","No reward status labels");
                var top=screen.GetComponentsInChildren<FloodAchievementCard>(true).Where(c=>c.gameObject.activeSelf).OrderByDescending(c=>((RectTransform)c.transform).anchoredPosition.y).First();Check(top.Definition==definition,"Unclaimed achievement sorts before catalog entries");
                var state=card.rewardState;state.selectedOverrideSize=true;state.selectedSize=new Vector2(900,205);state.Apply(true);Check(((RectTransform)card.transform).rect.size==state.selectedSize,"Selected sprite size is independently configurable");state.selectedOverrideSize=false;state.Apply(true);
                var normal=service.Engine.Catalog.achievements.First(d=>d.id!=first.id&&d.id!=second.id&&!d.hidden);
                card.Bind(normal,service,screen.OpenReward);Check(card.rewardState.GetComponent<UnityEngine.UI.Image>().sprite==card.rewardState.normalSprite,"Pooled card clears old reward highlight");card.Bind(definition,service,screen.OpenReward);Check(card.rewardState.GetComponent<UnityEngine.UI.Image>().sprite==card.rewardState.selectedSprite,"Rebinding pending card restores highlight");
                view.rewardCards=new FloodEconomyRewardCard3D[]{null};
                card.button.onClick.Invoke();Check(view.rewardPopup.activeSelf,"Card opens reward popup directly");
                Check(screen.GetComponentsInChildren<Transform>(true).All(t=>t.name!="AchievementDetail"),"Separate detail popup removed");
                var popup=view.rewardPopup.GetComponent<FloodAchievementRewardPopup3D>();Check(popup!=null&&popup.tiers.Length==3,"Reference popup has authored tier selector");
                Check(view.rewardCards.All(c=>c!=null),"Stale outer-prefab reward card references are rebuilt from live slots");
                Check(view.BindRewardCards(new long[]{0,0,0,0,0,2,0}),"Power-up-only reward binds to available live slot");
                Check(view.rewardCards[0].Kind==5&&view.rewardCards[0].quantity.text=="+2"&&view.rewardCards[0].RewardLabel.text=="UNDO","Reward type, count and label follow the displayed reward instead of slot index");
                Check(FloodRewardFlight3D.Capture(view.rewardCards).Single().kind==5,"Power-up-only reward flies toward inventory instead of coin balance");
                Check(view.BindRewardCards(new long[]{1,1,1,1,1,1,1})&&view.rewardCards.Count(c=>c.gameObject.activeSelf)==7,"Edited slot count can expand to show every awarded item");
                DG.Tweening.DOTween.CompleteAll();Canvas.ForceUpdateCanvases();
                var canvas=ui.GetComponent<Canvas>();var eventCamera=canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera;
                var inside=new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current){button=UnityEngine.EventSystems.PointerEventData.InputButton.Left,position=RectTransformUtility.WorldToScreenPoint(eventCamera,view.rewardPanel.TransformPoint(view.rewardPanel.rect.center))};
                view.OnPointerClick(inside);Check(view.rewardPopup.activeSelf,"Inside reward panel tap keeps popup open");
                var backdrop=(RectTransform)view.rewardPopup.transform;
                var outside=new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current){button=UnityEngine.EventSystems.PointerEventData.InputButton.Left,position=RectTransformUtility.WorldToScreenPoint(eventCamera,backdrop.TransformPoint(backdrop.rect.min+new Vector2(20,20)))};
                Check(view.rewardPopup.GetComponent<UnityEngine.UI.Image>().raycastTarget&&!RectTransformUtility.RectangleContainsScreenPoint(view.rewardPanel,outside.position,eventCamera),"Reward backdrop accepts taps outside the panel");
                outside.pointerPressRaycast=new UnityEngine.EventSystems.RaycastResult{gameObject=view.rewardPopup,module=canvas.GetComponent<UnityEngine.UI.GraphicRaycaster>()};
                UnityEngine.EventSystems.ExecuteEvents.ExecuteHierarchy(view.rewardPopup,outside,UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
                Check(!view.rewardPopup.activeSelf&&!FloodEconomyService3D.Reward(definition.tiers[0].id).claimed,"Outside dismissal preserves unclaimed reward without chaining another popup");
                card.button.onClick.Invoke();view.closeReward.onClick.Invoke();Check(!view.rewardPopup.activeSelf&&!FloodEconomyService3D.Reward(definition.tiers[0].id).claimed,"Close button still dismisses without claiming");
                screen.OpenReward(definition);view.claim.onClick.Invoke();Check(GameObject.Find("ClaimedRewardFlight")!=null,"Successful popup claim creates collection animation");Check(ownerTargets(ui),"Currency flight targets use main menu balances");Check(FloodEconomyService3D.Reward(definition.tiers[0].id).claimed&&!view.rewardPopup.activeSelf,"Explicit claim grants once without auto chaining");
                var claimedCard=screen.GetComponentsInChildren<FloodAchievementCard>(true).First();claimedCard.Bind(definition,service,screen.OpenReward);Check(claimedCard.rewardState.GetComponent<UnityEngine.UI.Image>().sprite==claimedCard.rewardState.normalSprite&&claimedCard.rewardText.text=="","Claiming clears list highlight immediately");
                if(!cold)
                {
                    var other=claimedCard;other.Bind(second,service,screen.OpenReward);Check(other.rewardState.GetComponent<UnityEngine.UI.Image>().sprite==other.rewardState.selectedSprite,"Other pending tiers remain highlighted");
                    Check(!FloodEconomyService3D.Reward(second.tiers[0].id).claimed,"Other pending reward not silently claimed");
                }
                if(!cold)
                {
                    var multi=service.Engine.Catalog.achievements.Single(d=>d.id=="ff3d.075");
                    service.Engine.Progress(multi,multi.tiers[0]).completed=true;service.Engine.Progress(multi,multi.tiers[1]).completed=true;service.EconomyRewardsChanged();FloodEconomyService3D.ReconcileAchievements(service);
                    screen.OpenReward(multi);Check(view.completedTier.text=="TIER 2 COMPLETED","Popup initially selects the highest completed unclaimed tier");Check(view.rewardPopup.activeSelf&&popup.tiers.All(t=>t.interactable),"Every tier is selectable, including upcoming tiers");
                    popup.tiers[1].onClick.Invoke();Check(view.completedTier.text=="TIER 2 COMPLETED"&&view.rewardCards.Count(c=>c.gameObject.activeSelf)==2,"Selecting a tier updates its frozen reward contents");
                    Check(popup.tierStates[1].GetComponent<UnityEngine.UI.Image>().sprite==popup.tierStates[1].selectedSprite,"Selected tier uses highlighted tile");
                    var walletCoins=FloodEconomyService3D.Coins;var walletDiamonds=FloodEconomyService3D.Diamonds;int ledgerCount=FloodEconomyService3D.Rewards.Count;
                    popup.tiers[2].onClick.Invoke();Check(view.completedTier.text=="TIER 3"&&!view.claim.interactable,"Upcoming tier displays rewards with claiming disabled");
                    Check(view.achievementStars[2].sprite==popup.emptyStar&&popup.tierStates[2].GetComponent<UnityEngine.UI.Image>().sprite==popup.tierStates[2].normalSprite,"Selecting an incomplete tier keeps its star empty and its background incomplete");
                    Check(view.achievementStars[0].sprite==popup.filledStar&&view.achievementStars[1].sprite==popup.filledStar,"Earned stars stay filled while browsing another tier");
                    Check(popup.tierConnectorFill!=null&&Mathf.Approximately(popup.tierConnectorFill.fillAmount,.5f),"Connector reaches the second earned star without filling toward the incomplete third tier");
                    view.claim.onClick.Invoke();Check(FloodEconomyService3D.Reward(multi.tiers[2].id)==null&&FloodEconomyService3D.Rewards.Count==ledgerCount&&FloodEconomyService3D.Coins==walletCoins&&FloodEconomyService3D.Diamonds==walletDiamonds,"Browsing or forcing a claim on an upcoming tier never saves or grants rewards");
                    popup.tiers[0].onClick.Invoke();view.claim.onClick.Invoke();Check(FloodEconomyService3D.Reward(multi.tiers[0].id).claimed,"Previous earned tier remains claimable");
                    screen.OpenReward(multi);popup.tiers[0].onClick.Invoke();Check(view.completedTier.text=="TIER 1 COMPLETED"&&!view.claim.interactable&&view.rewardCards.Any(c=>c.gameObject.activeSelf),"Previously claimed tier can still be viewed");
                    view.claim.onClick.Invoke();Check(FloodEconomyService3D.Coins==walletCoins+15,"Viewing a claimed tier cannot grant its coins twice");
                    popup.tiers[1].onClick.Invoke();Check(view.claim.interactable,"Returning to unclaimed tier restores claim availability");
                    service.Engine.Progress(multi,multi.tiers[2]).completed=true;service.EconomyRewardsChanged();FloodEconomyService3D.ReconcileAchievements(service);popup.tiers[2].onClick.Invoke();
                    Check(view.achievementStars[2].sprite==popup.filledStar&&popup.tierStates[2].GetComponent<UnityEngine.UI.Image>().sprite==popup.tierStates[2].selectedSprite&&Mathf.Approximately(popup.tierConnectorFill.fillAmount,1),"Completing the third tier fills its star, background and connector");
                    if(Environment.GetCommandLineArgs().Contains("-floodScreenshots"))Capture(ui,view);
                    view.closeReward.onClick.Invoke();
                }
                var progressEngine=new AchievementEngine(service.Engine.Catalog,new AchievementSaveData());
                var hard=progressEngine.Catalog.achievements.Single(d=>d.id=="ff3d.009");
                progressEngine.Progress(hard,hard.tiers[0]).completed=true;progressEngine.Progress(hard,hard.tiers[1]).completed=true;
                var current=progressEngine.Progress(hard,hard.tiers[2]);current.hasValue=true;current.value=37;
                Check(Mathf.Approximately(FloodAchievementRewardPopup3D.TierProgressFill(hard,progressEngine),.74f),"37 Hard completions fill 48 percent of the 25-to-50 tier segment");
                current.value=25;Check(Mathf.Approximately(FloodAchievementRewardPopup3D.TierProgressFill(hard,progressEngine),.5f),"Exact second milestone fills half of the connector");
                current.value=50;current.completed=true;Check(Mathf.Approximately(FloodAchievementRewardPopup3D.TierProgressFill(hard,progressEngine),1),"Final completed milestone fills the entire connector");
                var speed=progressEngine.Catalog.achievements.Single(d=>d.id=="ff3d.075");progressEngine.Progress(speed,speed.tiers[0]).completed=true;
                var faster=progressEngine.Progress(speed,speed.tiers[1]);faster.hasValue=true;faster.value=45;
                Check(Mathf.Approximately(FloodAchievementRewardPopup3D.TierProgressFill(speed,progressEngine),.25f),"Lower-is-better time achievements interpolate correctly between tier targets");
                var hidden=service.Engine.Catalog.achievements.FirstOrDefault(d=>FloodAchievementCard.IsHidden(d,service.Engine,service.settings));
                if(hidden!=null){screen.OpenReward(hidden);Check(!view.rewardPopup.activeSelf,"Hidden achievements do not expose rewards");}
                ui.CloseAchievements();Check(!view.rewardPopup.activeSelf,"Home stays clear after closing achievements");
                var indicator=ui.GetComponentInChildren<FloodAchievementNotifications>(true).menuIndicator;
                Check(service.HasAttention()&&indicator.activeSelf,"Pending rewards show the main-menu star");
                var original=FloodPowerUpInventory3D.ReadIsolatedTestProfile(root);
                var fullyClaimed=JsonUtility.FromJson<FloodEconomyData3D>(JsonUtility.ToJson(original.economy));foreach(var r in fullyClaimed.rewards)r.claimed=true;
                var completedProgress=service.Engine.Progress(first,first.tiers[0]);bool wasSeen=completedProgress.seen;completedProgress.seen=false;
                Check(FloodPowerUpInventory3D.SaveIsolatedTestProfile(root,fullyClaimed,original.stock,out _),"Save isolated zero-pending-reward fixture");
                Check(!service.HasAttention()&&!indicator.activeSelf,"Zero claimable rewards hide the star even with unseen completed achievements");
                Check(FloodPowerUpInventory3D.SaveIsolatedTestProfile(root,original.economy,original.stock,out _),"Restore pending reward fixture");completedProgress.seen=wasSeen;
                Check(service.HasAttention()&&indicator.activeSelf,"Economy changes refresh the menu star immediately");
                File.WriteAllText(cold?"/tmp/FloodRewardEntryColdVerification.txt":"/tmp/FloodRewardEntryVerification.txt","PASS: "+checks+" checks; no startup/screen-change/event/claim-chain modal; persistent pending rewards; selected card sprite, reward-first sorting, configurable size and pooled reset; direct claim popup, tier selection, currency flight targets and collection animation; highlight clears only after claim.\n");
                EditorApplication.update-=Tick;flightDeadline=EditorApplication.timeSinceStartup+2;EditorApplication.update+=FinishFlights;
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText(cold?"/tmp/FloodRewardEntryColdVerification.txt":"/tmp/FloodRewardEntryVerification.txt","FAIL: "+e);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
        }
    }
}

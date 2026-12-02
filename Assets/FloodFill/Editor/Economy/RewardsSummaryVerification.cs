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
using UnityEngine.EventSystems;
namespace FloodFill.EditorTools
{
    public static class RewardsSummaryVerification
    {
        static string root;static int stage,checks;static double deadline,finish;
        static string[] ids;static long[] totals;
        static void Check(bool value,string message){checks++;if(!value)throw new Exception(message);}
        public static void BeginBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Isolated project required.");
            root=Path.Combine(ProfilePaths.TestBase,"rewards-summary-"+Guid.NewGuid().ToString("N"));ProfilePaths.SetEditorTestRoot(root);PowerUpInventory.ResetCacheForVerification();LevelProgression.Reload();
            EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");deadline=EditorApplication.timeSinceStartup+90;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
        }
        static void Capture(MobileUI ui)
        {
            if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null)return;
            var canvas=ui.GetComponent<Canvas>();var camera=Camera.main;var mode=canvas.renderMode;var previous=canvas.worldCamera;int mask=camera.cullingMask;
            var target=new RenderTexture(540,1080,24);camera.targetTexture=target;camera.cullingMask|=1<<5;canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
            Canvas.ForceUpdateCanvases();foreach(var fit in ui.GetComponentsInChildren<UIFit>())fit.SendMessage("LateUpdate");Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=target;
            var picture=new Texture2D(540,1080,TextureFormat.RGB24,false);picture.ReadPixels(new Rect(0,0,540,1080),0,0);picture.Apply();File.WriteAllBytes("/tmp/FloodRewardsSummary.png",picture.EncodeToPNG());RenderTexture.active=null;camera.targetTexture=null;camera.cullingMask=mask;canvas.renderMode=mode;canvas.worldCamera=previous;target.Release();UnityEngine.Object.DestroyImmediate(target);UnityEngine.Object.DestroyImmediate(picture);
        }
        static void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Summary verification timed out.");if(!Application.isPlaying)return;
                var ui=UnityEngine.Object.FindAnyObjectByType<MobileUI>();var service=AchievementService.Instance;if(ui==null||!ui.IsBuilt||service==null||!service.Ready)return;
                var view=ui.GetComponentInChildren<EconomyUI>(true);var summary=view.rewardsSummary;var screen=ui.GetComponentInChildren<AchievementScreen>(true);
                if(stage==0)
                {
                    Check(summary!=null,"Summary prefab reference resolves through main canvas");
                    Check(!summary.gameObject.activeSelf,"Summary does not open on startup");
                    var fixture=PowerUpInventory.ReadIsolatedTestProfile(root);fixture.economy.rewards.Clear();
                    int n=0;foreach(string aid in new[]{"ff3d.001","ff3d.007","ff3d.009"})
                    {
                        var d=service.Engine.Catalog.achievements.Single(a=>a.id==aid);var t=d.tiers[0];var r=new PendingReward{id=d.id+"/"+t.id,achievementId=d.id,tierId=t.id,name=d.name,tierNumber=1,tierCount=d.tiers.Count,hidden=n==2,contents=new RewardContents(n==0?15:n==1?30:5,n==0?2:n==1?3:1){powerUps=n==0?new[]{1,0,1,0,0}:n==1?new[]{2,4,0,1,0}:new[]{0,0,0,2,1}}};fixture.economy.rewards.Add(r);n++;
                    }
                    fixture.economy.rewards.Add(new PendingReward{id="claimed",claimed=true,contents=new RewardContents(999,999)});fixture.economy.rewards.Add(new PendingReward{id="ineligible",eligible=false,contents=new RewardContents(999,999)});
                    Check(PowerUpInventory.SaveIsolatedTestProfile(root,fixture.economy,fixture.stock,out _),"Fixture saves in isolated profile");
                    totals=EconomyService.PendingRewardTotals(out ids);Check(totals.SequenceEqual(new long[]{50,6,3,4,1,3,1})&&ids.Length==3,"Rewards of all seven types aggregate; claimed and ineligible entries excluded");
                    ui.OpenPendingEconomyRewards();Check(!summary.gameObject.activeSelf,"Summary is restricted to achievements screen");ui.OpenAchievements();screen.pendingRewardsButton.onClick.Invoke();
                    Check(summary.gameObject.activeSelf&&!view.rewardPopup.activeSelf&&view.IsOpen,"Rewards button opens separate summary");Check(summary.GetComponentInChildren<AchievementRewardPopup>(true)==null,"Summary has no achievement or tier details");
                    for(int kind=0;kind<7;kind++){var card=summary.cards.Single(c=>c.Kind==kind);Check(card.quantity.text=="+"+totals[kind].ToString("N0")&&card.icon.sprite==view.visuals.Icon(kind),"Combined quantity and icon: "+kind);}
                    stage=1;return;
                }
                if(stage==1)
                {
                    DG.Tweening.DOTween.CompleteAll();Canvas.ForceUpdateCanvases();Capture(ui);
                    var canvas=ui.GetComponent<Canvas>();var camera=canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera;
                    var data=new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left,position=RectTransformUtility.WorldToScreenPoint(camera,summary.panel.TransformPoint(summary.panel.rect.center))};
                    view.OnPointerClick(data);Check(summary.gameObject.activeSelf,"Inside tap leaves summary open");var backdrop=(RectTransform)summary.transform;data.position=RectTransformUtility.WorldToScreenPoint(camera,backdrop.TransformPoint(backdrop.rect.min+new Vector2(20,20)));view.OnPointerClick(data);
                    Check(!summary.gameObject.activeSelf&&EconomyService.ClaimableRewards().Length==3,"Outside tap closes without claiming");screen.pendingRewardsButton.onClick.Invoke();summary.close.onClick.Invoke();Check(!summary.gameObject.activeSelf,"Close button works");
                    var full=PowerUpInventory.ReadIsolatedTestProfile(root);full.stock[1]=EconomyService.Config.maximumStock[1];Check(PowerUpInventory.SaveIsolatedTestProfile(root,full.economy,full.stock,out _),"Full inventory fixture");var before=PowerUpInventory.ReadIsolatedTestProfile(root);string json=JsonUtility.ToJson(before.economy);
                    Check(!EconomyService.ClaimAll(ids,out var error)&&error.Contains("capacity"),"Claim All reports capacity failure");var after=PowerUpInventory.ReadIsolatedTestProfile(root);Check(JsonUtility.ToJson(after.economy)==json&&after.stock.SequenceEqual(before.stock),"Failed batch rolls back earlier rewards, balances, stock, and claim flags");
                    after.stock[1]=3;Check(PowerUpInventory.SaveIsolatedTestProfile(root,after.economy,after.stock,out _),"Free inventory fixture");screen.pendingRewardsButton.onClick.Invoke();
                    var stock=(int[])after.stock.Clone();long coins=EconomyService.Coins,diamonds=EconomyService.Diamonds;summary.claimAll.onClick.Invoke();
                    Check(!summary.gameObject.activeSelf&&EconomyService.ClaimableRewards().Length==0,"Claim All closes and claims entire batch");Check(EconomyService.Coins==coins+50&&EconomyService.Diamonds==diamonds+6,"Currencies paid exact aggregate");
                    var paid=PowerUpInventory.ReadIsolatedTestProfile(root);for(int i=0;i<5;i++)Check(paid.stock[i]==stock[i]+totals[i+2],"Stock paid exact aggregate: "+i);
                    Check(!EconomyService.ClaimAll(ids,out _)&&EconomyService.Coins==coins+50,"Repeated batch cannot pay twice");Check(!screen.pendingRewardsButton.interactable&&screen.pendingRewardsButton.GetComponentInChildren<TMPro.TMP_Text>().text=="REWARDS (0)","Rewards count updates after batch");
                    ui.OpenPendingEconomyRewards();Check(summary.empty.gameObject.activeSelf&&!summary.claimAll.interactable,"Empty summary has disabled claim action");ui.CloseAchievements();Check(!summary.gameObject.activeSelf&&!view.IsOpen,"Navigation closes summary");
                    PowerUpInventory.ResetCacheForVerification();Check(EconomyService.Coins==coins+50&&EconomyService.ClaimableRewards().Length==0,"Reload retains committed batch claims");finish=EditorApplication.timeSinceStartup+2;stage=2;return;
                }
                if(EditorApplication.timeSinceStartup<finish)return;
                File.WriteAllText("/tmp/FloodRewardsSummaryVerification.txt","PASS: "+checks+" checks; aggregate totals, separate summary entry, all seven icons, outside/inside taps, close, atomic capacity rollback, exact payout, duplicate protection, empty state, navigation, and persisted claims.\n");EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();EditorApplication.delayCall+=()=>EditorApplication.Exit(0);
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText("/tmp/FloodRewardsSummaryVerification.txt","FAIL: "+e);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
        }
    }
}

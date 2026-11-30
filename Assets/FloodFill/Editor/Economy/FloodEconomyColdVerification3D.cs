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
    public static class FloodEconomyColdVerification3D
    {
        private static string root,frozen,receipt;
        private static long coins,diamonds;
        private static int[] quantities;
        private static int stage,checks;
        private static double deadline,wait;
        private static FloodFillMobileUI3D ui;
        private static FloodEconomyUI3D view;
        private static FloodFillGameManager3D game;
        private static void Check(bool value,string label){checks++;if(!value)throw new Exception(label);}
        public static void CompilePlayersBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Isolated project required.");
            foreach(var target in new[]{BuildTarget.Android,BuildTarget.iOS})
            {
                string output="/tmp/FloodEconomyPlayerScripts/"+target;Directory.CreateDirectory(output);
                var settings=new UnityEditor.Build.Player.ScriptCompilationSettings{group=BuildPipeline.GetBuildTargetGroup(target),target=target,options=UnityEditor.Build.Player.ScriptCompilationOptions.None};
                var result=UnityEditor.Build.Player.PlayerBuildInterface.CompilePlayerScripts(settings,output);
                if(result.assemblies==null||result.assemblies.Count==0)throw new Exception(target+" scripts did not compile.");
                File.AppendAllText("/tmp/FloodEconomyPlayerCompilation.txt","PASS: "+target+" player scripts compiled ("+result.assemblies.Count+" assemblies). No physical device test.\n");
            }
        }
        public static void BeginBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Isolated project required.");
            root=File.ReadAllText("/tmp/FloodEconomyVerificationProfile.txt");FloodProfilePaths3D.SetEditorTestRoot(root);
            var data=FloodPowerUpInventory3D.ReadIsolatedTestProfile(root);coins=data.economy.coins;diamonds=data.economy.diamonds;quantities=(int[])data.stock.Clone();frozen=JsonUtility.ToJson(data.economy);
            var reward=data.economy.rewards.First(r=>r.claimed&&r.eligible&&!r.legacyClaimAmbiguous&&r.contents.powerUps.Where((q,i)=>q>data.stock[i]).Count()==0&&r.contents.coins<=coins&&r.contents.diamonds<=diamonds);
            receipt=reward.id;reward.claimed=false;data.economy.coins-=reward.contents.coins;data.economy.diamonds-=reward.contents.diamonds;for(int i=0;i<5;i++)data.stock[i]-=reward.contents.powerUps[i];
            Check(FloodPowerUpInventory3D.SaveIsolatedTestProfile(root,data.economy,data.stock,out _),"Older inventory backup fixture saved");
            File.Copy(FloodPowerUpInventory3D.StorePath,FloodPowerUpInventory3D.StorePath+".bak",true);File.WriteAllText(FloodPowerUpInventory3D.StorePath,"corrupt interrupted primary");FloodPowerUpInventory3D.ResetCacheForVerification();
            EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
            EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");deadline=EditorApplication.timeSinceStartup+150;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
        }
        private static void Dismiss(){int count=0;while(view.rewardPopup.activeSelf&&count++<300)view.closeReward.onClick.Invoke();Check(count<300,"Pending queue bounded");}
        private static void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Cold verification timeout stage "+stage);
                if(!Application.isPlaying)return;
                ui=UnityEngine.Object.FindAnyObjectByType<FloodFillMobileUI3D>();game=UnityEngine.Object.FindAnyObjectByType<FloodFillGameManager3D>();if(ui==null||!ui.IsBuilt||game==null)return;
                view=ui.GetComponentInChildren<FloodEconomyUI3D>(true);var service=FloodAchievementService.Instance;if(view==null||service==null||!service.Ready)return;
                if(stage==0)
                {
                    Check(FloodEconomyService3D.Coins==coins&&FloodEconomyService3D.Diamonds==diamonds,"Cold process restores committed wallet from backup and claim proof");
                    Check(FloodPowerUpInventory3D.ReadIsolatedTestProfile(root).stock.SequenceEqual(quantities),"Cold process restores exact stock");Check(FloodEconomyService3D.Rewards.Single(r=>r.id==receipt).claimed,"Recovered claim marked claimed");
                    Check(view.rewardCards.Length==7&&view.rewardCards.All(c=>c.icon!=null&&c.quantity!=null)&&view.visuals.powerUps.Length==5&&view.visuals.powerUps.All(s=>s!=null),"All authored reward card and inventory icon references assigned");
                    var previous=JsonUtility.FromJson<FloodEconomyData3D>(frozen);
                    FloodEconomyService3D.Config.randomWeights=new[]{0,0,0,1};FloodEconomyService3D.ReconcileAchievements(service);
                    foreach(var reward in previous.rewards){var now=FloodEconomyService3D.Rewards.Single(r=>r.id==reward.id);Check(JsonUtility.ToJson(now.contents)==JsonUtility.ToJson(reward.contents),"Cold process and changed weights preserve frozen snapshot");}
                    FloodEconomyService3D.ReconcileAchievements(service);Check(FloodEconomyService3D.Coins==coins&&FloodEconomyService3D.Diamonds==diamonds,"Repeated recovery pays once");
                    Dismiss();Capture("MainMenu",432,936);ui.OpenLevelSelection();Dismiss();Capture("Levels",432,936);Capture("LevelsTablet",768,1024);
                    var pending=FloodEconomyService3D.Rewards.FirstOrDefault(r=>!r.claimed&&r.eligible);if(pending!=null){ui.OpenEconomyReward(pending.tierId);Check(view.transform.GetSiblingIndex()==view.transform.parent.childCount-1,"Economy overlay stays above active menu screens");Capture("AchievementReward",432,936);Capture("AchievementRewardTablet",768,1024);view.closeReward.onClick.Invoke();}
                    ui.StartSelectedLevel(0,0,1);stage=1;return;
                }
                if(stage==1&&!game.IsLoading&&game.CanChooseColor&&Time.time>=game.BoardManager.VisualsSettledAt)
                {
                    Check(view.OpenPurchase(0),"Authored replenish opens after cold restart");Capture("Replenishment",432,936);Capture("ReplenishmentTablet",768,1024);view.closePurchase.onClick.Invoke();
                    Check(view.OpenPurchase(4),"Auto Solver placeholder popup opens");Capture("AutoSolver",432,936);view.closePurchase.onClick.Invoke();
                    File.WriteAllText("/tmp/FloodEconomyColdVerification.txt","PASS: "+checks+" cold-process/backup/claim-proof/frozen-config/UI assertions; captures in /tmp/FloodEconomy*.png.\n");stage=2;EditorApplication.ExitPlaymode();wait=EditorApplication.timeSinceStartup+1;return;
                }
                if(stage==2)return;
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText("/tmp/FloodEconomyColdVerification.txt","FAIL: "+e);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
        }
        [InitializeOnLoadMethod] private static void SetupExit(){EditorApplication.playModeStateChanged+=s=>{if(s==PlayModeStateChange.EnteredEditMode&&stage==2){EditorApplication.update-=Tick;EditorApplication.Exit(0);}};}
        private static void Capture(string name,int width,int height)
        {
            if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null)return;
            var canvas=ui.GetComponent<Canvas>();var camera=Camera.main;var mode=canvas.renderMode;var oldCamera=canvas.worldCamera;int mask=camera.cullingMask;
            var rt=new RenderTexture(width,height,24);camera.targetTexture=rt;camera.cullingMask|=1<<5;canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
            Canvas.ForceUpdateCanvases();foreach(var fit in ui.GetComponentsInChildren<FloodFillUIFit3D>(true))if(fit.gameObject.activeInHierarchy)fit.SendMessage("LateUpdate");Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=rt;
            var image=new Texture2D(width,height,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,width,height),0,0);image.Apply();File.WriteAllBytes("/tmp/FloodEconomy"+name+".png",image.EncodeToPNG());
            if(view.IsOpen){var corners=new Vector3[4];(view.rewardPopup.activeSelf?view.rewardPanel:view.replenishmentCard).GetWorldCorners(corners);foreach(var corner in corners){var p=camera.WorldToViewportPoint(corner);Check(p.x>=0&&p.x<=1&&p.y>=0&&p.y<=1,"Popup fits target aspect ratio");}}
            RenderTexture.active=null;camera.targetTexture=null;camera.cullingMask=mask;canvas.renderMode=mode;canvas.worldCamera=oldCamera;rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(image);
        }
    }
}

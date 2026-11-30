using System;
using System.IO;
using System.Linq;
using System.Reflection;
using FloodFill.ThreeD;
using FloodFill.ThreeD.Achievements;
using FloodFill.ThreeD.Economy;
using FloodFill.ThreeD.PowerUps;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace FloodFill.EditorTools
{
    /// <summary>Checks inactive-screen event lifetimes and a real claim after stale callbacks.</summary>
    public static class FloodAchievementScreenLifecycleVerification3D
    {
        private static string root;
        private static double deadline;
        private static int checks,stage;
        private static bool missingReference;
        private const BindingFlags Private=BindingFlags.NonPublic|BindingFlags.Instance;
        private static void Check(bool condition,string message){checks++;if(!condition)throw new Exception(message);}
        public static void BeginBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Run only in an isolated /tmp project.");
            root=Path.Combine(FloodProfilePaths3D.TestBase,"screen-lifecycle-"+Guid.NewGuid().ToString("N"));FloodProfilePaths3D.SetEditorTestRoot(root);
            FloodPowerUpInventory3D.ResetCacheForVerification();FloodLevelProgression3D.Reload();
            EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
            EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");deadline=EditorApplication.timeSinceStartup+100;
            Application.logMessageReceived+=Log;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
        }
        private static void Log(string message,string trace,LogType type)
        {if(message.Contains("MissingReferenceException")&&message.Contains("FloodAchievementScreen"))missingReference=true;}
        private static int Listeners(Type type,object owner,string name,object target)
        {
            var action=type.GetField(name,BindingFlags.NonPublic|(owner==null?BindingFlags.Static:BindingFlags.Instance)).GetValue(owner) as Delegate;
            return action?.GetInvocationList().Count(d=>ReferenceEquals(d.Target,target))??0;
        }
        private static void CheckListeners(FloodAchievementScreen screen,FloodAchievementService service,int expected)
        {
            Check(Listeners(typeof(FloodEconomyService3D),null,"Changed",screen)==expected,"Economy subscription count "+expected);
            Check(Listeners(typeof(FloodAchievementService),service,"Changed",screen)==expected,"Achievement-change subscription count "+expected);
            Check(Listeners(typeof(FloodAchievementService),service,"Unlocked",screen)==expected,"Achievement-unlock subscription count "+expected);
        }
        private static FloodAchievementScreen MakeScreen(Transform parent,FloodFillMobileUI3D ui)
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/FloodFill/Prefabs/UI/Achievements/AchievementScreen.prefab");
            var clone=UnityEngine.Object.Instantiate(prefab,parent);var screen=clone.GetComponent<FloodAchievementScreen>();screen.Initialize(ui);return screen;
        }
        private static void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Screen lifecycle verification timeout.");
                if(!Application.isPlaying)return;
                var ui=UnityEngine.Object.FindAnyObjectByType<FloodFillMobileUI3D>();var service=FloodAchievementService.Instance;
                if(ui==null||!ui.IsBuilt||service==null||!service.Ready)return;
                if(stage==0)
                {
                    var parent=new GameObject("Inactive lifecycle fixture");parent.SetActive(false);
                    var neverOpened=MakeScreen(parent.transform,ui);CheckListeners(neverOpened,service,0);
                    UnityEngine.Object.DestroyImmediate(neverOpened.gameObject);CheckListeners(neverOpened,service,0);
                    var active=MakeScreen(parent.transform,ui);active.gameObject.SetActive(true);parent.SetActive(true);CheckListeners(active,service,1);
                    for(int i=0;i<4;i++){active.gameObject.SetActive(false);CheckListeners(active,service,0);active.gameObject.SetActive(true);active.Initialize(ui);CheckListeners(active,service,1);}
                    active.gameObject.SetActive(false);UnityEngine.Object.DestroyImmediate(active.gameObject);CheckListeners(active,service,0);
                    // Simulate an old callback retained before this fix, including an in-flight event invocation.
                    var oldHandler=(Action)Delegate.CreateDelegate(typeof(Action),neverOpened,typeof(FloodAchievementScreen).GetMethod("OnEconomyChanged",Private));FloodEconomyService3D.Changed+=oldHandler;
                    var oldChanged=(Action<string>)Delegate.CreateDelegate(typeof(Action<string>),neverOpened,typeof(FloodAchievementScreen).GetMethod("OnChanged",Private));service.Changed+=oldChanged;
                    var oldUnlocked=(Action<AchievementUnlock>)Delegate.CreateDelegate(typeof(Action<AchievementUnlock>),neverOpened,typeof(FloodAchievementScreen).GetMethod("OnUnlocked",Private));service.Unlocked+=oldUnlocked;
                    ui.OpenLevelSelection();
                    var fixture=FloodPowerUpInventory3D.ReadIsolatedTestProfile(root);Array.Clear(fixture.stock,0,fixture.stock.Length);
                    fixture.economy.rewards.Add(new FloodPendingReward3D{id="test.lifecycle/claim",achievementId="test.lifecycle",tierId="test.lifecycle.tier",name="Lifecycle reward",description="Isolated fixture",tierNumber=1,tierCount=1,contents=new FloodRewardContents3D(15,2){powerUps=new[]{1,0,0,0,0}}});
                    Check(FloodPowerUpInventory3D.SaveIsolatedTestProfile(root,fixture.economy,fixture.stock,out var error),"Clear test inventory and create pending claim: "+error);CheckListeners(neverOpened,service,0);
                    var view=ui.GetComponentInChildren<FloodEconomyUI3D>(true);Check(view.rewardPopup.activeSelf,"Real pending reward popup opens");
                    long coins=FloodEconomyService3D.Coins,diamonds=FloodEconomyService3D.Diamonds;view.claim.onClick.Invoke();
                    Check(FloodEconomyService3D.Coins==coins+15&&FloodEconomyService3D.Diamonds==diamonds+2,"Claim updates currencies exactly once");
                    Check(FloodPowerUpInventory3D.Quantity(FloodPowerUpKind.ColorSwap)==1,"Claim adds item to cleared inventory");
                    Check(FloodEconomyService3D.Reward("test.lifecycle.tier").claimed&&!view.rewardPopup.activeSelf,"Claim finishes and closes popup");
                    Check(!FloodEconomyService3D.Claim("test.lifecycle/claim",out _),"Claim cannot duplicate");
                    UnityEngine.Object.DestroyImmediate(parent);stage=1;
                    EditorSceneManager.LoadSceneInPlayMode("Assets/FloodFill/Scenes/FloodFill3DDemo.unity",new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));return;
                }
                if(stage==1)
                {
                    var fixture=FloodPowerUpInventory3D.ReadIsolatedTestProfile(root);
                    Check(FloodPowerUpInventory3D.SaveIsolatedTestProfile(root,fixture.economy,fixture.stock,out _),"Wallet event after scene reload succeeds");
                    Check(!missingReference,"No destroyed achievement-screen callback exceptions");
                    File.WriteAllText("/tmp/FloodAchievementScreenLifecycleVerification.txt","PASS: "+checks+" checks; inactive initialization/destruction, repeated enable/disable without duplicates, stale callback cleanup, full claim after clearing stock, duplicate-claim rejection and wallet notification after scene reload.\n");
                    EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();EditorApplication.delayCall+=()=>EditorApplication.Exit(0);
                }
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText("/tmp/FloodAchievementScreenLifecycleVerification.txt","FAIL: "+e);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
        }
    }
}

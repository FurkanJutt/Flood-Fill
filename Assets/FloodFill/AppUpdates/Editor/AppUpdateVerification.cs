using System;
using System.Collections;
using System.IO;
using FloodFill.ThreeD;
using FloodFill.CloudSave;
using FloodFill.ThreeD.PowerUps;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace FloodFill.AppUpdates.Editor
{
    public static class AppUpdateVerification
    {
        sealed class Check:IUpdateCheck {public bool done=true;public string error;public UpdateInfo info;public bool Done=>done;public string Error=>error;public UpdateInfo Info=>info;}
        sealed class Flow:IUpdateFlow {public bool done;public string error;public int status=1;public ulong downloaded,total=100;public bool Done=>done;public string Error=>error;public int Status=>status;public ulong Downloaded=>downloaded;public ulong Total=>total;}
        sealed class Install:IUpdateInstall{public bool done;public string error;public bool Done=>done;public string Error=>error;}
        sealed class Provider:IUpdateProvider
        {
            public bool supported=true;public Check check=new Check();public Flow flow=new Flow();public Install install=new Install();public int checks,starts,installs;
            public bool Supported=>supported;public IUpdateCheck Check(){checks++;return check;}public IUpdateFlow Start(UpdateChoice choice){starts++;return flow;}public IUpdateInstall Install(){installs++;return install;}
        }
        static int assertions;static double clock;
        static void Assert(bool condition,string label){if(!condition)throw new Exception(label);assertions++;}
        static UpdateInfo Info(int priority=0,bool flexible=true,bool immediate=true)=>new UpdateInfo{availability=2,priority=priority,flexible=flexible,immediate=immediate,version=42};
        static AppUpdateSession Session(Provider p,AppUpdateConfiguration c){clock=0;return new AppUpdateSession(p,c,()=>clock);}
        static AppUpdateSession Available(Provider p,AppUpdateConfiguration c,UpdateInfo info){p.check.info=info;var s=Session(p,c);s.Startup();s.Tick();return s;}
        public static void RunPolicy()
        {
            var c=ScriptableObject.CreateInstance<AppUpdateConfiguration>();var p=new Provider();var s=Available(p,c,new UpdateInfo{availability=1});
            Assert(s.State==UpdateState.Current&&!s.PromptPending,"No-update response never prompts");s.Startup();Assert(p.checks==1,"Startup check runs once");
            s=Available(p=new Provider(),c,Info());Assert(s.Choice==UpdateChoice.Flexible&&s.PromptPending,"Regular update uses flexible");Assert(!s.CanPresent(false)&&s.CanPresent(true),"Popup obeys existing safe point gate");
            s.Postpone();Assert(!s.PromptPending&&p.starts==0,"Later never starts native download");s.Foreground();s.Tick();Assert(!s.PromptPending,"Foreground does not re-prompt postponed update");s.Check(true);Assert(s.PromptPending,"Manual check reopens available update");
            s.Proceed(done=>{throw new Exception("Flexible must not install");});Assert(p.starts==1&&s.State==UpdateState.NativeFlow,"Flexible starts one native confirmation flow");s.Proceed(done=>done(true));Assert(p.starts==1,"Duplicate start is ignored");
            p.flow.status=2;p.flow.downloaded=65;s.Tick();Assert(s.State==UpdateState.Downloading&&s.Status.Contains("65%"),"Live progress");p.flow.total=0;s.Tick();Assert(s.Status=="Downloading update...","Unknown size is indeterminate");
            p.flow.done=true;p.flow.status=3;s.Tick();Assert(s.State==UpdateState.Ready&&s.PromptPending,"Download completion queues ready prompt");s.Postpone();Assert(s.State==UpdateState.Ready&&!s.PromptPending&&p.installs==0,"Ready Later preserves download");s.Check(true);Assert(s.PromptPending,"Ready can be opened manually");
            s.Proceed(done=>done(false));Assert(s.State==UpdateState.Failed&&p.installs==0,"Failed local checkpoint blocks install");
            s=Available(p=new Provider(),c,new UpdateInfo{status=3,availability=2});s.Proceed(done=>done(true));Assert(p.installs==1,"Downloaded update saves then installs without downloading again");p.install.done=true;p.install.error="ErrorInstallNotAllowed";s.Tick();Assert(s.State==UpdateState.Failed&&s.Error==p.install.error,"Installation errors retain actual SDK code");
            s.Foreground();s.Tick();Assert(s.State==UpdateState.Ready&&!s.PromptPending,"Failed installation does not automatically re-prompt on focus");s.Check(true);Assert(s.PromptPending,"Failed installation can be retried manually");
            s=Available(p=new Provider(),c,Info(4));Assert(s.Choice==UpdateChoice.Immediate,"Priority4 immediate");bool saved=false;s.Proceed(done=>{saved=true;done(true);});Assert(saved&&p.starts==1,"Immediate flow saves before SDK start");
            s=Available(p=new Provider(),c,Info(5,true,false));Assert(s.Choice==UpdateChoice.Flexible,"Immediate unavailable falls back to flexible");s=Available(p=new Provider(),c,Info(0,false,false));Assert(s.State==UpdateState.Unsupported&&!s.PromptPending,"Unsupported update type");
            c.immediatePriorityThreshold=5;s=Available(new Provider(),c,Info(4));Assert(s.Choice==UpdateChoice.Flexible,"Configurable priority threshold");c.immediatePriorityThreshold=4;
            s=Available(p=new Provider(),c,Info());s.Proceed(done=>done(true));p.flow.done=true;p.flow.error="ErrorUserCanceled";s.Tick();Assert(s.State==UpdateState.Canceled&&!s.PromptPending,"Native cancellation is not a timeout");s.Foreground();s.Tick();Assert(!s.PromptPending,"Cancellation does not re-prompt");
            s=Session(p=new Provider{supported=false},c);s.Startup();Assert(s.State==UpdateState.Unsupported&&p.checks==0,"Unsupported platform never calls SDK");
            p=new Provider();p.check.done=false;s=Session(p,c);s.Startup();s.Check(true);Assert(p.checks==1,"Duplicate checks ignored");clock=16;s.Tick();Assert(s.State==UpdateState.Failed&&s.Busy&&s.Error.Contains("timed out"),"Check timeout releases startup without duplicating native task");s.Check(true);Assert(p.checks==1,"Timed-out native task retains duplicate guard");p.check.done=true;p.check.info=Info();s.Tick();Assert(s.State==UpdateState.Available&&s.PromptPending,"Late success queues at safe transition");
            s=Session(p=new Provider(),c);p.check.error="ErrorApiNotAvailable";s.Startup();s.Tick();Assert(s.State==UpdateState.Failed&&!s.PromptPending&&s.Error==p.check.error,"Offline/SDK failures do not pretend up to date or show automatic modal");
            s=Available(p=new Provider(),c,Info(5));s.Proceed(done=>done(true));p.flow.done=true;p.flow.error="ErrorUserCanceled";s.Tick();p.check.info=new UpdateInfo{availability=3,immediate=true};s.Foreground();s.Tick();Assert(!s.ResumeImmediate&&!s.PromptPending,"Canceled immediate update cannot form a foreground resume loop");
            s=Available(new Provider(),c,new UpdateInfo{availability=3,immediate=true,priority=1});Assert(s.ResumeImmediate,"Immediate interrupted flow recovery");
            s=Available(p=new Provider(),c,new UpdateInfo{availability=2,status=2,downloaded=40,total=100});Assert(s.State==UpdateState.Downloading&&p.starts==0,"Recovered flexible download is monitored without native re-download");
            s=Available(p=new Provider(),c,new UpdateInfo{availability=2,status=3});Assert(s.State==UpdateState.Ready&&p.starts==0,"Recovered download queues installation only");
            bool completed=false,cloudDirty=true;int saves=0;clock=0;
            IEnumerator guard=UpdateSaveGuard.Run(()=>{saves++;return true;},()=>{},()=>true,()=>clock,5,()=>true,ok=>completed=ok);while(guard.MoveNext())clock++;
            Assert(completed&&saves==2&&clock<=6&&cloudDirty,"Cloud timeout is bounded; local state preserved and installation allowed");
            completed=false;saves=0;guard=UpdateSaveGuard.Run(()=>{saves++;return true;},()=>throw new Exception("offline"),()=>false,()=>clock,5,()=>true,ok=>completed=ok);while(guard.MoveNext()){}Assert(completed&&saves==2,"Cloud failure does not block successful local persistence");
            completed=true;saves=0;guard=UpdateSaveGuard.Run(()=>false,()=>saves++,()=>false,()=>clock,5,()=>true,ok=>completed=ok);while(guard.MoveNext()){}Assert(!completed&&saves==0,"Failed local save never requests cloud/install");
            completed=true;guard=UpdateSaveGuard.Run(()=>true,null,()=>false,()=>clock,5,()=>false,ok=>completed=ok);while(guard.MoveNext()){}Assert(!completed,"New modal/conflict prevents installation");
            s=Available(p=new Provider(),c,Info());s.Proceed(done=>done(true));s.SetSuspended(true);clock=200;s.Tick();Assert(s.State==UpdateState.NativeFlow,"Native UI suspension is not cancellation or timeout");s.SetSuspended(false);s.Tick();Assert(s.State==UpdateState.NativeFlow,"Foreground gets a fresh native confirmation window");clock=400;s.Tick();Assert(s.State==UpdateState.Failed&&s.Busy,"Stalled native flow reports failure but prevents duplicate SDK operations");
            Assert(!new GooglePlayUpdateProvider().Supported,"Editor provider cannot call Android SDK");UnityEngine.Object.DestroyImmediate(c);
        }
        static int stage;static double until;static MobileUI ui;
        public static void RunBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Isolated verification project required.");
            EditorUtility.SetDirty(AppUpdateConfiguration.Asset);AssetDatabase.SaveAssets();
            try{RunPolicy();}catch(Exception e){File.WriteAllText("/tmp/AppUpdateVerification.txt","FAIL: "+e);throw;}
            var root=Path.Combine(ProfilePaths.TestBase,"app-update-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);ProfilePaths.SetEditorTestRoot(root);PowerUpInventory.ResetCacheForVerification();LevelProgression.ClearProfileCache();FloodFill.ThreeD.Economy.EconomyService.Ensure();FloodFill.ThreeD.Tutorial.TutorialStartup.Store(new FloodFill.ThreeD.Tutorial.TutorialProfile{completed=true,migrated=true});
            EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;EditorSceneManager.playModeStartScene=null;EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");until=EditorApplication.timeSinceStartup+100;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
        }
        static void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>until)throw new Exception("UI verification timeout");if(!Application.isPlaying)return;EditorApplication.QueuePlayerLoopUpdate();
                if(stage==0){ui=UnityEngine.Object.FindAnyObjectByType<MobileUI>();if(ui==null||!ui.IsBuilt)return;stage=1;return;}
                var view=ui.GetComponentInChildren<AppUpdateUI>(true);Assert(view!=null&&view.availablePopup!=null&&view.readyPopup!=null,"Authored popup references");
                Assert(UnityEngine.Object.FindObjectsByType<GooglePlayUpdateManager>().Length==1,"Single persistent manager");
                Assert(GooglePlayUpdateManager.Instance.Session.State==UpdateState.Unsupported,"Editor startup stays nonblocking and unsupported");
                var settings=ui.GetComponentInChildren<AppUpdateSettings>(true);Assert(settings!=null&&settings.status!=null&&settings.check.onClick.GetPersistentEventCount()==1,"Settings version/status/check binding");
                var dev=ui.GetComponentInChildren<AppUpdateDevelopment>(true);Assert(dev!=null&&dev.GetComponentsInChildren<UnityEngine.UI.Button>(true).Length==6,"Six authored development actions");
                var before=PowerUpInventory.Revision;view.PreviewAvailable();Assert(view.IsOpen&&!ui.CloudSafePoint&&!ui.NotificationsAllowed,"Preview popup coordinates with cloud and notifications");
                view.availablePopup.SetActive(false);view.PreviewReady();Assert(view.readyPopup.activeSelf,"Ready preview uses own panel");view.readyPopup.SetActive(false);
                dev.SimulateDownload();dev.SimulateFailure();Assert(PowerUpInventory.Revision==before,"Simulations do not mutate player inventory");
                Assert(ui.GetComponentsInChildren<AppUpdateUI>(true).Length==1,"Single authored update UI");
                File.WriteAllText("/tmp/AppUpdateVerification.txt","PASS: "+assertions+" policy, save-guard, SDK isolation and Play Mode UI checks.");EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();EditorApplication.delayCall+=()=>EditorApplication.Exit(0);
            }
            catch(Exception error){Debug.LogException(error);File.WriteAllText("/tmp/AppUpdateVerification.txt","FAIL: "+error);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
        }
    }
}

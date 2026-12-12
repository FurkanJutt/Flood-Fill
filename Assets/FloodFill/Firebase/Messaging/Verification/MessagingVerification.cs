#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using FloodFill.ThreeD;
using FloodFill.ThreeD.PowerUps;
using FloodFill.ThreeD.Tutorial;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FloodFill.RemoteServices.Messaging.Verification
{
    public static class MessagingVerification
    {
        sealed class Platform:IMessagingPlatform
        {
            public bool Supported=>true;
            public int subscriptions,maxSubscriptions,starts,registrations,stops;
            public bool failStart,fidOnly,silent;Action<string> tokens,installations;Action<PushNotice> messages;
            void Added(){subscriptions++;maxSubscriptions=Math.Max(maxSubscriptions,subscriptions);}
            public event Action<string> Token{add{tokens+=value;Added();}remove{tokens-=value;subscriptions--;}}
            public event Action<string> Installation{add{installations+=value;Added();}remove{installations-=value;subscriptions--;}}
            public event Action<PushNotice> Received{add{messages+=value;Added();}remove{messages-=value;subscriptions--;}}
            public Task StartAsync(){starts++;return failStart?Task.FromException(new InvalidOperationException("Controlled SDK failure")):Task.CompletedTask;}
            public Task RegisterAsync(){registrations++;if(!silent){if(!fidOnly)tokens?.Invoke("test-registration-secret-token");installations?.Invoke("test-installation-id");}return Task.CompletedTask;}
            public void Stop(){stops++;}
            public void Emit(PushNotice message)=>messages?.Invoke(message);
            public void Rotate(string value)=>tokens?.Invoke(value);
            public Action<string> StaleToken=>tokens;
        }
        sealed class Permission:INotificationPermission
        {
            public NotificationPermissionState value=NotificationPermissionState.NotRequested;
            public int requests,manages,channels;
            public NotificationPermissionState Read(bool asked)=>value==NotificationPermissionState.NotRequested&&asked?NotificationPermissionState.Denied:value;
            public void Request(Action done){requests++;value=NotificationPermissionState.Denied;done();}
            public void Manage(){manages++;}
            public void ConfigureChannel(){channels++;}
        }
        static IEnumerator routine;static int checks;static double deadline;static string logs="";
        static readonly BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
        static void Check(bool value,string reason){checks++;if(!value)throw new Exception(reason);}
        public static void BeginBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new InvalidOperationException("Disposable project required.");
            string root=Path.Combine(ProfilePaths.TestBase,"messaging-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);ProfilePaths.SetEditorTestRoot(root);PowerUpInventory.ResetCacheForVerification();LevelProgression.ClearProfileCache();
            TutorialStartup.Store(new TutorialProfile{completed=true,migrated=true});
            EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;EditorSceneManager.playModeStartScene=null;
            EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");routine=Run();deadline=EditorApplication.timeSinceStartup+120;EditorApplication.update+=Tick;
            Application.logMessageReceived+=Capture;EditorApplication.EnterPlaymode();
        }
        static void Capture(string message,string trace,LogType kind){logs+=message+"\n";}
        static void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Messaging verification timeout");
                if(!Application.isPlaying)return;EditorApplication.QueuePlayerLoopUpdate();if(routine.MoveNext())return;
                File.WriteAllText("/tmp/FloodMessagingVerification.txt","PASS: "+checks+" checks: shared async initialization, offline/failure/retry, one subscription set, registration rotation, main-thread callbacks, permission denial/no repeat, safe-point queue/defer/dedup, persisted text-only notices, authored Settings/dev controls, configuration and diagnostic privacy. Controlled SDK; physical push delivery unverified.");
                Finish(0);
            }
            catch(Exception error){Debug.LogException(error);File.WriteAllText("/tmp/FloodMessagingVerification.txt","FAIL after "+checks+": "+error);Finish(1);}
        }
        static void Finish(int code){Application.logMessageReceived-=Capture;EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();EditorApplication.delayCall+=()=>EditorApplication.Exit(code);}
        static void Show(MobileUI ui,string name)
        {var screen=ui.transform.Find("SafeArea/"+name).gameObject;typeof(MobileUI).GetMethod("Show",Hidden).Invoke(ui,new object[]{screen});DG.Tweening.DOTween.CompleteAll();}
        static IEnumerator Run()
        {
            MobileUI ui;MessagingService service;
            while((ui=UnityEngine.Object.FindAnyObjectByType<MobileUI>())==null||!ui.IsBuilt||!UnityEngine.Object.FindAnyObjectByType<GameManager>().IsReady||(service=MessagingService.Instance)==null)yield return null;
            service.configuration=UnityEngine.Object.Instantiate(service.configuration);var config=service.configuration;
            Check(!new FirebaseMessagingPlatform().Supported,"Editor cannot use production FCM");
            Check(UnityEngine.Object.FindObjectsByType<MessagingService>(FindObjectsSortMode.None).Length==1,"One persistent Messaging singleton");
            var native=new Platform();var permission=new Permission();int dependencyCalls=0;bool connected=false;
            service.ConfigureVerification(native,permission,()=>{dependencyCalls++;return Task.CompletedTask;},()=>connected);
            Show(ui,"GameplayHUD");service.TickVerification();yield return null;
            Check(permission.requests==0&&dependencyCalls==0,"Gameplay and offline status neither prompt nor block on initialization");
            connected=true;native.failStart=true;service.RetryRegistration();yield return null;
            Check(!service.Busy&&service.InitializationStatus.Contains("Unavailable"),"Initialization failure is nonblocking");
            native.failStart=false;service.RetryRegistration();yield return null;service.TickVerification();
            Check(service.InitializationStatus=="Ready"&&service.HasToken&&native.registrations==1,"Retry registers successfully through shared dependencies");
            Check(native.maxSubscriptions==3&&native.subscriptions==3,"Retries never duplicate the three event bindings");
            Check(!service.Diagnostics().Contains("test-registration-secret-token")&&!service.Diagnostics().Contains("test-installation-id"),"Diagnostics mask both identifiers");
            Check(service.MaskedIdentifier.Contains("sha256:"),"Token has a consistent masked diagnostic label");
            var thread=Task.Run(()=>native.Rotate("rotated-secret-token"));while(!thread.IsCompleted)yield return null;service.TickVerification();
            Check(service.MaskedIdentifier==FirebaseAuthenticationDiagnostics.Id("rotated-secret-token"),"Registration changes marshal onto the main thread");
            native.Emit(new PushNotice{id="normal",title="News",body="Plain notification text"});service.TickVerification();yield return null;
            var view=ui.GetComponentInChildren<MessagingNotificationView>(true);
            Check(view!=null&&view.panel!=null&&view.title!=null&&view.body!=null,"Authored notification references are complete");
            Check(service.PendingCount==1&&!view.panel.gameObject.activeSelf,"Foreground message waits while playing");
            native.Emit(new PushNotice{id="normal",title="News",body="Duplicate"});service.TickVerification();Check(service.PendingCount==1,"Duplicate delivery is suppressed");
            service.SendMessage("OnApplicationFocus",false);native.Emit(new PushNotice{id="background",title="OS tray",body="Background delivery"});service.TickVerification();
            Check(service.PendingCount==1,"Background notification delivery is left to Android's tray");service.SendMessage("OnApplicationFocus",true);
            native.Emit(new PushNotice{id="tap",title="Opened",body="Already in OS tray",opened=true});service.TickVerification();Check(service.PendingCount==1,"OS notification tap is not repeated in-app");
            string file=File.ReadAllText(Path.Combine(ProfilePaths.DevicePath,"firebase-messaging-inbox-v1.json"));
            Check(file.Contains("Plain notification text")&&!file.Contains("rotated-secret-token"),"Pending notice persists without device registration credentials");
            config.notificationPermissionRequestEnabled=false;Show(ui,"MainMenu");service.TickVerification();
            Check(permission.requests==0,"Automatic permission requests can be disabled independently");
            config.notificationPermissionRequestEnabled=true;
            TutorialStartup.Store(new TutorialProfile{completed=false,migrated=false});service.TickVerification();
            Check(permission.requests==0&&!ui.MessagingMainMenuSafePoint,"Initial onboarding blocks permission requests");
            TutorialStartup.Store(new TutorialProfile{completed=true,migrated=true});
            Show(ui,"MainMenu");for(int i=0;i<3;i++){service.TickVerification();yield return null;}
            Check(ui.MessagingMainMenuSafePoint&&permission.requests==1&&service.PermissionStatus==NotificationPermissionState.Denied,"Automatic permission prompt only occurs at the post-tutorial Main Menu");
            Check(!view.panel.gameObject.activeSelf,"Denied Android permission suppresses foreground banners");
            for(int i=0;i<3;i++)service.TickVerification();Check(permission.requests==1,"Denial never causes repeated permission dialogs");
            service.RequestPermission();Check(permission.manages==1&&permission.requests==1,"Explicit later enable routes to system management");
            permission.value=NotificationPermissionState.SystemBlocked;service.RefreshPermission();yield return null;Check(!view.panel.gameObject.activeSelf,"System notification block is respected");
            permission.value=NotificationPermissionState.Allowed;service.RefreshPermission();yield return null;yield return null;
            Check(view.panel.gameObject.activeSelf&&view.body.text=="Plain notification text","Queued text appears at a permitted safe point");
            ui.transform.Find("SafeArea/HomeConfirmation").gameObject.SetActive(true);yield return null;
            Check(!view.panel.gameObject.activeSelf&&service.PendingCount==1,"Modal defers an active banner without dropping it");
            ui.transform.Find("SafeArea/HomeConfirmation").gameObject.SetActive(false);yield return null;yield return null;
            typeof(MessagingNotificationView).GetField("elapsed",Hidden).SetValue(view,5f);view.SendMessage("Update");DG.Tweening.DOTween.CompleteAll();
            Check(service.PendingCount==0,"Completed banner is acknowledged and removed");
            var settings=ui.GetComponentInChildren<SettingsPanel>(true);Check(settings.notificationsPage!=null&&settings.notificationsRows.Length==4,"Settings notification page and animation rows are configured");
            Check(settings.generalRows.Any(r=>r.name=="NotificationsButton"),"Settings exposes the Notifications option");
            var dev=ui.GetComponentInChildren<FirebaseDevelopment>(true);Check(dev.transform.Find("CopyMessagingIdentifier")!=null&&dev.transform.Find("RetryMessaging")!=null&&dev.transform.Find("PreviewMessaging")!=null,"All three Messaging development controls are authored");
            var stale=native.StaleToken;config.messagingEnabled=false;service.TickVerification();Check(native.subscriptions==0,"Disabling the module removes event bindings");
            stale("stale-token");service.TickVerification();Check(!service.HasToken,"Late detached callbacks cannot update registration");
            config.messagingEnabled=true;service.RetryRegistration();yield return null;service.TickVerification();Check(native.subscriptions==3&&permission.requests==1,"Re-enable binds once and retains the denied-prompt history");
            config.messagingEnabled=false;service.TickVerification();native.fidOnly=true;config.messagingEnabled=true;service.RetryRegistration();yield return null;service.TickVerification();
            Check(service.HasRegistration&&!service.HasToken&&service.MaskedInstallation==FirebaseAuthenticationDiagnostics.Id("test-installation-id"),"Installed SDK registration succeeds with only a Firebase Installation ID");
            config.foregroundNotificationDisplayEnabled=false;native.Emit(new PushNotice{id="hidden",title="Hidden",body="No foreground banner"});service.TickVerification();Check(service.PendingCount==0,"Foreground display configuration is honored");
            config.foregroundNotificationDisplayEnabled=true;service.PreviewNotification();Check(service.PendingCount==1,"Development preview uses the same queue without rewards");
            Check(!logs.Contains("rotated-secret-token")&&!logs.Contains("test-registration-secret-token")&&!logs.Contains("stale-token"),"Ordinary logs never expose registration identifiers");
            var silent=new Platform{silent=true};service.ConfigureVerification(silent,permission,()=>Task.CompletedTask,()=>true);config.automaticRetries=1;
            for(int i=0;i<5;i++){typeof(MessagingService).GetField("nextAttempt",Hidden).SetValue(service,0d);service.TickVerification();yield return null;}
            Check(silent.registrations==2,"Missing registration identifiers cannot cause an unlimited retry loop");
        }
    }
}
#endif

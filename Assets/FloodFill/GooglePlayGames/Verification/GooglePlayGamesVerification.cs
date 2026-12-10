#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using FloodFill.PlatformServices;
using FloodFill.ThreeD;
using FloodFill.ThreeD.Economy;
using FloodFill.ThreeD.PowerUps;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace FloodFill.EditorTools
{
    public static class GooglePlayGamesVerification
    {
        static IEnumerator routine;
        static double deadline;
        static int checks;
        static readonly BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        sealed class Platform : IGooglePlayGamesAuthentication
        {
            public bool supported=true, services=true, network=true, authenticated, throwInitialize, throwAuthenticate;
            public int initializes, automatic, manual, availability;
            public Action<GooglePlayGamesAuthenticationResult> callback;
            public string id="isolated-fixture-id", name="Isolated Fixture";
            public bool IsSupported=>supported;
            public bool NetworkAvailable=>network;
            public bool IsAuthenticated=>authenticated;
            public string PlayerId=>id;
            public string DisplayName=>name;
            public bool ServicesAvailable(out string diagnostic) { availability++; diagnostic="Fixture services unavailable"; return services; }
            public void Initialize() { initializes++; if(throwInitialize) throw new InvalidOperationException("must-not-be-logged-fixture-secret"); }
            public void Authenticate(bool user,Action<GooglePlayGamesAuthenticationResult> completed)
            { if(user)manual++;else automatic++; callback=completed; if(throwAuthenticate)throw new InvalidOperationException("must-not-be-logged-fixture-secret"); }
            public void Reply(GooglePlayGamesAuthenticationResult result) { authenticated=result==GooglePlayGamesAuthenticationResult.Success; callback(result); }
        }
        static void Check(bool value,string detail)
        { if(!value)throw new Exception(detail); checks++; Debug.Log("[PlayGames Verify] "+detail); }
        public static void BeginBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new InvalidOperationException("Disposable verification project required.");
            PlayerSettings.companyName="FloodFillVerification";PlayerSettings.productName="GooglePlayGamesVerification";
            var root=Path.Combine(ProfilePaths.TestBase,"playgames-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);ProfilePaths.SetEditorTestRoot(root);PowerUpInventory.ResetCacheForVerification();LevelProgression.ClearProfileCache();EconomyService.Ensure();
            FloodFill.ThreeD.Tutorial.TutorialStartup.Store(new FloodFill.ThreeD.Tutorial.TutorialProfile{completed=true,migrated=true});
            EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;EditorSceneManager.playModeStartScene=null;
            EditorSceneManager.OpenScene("Assets/SplashScreen/Scenes/SplashScreen.unity");routine=Run();deadline=EditorApplication.timeSinceStartup+100;
            EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
        }
        static void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Google Play Games verification timeout");
                if(!Application.isPlaying)return;EditorApplication.QueuePlayerLoopUpdate();
                if(routine.MoveNext())return;
                File.WriteAllText("/tmp/GooglePlayGamesVerification.txt","PASS: "+checks+" checks. Editor exclusion, automatic/manual routing, offline/services/errors/cancellation, duplicate protection, unscaled timeout, late/stale callbacks, identity and events, unchanged player files, actual splash-to-game transition and singleton lifetime. Controlled provider; no physical Android login was performed.");
                EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();EditorApplication.delayCall+=()=>EditorApplication.Exit(0);
            }
            catch(Exception exception)
            {Debug.LogException(exception);File.WriteAllText("/tmp/GooglePlayGamesVerification.txt","FAIL after "+checks+": "+exception);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
        }
        static IEnumerator Run()
        {
            GooglePlayGamesManager manager;while((manager=GooglePlayGamesManager.Instance)==null)yield return null;
            yield return null;
            Check(manager.State==GooglePlayGamesAuthenticationState.Unsupported&&!manager.IsAuthenticationInProgress&&!manager.IsAuthenticated,"Editor boot uses unsupported adapter and never signs in");
            Check(manager.gameObject.scene.name=="DontDestroyOnLoad","Authored startup manager persists independently of the splash scene");
            var provider=new Platform();manager.ConfigureVerification(provider);
            int states=0,completions=0;bool completed=false;
            manager.AuthenticationStateChanged+=state=>states++;
            manager.AuthenticationCompleted+=success=>{completions++;completed=success;};
            manager.AuthenticateOnStartup();manager.AuthenticateOnStartup();manager.ManuallyAuthenticate();
            Check(provider.initializes==1&&provider.automatic==1&&provider.manual==0&&manager.IsAuthenticationInProgress,"Startup authenticates once; duplicate automatic and overlapping manual calls are rejected");
            Check(manager.State==GooglePlayGamesAuthenticationState.Authenticating&&manager.PlayerId==string.Empty,"Pending sign-in exposes no player identity");
            var original=manager;
            while(!SceneManager.GetSceneByName("FloodFill3DDemo").isLoaded||Object.FindAnyObjectByType<MobileUI>()==null||!Object.FindAnyObjectByType<MobileUI>().IsBuilt)yield return null;
            Check(GooglePlayGamesManager.Instance==original&&original.IsAuthenticationInProgress,"Actual splash-to-game transition completes while authentication is still pending");
            Check(Object.FindAnyObjectByType<GameManager>().IsReady,"Existing game initializes without waiting for authentication");
            // Prove identity/authentication cannot mutate the existing saved-game file.
            string path=SessionPersistence.SavePath;byte[] before=File.Exists(path)?File.ReadAllBytes(path):null;
            provider.Reply(GooglePlayGamesAuthenticationResult.Success);
            Check(manager.IsAuthenticated&&manager.PlayerId==provider.id&&manager.DisplayName==provider.name,"Successful SDK callback exposes player ID and display name in memory");
            Check(completed&&completions==1&&states==2,"State and authentication completion events are delivered");
            provider.callback(GooglePlayGamesAuthenticationResult.Canceled);
            Check(manager.IsAuthenticated&&completions==1,"Duplicate callback cannot replace a completed authentication");
            manager.ManuallyAuthenticate();Check(provider.manual==0,"Already authenticated player is never prompted again");
            Check(!manager.LastDiagnostic.Contains(provider.id)&&!manager.LastDiagnostic.Contains(provider.name),"Diagnostic messages omit player identity");
            byte[] after=File.Exists(path)?File.ReadAllBytes(path):null;
            Check((before==null&&after==null)||(before!=null&&after!=null&&Convert.ToBase64String(before)==Convert.ToBase64String(after)),"Authentication leaves the existing session file unchanged");
            provider.authenticated=false;manager.SendMessage("OnApplicationFocus",true);
            Check(!manager.IsAuthenticated&&manager.PlayerId==string.Empty&&manager.DisplayName==string.Empty&&provider.manual==0,"Lost platform identity is cleared on focus without prompting");
            var duplicate=Object.Instantiate(Resources.Load<GameObject>("GooglePlayGamesManager"));yield return null;
            Check(duplicate==null&&GooglePlayGamesManager.Instance==manager,"Duplicate manager GameObject is destroyed without replacing the persistent singleton");
            provider=new Platform{network=false};manager.ConfigureVerification(provider);manager.AuthenticateOnStartup();manager.AuthenticateOnStartup();
            Check(manager.State==GooglePlayGamesAuthenticationState.Offline&&provider.initializes==1&&provider.automatic==0,"Offline startup initializes the platform but makes no authentication request");
            provider.network=true;manager.AuthenticateOnStartup();manager.SendMessage("OnApplicationFocus",true);
            Check(provider.automatic==0&&provider.manual==0,"Restored internet or focus never causes automatic retry prompts");
            manager.ManuallyAuthenticate();Check(provider.manual==1&&provider.initializes==1,"Explicit retry after reconnect uses the manual SDK API without reinitialization");
            provider.Reply(GooglePlayGamesAuthenticationResult.Canceled);manager.AuthenticateOnStartup();manager.SendMessage("OnApplicationFocus",true);
            Check(manager.State==GooglePlayGamesAuthenticationState.Canceled&&provider.manual==1&&!manager.IsAuthenticationInProgress,"Cancellation remains settled until another explicit retry");
            manager.ManuallyAuthenticate();provider.Reply(GooglePlayGamesAuthenticationResult.InternalError);
            Check(manager.State==GooglePlayGamesAuthenticationState.Failed&&manager.CanManuallyAuthenticate,"SDK failure leaves gameplay-independent manual retry available");
            provider=new Platform{services=false};manager.ConfigureVerification(provider);manager.AuthenticateOnStartup();
            Check(manager.State==GooglePlayGamesAuthenticationState.Unavailable&&provider.initializes==0&&provider.automatic==0,"Unavailable services are handled before SDK authentication without a resolution popup");
            provider=new Platform{throwInitialize=true};manager.ConfigureVerification(provider);manager.AuthenticateOnStartup();
            Check(manager.State==GooglePlayGamesAuthenticationState.Unavailable&&!manager.LastDiagnostic.Contains("fixture-secret"),"Initialization exceptions are sanitized and do not escape startup");
            provider=new Platform{throwAuthenticate=true};manager.ConfigureVerification(provider);manager.AuthenticateOnStartup();
            Check(manager.State==GooglePlayGamesAuthenticationState.Unavailable&&!manager.IsAuthenticationInProgress&&!manager.LastDiagnostic.Contains("fixture-secret"),"Synchronous authentication exceptions release the request guard safely");
            provider=new Platform();manager.ConfigureVerification(provider);manager.AuthenticateOnStartup();Time.timeScale=0;manager.TimeoutForVerification();
            Check(manager.State==GooglePlayGamesAuthenticationState.TimedOut&&manager.IsAuthenticationInProgress,"Timeout uses realtime and works while game time is paused");
            manager.ManuallyAuthenticate();Check(provider.manual==0,"Timed-out native operation cannot be overlapped by a second prompt");
            provider.Reply(GooglePlayGamesAuthenticationResult.Success);Time.timeScale=1;
            Check(manager.IsAuthenticated&&!manager.IsAuthenticationInProgress,"A genuine late callback can finish the outstanding native operation");
            provider=new Platform{id=""};manager.ConfigureVerification(provider);manager.AuthenticateOnStartup();provider.Reply(GooglePlayGamesAuthenticationResult.Success);
            Check(manager.State==GooglePlayGamesAuthenticationState.Failed&&!manager.IsAuthenticated,"Malformed success without player ID is not reported as authenticated");
            provider=new Platform();manager.ConfigureVerification(provider);manager.AuthenticateOnStartup();var stale=provider.callback;
            manager.ConfigureVerification(new Platform{supported=false});manager.AuthenticateOnStartup();stale(GooglePlayGamesAuthenticationResult.Success);
            Check(manager.State==GooglePlayGamesAuthenticationState.Unsupported&&!manager.IsAuthenticated,"Stale callbacks cannot authenticate a replaced request");
            provider=new Platform();manager.ConfigureVerification(provider);manager.AuthenticateOnStartup();stale=provider.callback;
            Object.Destroy(manager.gameObject);yield return null;stale(GooglePlayGamesAuthenticationResult.Success);
            Check(GooglePlayGamesManager.Instance==null,"Destroyed manager ignores late callbacks and cannot resurrect itself");
        }
    }
}
#endif

using System;
using System.Collections;
using FloodFill.CloudSave;
using FloodFill.PlatformServices;
using FloodFill.ThreeD;
using FloodFill.ThreeD.Achievements;
using FloodFill.ThreeD.PowerUps;
using UnityEngine;
namespace FloodFill.AppUpdates
{
    [DefaultExecutionOrder(-1900),DisallowMultipleComponent]
    public sealed class GooglePlayUpdateManager:MonoBehaviour
    {
        public static GooglePlayUpdateManager Instance{get;private set;}
        [SerializeField] AppUpdateConfiguration configuration;
        public AppUpdateSession Session{get;private set;}
        public AppUpdateConfiguration Configuration=>configuration;
        public bool CriticalOperation=>Session?.State==UpdateState.Preparing||Session?.State==UpdateState.NativeFlow||Session?.State==UpdateState.Installing;
        public bool StartupWindowExpired=>Time.realtimeSinceStartupAsDouble>=startupDeadline;
        double startupDeadline,nextRecovery;string logged;bool suspended;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]static void ResetStatics()=>Instance=null;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]static void Bootstrap()
        {if(Instance==null){var prefab=Resources.Load<GameObject>("GooglePlayUpdateManager");if(prefab!=null)Instantiate(prefab).name="GooglePlayUpdateManager";}}
        void Awake()
        {
            if(Instance!=null&&Instance!=this){Destroy(gameObject);return;}Instance=this;DontDestroyOnLoad(gameObject);
            configuration=configuration!=null?configuration:AppUpdateConfiguration.Asset;
            if(configuration==null){Debug.LogWarning("[AppUpdate] Missing configuration. Gameplay continues.");return;}
            Session=new AppUpdateSession(new GooglePlayUpdateProvider(),configuration,()=>Time.realtimeSinceStartupAsDouble);
            Session.Changed+=Log;startupDeadline=Time.realtimeSinceStartupAsDouble+configuration.startupWaitingLimit;
        }
        void Start()=>Session?.Startup();
        void Update()
        {
            Session?.Tick();
            // Recovered downloads have no live request object. Refresh their official
            // install status at a modest interval; normal downloads use SDK events.
            if(Session?.State==UpdateState.Downloading&&!Session.Busy&&!suspended&&Time.realtimeSinceStartupAsDouble>=nextRecovery){nextRecovery=Time.realtimeSinceStartupAsDouble+15;Session.Foreground();}
        }
        void OnApplicationPause(bool paused){suspended=paused;Session?.SetSuspended(paused);if(!paused)Recover();}
        void OnApplicationFocus(bool focused){Session?.SetSuspended(!focused||suspended);if(focused&&!suspended)Recover();}
        void Recover(){if(Session==null||!configuration.enabledUpdates||Time.realtimeSinceStartupAsDouble<nextRecovery)return;nextRecovery=Time.realtimeSinceStartupAsDouble+2;Session.Foreground();}
        public void CheckForUpdates()=>Session?.Check(true);
        public void Proceed()=>Session?.Proceed(done=>StartCoroutine(SaveBeforeInstall(done)));
        IEnumerator SaveBeforeInstall(Action<bool> done)
        {
            var ui=FindAnyObjectByType<MobileUI>();
            var game=FindAnyObjectByType<GameManager>();var cloud=CloudSaveService.Instance;
            bool first=true;
            Func<bool> checkpoint=()=>
            {
                ui.GetComponentInChildren<SettingsPanel>(true)?.FlushPreferences();
                if(game!=null&&!game.CheckpointForAppUpdate()||!FlushLocal())return false;
                if(first){cloud?.CheckpointForAppUpdate();first=false;Debug.Log("[AppUpdate] Local progress saved.");}
                return true;
            };
            Action requestCloud=cloud!=null&&cloud.Available&&GooglePlayGamesManager.Instance?.IsAuthenticated==true&&!cloud.PendingDecision?(Action)cloud.RequestSynchronization:null;
            yield return UpdateSaveGuard.Run(checkpoint,requestCloud,()=>cloud.Busy||cloud.Metadata?.dirty==true,()=>Time.realtimeSinceStartupAsDouble,configuration.cloudWaitingLimit,()=>ui!=null&&ui.AppUpdateSafePoint,done);
        }
        static bool FlushLocal()
        {
            PowerUpInventory.RecoverPendingSession();var achievements=AchievementService.Instance;achievements?.Flush();PlayerPrefs.Save();
            return PowerUpInventory.CloudCheckpointDurable&&(achievements==null||achievements.CloudCheckpointDurable);
        }
        public string Diagnostics()
        {
            var s=Session;var i=s?.Info;
            return "APPLICATION UPDATES\nSDK: Google Play In-App Updates 1.8.5\nGame: "+Application.version+" · Android code: "+InstalledVersionCode()+
                "\nState: "+s?.State+" · Availability: "+(i?.availability.ToString()??"Unknown")+"\nAvailable code: "+(i?.version.ToString()??"Unknown")+" · Priority: "+(i?.priority.ToString()??"Unknown")+
                "\nStaleness: "+(i?.staleness?.ToString()??"Unavailable")+" days\nFlexible: "+i?.flexible+" · Immediate: "+i?.immediate+" · Selected: "+s?.Choice+
                "\nInstall status: "+(i?.status.ToString()??"Unknown")+" / "+s?.State+"\nDownload: "+s?.Downloaded+" / "+s?.Total+" bytes\nLast check: "+s?.LastCheckUtc+"\nResult: "+s?.Status+"\nSDK error: "+s?.SdkError+"\nException: "+s?.Exception;
        }
        static string InstalledVersionCode()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try{using(var unity=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))using(var activity=unity.GetStatic<AndroidJavaObject>("currentActivity"))using(var pm=activity.Call<AndroidJavaObject>("getPackageManager"))using(var info=pm.Call<AndroidJavaObject>("getPackageInfo",Application.identifier,0))return info.Get<int>("versionCode").ToString();}catch{return "Unavailable";}
#elif UNITY_EDITOR
            return UnityEditor.PlayerSettings.Android.bundleVersionCode.ToString();
#else
            return "Not Android";
#endif
        }
        void Log()
        {
            string significant=Session.State+"/"+Session.Error;if(logged==significant)return;logged=significant;
            if(configuration.diagnosticLogging&&(Application.isEditor||Debug.isDebugBuild))Debug.Log("[AppUpdate] "+Session.Status+" Priority="+Session.Info?.priority+" Type="+Session.Choice);
        }
        void OnDestroy(){if(Instance!=this)return;if(Session!=null)Session.Changed-=Log;StopAllCoroutines();Instance=null;}
    }
}

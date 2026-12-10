using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using FloodFill.ThreeD.Economy;
using FloodFill.ThreeD.PowerUps;
namespace FloodFill.ThreeD.Advertisements
{
    [DefaultExecutionOrder(-2000)]
    public sealed class AdvertisementService:MonoBehaviour
    {
        public static AdvertisementService Instance {get;private set;}
        [SerializeField] AdvertisementConfiguration configuration;
        public AdvertisementConfiguration Configuration=>configuration;
        public event Action Changed;
        public string LastError {get;private set;}
        public bool Initialized {get;private set;}
        public bool FullScreenActive {get;private set;}
        public bool CloudRewardTransactionPending=>FullScreenActive||pendingEarns.Count>0||AdvertisementLedger.Data?.transactions?.Any(t=>!t.closed&&!t.delivered)==true;
        public bool RequestsPermitted=>!stopping&&configuration!=null&&configuration.mode!=AdvertisementMode.Disabled&&Supported&&consent!=null&&consent.CanRequest;
        public bool PrivacyOptionsRequired=>!stopping&&Supported&&consent!=null&&consent.PrivacyRequired;
        public string ConsentStatus=>stopping?"Stopped":Supported?consent?.Status??"Not requested":"Unsupported platform";
        public int InterstitialCount=>schedule.Count;
        public bool InterstitialReady=>slots[5].ad?.Ready==true;
        public int SolverProgress=>AdvertisementLedger.Data?.solverProgress??0;
        public int DailyTotal=>AdvertisementLedger.Data?.total??0;
        public int DailyCount(int kind){var counts=AdvertisementLedger.Data?.completed;return counts!=null&&kind>=0&&kind<counts.Length?counts[kind]:0;}
        public bool DeveloperToolsAvailable {
            get {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                return true;
#else
                return false;
#endif
            }
        }
        public bool DeveloperTestingAllowed=>DeveloperToolsAvailable&&configuration!=null&&configuration.mode!=AdvertisementMode.ProductionAds;
        sealed class Slot {public IAdvertisementHandle ad;public string unit;public bool loading;public int version,failures;public double next,loadedAt,requestedAt;}
        readonly Slot[] slots=Enumerable.Range(0,7).Select(_=>new Slot()).ToArray();
        readonly ConcurrentQueue<Action> callbacks=new ConcurrentQueue<Action>();
        readonly ConcurrentQueue<AdvertisementRewardTicket> earnedCallbacks=new ConcurrentQueue<AdvertisementRewardTicket>();
        readonly object earnedGate=new object();
        volatile bool stopping;
        readonly InterstitialSchedule schedule=new InterstitialSchedule();
        readonly Dictionary<string,AdvertisementRewardTicket> pendingEarns=new Dictionary<string,AdvertisementRewardTicket>();
        IAdvertisementProvider provider;IConsentGateway consent;
        bool quitting,initializing,consentUpdatePending,formPending,background,unfocused,transitionHeld,ledgerBusy,releasePending;
        double lastFullScreenEnd=double.NegativeInfinity;
        int preferred,nativeLoads;double nextLedger,nextStatus,nextConfigurationCheck,nextLoadPump;
        GameManager heldGame;Action continuation;IAdvertisementHandle showing;
        bool audioHeld;MobileUI heldUI;
#if UNITY_EDITOR
        RuntimePlatform? verificationPlatform;
        double verificationTimeOffset;
#endif
        RuntimePlatform Platform {
            get {
#if UNITY_EDITOR
                if(verificationPlatform.HasValue)return verificationPlatform.Value;
#endif
                return Application.platform;
            }
        }
        double Now {
            get {
#if UNITY_EDITOR
                return Time.realtimeSinceStartupAsDouble+verificationTimeOffset;
#else
                return Time.realtimeSinceStartupAsDouble;
#endif
            }
        }
        bool Foreground {
            get {
#if UNITY_EDITOR
                // Selecting the Economy test window removes Game View focus, not application
                // foreground. Local SDK prefabs must remain testable from Editor controls.
                if(AdvertisementConfiguration.IsEditorPlatform(Platform))return !background;
#endif
                return !background&&!unfocused;
            }
        }
        bool SplashVisible=>UnityEngine.SceneManagement.SceneManager.GetSceneByName("SplashScreen").isLoaded;
        string lastConfiguration;
        void Awake()
        {
            if(Instance!=null&&Instance!=this){Destroy(gameObject);return;}
            Instance=this;DontDestroyOnLoad(gameObject);
            configuration=configuration!=null?configuration:AdvertisementConfiguration.Asset;
            provider=new GoogleAdvertisementProvider();
#if UNITY_EDITOR
            EditorAdvertisementSimulation.Quitting=false;consent=new EditorConsentGateway();
#else
            consent=new GoogleConsentGateway();
#endif
        }
        void Start()
        {
            if(Instance!=this)return;
            if(configuration==null){Error("Advertisement configuration is missing.");return;}
            EconomyService.Ensure();AdvertisementLedger.Ensure(DateTime.UtcNow,true);
            PowerUpInventory.Changed+=InventoryChanged;
            BeginConsent();
        }
        void Post(Action action){if(!stopping)callbacks.Enqueue(action);}
        void InventoryChanged(){if(!ledgerBusy)nextLedger=0;Changed?.Invoke();}
        void Error(string error){LastError=error;Log(error);Changed?.Invoke();}
        void Log(string message){if(configuration!=null&&configuration.verboseLogging&&DeveloperTestingAllowed)Debug.Log("[Advertisements] "+message);}
        void BeginConsent()
        {
            if(consentUpdatePending||configuration==null||!Supported)return;
            consentUpdatePending=true;
            try{consent.Update(configuration,configuration.mode==AdvertisementMode.TestAds,error=>Post(()=>{
                consentUpdatePending=false;if(error!=null)Error("Consent: "+error);
                // UMP alone decides whether previous valid consent allows requests after an error.
                if(error==null)formPending=true;
                EvaluateConsent();
            }));}catch(Exception e){consentUpdatePending=false;Error(e.Message);EvaluateConsent();}
        }
        bool Supported=>Platform==RuntimePlatform.Android||Platform==RuntimePlatform.IPhonePlayer||AdvertisementConfiguration.IsEditorPlatform(Platform);
        bool NetworkAvailable {
            get {
#if UNITY_EDITOR
                if(AdvertisementConfiguration.IsEditorPlatform(Platform))return true; // SDK prefabs are local.
#endif
                return Application.internetReachability!=NetworkReachability.NotReachable;
            }
        }
        void EvaluateConsent()
        {
            if(!RequestsPermitted){Invalidate();Changed?.Invoke();return;}
            if(!initializing&&!Initialized)
            {
                initializing=true;
                try{provider.Initialize(()=>Post(()=>{Initialized=true;initializing=false;Log("SDK initialized once; mode "+configuration.mode);Changed?.Invoke();}));}
                catch(Exception e){Error("SDK initialization: "+e.Message);} // Never initialize twice.
            }
            Changed?.Invoke();
        }
        void QueueEarned(AdvertisementRewardTicket ticket){lock(earnedGate){if(!stopping)earnedCallbacks.Enqueue(ticket);}}
        void FlushEarnedCallbacks()
        {while(earnedCallbacks.TryDequeue(out var ticket))CommitEarn(ticket);}
        void Update()
        {
            FlushEarnedCallbacks();
            while(callbacks.TryDequeue(out var action)){try{action();}catch(Exception e){Error("Callback: "+e.Message);}}
            if(stopping||configuration==null)return;
            if(Now>=nextLedger)
            {
                nextLedger=Now+5;ledgerBusy=true;
                try{if(AdvertisementLedger.Ensure(DateTime.UtcNow))AdvertisementLedger.DeliverOwed();
                    foreach(var ticket in pendingEarns.Values.ToArray())CommitEarn(ticket);}
                finally{ledgerBusy=false;}
            }
            if(Now>=nextConfigurationCheck)
            {
                nextConfigurationCheck=Now+1;string fingerprint=JsonUtility.ToJson(configuration);
                if(lastConfiguration!=null&&fingerprint!=lastConfiguration){Invalidate();EvaluateConsent();}
                lastConfiguration=fingerprint;
            }
            if(!Foreground)return;
            if(releasePending)Release();
            if(formPending&&!FullScreenActive&&!consentUpdatePending&&!SplashVisible)
            {
                var ui=FindAnyObjectByType<MobileUI>();
                if(ui!=null&&ui.IsBuilt&&!ui.EconomyGame.IsLoading){formPending=false;PresentConsent(false,ui);}
            }
            if(!FullScreenActive&&continuation!=null)FinishContinuation();
            if(Now>=nextLoadPump&&!FullScreenActive&&!consentUpdatePending&&!formPending&&Initialized&&Supported&&RequestsPermitted&&NetworkAvailable){nextLoadPump=Now+.25;LoadNext();}
            if(Now>=nextStatus){nextStatus=Now+.5;Changed?.Invoke();}
        }
        void LoadNext()
        {
            foreach(var slot in slots)
            {
                if(slot.loading&&Now-slot.requestedAt>configuration.loadTimeoutSeconds){slot.loading=false;slot.version++;Retry(slot,"Ad load timed out");}
                if(slot.ad!=null&&(Now-slot.loadedAt>=configuration.expirationSeconds||!slot.ad.Ready)){slot.ad.Dispose();slot.ad=null;}
            }
            foreach(int index in new[]{5,preferred==5?6:preferred,0,1,2,3,4,6}.Distinct())
            {
                if(nativeLoads>=configuration.maximumConcurrentLoads)break;
                var slot=slots[index];
                if(slot.loading||slot.ad!=null||Now<slot.next||index==5&&!configuration.interstitialEnabled||index!=5&&!configuration.rewardedEnabled)continue;
                if(index!=5&&!AdvertisementLedger.Eligible(configuration,index==6?5:index,DateTime.UtcNow,out _))continue;
                string unit=configuration.Unit(Platform,index==5,index==6?5:index);
                if(string.IsNullOrEmpty(unit))continue;
                slot.unit=unit;slot.loading=true;slot.requestedAt=Now;int version=++slot.version;nativeLoads++;bool completed=false;
                try{provider.Load(unit,index==5,(ad,error)=>Post(()=>{
                    if(completed){ad?.Dispose();return;}completed=true;nativeLoads=Math.Max(0,nativeLoads-1);
                    if(slot.version!=version||!RequestsPermitted){ad?.Dispose();return;}
                    slot.loading=false;
                    if(error!=null||ad==null){ad?.Dispose();Retry(slot,error??"Ad unavailable");}
                    else{slot.ad=ad;slot.loadedAt=Now;slot.failures=0;Log("Loaded slot "+index);Changed?.Invoke();}
                }));}catch(Exception e){if(!completed){completed=true;nativeLoads=Math.Max(0,nativeLoads-1);}slot.loading=false;Retry(slot,e.Message);}
            }
        }
        void Retry(Slot slot,string error)
        {slot.failures=Math.Min(8,slot.failures+1);slot.next=Now+Math.Min(configuration.maximumRetrySeconds,configuration.initialRetrySeconds*Math.Pow(2,slot.failures-1));Error(error);}
        void Invalidate()
        {foreach(var slot in slots){slot.version++;slot.loading=false;slot.ad?.Dispose();slot.ad=null;slot.next=Now+1;}}
        public bool RewardAvailable(int kind,out string label)
        {
            label="Ad Unavailable";if(stopping||configuration==null||kind<0||kind>5)return false;
            if(FullScreenActive||transitionHeld){label="Advertisement In Progress";return false;}
            if(!Foreground||SplashVisible){label="Ad Unavailable";return false;}
            if(!AdvertisementLedger.Eligible(configuration,kind,DateTime.UtcNow,out label))return false;
            if(!NetworkAvailable){label="Offline";return false;}
            if(!Supported||configuration.Unit(Platform,false,kind)==null||!RequestsPermitted||!Initialized||consentUpdatePending||formPending){label="Ad Unavailable";return false;}
            var slot=slots[kind==5?6:kind];bool ready=slot.unit==configuration.Unit(Platform,false,kind)&&slot.ad!=null&&slot.ad.Ready&&Now-slot.loadedAt<configuration.expirationSeconds;
            label=ready?"Watch Ad":slot.loading?"Loading Ad":"Ad Unavailable";return ready;
        }
        public bool ShowRewarded(RewardPlacement placement,MobileUI ui)=>ShowRewarded(placement,ui,false);
        bool ShowRewarded(RewardPlacement placement,MobileUI ui,bool development)
        {
            int kind=(int)placement;if(kind<0||kind>5)return false;preferred=kind;
            if(ui==null||(!development||!DeveloperTestingAllowed)&&!ui.AdvertisementRewardContext(kind)||!RewardAvailable(kind,out var reason)){Changed?.Invoke();return false;}
            if(!(kind==5?ui.EconomyGame.CheckpointForMoreMovesAdvertisement():ui.EconomyGame.CheckpointBeforeAdvertisement())){Error("The level could not be saved. No advertisement was shown.");return false;}
            var ticket=AdvertisementLedger.Begin(configuration,kind,DateTime.UtcNow,kind==5?ui.EconomyGame.EconomyAttempt?.id:null);if(ticket==null){Error("Reward reservation could not be saved.");return false;}
            var slot=slots[kind==5?6:kind];var ad=slot.ad;slot.ad=null;slot.next=Now+1;
            Hold(ui);showing=ad;bool ended=false;
            Action<string> close=error=>Post(()=>{
                if(ended)return;ended=true;AdvertisementLedger.Close(ticket.id);if(error!=null)Error(error);
                ad.Dispose();if(showing==ad)showing=null;Release();Log("Rewarded closed independently of earned callback");
            });
            try{ad.Show(()=>QueueEarned(ticket),close);}catch(Exception e){close(e.Message);}
            return true;
        }
        void CommitEarn(AdvertisementRewardTicket ticket)
        {
            if(AdvertisementLedger.Earn(ticket,DateTime.UtcNow,out bool duplicate))
            {pendingEarns.Remove(ticket.id);Log(duplicate?"Duplicate earned callback ignored":"Reward committed: "+ticket.placement);Changed?.Invoke();}
            else{pendingEarns[ticket.id]=ticket;Error("Earned reward could not be saved; retrying while this process remains active.");}
        }
        void Hold(MobileUI ui)
        {
            FullScreenActive=true;heldUI=ui;heldGame=ui!=null?ui.EconomyGame:null;
            if(heldGame!=null)heldGame.AcquireEconomyPause();if(ui!=null)ui.SetAdvertisementInputBlocked(true);
            var audio=Audio.AudioManager.Instance;if(audio!=null){audio.SetAdvertisementSuspended(true);audioHeld=true;}
            Changed?.Invoke();
        }
        void Release()
        {
            if(!FullScreenActive)return;
            if(!Foreground&&!stopping){releasePending=true;return;}
            releasePending=false;FullScreenActive=false;lastFullScreenEnd=Now;
            if(audioHeld){var audio=Audio.AudioManager.Instance;if(audio!=null)audio.SetAdvertisementSuspended(false);audioHeld=false;}
            if(heldUI!=null)heldUI.SetAdvertisementInputBlocked(false);
            if(heldGame!=null)heldGame.ReleaseEconomyPause(heldUI!=null&&heldUI.PowerUpGameplayVisible);
            heldGame=null;heldUI=null;Changed?.Invoke();
            if(Foreground)FinishContinuation();
        }
        public void ShowPrivacyOptions(MobileUI ui)
        {if(!PrivacyOptionsRequired||FullScreenActive||!Foreground||ui==null)return;PresentConsent(true,ui);}
        void PresentConsent(bool privacy,MobileUI ui)
        {
            Hold(ui);Invalidate();
            try{consent.Form(privacy,error=>Post(()=>{if(error!=null)Error("Privacy form: "+error);Release();EvaluateConsent();}));}
            catch(Exception e){Error(e.Message);Release();EvaluateConsent();}
        }
        public void RecordResult(GameManager game)
        {
            if(game==null||!game.IsResultReady||configuration==null||game.State!=GameManager.GameState.Won&&game.State!=GameManager.GameState.Lost)return;
            bool eligible=game.TutorialState?.context!=Tutorial.TutorialContext.Onboarding&&game.TutorialState?.context!=Tutorial.TutorialContext.Practice&&game.EconomyAttempt?.development!=true&&(!Application.isEditor||configuration.mode==AdvertisementMode.TestAds||testResultsAllowed)&& (configuration.includeCustomLevels||game.NumberedLevel>0);
            schedule.Result(game.EconomyAttempt?.id,eligible);Log("Result opportunity count "+schedule.Count);
        }
        bool testResultsAllowed;
        public bool BeforeResultTransition(MobileUI ui,Action requested)
        {
            if(transitionHeld)return true;
            var game=ui!=null?ui.EconomyGame:null;
            if(configuration==null||game==null||!game.IsResultReady||!schedule.Consume(game.EconomyAttempt?.id,configuration.attemptsPerInterstitial))return false;
            var slot=slots[5];
            if(!configuration.interstitialEnabled||SplashVisible||!ui.AdvertisementResultPresented||Now-lastFullScreenEnd<configuration.minimumFullScreenSpacingSeconds||FullScreenActive||!Foreground||!Initialized||!RequestsPermitted||consentUpdatePending||formPending||ui.AdvertisementRewardPopupOpen||Tutorial.TutorialPolicy.Active||!NetworkAvailable||configuration.Unit(Platform,true)==null||slot.unit!=configuration.Unit(Platform,true)||slot.ad==null||!slot.ad.Ready||Now-slot.loadedAt>=configuration.expirationSeconds)
            {Log("Interstitial opportunity skipped without delaying transition");return false;}
            transitionHeld=true;continuation=()=>{if(ui!=null)requested?.Invoke();};var ad=slot.ad;slot.ad=null;slot.next=Now+1;Hold(ui);showing=ad;bool ended=false;
            Action<string> close=error=>Post(()=>{if(ended)return;ended=true;if(error!=null)Error(error);ad.Dispose();if(showing==ad)showing=null;Release();});
            try{ad.Show(null,close);}catch(Exception e){close(e.Message);}
            return true;
        }
        void FinishContinuation(){var action=continuation;continuation=null;transitionHeld=false;action?.Invoke();}
        void OnApplicationPause(bool paused){background=paused;if(!paused){AdvertisementLedger.Ensure(DateTime.UtcNow);Changed?.Invoke();}}
        void OnApplicationFocus(bool focus){unfocused=!focus;}
        void OnApplicationQuit()
        {
#if UNITY_EDITOR
            EditorAdvertisementSimulation.Quitting=true;
#endif
            lock(earnedGate){quitting=stopping=true;}
            // Persist callbacks that have actually reached the client before Unity stops updating.
            // Never infer an earned reward from an open or interrupted advertisement.
            FlushEarnedCallbacks();
            foreach(var ticket in pendingEarns.Values.ToArray())CommitEarn(ticket);
        }
        void OnDestroy()
        {
            if(Instance!=this)return;lock(earnedGate){stopping=true;}PowerUpInventory.Changed-=InventoryChanged;
            continuation=null;FlushEarnedCallbacks();Invalidate();showing?.Dispose();showing=null;
            if(!quitting)Release();else{FullScreenActive=false;heldGame=null;heldUI=null;}
            Instance=null;
        }
        public string Diagnostics()
        {
            return "Ads: "+configuration?.mode+" · SDK: "+(Initialized?"Initialized":initializing?"Initializing":"Not initialized")+
                "\nConsent: "+ConsentStatus+" · Requests: "+RequestsPermitted+" · Full screen: "+FullScreenActive+
                "\nDaily: "+DailyTotal+" / "+configuration?.combinedDailyLimit+" · Solver progress: "+SolverProgress+" / "+configuration?.solverAdsPerStock+
                "\nInterstitial: "+schedule.Count+" / "+configuration?.attemptsPerInterstitial+" · Ready: "+(slots[5].ad?.Ready==true)+
                "\n"+string.Join(" · ",Enumerable.Range(0,6).Select(i=>((RewardPlacement)i)+" "+DailyCount(i)+" ready="+(slots[i==5?6:i].ad?.Ready==true)))+
                "\nLast error: "+(LastError??"None");
        }
        public void DeveloperShowRewarded(int kind,MobileUI ui)
        {if(DeveloperTestingAllowed&&kind>=0&&kind<6)ShowRewarded((RewardPlacement)kind,ui,true);}
        public void DeveloperTestInterstitial(MobileUI ui)
        {
            if(!DeveloperTestingAllowed||FullScreenActive||!Foreground||SplashVisible||!Initialized||!RequestsPermitted||consentUpdatePending||formPending||configuration.Unit(Platform,true)==null||slots[5].unit!=configuration.Unit(Platform,true)||slots[5].ad?.Ready!=true)return;
            var ad=slots[5].ad;slots[5].ad=null;Hold(ui);showing=ad;bool ended=false;
            Action<string> close=error=>Post(()=>{if(ended)return;ended=true;if(error!=null)Error(error);ad.Dispose();if(showing==ad)showing=null;Release();});
            try{ad.Show(null,close);}catch(Exception e){close(e.Message);}
        }

#if UNITY_EDITOR
        public void EditorSetConsent(bool allowed)
        {
            if(!DeveloperTestingAllowed||FullScreenActive)return;
            EditorAdvertisementSimulation.ConsentAllowed=allowed;Invalidate();BeginConsent();
        }
        public void EditorFailNextLoad()
        {
            if(!DeveloperTestingAllowed||FullScreenActive)return;
            EditorAdvertisementSimulation.NextFailure=EditorAdvertisementSimulation.Failure.Load;DeveloperReload();
        }
        public void EditorFailNextDisplay()
        {
            if(DeveloperTestingAllowed&&!FullScreenActive)EditorAdvertisementSimulation.NextFailure=EditorAdvertisementSimulation.Failure.Display;
        }
        internal void ConfigureVerification(AdvertisementConfiguration config,IAdvertisementProvider fake,IConsentGateway fakeConsent)
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/")||config.mode!=AdvertisementMode.TestAds)throw new InvalidOperationException("Mock providers require a disposable Editor batch project in Test Ads mode.");
            Invalidate();configuration=config;provider=fake;consent=fakeConsent;verificationPlatform=RuntimePlatform.Android;testResultsAllowed=true;
            Initialized=false;initializing=consentUpdatePending=formPending=false;background=unfocused=false;lastConfiguration=null;BeginConsent();
        }
        internal void PumpVerification()=>Update();
        internal void AdvanceVerification(double seconds){if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new InvalidOperationException();verificationTimeOffset+=seconds;Update();}
#endif
        public void DeveloperReload(){if(!DeveloperTestingAllowed)return;Invalidate();if(!RequestsPermitted)BeginConsent();else EvaluateConsent();}
        public void DeveloperResetConsent(){if(!DeveloperTestingAllowed||FullScreenActive)return;Invalidate();consent.Reset();BeginConsent();}
        public void DeveloperResetCounters(bool solverProgress)
        {
            if(!DeveloperTestingAllowed||FullScreenActive)return;
            PowerUpInventory.TransactEconomy(s=>{if(s.advertisements==null)s.advertisements=new AdvertisementData();AdvertisementLedger.Day(s.advertisements,DateTime.UtcNow);if(solverProgress)s.advertisements.solverProgress=0;else{Array.Clear(s.advertisements.completed,0,s.advertisements.completed.Length);s.advertisements.total=0;}return true;},out _);Changed?.Invoke();
        }
        public bool DeveloperResetSolverAdsCooldown()
        {
            if(!DeveloperTestingAllowed||FullScreenActive||!AdvertisementLedger.Ensure(DateTime.UtcNow))return false;
            bool saved=PowerUpInventory.TransactEconomy(store=>{
                var data=store.advertisements;
                // Remove only Solver ads from the shared daily total. Keep earned stock,
                // partial two-ad progress and receipts (including duplicate protection).
                data.total-=data.completed[4];data.completed[4]=0;
                return true;
            },out var error);
            if(!saved){Error(error??"Solver ad cooldown could not be reset.");return false;}
            slots[4].next=Now;Changed?.Invoke();return true;
        }
        public void DeveloperResetInterstitial(){if(DeveloperTestingAllowed)schedule.Reset();}
    }
}

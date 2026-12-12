#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using FloodFill.ThreeD.PowerUps;
using FloodFill.ThreeD.Economy;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
namespace FloodFill.ThreeD.Advertisements
{
    // Editor-only fake provider: never compiled into a player, never requests an ad network.
    public static class AdvertisementVerification
    {
        static int checks;static DateTime day=new DateTime(2030,1,1,12,0,0,DateTimeKind.Utc);
        static AdvertisementConfiguration config;static string root;
        static void Check(bool value,string name){checks++;if(!value)throw new Exception(name);}
        static void Reset()
        {
            root=Path.Combine(ProfilePaths.TestBase,"admob-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
            ProfilePaths.SetEditorTestRoot(root);PowerUpInventory.ResetCacheForVerification();LevelProgression.ClearProfileCache();
            Check(EconomyService.Ensure(),"Existing economy authority initializes isolated profile");
            Check(AdvertisementLedger.Ensure(day,true),"Missing advertisement fields initialize safely");
        }
        static AdvertisementRewardTicket Reward(int kind,DateTime? now=null)
        {
            var ticket=AdvertisementLedger.Begin(config,kind,now??day);Check(ticket!=null,"Eligible ad reserves immutable reward "+kind);
            Check(AdvertisementLedger.Earn(ticket,now??day,out var duplicate)&&!duplicate,"Only earned callback commits "+kind);
            AdvertisementLedger.Close(ticket.id);return ticket;
        }
        static void Rules()
        {
            config=ScriptableObject.CreateInstance<AdvertisementConfiguration>();Check(config.Validate().Count==0,"Default configuration valid");
            Check(config.mode==AdvertisementMode.TestAds&&!config.productionReady,"Test mode and production safeguard defaults");
            Check(config.Unit(RuntimePlatform.Android,false)=="ca-app-pub-3940256099942544/5224354917","Official Android rewarded test unit");
            Check(config.Unit(RuntimePlatform.Android,true)=="ca-app-pub-3940256099942544/1033173712","Official Android interstitial test unit");
            Check(config.Unit(RuntimePlatform.IPhonePlayer,false)=="ca-app-pub-3940256099942544/1712485313","Official iOS rewarded test unit");
            Check(config.Unit(RuntimePlatform.IPhonePlayer,true)=="ca-app-pub-3940256099942544/4411468910","Official iOS interstitial test unit");
            Check(config.Unit(RuntimePlatform.WindowsPlayer,false)==null,"Unsupported platform fails safely");
            config.mode=AdvertisementMode.ProductionAds;Check(config.Unit(RuntimePlatform.Android,false)==null,"Production cannot activate without safeguard");config.productionReady=true;
            Check(config.Unit(RuntimePlatform.Android,false,2)==config.android.productionRewarded[2],"Correct production placement routing");
            Check(config.Unit(RuntimePlatform.IPhonePlayer,false)==null,"Missing iOS production ID never uses Android ID");config.mode=AdvertisementMode.TestAds;config.productionReady=false;
            config.android.testRewarded=config.android.productionRewarded[0];Check(config.Unit(RuntimePlatform.Android,false)==null,"Edited test field cannot request production ad");config.android.testRewarded="ca-app-pub-3940256099942544/5224354917";
            Reset();var balances=(EconomyService.Coins,EconomyService.Diamonds);int[] initial=(int[])PowerUpInventory.EconomyStore.quantities.Clone();
            for(int kind=0;kind<4;kind++)
            {
                var ticket=Reward(kind);Check(PowerUpInventory.Quantity((PowerUpKind)kind)==initial[kind]+1,"Correct regular reward +1, including Undo");
                Check(AdvertisementLedger.Earn(ticket,day,out bool duplicate)&&duplicate&&PowerUpInventory.Quantity((PowerUpKind)kind)==initial[kind]+1,"Duplicate callbacks do not grant again");
            }
            Check((EconomyService.Coins,EconomyService.Diamonds)==balances,"No currency or price mutations from rewards");
            var cancelled=AdvertisementLedger.Begin(config,0,day);int total=AdvertisementLedger.Data.total,stock=PowerUpInventory.Quantity(PowerUpKind.ColorMerge);AdvertisementLedger.Close(cancelled.id);
            Check(AdvertisementLedger.Data.total==total&&PowerUpInventory.Quantity(PowerUpKind.ColorMerge)==stock,"Closed or failed ad has no unearned reward or daily charge");
            Check(AdvertisementLedger.Earn(cancelled,day,out _)&&PowerUpInventory.Quantity(PowerUpKind.ColorMerge)==stock+1,"Close-before-earned callback remains valid");
            int solver=AutoSolverInventory.Count;Reward(4);Check(AdvertisementLedger.Data.solverProgress==1&&AutoSolverInventory.Count==solver,"First Solver ad stores partial progress only");
            PowerUpInventory.ResetCacheForVerification();Check(AdvertisementLedger.Data.solverProgress==1,"Partial Solver progress survives store reload");
            Check(AdvertisementLedger.Ensure(day.AddDays(1))&&AdvertisementLedger.Data.total==0&&AdvertisementLedger.Data.solverProgress==1,"Daily UTC reset keeps partial Solver progress");
            Reward(4,day.AddDays(1));Check(AdvertisementLedger.Data.solverProgress==0&&AutoSolverInventory.Count==solver+1,"Second voluntary Solver ad atomically grants independent stock");
            Check(AdvertisementLedger.Ensure(day.AddDays(-2))&&AdvertisementLedger.Data.completed[4]==1,"Clock rollback cannot reset daily counters");
            Reset();var midnight=AdvertisementLedger.Begin(config,3,day);Check(AdvertisementLedger.Earn(midnight,day.AddDays(1),out _),"Midnight cannot invalidate an already earned reward");
            Check(AdvertisementLedger.Data.completed[3]==1&&AdvertisementLedger.Data.total==1,"Midnight rewards count on processing UTC day");
            Reset();for(int i=0;i<3;i++)Reward(0);Check(!AdvertisementLedger.Eligible(config,0,day,out var state)&&state=="Daily Limit Reached","Regular per-placement limit enforced");
            for(int i=0;i<3;i++){Reward(1);Reward(2);}for(int i=0;i<5;i++)Reward(3);Reward(4);
            Check(AdvertisementLedger.Data.total==15&&!AdvertisementLedger.Eligible(config,4,day,out state)&&state=="Daily Limit Reached","Combined limit 15 overrides remaining placement allowance");
            Reset();Reward(4);Reward(4);Check(!AdvertisementLedger.Eligible(config,4,day,out _),"Independent Solver daily maximum two ads");
            Reset();Check(PowerUpInventory.Add(PowerUpKind.ColorMerge,95),"Capacity fixture");var reserved=AdvertisementLedger.Begin(config,0,day);Check(reserved!=null,"Last inventory slot reserved before playback");
            Check(PowerUpInventory.Add(PowerUpKind.ColorMerge,100)&&PowerUpInventory.Quantity(PowerUpKind.ColorMerge)==98,"Development add cannot consume reserved slot");
            Check(!PowerUpInventory.TransactEconomy(s=>{s.quantities[0]=99;return true;},out _),"Currency/claim transactions cannot consume reserved capacity");
            Check(AdvertisementLedger.Earn(reserved,day,out _)&&PowerUpInventory.Quantity(PowerUpKind.ColorMerge)==99,"Earned reward fills protected slot");
            Check(!AdvertisementLedger.Eligible(config,0,day,out state)&&state=="Inventory Full","Full inventory blocks playback");
            Reset();var late=AdvertisementLedger.Begin(config,0,day);AdvertisementLedger.Close(late.id);PowerUpInventory.Add(PowerUpKind.ColorMerge,99);
            Check(AdvertisementLedger.Earn(late,day,out _)&&AdvertisementLedger.Data.transactions.Single(t=>t.id==late.id).earned&&!AdvertisementLedger.Data.transactions.Single(t=>t.id==late.id).delivered,"Exceptional late callback at full capacity is retained as durable owed reward");
            PowerUpInventory.Add(PowerUpKind.ColorMerge,-1);AdvertisementLedger.DeliverOwed();Check(AdvertisementLedger.Data.transactions.Single(t=>t.id==late.id).delivered&&PowerUpInventory.Quantity(PowerUpKind.ColorMerge)==99,"Owed reward delivers when capacity becomes available");
            Reset();var persistenceTicket=AdvertisementLedger.Begin(config,0,day);int persistedCount=AdvertisementLedger.Data.total,persistedStock=PowerUpInventory.Quantity(PowerUpKind.ColorMerge);
            var powerSettings=Resources.Load<PowerUpSettings>("FloodPowerUps");powerSettings.saveInventory=false;
            Check(!AdvertisementLedger.Earn(persistenceTicket,day,out _)&&AdvertisementLedger.Data.total==persistedCount&&PowerUpInventory.Quantity(PowerUpKind.ColorMerge)==persistedStock,"Failed atomic write changes neither stock nor daily counters");
            powerSettings.saveInventory=true;Check(AdvertisementLedger.Earn(persistenceTicket,day,out _)&&AdvertisementLedger.Data.total==persistedCount+1,"Verified earned transaction retries successfully once persistence recovers");
            Reset();Check(PowerUpInventory.TransactEconomy(s=>{s.advertisements=new AdvertisementData{version=99,transactions=null};return true;},out _),"Unsupported ad-schema fixture preserves existing economy");
            Check(!AdvertisementLedger.Ensure(day)&&PowerUpInventory.Add(PowerUpKind.SmartHint,1),"Unsupported ad save disables ads without breaking normal inventory");
            Check(PowerUpInventory.TransactEconomy(s=>{s.economy.coins++;return true;},out _),"Unsupported ad save cannot block unrelated wallet transactions");
            Reset();var abandoned=AdvertisementLedger.Begin(config,0,day);int before=PowerUpInventory.Quantity(PowerUpKind.ColorMerge);AdvertisementLedger.Ensure(day,true);
            Check(AdvertisementLedger.Data.transactions.All(t=>t.id!=abandoned.id)&&PowerUpInventory.Quantity(PowerUpKind.ColorMerge)==before,"Unverified interrupted ad is not rewarded on fresh launch");
            var schedule=new InterstitialSchedule();
            foreach(string pair in new[]{"WW","WL","LW","LL"})
            {
                schedule=new InterstitialSchedule();schedule.Result(pair+"1",true);Check(schedule.Count==1&&!schedule.Consume(pair+"1",2),pair+" first result no opportunity");schedule.Result(pair+"2",true);Check(schedule.Count==2&&schedule.Consume(pair+"2",2)&&schedule.Count==0,pair+" second result opportunity consumed");
            }
            schedule.Result("same-attempt",true);schedule.Result("same-attempt",true);Check(schedule.Count==1,"Duplicate victory/defeat events count once");
            schedule.Result("tutorial",false);schedule.Result("abandon",false);schedule.Result("restart",false);schedule.Result("development",false);Check(schedule.Count==1,"Ineligible tutorial, abandon, restart and debug results excluded");
            schedule.Result("former-tutorial-ordinary-replay",true);Check(schedule.Consume("former-tutorial-ordinary-replay",2),"Ordinary replay of early numbered level counts");
            schedule.Result("custom",true);var sameService=schedule;Check(sameService.Count==1,"Scene/background changes keep same session scheduler");
            schedule=new InterstitialSchedule();Check(schedule.Count==0,"Fresh application scheduler resets to zero");schedule.Result("fresh1",true);Check(!schedule.Consume("fresh1",2),"After fresh launch one new attempt is not due");schedule.Result("fresh2",true);Check(schedule.Consume("fresh2",2),"After fresh launch two new attempts are due");
            Reset();Tutorial.TutorialStartup.Store(new Tutorial.TutorialProfile{completed=true,migrated=true});
        }
        sealed class FakeConsent:IConsentGateway
        {
            public bool allowed;public int updates,forms;public bool CanRequest=>allowed;public bool PrivacyRequired=>true;public string Status=>"Mock";
            public void Update(AdvertisementConfiguration c,bool d,Action<string> done){updates++;done(null);}
            public void Form(bool p,Action<string> done){forms++;done(null);}
            public void Reset(){allowed=false;}
        }
        sealed class FakeProvider:IAdvertisementProvider
        {
            public int initializes,loads;public bool failLoads,stallLoads;public readonly System.Collections.Generic.List<Action> stalled=new System.Collections.Generic.List<Action>();public string lastUnit;public FakeHandle lastShown;
            public void Initialize(Action done){initializes++;done();}
            public void Load(string unit,bool interstitial,Action<IAdvertisementHandle,string> done){loads++;lastUnit=unit;if(stallLoads){stalled.Add(()=>done(null,"Released stalled request"));return;}if(failLoads)done(null,"Simulated load failure");else done(new FakeHandle(this),null);}
        }
        sealed class FakeHandle:IAdvertisementHandle
        {
            readonly FakeProvider owner;public Action earned;public Action<string> close;public bool ready=true;
            public FakeHandle(FakeProvider p){owner=p;}public bool Ready=>ready;
            public void Show(Action e,Action<string> c){owner.lastShown=this;earned=e;close=c;ready=false;}
            public void Dispose(){ready=false;}
        }
        static FakeProvider provider;static FakeConsent consent;static AdvertisementService service;static MobileUI ui;static GameManager game;static int stage,transitions;static bool coldCase;static double deadline;
        public static void BeginBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Disposable project required.");
            try{Rules();}catch(Exception e){Fail(e);return;}
            EditorApplication.isPaused=false;EditorSceneManager.playModeStartScene=null;EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
            EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");deadline=EditorApplication.timeSinceStartup+180;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
        }
        public static void ColdSessionBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Disposable project required.");
            coldCase=true;root=File.ReadAllText("/tmp/FloodAdvertisementColdRoot.txt");ProfilePaths.SetEditorTestRoot(root);PowerUpInventory.ResetCacheForVerification();LevelProgression.ClearProfileCache();
            EditorApplication.isPaused=false;EditorSceneManager.playModeStartScene=null;EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
            EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");deadline=EditorApplication.timeSinceStartup+120;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
        }
        static void SetResult(bool ready)
        {
            typeof(GameManager).GetProperty("IsResultReady").SetValue(game,ready);
            typeof(GameManager).GetProperty("State").SetValue(game,ready?GameManager.GameState.Won:GameManager.GameState.Playing);
            var results=(GameObject)new SerializedObject(ui).FindProperty("results").objectReferenceValue;results.SetActive(ready);
        }
        static void ApplicationPause(bool paused)=>typeof(AdvertisementService).GetMethod("OnApplicationPause",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(service,new object[]{paused});
        static void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Advertisement scene verification timeout at "+stage);
                if(!Application.isPlaying)return;
                if(stage==0)
                {
                    service=AdvertisementService.Instance;ui=UnityEngine.Object.FindAnyObjectByType<MobileUI>();game=UnityEngine.Object.FindAnyObjectByType<GameManager>();
                    if(service==null||ui==null||!ui.IsBuilt||game==null||!game.IsReady)return;
                    if(coldCase)
                    {
                        Check(service.InterstitialCount==0,"Fresh Unity process resets session interstitial count to zero");
                        Check(service.SolverProgress==1&&service.DailyTotal==3,"Partial Solver progress and daily counts survive a genuinely fresh process");
                        Check(AutoSolverInventory.Count==0,"Cold launch never fabricates Solver stock from a partial ad");
                        File.WriteAllText("/tmp/FloodAdvertisementColdVerification.txt","PASS: "+checks+" checks in a new Unity process. Interstitial session count reset; earned daily counts and partial Solver progress persisted.");
                        EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();EditorApplication.delayCall+=()=>EditorApplication.Exit(0);return;
                    }
                    config=UnityEngine.Object.Instantiate(AdvertisementConfiguration.Asset);provider=new FakeProvider();consent=new FakeConsent();service.ConfigureVerification(config,provider,consent);service.PumpVerification();
                    Check(provider.initializes==0&&provider.loads==0,"UMP denial prevents initialization and requests without blocking UI");
                    consent.allowed=true;service.DeveloperReload();service.PumpVerification();service.PumpVerification();service.PumpVerification();
                    Check(provider.initializes==1&&service.Initialized,"Multiple consent callbacks initialize SDK exactly once: count="+provider.initializes+" "+service.Diagnostics());
                    
                    Check(service.PrivacyOptionsRequired,"Privacy options requirement exposed");
                    service.ShowPrivacyOptions(ui);service.PumpVerification();service.PumpVerification();Check(consent.forms>0&&!service.FullScreenActive,"Privacy form releases full-screen ownership");
                    // This fixture tests ordinary gameplay, not the menu's tutorial-practice routing.
                    game.StartNumberedLevel(0,0,1);ui.EnterTutorialHUD();stage=1;return;
                }
                if(stage==1)
                {
                    if(game.IsLoading||!game.CanInteract||Time.time<game.BoardManager.VisualsSettledAt)return;
                    service.PumpVerification();service.PumpVerification();
                    if(!service.RewardAvailable(0,out _))return;
                    Check(provider.loads>0&&provider.lastUnit.Contains("3940256099942544"),"Fake requests route only through official test units");
                    int before=PowerUpInventory.Quantity(PowerUpKind.ColorMerge),total=service.DailyTotal;
                    service.DeveloperShowRewarded(0,ui);Check(service.FullScreenActive&&!game.CanInteract,"Rewarded playback suspends input with modal pause ownership");
                    var ad=provider.lastShown;service.DeveloperShowRewarded(1,ui);Check(provider.lastShown==ad,"Rapid taps cannot open a second full-screen ad");
                    ad.close(null);service.PumpVerification();Check(PowerUpInventory.Quantity(PowerUpKind.ColorMerge)==before&&service.DailyTotal==total,"Close alone does not reward");
                    ad.earned();ad.earned();service.PumpVerification();Check(PowerUpInventory.Quantity(PowerUpKind.ColorMerge)==before+1&&service.DailyTotal==total+1,"Late duplicate earned callbacks commit exactly once after close");
                    Check(!game.ColorMergeUsed,"Acquisition does not consume/reset a Merge action");
                    service.ShowPrivacyOptions(ui);service.PumpVerification();Check(!service.FullScreenActive,"Consent and ad locks release independently");
                    Check(service.InterstitialCount==0,"Ads/background do not increment result counter");
                    Check(UnityEngine.Object.FindObjectsByType<AdvertisementService>(FindObjectsSortMode.None).Length==1,"One persistent advertisement service");
                    stage=2;return;
                }
                if(stage==2)
                {
                    service.PumpVerification();if(!service.InterstitialReady)return;
                    service.AdvanceVerification(config.minimumFullScreenSpacingSeconds+1);
                    var oldTutorial=game.TutorialState;bool oldDevelopment=game.EconomyAttempt.development;string oldId=game.EconomyAttempt.id;
                    SetResult(true);game.EconomyAttempt.development=false;
                    game.TutorialState=new Tutorial.TutorialState{context=Tutorial.TutorialContext.Onboarding};service.RecordResult(game);
                    game.TutorialState=new Tutorial.TutorialState{context=Tutorial.TutorialContext.Practice};service.RecordResult(game);
                    game.TutorialState=oldTutorial;game.EconomyAttempt.development=true;service.RecordResult(game);
                    Check(service.InterstitialCount==0,"Actual lifecycle excludes onboarding, How to Play and development testing");
                    game.EconomyAttempt.development=false;game.EconomyAttempt.id="service-result-1";service.RecordResult(game);service.RecordResult(game);
                    Check(service.InterstitialCount==1,"Actual lifecycle counts genuine result once");
                    ApplicationPause(true);ApplicationPause(false);Check(service.InterstitialCount==1,"Background/device lock does not reset session count");
                    var activeScene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
                    var temporaryScene=UnityEngine.SceneManagement.SceneManager.CreateScene("AdvertisementCounterTransition");
                    UnityEngine.SceneManagement.SceneManager.SetActiveScene(temporaryScene);
                    Check(AdvertisementService.Instance==service&&service.InterstitialCount==1&&service.gameObject.scene.name=="DontDestroyOnLoad","Actual Unity scene change preserves the persistent service and session counter");
                    UnityEngine.SceneManagement.SceneManager.SetActiveScene(activeScene);UnityEngine.SceneManagement.SceneManager.UnloadSceneAsync(temporaryScene);
                    game.EconomyAttempt.id="service-result-2";service.RecordResult(game);Check(service.InterstitialCount==2,"Second finalized attempt makes interstitial due");
                    Check(service.BeforeResultTransition(ui,()=>transitions++),"Ready due interstitial intercepts requested result transition");
                    Check(service.FullScreenActive&&service.InterstitialCount==0&&transitions==0,"Interstitial waits for close before transition");
                    var ad=provider.lastShown;Check(service.BeforeResultTransition(ui,()=>transitions++),"Rapid repeated result action is held");
                    ApplicationPause(true);ad.close(null);ad.close(null);service.PumpVerification();Check(transitions==0,"No transition or surprise ad while backgrounded");
                    ApplicationPause(false);service.PumpVerification();Check(transitions==1&&!service.FullScreenActive,"Duplicate close callbacks execute requested transition exactly once on foreground");
                    Check(service.DailyTotal==1,"Interstitial never consumes rewarded allowances");
                    game.EconomyAttempt.id="unavailable1";service.RecordResult(game);game.EconomyAttempt.id="unavailable2";service.RecordResult(game);
                    Check(!service.BeforeResultTransition(ui,()=>transitions++)&&service.InterstitialCount==0,"Unavailable interstitial skips immediately and resets opportunity");
                    game.EconomyAttempt.id=oldId;game.EconomyAttempt.development=oldDevelopment;SetResult(false);stage=3;return;
                }
                if(stage==3)
                {
                    service.PumpVerification();if(!service.RewardAvailable(1,out _))return;
                    game.PauseGame();service.DeveloperShowRewarded(1,ui);var failed=provider.lastShown;failed.close("Simulated display failure");service.PumpVerification();
                    Check(game.IsGamePaused&&!service.FullScreenActive,"Failed display preserves pre-existing gameplay pause");game.ResumeGame();
                    Check(service.DailyCount(1)==0,"Failed display does not consume daily allowance");
                    consent.allowed=false;int loads=provider.loads;service.DeveloperReload();service.PumpVerification();service.PumpVerification();
                    Check(!service.RequestsPermitted&&!service.RewardAvailable(0,out _)&&provider.loads==loads,"Revoked UMP eligibility invalidates cached ads and prevents new requests");
                    Check(provider.initializes==1,"SDK initialization remains once after consent reevaluation");
                    consent.allowed=true;provider.failLoads=true;service.DeveloperReload();service.PumpVerification();service.AdvanceVerification(2);service.PumpVerification();
                    int requests=provider.loads;for(int i=0;i<20;i++)service.PumpVerification();
                    Check(provider.loads==requests&&service.DailyTotal==1,"Failed loads use delayed retry and never consume daily allowances");
                    service.AdvanceVerification(6);service.PumpVerification();Check(provider.loads>requests,"Bounded retry resumes after the unscaled cooldown");
                    provider.failLoads=false;provider.stallLoads=true;service.DeveloperReload();service.AdvanceVerification(2);service.PumpVerification();
                    int stalledRequests=provider.loads;for(int i=0;i<10;i++)service.AdvanceVerification(60);
                    Check(provider.loads==stalledRequests&&!service.FullScreenActive,"Hung SDK loads cannot create unbounded concurrent requests or block gameplay");
                    foreach(var release in provider.stalled.ToArray())release();provider.stalled.Clear();service.PumpVerification();provider.stallLoads=false;
                    Reward(4,DateTime.UtcNow);Check(service.SolverProgress==1&&service.DailyTotal==2,"Cold fixture stores a verified partial Solver ad");
                    SetResult(true);game.EconomyAttempt.id="cold-before-exit";game.EconomyAttempt.development=false;service.RecordResult(game);Check(service.InterstitialCount==1,"One finished attempt exists before process shutdown");SetResult(false);
                    provider.failLoads=false;service.DeveloperReload();
                    for(int i=0;i<8&&!service.RewardAvailable(1,out _);i++){service.AdvanceVerification(2);service.PumpVerification();}
                    int shutdownStock=PowerUpInventory.Quantity(PowerUpKind.SmartHint);service.DeveloperShowRewarded(1,ui);
                    Check(service.FullScreenActive,"Shutdown fixture starts a real provider playback context");provider.lastShown.earned();
                    typeof(AdvertisementService).GetMethod("OnApplicationQuit",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(service,null);
                    Check(PowerUpInventory.Quantity(PowerUpKind.SmartHint)==shutdownStock+1&&service.DailyTotal==3,"Quit flushes an actually received SDK earned callback before the next Update");
                    File.WriteAllText("/tmp/FloodAdvertisementColdRoot.txt",root);
                    File.WriteAllText("/tmp/FloodAdvertisementVerification.txt","PASS: "+checks+" checks. Atomic reward routing, Undo +1, independent Solver 2-ad progress, UTC rollover/rollback, duplicate/late callbacks, protected capacity, earned debt, session scheduling, test-ID guards, UMP gating, initialization and authored scene/modal integration. Headless Editor mocks; no device/network ad testing.");
                    EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();EditorApplication.delayCall+=()=>EditorApplication.Exit(0);stage=2;
                }
            }
            catch(Exception e){Fail(e);}
        }
        static void Fail(Exception e){Debug.LogException(e);File.WriteAllText("/tmp/FloodAdvertisementVerification.txt","FAIL after "+checks+" checks, stage "+stage+": "+e);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
    }
}
#endif

#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using FloodFill.ThreeD.Economy;
using FloodFill.ThreeD.PowerUps;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
namespace FloodFill.ThreeD.Advertisements
{
    // Uses the INSTALLED Google SDK clients/prefabs and their actual unscaled countdown.
    // Does not inject FakeProvider or invoke a synthetic earned callback.
    public static class EditorSdkAdvertisementVerification
    {
        static bool solverRewardOnly,solverCooldownOnly,solverMotionOnly,solverCloseOnly;
        static IEnumerator routine;static int checks;static double deadline;static string step;
        static double nextDiagnostic;
        static AdvertisementService service;static MobileUI ui;static GameManager game;
        const string Result="/tmp/FloodEditorSdkAdvertisements.txt";
        static void Check(bool value,string name){checks++;if(!value)throw new Exception(name);Debug.Log("[EditorSDK Verify] "+name);}
        public static void SolverCloseMotionBatch(){solverCloseOnly=true;BeginBatch();}
        public static void SolverMotionBatch(){solverMotionOnly=true;BeginBatch();}
        public static void SolverCooldownBatch(){solverCooldownOnly=true;BeginBatch();}
        public static void SolverRewardBatch(){solverRewardOnly=true;BeginBatch();}
        public static void SolverRewardColdBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Disposable project required.");
            var fixture=File.ReadAllLines("/tmp/FloodSolverRewardColdFixture.txt");ProfilePaths.SetEditorTestRoot(fixture[0]);PowerUpInventory.ResetCacheForVerification();
            if(AutoSolverInventory.Count!=int.Parse(fixture[1]))throw new Exception("Solver stock did not survive quitting without OK.");
            File.WriteAllText("/tmp/FloodSolverRewardColdResult.txt","PASS: fresh Unity process restored Solver stock after the previous process exited with the congratulations popup still open, without pressing OK.");
            EditorApplication.Exit(0);
        }
        public static void BeginBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Disposable project required.");
            File.Delete(Result);string root=Path.Combine(ProfilePaths.TestBase,"editor-sdk-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
            ProfilePaths.SetEditorTestRoot(root);PowerUpInventory.ResetCacheForVerification();LevelProgression.ClearProfileCache();
            EconomyService.Ensure();Tutorial.TutorialStartup.Store(new Tutorial.TutorialProfile{completed=true,migrated=true});
            EditorAdvertisementSimulation.ConsentAllowed=false;EditorAdvertisementSimulation.NextFailure=EditorAdvertisementSimulation.Failure.None;
            EditorApplication.isPaused=false;EditorSceneManager.playModeStartScene=null;
            EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
            EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");
            routine=Run();deadline=EditorApplication.timeSinceStartup+240;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
        }
        static void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Timeout: "+step+" "+service?.Diagnostics());
                if(!Application.isPlaying)return;EditorApplication.QueuePlayerLoopUpdate();
                if(Now>=nextDiagnostic){nextDiagnostic=Now+15;Debug.Log("[EditorSDK Status] "+step+" "+service?.Diagnostics());}
                if(!routine.MoveNext())
                {
                    EditorApplication.update-=Tick;
                    File.WriteAllText(Result,"PASS: "+checks+" actual Google SDK Editor Play Mode checks. Native SDK prefab rewarded countdown, all four regular inventories, independent Solver 2-ad transaction/daily cap, early cancel, display failure, load failure/retry, simulated consent block/allow, production-unit rejection, topmost raycast controls, pause/timeScale, scheduled interstitial and single continuation. Isolated profile; no production/network advertisement requested. Headless automation, not physical-device testing.\n");
                    if(solverCloseOnly)File.WriteAllText("/tmp/FloodSolverCloseMotionVerification.txt","PASS: "+checks+" checks. Both actual prompt dismissal routes visibly shrink before fading, stay active until complete, restore scale/alpha, and preserve stock at timeScale zero.");
                    if(solverMotionOnly)File.WriteAllText("/tmp/FloodSolverMotionVerification.txt","PASS: "+checks+" checks. Real SDK two-ad flow; animated Back/Confirm and return; unscaled prompt open/close; OK creates one Solver icon flight to actual HUD button; stock unchanged; flight cleaned up.");
                    if(solverCooldownOnly)File.WriteAllText("/tmp/FloodSolverCooldownVerification.txt","PASS: "+checks+" checks. Inspector/public MobileUI route and authored dev action reset Solver daily allowance only; preserve other counts, stock, partial progress and receipts; survive cache reload; reject Production mode and reset during an actual SDK ad.");
                    if(solverRewardOnly)File.WriteAllText(Result,"PASS: "+checks+" SDK Solver reward checks: stock saved before ad close, congratulations after second ad only, cache reload without OK, and application exit while congratulations remains open without OK.");
                    EditorApplication.ExitPlaymode();EditorApplication.delayCall+=()=>EditorApplication.Exit(0);
                }
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText(Result,"FAIL after "+checks+" checks at "+step+": "+e);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
        }
        static double Now=>EditorApplication.timeSinceStartup;
        static EditorAdvertisementPresentation View()=>UnityEngine.Object.FindAnyObjectByType<EditorAdvertisementPresentation>();
        static bool Ready(int kind)=>service.RewardAvailable(kind,out _);
        static int Stock(int kind)=>kind==4?AutoSolverInventory.Count:PowerUpInventory.Quantity((PowerUpKind)kind);
        static void Click(Button button)
        {
            Check(button!=null&&button.gameObject.activeInHierarchy&&button.IsInteractable(),"SDK mock control active and interactable: "+button?.name);
            Canvas.ForceUpdateCanvases();var rect=(RectTransform)button.transform;
            var pointer=new PointerEventData(EventSystem.current){position=RectTransformUtility.WorldToScreenPoint(null,rect.TransformPoint(rect.rect.center)),button=PointerEventData.InputButton.Left};
            var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(pointer,hits);
            Check(hits.Count>0&&hits[0].gameObject.transform.IsChildOf(button.transform),"Mock control wins raycast above game UI: "+button.name+" first="+(hits.FirstOrDefault().gameObject?.name??"none"));
            ExecuteEvents.Execute(button.gameObject,pointer,ExecuteEvents.pointerClickHandler);
        }
        static void SeedEarned(int kind)
        {
            var ticket=AdvertisementLedger.Begin(service.Configuration,kind,DateTime.UtcNow);
            Check(ticket!=null&&AdvertisementLedger.Earn(ticket,DateTime.UtcNow,out _),"Earned ledger fixture "+kind);
            AdvertisementLedger.Close(ticket.id);
        }
        static IEnumerator VerifyCooldown()
        {
            step="solver cooldown";
            var authored=ui.GetComponentsInChildren<UIActionBinding>(true).Single(b=>b.action==UIAction.ResetSolverAdsCooldown);
            Check(authored.GetComponent<Button>()!=null&&authored.GetComponentInChildren<TMPro.TMP_Text>(true).text=="RESET SOLVER ADS COOLDOWN","Authored Development Tools button and action present");
            SeedEarned(0);SeedEarned(4);SeedEarned(4);
            int stock=Stock(4),regular=Stock(0),receipts=AdvertisementLedger.Data.transactions.Count;
            Check(service.DailyCount(4)==2&&!AdvertisementLedger.Eligible(service.Configuration,4,DateTime.UtcNow,out _),"Completed Solver allowance is exhausted");
            ui.ExecuteAuthoredAction(UIAction.ResetSolverAdsCooldown,0);
            Check(service.DailyCount(4)==0&&service.DailyTotal==1&&service.DailyCount(0)==1,"Dev action removes only Solver usage from combined count");
            Check(Stock(4)==stock&&Stock(0)==regular&&AdvertisementLedger.Data.transactions.Count==receipts,"Reset preserves all inventory and earned receipts");
            Check(AdvertisementLedger.Eligible(service.Configuration,4,DateTime.UtcNow,out _),"Solver ads eligible again after reset");
            SeedEarned(4);Check(service.SolverProgress==1&&Stock(4)==stock,"Partial Solver fixture");
            ui.ResetSolverAdsCooldown();PowerUpInventory.ResetCacheForVerification();
            Check(service.SolverProgress==1&&service.DailyCount(4)==0&&service.DailyTotal==1&&Stock(4)==stock,"Inspector route preserves partial progress and reset persists on disk");
            SeedEarned(4);int expectedStock=Stock(4);
            service.Configuration.mode=AdvertisementMode.ProductionAds;
            Check(!service.DeveloperResetSolverAdsCooldown()&&service.DailyCount(4)==1&&Stock(4)==expectedStock,"Production mode cannot reset daily allowance");
            service.Configuration.mode=AdvertisementMode.TestAds;
            while(!Ready(4))yield return null;
            service.DeveloperShowRewarded(4,ui);yield return null;yield return null;
            Check(service.FullScreenActive&&!service.DeveloperResetSolverAdsCooldown(),"Reset blocked during actual SDK mock ad");
            Check(service.DailyCount(4)==1&&Stock(4)==expectedStock,"Blocked reset leaves allowance and stock untouched");
            Click(View().CloseButton);while(service.FullScreenActive)yield return null;
        }
        static IEnumerator VerifyCloseMotion()
        {
            while(service.FullScreenActive)yield return null;
            var fields=new SerializedObject(ui);int stock=Stock(4);
            foreach(var field in new[]{"solverAdvertisementConfirmation","solverAdvertisementReward"})
            {
                var prompt=(GameObject)fields.FindProperty(field).objectReferenceValue;
                typeof(MobileUI).GetMethod("Show",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(ui,new object[]{prompt});
                var motion=prompt.GetComponent<SolverAdvertisementPromptMotion>();
                Time.timeScale=0;double settle=Now+.32;while(Now<settle)yield return null;
                var rest=motion.card.localScale;double closed=Now;
                if(field=="solverAdvertisementConfirmation")ui.CancelSolverAdvertisement();else ui.AcknowledgeSolverAdvertisement();
                Check(prompt.activeSelf&&motion.IsClosing,"Close waits for inward animation: "+field);
                while(Now<closed+motion.closeDuration*.6)yield return null;
                Check(prompt.activeSelf&&motion.card.localScale.x<rest.x*.8f,"Card visibly shrinks before deactivation: "+field);
                Check(prompt.GetComponent<CanvasGroup>().alpha>.9f,"Card remains visible during inward shrink: "+field);
                while(prompt.activeSelf)yield return null;
                Check(motion.card.localScale==rest&&prompt.GetComponent<CanvasGroup>().alpha==1,"Dismissal restores prefab scale and alpha: "+field);
                Check(Stock(4)==stock,"Animation does not mutate stock: "+field);
            }
            double finish=Now+1.2;while(Now<finish)yield return null;Time.timeScale=1;
        }
        static IEnumerator Run()
        {
            step="startup";
            while((service=AdvertisementService.Instance)==null||(ui=UnityEngine.Object.FindAnyObjectByType<MobileUI>())==null||!ui.IsBuilt||(game=UnityEngine.Object.FindAnyObjectByType<GameManager>())==null||!game.IsReady)yield return null;
            Check(!service.Initialized&&!service.RequestsPermitted,"Editor simulated denial blocks SDK initialization");
            Check(service.ConsentStatus.Contains("EDITOR SIMULATION"),"Explicit isolated Editor consent status");
            if(solverCloseOnly){var closing=VerifyCloseMotion();while(closing.MoveNext())yield return closing.Current;yield break;}
            while(service.FullScreenActive)yield return null;service.EditorSetConsent(true);
            while(!Ready(4))yield return null;
            Check(service.Initialized&&service.RequestsPermitted,"Real installed SDK initializes and preloads on Editor platform");
            typeof(AdvertisementService).GetMethod("OnApplicationFocus",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(service,new object[]{false});
            Check(Ready(4),"Selecting an Editor test window does not block local mocks through Game View focus");
            typeof(AdvertisementService).GetMethod("OnApplicationFocus",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(service,new object[]{true});
            var config=service.Configuration;
            foreach(var platform in new[]{RuntimePlatform.OSXEditor,RuntimePlatform.WindowsEditor,RuntimePlatform.LinuxEditor})
            {
                Check(AdvertisementConfiguration.OfficialTestUnit(config.Unit(platform,false),false),"Editor rewarded uses only official test units "+platform);
                Check(AdvertisementConfiguration.OfficialTestUnit(config.Unit(platform,true),true),"Editor interstitial uses only official test units "+platform);
            }
            config.mode=AdvertisementMode.ProductionAds;config.productionReady=true;
            Check(config.Unit(Application.platform,false)==null&&config.Unit(Application.platform,true)==null&&!service.RequestsPermitted,"Editor production mode blocked even when Production Ready");
            bool rejected=false;new GoogleAdvertisementProvider().Load(config.android.productionRewarded[0],false,(ad,error)=>rejected=ad==null&&error!=null);
            Check(rejected,"Provider additionally rejects direct production unit injection");config.mode=AdvertisementMode.TestAds;config.productionReady=false;
            if(solverCooldownOnly){var reset=VerifyCooldown();while(reset.MoveNext())yield return reset.Current;yield break;}
            // Real Main Menu route for independent Solver, twice through actual SDK reward countdown.
            for(int i=0;i<2;i++)
            {
                step="solver "+i;service.AdvanceVerification(31);while(!Ready(4))yield return null;
                int stock=Stock(4),total=service.DailyTotal;ui.WatchSolverAdvertisement();
                var bindings=new SerializedObject(ui);
                var prompt=(GameObject)bindings.FindProperty("solverAdvertisementConfirmation").objectReferenceValue;
                var progress=(Image)bindings.FindProperty("solverAdvertisementProgress").objectReferenceValue;
                var secondProgress=(Image)bindings.FindProperty("solverAdvertisementSecondProgress").objectReferenceValue;
                Check(prompt.activeInHierarchy&&!service.FullScreenActive&&View()==null,"Solver button opens confirmation without starting an ad");
                Check(Mathf.Approximately(progress.fillAmount,i>=1?1:0)&&secondProgress.fillAmount==0,"Prompt restores persisted watched-ad progress");
                if(solverMotionOnly)
                {
                    var motion=prompt.GetComponent<SolverAdvertisementPromptMotion>();Check(motion!=null&&motion.card.localScale.x<1,"Popup begins with pop-in scale");
                    Time.timeScale=0;ui.CancelSolverAdvertisement();ui.CancelSolverAdvertisement();
                    Check(motion.IsClosing&&prompt.activeSelf,"Back starts reverse animation and guards repeated taps");
                    while(prompt.activeSelf)yield return null;
                    Check(motion.card.localScale==Vector3.one,"Close restores authored card scale even at timeScale zero");Time.timeScale=1;
                }
                ui.CancelSolverAdvertisement();while(prompt.activeSelf)yield return null;Check(!prompt.activeSelf&&Stock(4)==stock&&service.DailyTotal==total,"Back closes prompt without ad or transaction");
                ui.WatchSolverAdvertisement();ui.ConfirmSolverAdvertisement();while(!service.FullScreenActive)yield return null;
                Check(service.FullScreenActive&&View()!=null,"Main Menu Solver opens SDK mock prefab");
                double opened=Now;while(View()!=null&&!View().RewardEarned)yield return null;
                Check(View()!=null&&Now-opened>=4.5,"Actual SDK countdown earns reward after playback");
                yield return null;service.PumpVerification();
                Check(service.DailyTotal==total+1&&Stock(4)==stock+(i==1?1:0),"Solver uses shared ledger and independent two-ad stock transaction");
                Check(progress.fillAmount==1&&Mathf.Approximately(secondProgress.fillAmount,i==1?1:0),"Prompt tracks earned progress including full bar when Solver received");
                var congratulations=(GameObject)bindings.FindProperty("solverAdvertisementReward").objectReferenceValue;
                Check(!congratulations.activeSelf,"Congratulations stays hidden until the native ad closes");
                Click(View().CloseButton);while(service.FullScreenActive)yield return null;
                Check(congratulations.activeSelf==(i==1),"Congratulations appears only after the second completed ad closes");
                if(i==1)
                {
                    PowerUpInventory.ResetCacheForVerification();Check(Stock(4)==stock+1&&congratulations.activeSelf,"Stock reloads from disk before OK is pressed");
                    if(solverMotionOnly)
                    {
                        var motion=congratulations.GetComponent<SolverAdvertisementPromptMotion>();double settle=Now+.3;
                        while(Now<settle)yield return null;
                        Check(motion.card.localScale==Vector3.one,"Congratulations pop-in finishes at authored scale");
                        Time.timeScale=0;double launched=Now;
                        ui.AcknowledgeSolverAdvertisement();ui.AcknowledgeSolverAdvertisement();
                        var flights=UnityEngine.Object.FindObjectsByType<Canvas>().Where(c=>c.name=="ClaimedRewardFlight").ToArray();
                        Check(flights.Length==1&&motion.IsClosing,"Repeated OK creates one reward flight and one closing animation");
                        var flight=flights[0];var flightRect=(RectTransform)flight.transform;
                        var target=ui.GetComponentsInChildren<UIActionBinding>(true).Single(b=>b.action==UIAction.PromptAutoSolver).GetComponent<RectTransform>();
                        var targetCanvas=target.GetComponentInParent<Canvas>().rootCanvas;
                        var screen=RectTransformUtility.WorldToScreenPoint(targetCanvas.renderMode==RenderMode.ScreenSpaceOverlay?null:targetCanvas.worldCamera,target.position);
                        RectTransformUtility.ScreenPointToLocalPointInRectangle(flightRect,screen,null,out var expected);
                        var icon=flight.transform.Find("Reward6").GetComponent<RectTransform>();
                        while(congratulations.activeSelf)yield return null;
                        Check(Stock(4)==stock+1,"Closing reward popup and flight do not change saved stock");
                        while(Now<launched+.95)yield return null;
                        Check(icon!=null&&Vector2.Distance(icon.anchoredPosition,expected)<35,"Reward icon flies to inactive gameplay Solver button position");
                        while(Now<launched+1.25)yield return null;
                        Check(flight==null,"Reward flight cleans itself up with timeScale zero");Time.timeScale=1;
                        yield break;
                    }
                    if(solverRewardOnly)
                    {
                        File.WriteAllLines("/tmp/FloodSolverRewardColdFixture.txt",new[]{ProfilePaths.EditorTestRoot,Stock(4).ToString()});
                        yield break;
                    }
                    ui.ExecuteAuthoredAction(UIAction.AcknowledgeSolverAdvertisement,0);while(congratulations.activeSelf)yield return null;
                    Check(!congratulations.activeSelf&&Stock(4)==stock+1,"OK only dismisses saved Solver reward");
                }
                else {ui.CancelSolverAdvertisement();while(prompt.activeSelf)yield return null;}
            }
            Check(!Ready(4)&&service.DailyCount(4)==2&&service.SolverProgress==0,"Solver daily cap and progress enforced by existing ledger");
            ui.StartSelectedLevel(0,0,1);while(game.IsLoading||!game.CanInteract)yield return null;
            var economy=UnityEngine.Object.FindAnyObjectByType<EconomyUI>();
            for(int kind=0;kind<4;kind++)
            {
                step="regular "+kind;service.AdvanceVerification(31);while(!Ready(kind))yield return null;
                int stock=Stock(kind),total=service.DailyTotal;
                ui.OpenEconomyReplenishment(kind);double wait=Now+.5;while(Now<wait)yield return null;
                Check(economy.watchAd.IsInteractable()&&ui.AdvertisementRewardContext(kind),"Real replenishment placement ready "+kind);
                // The actual authored Watch Ad button uses the normal production transaction route.
                economy.watchAd.onClick.Invoke();Check(service.FullScreenActive&&View()!=null,"Regular placement opens actual SDK prefab "+kind);
                
                while(View()!=null&&!View().RewardEarned)yield return null;
                yield return null;service.PumpVerification();
                Check(Stock(kind)==stock+1&&service.DailyTotal==total+1&&service.DailyCount(kind)==1,"Actual SDK-earned callback atomically grants correct powerup "+kind);
                Click(View().CloseButton);while(service.FullScreenActive)yield return null;
                economy.closePurchase.onClick.Invoke();wait=Now+.5;while(Now<wait)yield return null;
            }
            step="early cancel";service.AdvanceVerification(31);while(!Ready(0))yield return null;
            int oldStock=Stock(0),oldTotal=service.DailyTotal;Time.timeScale=.35f;
            service.DeveloperShowRewarded(0,ui);yield return null;yield return null;
            Check(Mathf.Approximately(Time.timeScale,.35f),"SDK Show does not overwrite game timeScale");
            Check(!View().RewardEarned,"Early cancel occurs before SDK reward");Click(View().CloseButton);
            while(service.FullScreenActive)yield return null;
            Check(Mathf.Approximately(Time.timeScale,.35f),"SDK close preserves previous timeScale");Time.timeScale=1;
            Check(Stock(0)==oldStock&&service.DailyTotal==oldTotal,"Cancellation grants nothing and consumes no daily allowance");
            step="mock failure control";service.AdvanceVerification(31);while(!Ready(0))yield return null;
            service.DeveloperShowRewarded(0,ui);yield return null;yield return null;Click(View().FailureButton);
            while(service.FullScreenActive)yield return null;
            Check(Stock(0)==oldStock&&service.DailyTotal==oldTotal&&service.LastError.Contains("display failure"),"Mid-ad failure releases UI with no unearned rewards");
            step="pre-display failure";service.AdvanceVerification(31);while(!Ready(0))yield return null;
            service.EditorFailNextDisplay();service.DeveloperShowRewarded(0,ui);while(service.FullScreenActive)yield return null;
            Check(View()==null&&Stock(0)==oldStock&&service.DailyTotal==oldTotal,"Display failure before prefab opens is recoverable");
            step="load failure";service.EditorFailNextLoad();while(service.LastError==null||!service.LastError.Contains("load failure"))yield return null;
            Check(!service.FullScreenActive&&Stock(0)==oldStock&&service.DailyTotal==oldTotal,"SDK load failure does not grant or lock the game");
            service.AdvanceVerification(10);while(!service.InterstitialReady||!Ready(0))yield return null;
            Check(service.InterstitialReady&&Ready(0),"Existing retry pipeline recovers failed SDK mock load");
            step="consent revoke";service.EditorSetConsent(false);yield return null;service.PumpVerification();
            Check(!service.RequestsPermitted&&!Ready(0)&&!service.InterstitialReady,"Editor consent blocking invalidates cached advertisements");
            service.EditorSetConsent(true);while(!service.InterstitialReady)yield return null;
            step="scheduled interstitial";service.AdvanceVerification(31);service.DeveloperResetInterstitial();
            typeof(GameManager).GetProperty("IsResultReady").SetValue(game,true);typeof(GameManager).GetProperty("State").SetValue(game,GameManager.GameState.Won);
            ((GameObject)new SerializedObject(ui).FindProperty("results").objectReferenceValue).SetActive(true);
            game.EconomyAttempt.development=false;game.EconomyAttempt.id="editor-sdk-result-1";service.RecordResult(game);service.RecordResult(game);
            Check(service.InterstitialCount==1,"Ordinary Editor result counts exactly once without batch-provider override");
            game.EconomyAttempt.id="editor-sdk-result-2";service.RecordResult(game);Check(service.InterstitialCount==2,"Second ordinary result reaches existing schedule");
            int transitions=0;Check(service.BeforeResultTransition(ui,()=>transitions++),"Normal scheduled interstitial uses SDK mock");
            Check(View()!=null&&transitions==0&&service.FullScreenActive,"Scheduled transition waits for actual SDK close");
            Check(service.BeforeResultTransition(ui,()=>transitions++),"Repeated transition remains held");yield return null;Click(View().CloseButton);
            while(service.FullScreenActive)yield return null;
            Check(transitions==1&&service.InterstitialCount==0&&service.DailyTotal==oldTotal,"Interstitial closure continues exactly once without rewarded charge");
            // End Play Mode while a genuine SDK mock is still displayed to exercise teardown.
            step="interstitial failure";service.AdvanceVerification(31);while(!service.InterstitialReady)yield return null;
            service.DeveloperTestInterstitial(ui);yield return null;Click(View().FailureButton);while(service.FullScreenActive)yield return null;
            Check(service.LastError.Contains("display failure")&&service.DailyTotal==oldTotal,"SDK interstitial display failure releases input without reward changes");
            step="open mock teardown";service.AdvanceVerification(31);while(!Ready(0))yield return null;
            service.DeveloperShowRewarded(0,ui);yield return null;
            Check(View()!=null,"Exit test leaves a real SDK prefab/countdown open for teardown");
        }
    }
}
#endif

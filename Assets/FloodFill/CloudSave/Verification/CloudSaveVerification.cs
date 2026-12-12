#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using FloodFill.CloudSave;
using FloodFill.PlatformServices;
using FloodFill.ThreeD;
using FloodFill.ThreeD.Economy;
using FloodFill.ThreeD.PowerUps;
using FloodFill.ThreeD.Achievements;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;
namespace FloodFill.EditorTools
{
    public static class CloudSaveVerification
    {
        static byte[] startupSeed;
        static int unexpectedErrors;
        static void LogReceived(string message,string trace,LogType type){if(type==LogType.Error||type==LogType.Exception)unexpectedErrors++;}
        static void WatchErrors(){unexpectedErrors=0;Application.logMessageReceived-=LogReceived;Application.logMessageReceived+=LogReceived;}
        static readonly Stack<IEnumerator> work=new Stack<IEnumerator>();static double deadline;static int checks;static readonly List<string> measurements=new List<string>();
        static readonly System.Reflection.BindingFlags Hidden=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
        static void Check(bool value,string message){if(!value)throw new Exception(message);checks++;Debug.Log("[Cloud Verify] "+message);}
        static void Reject(Action action,string message){bool rejected=false;try{action();}catch(Exception){rejected=true;}Check(rejected,message);}
        sealed class Auth:IGooglePlayGamesAuthentication
        {
            public string id="cloud-fixture-account-a";public bool authenticated;
            public bool IsSupported=>true;public bool NetworkAvailable=>true;public bool IsAuthenticated=>authenticated;public string PlayerId=>id;public string DisplayName=>"Isolated Cloud Tester";
            public bool ServicesAvailable(out string diagnostic){diagnostic="Fixture";return true;}public void Initialize(){}
            public void Authenticate(bool manual,Action<GooglePlayGamesAuthenticationResult> done){authenticated=true;done(GooglePlayGamesAuthenticationResult.Success);}
        }
        sealed class Provider:ICloudSaveProvider,ICloudMetadataInspector
        {
            public readonly Dictionary<string,byte[]> data=new Dictionary<string,byte[]>();public bool Supported=>true;public int reads,writes,inspections;public bool sdkMetadata;public long nativeMilliseconds;public DateTime sdkDate;public string nativeDescription="",sdkDescription="";public bool duplicateRead;public string inspectionError;public bool delayCommit,delayRead;public readonly List<Action> pendingReads=new List<Action>();public int resolutions;public readonly Dictionary<string,byte[]> conflicts=new Dictionary<string,byte[]>();public Action releaseCommit;public string nextError;public Auth auth;
            public void Cancel(){}
            public void Inspect(string slot,Action<CloudMetadataResult> done)
            {inspections++;done(new CloudMetadataResult{error=inspectionError,exists=data.ContainsKey(auth.id),freshness=inspectionError==null?"Fresh":"Unconfirmed"});}
            public void Read(string slot,string choice,Action<CloudReadResult> done)
            {
                reads++;if(nextError!=null){var error=nextError;nextError=null;done(new CloudReadResult{error=error});return;}
                string owner=auth.id;
                Action respond=()=>
                {
                    data.TryGetValue(owner,out var bytes);conflicts.TryGetValue(owner,out var other);
                    if(other!=null)
                    {
                        var expected=(choice??"").Split('|');string a=GooglePlaySavedGamesProvider.ByteHash(bytes),b=GooglePlaySavedGamesProvider.ByteHash(other);
                        if(expected.Length==3&&(expected[1]==a&&expected[2]==b||expected[1]==b&&expected[2]==a)&&(expected[0]==a||expected[0]==b))
                        {bytes=expected[0]==a?bytes:other;data[owner]=bytes;conflicts.Remove(owner);resolutions++;other=null;}
                    }
                    var result=new CloudReadResult{exists=bytes!=null,data=bytes,conflictData=other,handle=bytes==null?null:GooglePlaySavedGamesProvider.ByteHash(bytes)};
                    if(sdkMetadata&&bytes!=null&&other==null)result=GooglePlaySavedGamesProvider.OpenedContents(true,bytes,result.handle,GooglePlaySavedGamesProvider.MetadataMatches(nativeMilliseconds,nativeDescription,sdkDate,sdkDescription),sdkDescription);
                    done(result);if(duplicateRead)done(result);
                };
                if(delayRead)pendingReads.Add(respond);else respond();
            }
            public void Commit(string slot,object handle,byte[] bytes,string id,Action<string> done)
            {
                string owner=auth.id;Action commit=()=>{writes++;data[owner]=(byte[])bytes.Clone();done(null);};
                if(delayCommit){delayCommit=false;releaseCommit=commit;}else commit();
            }
        }
        public static void BeginBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new InvalidOperationException("Disposable project required.");
            WatchErrors();PlayerSettings.companyName="FloodFillVerification";PlayerSettings.productName="CloudSaveVerification";
            var root=Path.Combine(ProfilePaths.TestBase,"cloud-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);ProfilePaths.SetEditorTestRoot(root);PowerUpInventory.ResetCacheForVerification();LevelProgression.ClearProfileCache();EconomyService.Ensure();
            ThreeD.Tutorial.TutorialStartup.Store(new ThreeD.Tutorial.TutorialProfile{completed=true,migrated=true});
            EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;EditorSceneManager.playModeStartScene=null;
            EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");work.Clear();work.Push(Run());deadline=EditorApplication.timeSinceStartup+180;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
        }
        public static void BeginRestoreStartupBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new InvalidOperationException("Disposable project required.");
            WatchErrors();PlayerSettings.companyName="FloodFillVerification";PlayerSettings.productName="CloudSaveStartupVerification";
            var root=Path.Combine(ProfilePaths.TestBase,"cloud-server-fixture-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);ProfilePaths.SetEditorTestRoot(root);PowerUpInventory.ResetCacheForVerification();LevelProgression.ClearProfileCache();EconomyService.Ensure();
            ThreeD.Tutorial.TutorialStartup.Store(new ThreeD.Tutorial.TutorialProfile{completed=true,migrated=false});
            PowerUpInventory.TransactEconomy(store=>
            {
                store.economy.coins=777;
                var reward=new PendingReward{id="isolated-restored-reward",achievementId="isolated-legacy",tierId="isolated-legacy-tier",name="Isolated preserved reward",eligible=true,contents=new RewardContents{coins=41,diamonds=2}};
                reward.contents.powerUps[0]=1;store.economy.rewards.Add(reward);return true;
            },out _);
            var metadata=new CloudSyncMetadata{ownerId="cloud-fixture-account-a",saveId=Guid.NewGuid().ToString("N"),installationId="isolated-other-device",createdUtc=DateTime.UtcNow.ToString("O")};
            startupSeed=Encode(CloudSnapshotCodec.Capture(metadata,metadata.ownerId,Application.version));
            var fresh=Path.Combine(ProfilePaths.TestBase,"cloud-reinstall-fixture-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(fresh);ProfilePaths.SetEditorTestRoot(fresh);PowerUpInventory.ResetCacheForVerification();LevelProgression.ClearProfileCache();
            EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;EditorSceneManager.playModeStartScene=null;
            EditorSceneManager.OpenScene("Assets/SplashScreen/Scenes/SplashScreen.unity");work.Clear();work.Push(RunStartupRestore());deadline=EditorApplication.timeSinceStartup+150;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
        }
        static IEnumerator RunStartupRestore()
        {
            CloudSaveService service;GooglePlayGamesManager auth;
            while((service=CloudSaveService.Instance)==null||service.Metadata==null||(auth=GooglePlayGamesManager.Instance)==null)yield return null;
            var identity=new Auth();var provider=new Provider{auth=identity};provider.data[identity.id]=startupSeed;
            auth.ConfigureVerification(identity);service.ConfigureVerification(provider,identity.id);auth.AuthenticateOnStartup();service.RequestSynchronization();
            MobileUI ui=null;CloudSaveUI view=null;
            while(!service.Metadata.restorePending||(ui=Object.FindAnyObjectByType<MobileUI>())==null||!ui.IsBuilt||(view=ui.GetComponentInChildren<CloudSaveUI>(true))==null||!view.restorePopup.activeInHierarchy)yield return null;
            Check(provider.writes==0,"A fresh/reinstalled device never uploads starting data over an existing cloud save");
            Check(ThreeD.Tutorial.TutorialManager.Instance?.Active!=true,"Bounded startup discovery presents Restore Progress before mandatory first-launch tutorial interaction");
            Check(service.RemoteVersions[0].summary.coins==777&&service.RemoteVersions[0].summary.tutorialCompleted,"Restore popup uses downloaded and validated progress, not sample data");
            view.AskRestore();Check(view.confirmationPopup.activeSelf,"Restoring requires explicit replacement confirmation");view.ConfirmKeep();yield return Idle(service);
            while(Object.FindAnyObjectByType<MobileUI>()==null||!Object.FindAnyObjectByType<MobileUI>().IsBuilt)yield return null;
            if(service.Metadata.restorePending)
            {
                view=Object.FindAnyObjectByType<MobileUI>().GetComponentInChildren<CloudSaveUI>(true);view.ShowDecision();view.AskRestore();view.ConfirmKeep();yield return Idle(service);
                while(Object.FindAnyObjectByType<MobileUI>()==null||!Object.FindAnyObjectByType<MobileUI>().IsBuilt)yield return null;
            }
            Check(EconomyService.Coins==777&&ThreeD.Tutorial.TutorialStartup.Profile?.completed==true,"Restore retains the cloud wallet and completed onboarding rather than granting starting currency or restarting lessons");
            Check(ThreeD.Tutorial.TutorialManager.Instance?.Active!=true,"Restored completed onboarding returns through the existing normal startup flow");
            var reward=EconomyService.Reward("isolated-legacy-tier");Check(reward!=null&&!reward.claimed&&reward.contents.coins==41&&reward.contents.powerUps[0]==1,"Previously selected pending reward contents survive restoration without rerolling");
            int quantity=PowerUpInventory.Quantity(PowerUpKind.ColorMerge);Check(EconomyService.Claim(reward.id,out var claimError),"Restored pending reward can be claimed through the original economy authority: "+claimError);
            Check(EconomyService.Coins==818&&PowerUpInventory.Quantity(PowerUpKind.ColorMerge)==quantity+1,"Claim grants the preserved reward exactly once");
            Check(!EconomyService.Claim(reward.id,out _)&&EconomyService.Coins==818,"Repeated reward claim cannot duplicate restored currency");
            Action<bool> failedCloudListener=changed=>throw new InvalidOperationException("Isolated listener failure");CloudPersistenceEvents.Committed+=failedCloudListener;
            bool saved=PowerUpInventory.TransactEconomy(store=>{store.economy.coins++;return true;},out _);CloudPersistenceEvents.Committed-=failedCloudListener;
            Check(saved&&EconomyService.Coins==819,"Cloud notification failure cannot roll back a successfully committed local transaction");
            service.RequestSynchronization();yield return Idle(service);int writes=provider.writes;service.RequestSynchronization();yield return Idle(service);
            Check(provider.writes==writes&&EconomyService.Coins==819,"Repeated post-restore synchronization is idempotent and grants no rewards");
            measurements.Add("Startup restore through actual SplashScreen completed; tutorial and original economy claim guards verified.");
        }
        static void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Cloud verification timed out.");if(!Application.isPlaying)return;EditorApplication.QueuePlayerLoopUpdate();
                while(work.Count>0){var current=work.Peek();if(!current.MoveNext()){work.Pop();continue;}if(current.Current is IEnumerator nested){work.Push(nested);continue;}return;}
                Check(unexpectedErrors==0,"Verification produced no unhandled Unity errors or exceptions");Application.logMessageReceived-=LogReceived;
                File.WriteAllText("/tmp/CloudSaveVerification.txt","PASS: "+checks+" checks\n"+string.Join("\n",measurements)+"\nControlled Saved Games provider. Physical Android/device network behavior remains unverified.");
                EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();EditorApplication.delayCall+=()=>EditorApplication.Exit(0);
            }
            catch(Exception error){Debug.LogException(error);File.WriteAllText("/tmp/CloudSaveVerification.txt","FAIL after "+checks+": "+error);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
        }
        static IEnumerator Idle(CloudSaveService service)
        {
            int initial=service.Metadata.retries;yield return null;yield return null;
            while(service.Busy)yield return null;
            yield return null;
        }
        static CloudSnapshot Copy(CloudSnapshot source)=>JsonUtility.FromJson<CloudSnapshot>(JsonUtility.ToJson(source));
        static byte[] Encode(CloudSnapshot snapshot)=>CloudSnapshotCodec.Encode(snapshot,true,32000000,3000000,out _);
        static void ChangeLocal(long coins)
        {Check(PowerUpInventory.TransactEconomy(s=>{s.economy.coins+=coins;return true;},out var error),"Existing economy transaction commits locally: "+error);}
        static CloudSnapshot ChangedRemote(CloudSnapshot original,long coins)
        {
            var copy=Copy(original);var entry=copy.payload.files.Single(f=>f.name==CloudSnapshotCodec.Inventory);var store=JsonUtility.FromJson<PowerUpInventory.Store>(entry.json);store.economy.coins+=coins;entry.json=JsonUtility.ToJson(store);
            copy.parentId=original.snapshotId;copy.ancestors.Insert(0,original.snapshotId);copy.snapshotId=Guid.NewGuid().ToString("N");copy.localRevision++;copy.contentHash=CloudSnapshotCodec.ContentHash(copy.payload);copy.summary=CloudSnapshotCodec.Summary(copy.payload);CloudSnapshotCodec.Seal(copy);return copy;
        }
        static void DiagnosticUnitChecks()
        {
            double time=90000;var watch=new CloudOperationDiagnostics(()=>time);
            watch.Begin(40,"VerifyNativeIdentity");time+=3;
            Check(!watch.Expired&&watch.Elapsed==3,"A newly started operation cannot inherit uptime or the previous request's deadline");
            watch.Advance("FetchRemoteMetadata");time+=5;
            Check(!watch.Expired&&watch.Elapsed==8,"Startup discovery's eight-second budget does not expire a forty-second request");
            time+=34.999;Check(!watch.Expired,"Each new request receives forty seconds, without borrowing earlier local-capture or identity time");time+=.0011;
            Check(watch.Expired,"Request deadline fires at forty monotonic seconds without scaled Unity time");watch.End(true);
            double elapsed=watch.Elapsed;time+=100;Check(watch.Elapsed==elapsed&&watch.FailedStage=="FetchRemoteMetadata","Failure retains its measured duration and exact stage");
            watch.Begin(40,"VerifyNativeIdentity");Check(!watch.Expired&&watch.Elapsed==0,"Retry starts with an independent full deadline");watch.End();
            var gate=new CloudCallbackGate(5);Check(gate.TryComplete(5)&&!gate.TryComplete(5),"Native callback gate accepts one success and rejects duplicate completion");
            gate=new CloudCallbackGate(5);gate.Cancel();Check(!gate.TryComplete(5),"Native callback arriving after cancellation is rejected");
            gate=new CloudCallbackGate(5);Check(!gate.TryComplete(6),"Native callback from a previous generation is rejected");
            Check(CloudOperationDiagnostics.SamePlayer("12345","12345")&&!CloudOperationDiagnostics.SamePlayer("12345","a_12345")&&!CloudOperationDiagnostics.SamePlayer(null,null),"Identity compares exact Player.getPlayerId values; no prefix conversion or empty identity match");
            watch.Observe(new CloudProviderDiagnostic{stage="VerifyNativeIdentity",exceptionType="ApiException",exceptionMessage="Network failure",sdkStatus="7",identity="Unconfirmed"});
            Check(watch.ExceptionType=="ApiException"&&watch.ExceptionMessage=="Network failure"&&watch.SdkStatus=="7","Native failure type, message and API status remain available rather than becoming a generic timeout");
            var safe=CloudOperationDiagnostics.Safe("email=test@example.com playerId=123456789012 token=secret-value a_account_test_123456789");
            Check(!safe.Contains("test@example.com")&&!safe.Contains("123456789012")&&!safe.Contains("secret-value")&&!safe.Contains("a_account_test_123456789"),"Structured diagnostic redaction removes addresses, credentials and full player IDs");
        }
        static IEnumerator MetadataChecks(CloudSaveService service,Provider provider)
        {
            var utc=new DateTime(2026,12,11,0,0,0,DateTimeKind.Utc);
            long native=new DateTimeOffset(utc).ToUnixTimeMilliseconds();
            var sdk=DateTime.SpecifyKind(utc,DateTimeKind.Unspecified); // Exact installed SDK epoch behavior.
            var plusFive=TimeZoneInfo.CreateCustomTimeZone("Isolated UTC+5",TimeSpan.FromHours(5),"UTC+5","UTC+5");
            long old=new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(sdk,plusFive)).ToUnixTimeMilliseconds();
            Check(native-old==18000000,"Old comparison reproduces the exact five-hour rejection on a UTC+5 device for an unchanged SDK timestamp");
            Check(GooglePlaySavedGamesProvider.SdkUnixMilliseconds(sdk)==native&&GooglePlaySavedGamesProvider.MetadataMatches(native,null,sdk,""),"SDK Unspecified Unix-epoch time normalizes as UTC; null/empty descriptions are equivalent");
            Check(GooglePlaySavedGamesProvider.SdkUnixMilliseconds(utc)==native&&GooglePlaySavedGamesProvider.SdkUnixMilliseconds(utc.ToLocalTime())==native,"UTC and Local DateTime kinds retain correct Unix millisecond units and precision");
            Check(!GooglePlaySavedGamesProvider.MetadataMatches(native+1,"same",sdk,"same")&&!GooglePlaySavedGamesProvider.MetadataMatches(native,"old",sdk,"new"),"A genuine one-millisecond change or nonempty description change remains protected");
            Check(GooglePlaySavedGamesProvider.OpenedContents(false,Array.Empty<byte>(),new object(),true,"").error!=null&&GooglePlaySavedGamesProvider.OpenedContents(true,null,new object(),true,"").error!=null,"Failed/null binary reads are not classified as empty snapshots");
            var empty=GooglePlaySavedGamesProvider.OpenedContents(true,Array.Empty<byte>(),new object(),true,"");
            Check(empty.exists&&empty.empty&&CloudSaveService.CanInitializeEmpty(empty,new CloudSyncMetadata(),false),"Successfully read fresh empty slot allows a first backup without pretending existing valid progress is absent");
            Check(!CloudSaveService.CanInitializeEmpty(empty,new CloudSyncMetadata{baselineId="previous"},false)&&!CloudSaveService.CanInitializeEmpty(empty,new CloudSyncMetadata(),true),"Known previous progress or a pending conflict blocks replacement of an unexpectedly empty slot");
            Check(GooglePlaySavedGamesProvider.OpenedContents(true,Array.Empty<byte>(),new object(),true,"Flood Fill snapshot previous").error!=null,"Empty bytes with metadata describing prior progress remain an error");

            int writes=provider.writes;long coins=EconomyService.Coins;byte[] original=provider.data[provider.auth.id];
            provider.sdkMetadata=true;provider.nativeMilliseconds=native;provider.sdkDate=sdk;
            provider.nativeDescription=provider.sdkDescription="same metadata";
            service.RequestSynchronization();yield return Idle(service);
            service.RequestSynchronization();yield return Idle(service);
            Check(provider.writes==writes&&!service.Metadata.dirty&&service.State==CloudSyncState.UpToDate,"Unchanged SDK metadata repeatedly proceeds through binary reading, validation and normal comparison without rejection or upload");
            provider.nativeMilliseconds++;
            service.RequestSynchronization();yield return Idle(service);
            Check(provider.writes==writes&&service.Metadata.lastError.Contains("metadata changed"),"Actual native/opened metadata race rejects the read and preserves the remote save");
            provider.nativeMilliseconds=native;provider.data[provider.auth.id]=new byte[]{1,2,3};
            service.RequestSynchronization();yield return Idle(service);
            Check(provider.writes==writes&&EconomyService.Coins==coins&&service.Metadata.dirty,"Corrupted nonempty opened data reaches validation and cannot be overwritten as an empty first save");
            provider.data[provider.auth.id]=original;service.RequestSynchronization();yield return Idle(service);
            provider.nativeDescription=provider.sdkDescription="";provider.data[provider.auth.id]=Array.Empty<byte>();
            service.RequestSynchronization();yield return Idle(service);
            Check(provider.writes==writes&&service.Metadata.lastError.Contains("unexpectedly empty"),"A previously backed-up slot becoming empty is never blindly reinitialized");
            // New isolated remote-slot fixture, with no remembered cloud history. Never real player data.
            service.Metadata.remoteId=service.Metadata.baselineId=service.Metadata.baselineHash=null;
            service.RequestSynchronization();yield return Idle(service);
            var confirmed=CloudSnapshotCodec.Decode(provider.data[provider.auth.id],provider.auth.id,32000000,3000000);
            Check(provider.writes==writes+1&&!service.Metadata.dirty&&confirmed.snapshotId==service.Metadata.baselineId&&service.Metadata.lastUploadUtc!=null,"Fresh empty-slot first backup completes commit and exact read-back confirmation through the full service workflow");
            service.RequestSynchronization();yield return Idle(service);
            Check(provider.writes==writes+1&&EconomyService.Coins==coins,"Repeated reads of that initialized slot do not upload again or duplicate currency");
            measurements.Add("Metadata fixture: nativeMs="+native+"; old UTC+5 conversion="+old+"; correctedSdkMs="+GooglePlaySavedGamesProvider.SdkUnixMilliseconds(sdk)+"; delta="+(native-old)+" ms.");
            provider.sdkMetadata=false;
        }
        static IEnumerator TimeoutAndInspectionChecks(CloudSaveService service,Provider provider)
        {
            var config=service.Configuration;float timeout=config.requestTimeout,startup=config.startupDiscoveryTimeout;float scaled=Time.timeScale;
            config.requestTimeout=1;config.startupDiscoveryTimeout=.1f;Time.timeScale=0;provider.delayRead=true;
            long coins=EconomyService.Coins;int writes=provider.writes;
            service.RequestSynchronization();while(provider.pendingReads.Count==0)yield return null;
            int operation=service.OperationDiagnostics.OperationId;
            var duplicate=(IEnumerator)typeof(CloudSaveService).GetMethod("Synchronize",Hidden).Invoke(service,null);
            typeof(CloudSaveService).GetMethod("StartOperation",Hidden).Invoke(service,new object[]{duplicate,"DuplicateStart"});
            Check(service.OperationDiagnostics.OperationId==operation,"An attempted overlapping operation cannot replace the active handle or deadline");
            Check(service.Busy&&service.OperationDiagnostics.Active,"Network deadline is armed before the first native callback while Time.timeScale is zero");
            typeof(CloudSaveService).GetField("<DiscoveryComplete>k__BackingField",Hidden).SetValue(service,false);
            yield return CloudSaveService.WaitForStartupDiscovery();
            Check(service.Busy&&!service.OperationDiagnostics.Expired,"Startup discovery releases its tutorial gate without canceling an ongoing background request");
            while(service.OperationDiagnostics.Elapsed<.8)yield return null;
            Check(service.Busy,"A missing callback does not fail before the configured timeout");
            while(service.Busy)yield return null;
            Check(service.OperationDiagnostics.Elapsed>=1&&service.Metadata.lastError.Contains("timed out at FetchRemoteMetadata"),"Missing callback reports the actual one-second deadline and failing stage");
            Check(EconomyService.Coins==coins&&provider.writes==writes&&service.Metadata.dirty,"Timeout preserves the local wallet, dirty state and previous cloud backup");
            foreach(var callback in provider.pendingReads.ToArray())callback();provider.pendingReads.Clear();provider.delayRead=false;
            yield return null;yield return null;
            Check(provider.writes==writes&&service.State==CloudSyncState.RetryLater,"Delayed callback after timeout cannot continue an abandoned operation");
            config.requestTimeout=timeout;config.startupDiscoveryTimeout=startup;
            provider.duplicateRead=true;service.RequestSynchronization();yield return Idle(service);provider.duplicateRead=false;
            Check(!service.Metadata.dirty&&provider.writes==writes,"Delayed recovery and duplicate successful read callbacks remain idempotent");
            provider.nextError="VerifyNativeIdentity: ApiException: Network unavailable (API status 7)";service.RequestSynchronization();yield return Idle(service);
            Check(service.Metadata.lastError.Contains("API status 7")&&!service.Metadata.lastError.Contains("timed out"),"Native failure returned promptly preserves its underlying API error");
            int reads=provider.reads;int retries=service.Metadata.retries;service.ValidateLocal();
            Check(service.LocalValidationResult=="Valid"&&provider.reads==reads&&provider.writes==writes&&service.Metadata.retries==retries,"Validate Local Save performs no cloud request and does not mutate network retries");
            bool automatic=config.automaticSynchronization;config.automaticSynchronization=false;
            service.InspectMetadata();while(provider.inspections==0)yield return null;yield return Idle(service);
            Check(provider.reads==reads&&provider.writes==writes&&service.OperationDiagnostics.Discovery=="Slot exists","Inspect Cloud Metadata uses metadata-only inspection without open/read/write or baseline replacement");
            provider.inspectionError="Stale metadata rejected";service.InspectMetadata();while(provider.inspections<2)yield return null;yield return Idle(service);
            Check(provider.writes==writes&&service.Metadata.lastError.Contains("Stale metadata"),"Stale metadata inspection is a failure, never confirmation of remote absence");
            provider.inspectionError=null;config.automaticSynchronization=automatic;Time.timeScale=scaled;
            service.RequestSynchronization();yield return Idle(service);
        }
        static IEnumerator Run()
        {
            MobileUI ui;GameManager game;while((ui=Object.FindAnyObjectByType<MobileUI>())==null||!ui.IsBuilt||(game=Object.FindAnyObjectByType<GameManager>())==null||!game.IsReady)yield return null;
            var service=CloudSaveService.Instance;Check(service!=null&&service.State==CloudSyncState.Unsupported,"Unsupported Editor keeps normal local persistence and does not request Saved Games");
            var cloud=ui.GetComponentInChildren<CloudSaveUI>(true);Check(cloud!=null&&ui.GetComponentsInChildren<CloudSaveUI>(true).Length==1,"Actual canvas contains exactly one authored cloud UI controller");
            Check(ui.GetComponentsInChildren<UIActionBinding>(true).Any(b=>b.action==UIAction.CloudSave)&&ui.GetComponentsInChildren<UIActionBinding>(true).Any(b=>b.action==UIAction.CloudDiagnostics),"Settings and Development Tools entries are wired in the actual canvas");
            Check(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/FloodFill/CloudSave/Resources/CloudSaveService.prefab")!=null,"Cloud service is an authored persistent prefab");
            var auth=GooglePlayGamesManager.Instance;var authProvider=new Auth();auth.ConfigureVerification(authProvider);auth.AuthenticateOnStartup();var provider=new Provider{auth=authProvider};service.ConfigureVerification(provider,authProvider.id);
            service.Configuration.minimumUploadInterval=999;service.Configuration.debounceSeconds=100;service.Configuration.sessionCheckpointInterval=999;
            DiagnosticUnitChecks();
            Check(FloodFill.Account.AccountProfile.TrySave("Cloud Captain",FloodFill.Account.AccountProfile.EditContext,out _),"Custom username commits to active profile before cloud capture");
            var meta=service.Metadata;var snapshot=CloudSnapshotCodec.Capture(meta,authProvider.id,Application.version);CloudSnapshotCodec.Validate(snapshot,authProvider.id);
            var watch=System.Diagnostics.Stopwatch.StartNew();var encoded=CloudSnapshotCodec.Encode(snapshot,true,32000000,3000000,out int expanded);watch.Stop();measurements.Add("Initial coherent snapshot: "+expanded+" serialized bytes; "+encoded.Length+" compressed bytes; encode "+watch.Elapsed.TotalMilliseconds.ToString("0.00")+" ms.");
            var decoded=CloudSnapshotCodec.Decode(encoded,authProvider.id,32000000,3000000);
            Check(decoded.payload.preferences.Any(p=>p.key==FloodFill.Account.AccountProfile.UsernameKey&&p.value=="Cloud Captain"),"Custom username is included in complete cloud snapshot");
            Check(decoded.contentHash==snapshot.contentHash&&decoded.snapshotId==snapshot.snapshotId,"Compressed snapshot round-trips with deterministic content and integrity hashes");
            Check(decoded.payload.files.Any(f=>f.name==CloudSnapshotCodec.Inventory)&&!decoded.payload.files.Any(f=>f.name.Contains("camera")||f.name.Contains("solver-summary")),"Explicit file whitelist includes inventory/economy and excludes device settings and solver data");
            Check(!CloudProfileStorage.IsGameplayPreference("FloodFill3D.ShowFPS")&&!CloudProfileStorage.IsGameplayPreference("FloodFill3D.Audio.Master"),"Device/debug preferences are never routed or serialized as gameplay data");
            Reject(()=>CloudSnapshotCodec.Decode(encoded,"wrong-account",32000000,3000000),"Account ownership mismatch is rejected");
            var broken=(byte[])encoded.Clone();broken[broken.Length/2]^=0x55;Reject(()=>CloudSnapshotCodec.Decode(broken,authProvider.id,32000000,3000000),"Corrupted compressed payload is rejected");
            Reject(()=>CloudSnapshotCodec.Decode(encoded,authProvider.id,10,3000000),"Expanded allocation limit is enforced before deserialization");
            Reject(()=>CloudSnapshotCodec.Encode(snapshot,true,32000000,32,out _),"Oversized cloud payload is rejected without truncation");
            var future=Copy(snapshot);future.schemaVersion=999;CloudSnapshotCodec.Seal(future);Reject(()=>CloudSnapshotCodec.Validate(future,authProvider.id),"Unsupported future schema is preserved rather than partially restored");
            var unsafePath=Copy(snapshot);unsafePath.payload.files.Add(new CloudEntry{name="../camera-settings.json",json="{}"});unsafePath.contentHash=CloudSnapshotCodec.ContentHash(unsafePath.payload);CloudSnapshotCodec.Seal(unsafePath);Reject(()=>CloudSnapshotCodec.Validate(unsafePath,authProvider.id),"Path traversal and unapproved files are rejected");
            var badEconomy=Copy(snapshot);var inventory=badEconomy.payload.files.Single(f=>f.name==CloudSnapshotCodec.Inventory);var store=JsonUtility.FromJson<PowerUpInventory.Store>(inventory.json);store.economy.coins=-1;inventory.json=JsonUtility.ToJson(store);badEconomy.contentHash=CloudSnapshotCodec.ContentHash(badEconomy.payload);CloudSnapshotCodec.Seal(badEconomy);Reject(()=>CloudSnapshotCodec.Validate(badEconomy,authProvider.id),"Negative balances cannot pass a recomputed checksum");
            var duplicateReward=Copy(snapshot);var rewardInventory=duplicateReward.payload.files.Single(f=>f.name==CloudSnapshotCodec.Inventory);var rewardStore=JsonUtility.FromJson<PowerUpInventory.Store>(rewardInventory.json);
            rewardStore.economy.history.Add(new EconomyAudit{id="duplicate-fixture"});rewardStore.economy.history.Add(new EconomyAudit{id="duplicate-fixture"});rewardInventory.json=JsonUtility.ToJson(rewardStore);duplicateReward.contentHash=CloudSnapshotCodec.ContentHash(duplicateReward.payload);CloudSnapshotCodec.Seal(duplicateReward);
            Reject(()=>CloudSnapshotCodec.Validate(duplicateReward,authProvider.id),"Duplicate economy transaction receipts are rejected");
            var malformed=Copy(snapshot);malformed.payload.files.Add(new CloudEntry{name=CloudSnapshotCodec.Session,json="{\"version\":999}"});malformed.contentHash=CloudSnapshotCodec.ContentHash(malformed.payload);CloudSnapshotCodec.Seal(malformed);
            var compatible=CloudSnapshotCodec.PrepareRestore(malformed,out string warning);Check(warning!=null&&!compatible.payload.files.Any(f=>f.name==CloudSnapshotCodec.Session)&&compatible.payload.files.Any(f=>f.name==CloudSnapshotCodec.Inventory),"Incompatible session is quarantined while preserving valid inventory and progression");
            var baseline=Copy(snapshot);meta.baselineId=baseline.snapshotId;meta.baselineHash=baseline.contentHash;
            Check(CloudConflictPolicy.Compare(snapshot,baseline,meta)==CloudDecision.Identical,"Identical content needs no upload or restore");
            var remote=ChangedRemote(baseline,13);Check(CloudConflictPolicy.Compare(snapshot,remote,meta)==CloudDecision.Restore,"Unchanged local state accepts a changed cloud state");
            var local=ChangedRemote(baseline,7);Check(CloudConflictPolicy.Compare(local,baseline,meta)==CloudDecision.Upload,"Changed local state can upload against its unchanged baseline");
            Check(CloudConflictPolicy.Compare(local,remote,meta)==CloudDecision.Conflict,"Independently changed saves conflict even with equal revisions");
            meta.baselineId=meta.baselineHash=null;var noProgress=Copy(snapshot);noProgress.summary.meaningful=false;
            Check(CloudConflictPolicy.Compare(noProgress,remote,meta)==CloudDecision.AskRestore,"Fresh installation with an existing remote save requires Restore Progress choice");
            local.summary.meaningful=true;Check(CloudConflictPolicy.Compare(local,remote,meta)==CloudDecision.Conflict,"Unbound meaningful progress never silently overwrites existing cloud progress");
            meta.baselineId=meta.baselineHash=null;
            service.RequestSynchronization();yield return Idle(service);
            Check(provider.writes==1&&!service.Metadata.dirty&&provider.data.ContainsKey(authProvider.id),"First backup occurs only after confirmed remote absence and confirmed upload");
            int writes=provider.writes;service.RequestSynchronization();yield return Idle(service);Check(provider.writes==writes,"Sync Now does not upload unchanged snapshots");
            yield return TimeoutAndInspectionChecks(service,provider);
            yield return MetadataChecks(service,provider);
            ChangeLocal(11);provider.delayCommit=true;service.RequestSynchronization();while(provider.releaseCommit==null)yield return null;
            ChangeLocal(7);provider.releaseCommit();provider.releaseCommit=null;yield return Idle(service);
            Check(service.Metadata.dirty,"Changes made during an upload remain dirty after the older snapshot completes");
            service.RequestSynchronization();yield return Idle(service);Check(!service.Metadata.dirty,"A later synchronization backs up the newer local revision");
            long coins=EconomyService.Coins;writes=provider.writes;provider.nextError="Simulated offline/stale metadata";service.RequestSynchronization();yield return Idle(service);
            Check(EconomyService.Coins==coins&&provider.writes==writes&&service.Metadata.dirty&&service.Metadata.retries>0,"Failed/stale discovery preserves both local transactions and the remote save");
            var server=CloudSnapshotCodec.Decode(provider.data[authProvider.id],authProvider.id,32000000,3000000);provider.data[authProvider.id]=Encode(ChangedRemote(server,19));ChangeLocal(3);
            service.RequestSynchronization();yield return Idle(service);Check(service.Metadata.conflictPending&&provider.writes==writes,"Divergent changes create a conflict without overwriting either save");
            service.DecideLater();service.RequestSynchronization();yield return Idle(service);Check(service.Metadata.conflictPending&&provider.writes==writes,"Decide Later and Sync Now cannot bypass a pending conflict");
            var displayedLocal=service.Local.contentHash;var displayedRemote=service.RemoteVersions[0].contentHash;ChangeLocal(2);
            service.ConfirmSelection(true,0,displayedLocal,displayedRemote);yield return Idle(service);Check(provider.writes==writes&&service.Metadata.conflictPending,"Local edits after comparison invalidate a destructive selection");
            // An unactivated staged generation is harmless if the app terminates before pointer commit.
            string directory=CloudProfileStorage.DirectoryId;string staged=CloudProfileStorage.Stage(service.Local,service.Metadata,true);Check(CloudProfileStorage.DirectoryId==directory&&staged!=directory,"Complete staged replacement does not affect the active profile before pointer commit");
            var selected=service.RemoteVersions[0];long cloudCoins=selected.summary.coins;
            var camera=CameraPreferences.Load();camera.rotation=1.75f;camera.Save();
            service.ConfirmSelection(false,0,service.Local.contentHash,selected.contentHash);yield return Idle(service);
            while(Object.FindAnyObjectByType<MobileUI>()==null||!Object.FindAnyObjectByType<MobileUI>().IsBuilt)yield return null;
            Check(CloudProfileStorage.DirectoryId!=directory&&EconomyService.Coins==cloudCoins,"Confirmed cloud selection atomically activates the complete staged player profile");
            Check(Mathf.Approximately(CameraPreferences.Load().rotation,1.75f),"Device camera settings remain local after restoration");
            Check(service.Metadata.ownerId==authProvider.id&&service.Metadata.baselineId==selected.snapshotId,"Restored profile retains ownership and synchronization ancestry");
            Check(Directory.Exists(Path.Combine(ProfilePaths.DevicePath,"cloud-profiles-v1","backups")),"Recoverable pre-replacement snapshots are retained locally");
            Check(AchievementService.Instance.Ready,"Achievement runtime refreshes after restoration without recreating a second authority");
            var ui2=Object.FindAnyObjectByType<MobileUI>();var view2=ui2.GetComponentInChildren<CloudSaveUI>(true);
            view2.Preview(CloudPreview.Restore);Check(view2.restorePopup.activeSelf&&!view2.restoreButton.interactable,"Runtime preview uses isolated data and disables destructive actions");view2.Close();
            Check(EconomyService.Coins==cloudCoins,"Preview does not alter player currency");
            service.ValidateLocal();Check(service.State!=CloudSyncState.Error,"Restored full local profile remains valid");
            // SDK conflict candidates can be separate cloud branches, neither one this device.
            var existing=CloudSnapshotCodec.Decode(provider.data[authProvider.id],authProvider.id,32000000,3000000);
            provider.data[authProvider.id]=Encode(ChangedRemote(existing,8));provider.conflicts[authProvider.id]=Encode(ChangedRemote(existing,12));
            service.RequestSynchronization();yield return Idle(service);
            Check(service.Metadata.conflictPending&&service.RemoteVersions.Length==2&&provider.resolutions==0,"Divergent SDK conflict candidates are preserved for explicit selection");
            var picked=service.RemoteVersions[1];service.ConfirmSelection(false,1,service.Local.contentHash,picked.contentHash);yield return Idle(service);
            while(Object.FindAnyObjectByType<MobileUI>()==null||!Object.FindAnyObjectByType<MobileUI>().IsBuilt)yield return null;
            Check(provider.resolutions==1&&EconomyService.Coins==picked.summary.coins,"SDK conflict is reopened, revalidated and resolved to the explicitly selected complete cloud candidate");
            yield return Idle(service);
            long accountACoins=EconomyService.Coins;string accountAUsername=FloodFill.Account.AccountProfile.Username;
            service.RequestSynchronization();yield return Idle(service);
            provider.delayRead=true;service.RequestSynchronization();while(provider.pendingReads.Count==0)yield return null;
            string previousProfile=CloudProfileStorage.DirectoryId;provider.delayRead=false;authProvider.id="cloud-fixture-account-b";auth.RefreshAuthenticatedIdentity();
            while(service.Metadata.ownerId!=authProvider.id||CloudProfileStorage.DirectoryId==previousProfile)yield return null;
            while(Object.FindAnyObjectByType<MobileUI>()==null||!Object.FindAnyObjectByType<MobileUI>().IsBuilt)yield return null;
            Check(EconomyService.Coins==EconomyService.Config.startingCoins&&service.Metadata.ownerId==authProvider.id,"Switching accounts opens independent starting inventory and wallet, never Account A balances");
            Check(FloodFill.Account.AccountProfile.Username=="","New Google Play account does not inherit previous account username");
            foreach(var late in provider.pendingReads.ToArray())late();provider.pendingReads.Clear();yield return null;yield return null;
            Check(service.Metadata.ownerId==authProvider.id&&EconomyService.Coins==EconomyService.Config.startingCoins,"Late callbacks from the previous account cannot restore or overwrite the new account profile");
            while(!provider.data.ContainsKey(authProvider.id))yield return null;
            var bSave=CloudSnapshotCodec.Decode(provider.data[authProvider.id],authProvider.id,32000000,3000000);Check(bSave.ownerId==authProvider.id&&bSave.summary.coins==EconomyService.Config.startingCoins,"Account B upload carries only its own ownership and wallet");
            while(ThreeD.Tutorial.TutorialManager.Instance?.Active!=true)yield return null;
            Check(ThreeD.Tutorial.TutorialManager.Instance.State.level==1&&ThreeD.Tutorial.TutorialStartup.Profile.completed==false,"A new account keeps first-launch onboarding and mandatory tutorial requirements");
            var bGame=Object.FindAnyObjectByType<GameManager>();bGame.TutorialState=null;Object.FindAnyObjectByType<MobileUI>().LevelSelectionHome();
            authProvider.id="cloud-fixture-account-a";auth.RefreshAuthenticatedIdentity();
            while(service.Metadata.ownerId!=authProvider.id)yield return null;
            while(Object.FindAnyObjectByType<MobileUI>()==null||!Object.FindAnyObjectByType<MobileUI>().IsBuilt)yield return null;
            Check(EconomyService.Coins==accountACoins&&service.Metadata.ownerId==authProvider.id,"Returning to Account A reopens its archived progress without account leakage");
            Check(FloodFill.Account.AccountProfile.Username==accountAUsername,"Returning to Google Play account restores its custom username");

            yield return Idle(service);
            string rollbackDirectory=CloudProfileStorage.DirectoryId;
            var rollbackMeta=service.Metadata;var rollbackSnapshot=CloudSnapshotCodec.Capture(rollbackMeta,authProvider.id,Application.version);
            string rollbackStage=CloudProfileStorage.Stage(rollbackSnapshot,rollbackMeta,true);
            var beforeRollbackGame=Object.FindAnyObjectByType<GameManager>();
            bool rollbackRejected=false;
            try{typeof(CloudSaveService).GetMethod("ActivateProfile",Hidden).Invoke(service,new object[]{rollbackStage,(Action)(()=>throw new InvalidDataException("Isolated activation failure"))});}
            catch(System.Reflection.TargetInvocationException){rollbackRejected=true;}
            yield return Idle(service);
            while(ReferenceEquals(Object.FindAnyObjectByType<GameManager>(),beforeRollbackGame))yield return null;
            while(Object.FindAnyObjectByType<MobileUI>()==null||!Object.FindAnyObjectByType<MobileUI>().IsBuilt)yield return null;
            Check(rollbackRejected&&CloudProfileStorage.DirectoryId==rollbackDirectory&&EconomyService.Coins==accountACoins,"Runtime activation failure rolls back the pointer and refreshes the previous complete player profile");

            var sessionGame=Object.FindAnyObjectByType<GameManager>();
            while(!sessionGame.IsReady)yield return null;
            // Test an ordinary persisted board; the menu deliberately routes lessons 1–6 to practice.
            sessionGame.StartNumberedLevel(0,0,1);Object.FindAnyObjectByType<MobileUI>().EnterTutorialHUD();
            Check(sessionGame.NumberedLevel==1,"Existing numbered-level startup remains available after cloud restore");
            while(sessionGame.IsLoading||sessionGame.State!=GameManager.GameState.Playing||!sessionGame.CanChooseColor)yield return null;
            sessionGame.FlushCloudCheckpoint();
            var sessionSnapshot=CloudSnapshotCodec.Capture(service.Metadata,authProvider.id,Application.version);
            var sessionEntry=sessionSnapshot.payload.files.Single(f=>f.name==CloudSnapshotCodec.Session);
            var savedSession=JsonUtility.FromJson<SessionSaveData>(sessionEntry.json);
            Check(sessionSnapshot.payload.files.Any(f=>f.name=="numbered-levels-v1/0_0_1.json")&&savedSession.board.voxels.Length>0,"One coherent snapshot includes the real persisted numbered definition, board and active session");
            Check(savedSession.powerUpRevision==JsonUtility.FromJson<PowerUpInventory.Store>(sessionSnapshot.payload.files.Single(f=>f.name==CloudSnapshotCodec.Inventory).json).revision,"Session checkpoint references the same inventory revision in its cloud snapshot");
            var definition=sessionSnapshot.payload.files.Single(f=>f.name=="numbered-levels-v1/0_0_1.json");
            Check(SessionPersistence.ValidateCloudDefinition(definition.name,definition.json,out _),"Saved board hash and original solution/goal witness validate without regeneration");
            var sessionRoundTrip=CloudSnapshotCodec.Decode(Encode(sessionSnapshot),authProvider.id,32000000,3000000);
            typeof(CloudSaveService).GetMethod("Apply",Hidden).Invoke(service,new object[]{sessionRoundTrip});
            yield return Idle(service);
            while(ReferenceEquals(Object.FindAnyObjectByType<GameManager>(),sessionGame))yield return null;
            while(Object.FindAnyObjectByType<MobileUI>()==null||!Object.FindAnyObjectByType<MobileUI>().IsBuilt)yield return null;
            sessionGame=Object.FindAnyObjectByType<GameManager>();
            while(!sessionGame.IsReady)yield return null;
            Check(sessionGame.ContinueSavedGame(),"Restored active session can resume through the existing Continue implementation");
            while(sessionGame.IsLoading)yield return null;
            Check(sessionGame.NumberedLevel==savedSession.numberedLevel&&sessionGame.MoveCount==savedSession.moveCount&&sessionGame.CurrentMoveBudget==savedSession.currentMoveBudget,"Continue preserves the restored level, move count and allowance");
            Check(SessionPersistence.TryLoadLevel(0,0,1,out var restoredDefinition,out _)&&restoredDefinition.boardHash==JsonUtility.FromJson<FloodFill.ThreeD.Goals.NumberedLevelDefinition>(definition.json).boardHash,"Restored numbered board retains its exact immutable board identity");

            measurements.Add("Service snapshot: "+service.SerializedBytes+" serialized bytes; "+service.CompressedBytes+" compressed bytes; "+service.SerializationMilliseconds.ToString("0.00")+" ms.");
        }
    }
}
#endif

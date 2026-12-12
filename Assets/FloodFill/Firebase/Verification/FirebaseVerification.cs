#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using FloodFill.CloudSave;
using FloodFill.PlatformServices;
using FloodFill.ThreeD;
using FloodFill.ThreeD.Economy;
using FloodFill.ThreeD.PowerUps;
using FloodFill.ThreeD.Tutorial;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace FloodFill.RemoteServices.Verification
{
    public static class FirebaseVerification
    {
        sealed class PlayAuth:IGooglePlayGamesAuthentication
        {
            public string id="play-a";public bool IsSupported=>true;public bool NetworkAvailable=>true;public bool IsAuthenticated=>true;public string PlayerId=>id;public string DisplayName=>"Test Player";
            public bool ServicesAvailable(out string text){text="Isolated test";return true;}public void Initialize(){}public void Authenticate(bool manual,Action<GooglePlayGamesAuthenticationResult> done)=>done(GooglePlayGamesAuthenticationResult.Success);
        }
        sealed class Cloud:ICloudSaveProvider
        {
            public bool Supported=>false;public void Cancel(){}public void Read(string slot,string choice,Action<CloudReadResult> done)=>done(new CloudReadResult());public void Commit(string slot,object handle,byte[] bytes,string id,Action<string> done)=>done(null);
        }
        sealed class Gateway:IFirebaseGateway
        {
            public bool Supported=>true;public string uid="firebase-a",playId="play-a",providerId="provider-c";public bool failAck,failInit,failReserve,delayReserve,delayAuth;public int writes,reserves,inits;public TaskCompletionSource<ClaimReservation> pending;public TaskCompletionSource<FirebaseIdentity> pendingAuth;
            public readonly Dictionary<string,ClaimReservation> receipts=new Dictionary<string,ClaimReservation>();public List<RemoteGrant> grants=new List<RemoteGrant>();public RemoteGrant nextGrant;
            public Task Initialize(){inits++;return failInit?Task.FromException(new InvalidOperationException("Dependency test failure")):Task.CompletedTask;}
            public Task<FirebaseIdentity> Authenticate(string id)=>delayAuth?(pendingAuth=new TaskCompletionSource<FirebaseIdentity>()).Task:Task.FromResult(new FirebaseIdentity{uid=uid,playId=id,firebasePlayGamesProviderId=providerId,displayName="Test Player"});
            public bool IdentityMatches(string id,string pg,string provider)=>uid==id&&playId==pg&&provider==providerId;
            public void SignOut(){}
            public Task<string> Role(string id)=>Task.FromResult("Tester");
            public Task Synchronize(FirebaseIdentity id,Dictionary<string,object> values){writes++;return Task.CompletedTask;}
            public Task<RewardPage> Rewards(string id,string after)=>Task.FromResult(after==null?new RewardPage{grants=grants,nextCursor=nextGrant!=null?"next":null}:new RewardPage{grants=new List<RemoteGrant>{nextGrant}});
            public Task<ClaimReservation> Reserve(RemoteClaim c)
            {
                reserves++;if(failReserve)return Task.FromException<ClaimReservation>(new TimeoutException());
                if(!receipts.TryGetValue(c.uid+"/"+c.rewardId,out var r)){r=new ClaimReservation{state="reserved",operationId=c.operationId,installationId=c.installationId,fingerprint=c.fingerprint,amounts=(long[])c.grant.amounts.Clone()};receipts[c.uid+"/"+c.rewardId]=r;}
                if(delayReserve){pending=new TaskCompletionSource<ClaimReservation>();return pending.Task;}return Task.FromResult(r);
            }
            public Task Acknowledge(RemoteClaim c)
            {
                if(RemoteRewardLedger.Find(c.uid,c.rewardId)?.Applied!=true)throw new Exception("Server delivery acknowledged before durable local application");
                if(failAck)return Task.FromException(new TimeoutException());receipts[c.uid+"/"+c.rewardId].state="applied";return Task.CompletedTask;
            }
        }
        static IEnumerator routine;static int checks;static double deadline;
        static void Check(bool ok,string name){checks++;if(!ok)throw new Exception(name);}
        static void Reject(Action action,string name){bool rejected=false;try{action();}catch{rejected=true;}Check(rejected,name);}
        static RemoteGrant Grant(string id,long coins=15)=>new RemoteGrant{id=id,title="A gift",message="Thanks for playing",enabled=true,createdSeconds=DateTimeOffset.UtcNow.ToUnixTimeSeconds(),amounts=new long[]{coins,2,1,1,1,1,1}};
        static ClaimReservation Reservation(RemoteClaim c)=>new ClaimReservation{state="reserved",operationId=c.operationId,installationId=c.installationId,fingerprint=c.fingerprint,amounts=c.grant.amounts};
        // Run the legacy suite after Editor startup indexing; its error guard should
        // cover the game run, not an unrelated Unity Search initialization callback.
        public static void CloudRegressionBatch()=>EditorApplication.delayCall+=FloodFill.EditorTools.CloudSaveVerification.BeginBatch;
        public static void BeginBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new InvalidOperationException("Disposable project required");
            PlayerSettings.companyName="FloodFirebaseVerification";PlayerSettings.productName="Disposable";
            string root=Path.Combine(ProfilePaths.TestBase,"firebase-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);ProfilePaths.SetEditorTestRoot(root);PowerUpInventory.ResetCacheForVerification();LevelProgression.ClearProfileCache();EconomyService.Ensure();TutorialStartup.Store(new TutorialProfile{completed=true,migrated=true});
            EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;EditorSceneManager.playModeStartScene=null;
            EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");routine=Run();deadline=EditorApplication.timeSinceStartup+180;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
        }
        static void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Firebase verification timeout");if(!Application.isPlaying)return;
                EditorApplication.QueuePlayerLoopUpdate();if(routine.MoveNext())return;
                File.WriteAllText("/tmp/FloodFirebaseVerification.txt","PASS: "+checks+" checks; legacy profile preserved; all seven additive rewards; durable intents; rollback on disk/capacity failure; replay/rollback and cross-device reservations blocked; cloud receipt round-trip; fake SDK account switch, duplicate press, network failure, ack recovery, summary deduplication; authored UI previews do not change inventory.");
                EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();EditorApplication.delayCall+=()=>EditorApplication.Exit(0);
            }
            catch(Exception error){Debug.LogException(error);File.WriteAllText("/tmp/FloodFirebaseVerification.txt","FAIL after "+checks+": "+error);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
        }
        static IEnumerator Run()
        {
            var service=FirebasePlayerService.Instance;MobileUI ui;while((ui=UnityEngine.Object.FindAnyObjectByType<MobileUI>())==null||!ui.IsBuilt||!UnityEngine.Object.FindAnyObjectByType<GameManager>().IsReady||service==null){service=FirebasePlayerService.Instance;yield return null;}
            service.enabled=false;
            Check(FirebaseIdentityValidation.Basic(true,false,"B","C")==null&&FirebaseIdentityValidation.Validate("playgames.google.com",new[]{"C"},"C","A","A","A",true,true)==null,"Observed A(native), B(Firebase), C(provider/token) relation is valid");
            Check(FirebaseIdentityValidation.Validate("playgames.google.com",new[]{"D"},"C","A","A","A",true,true)!=null,"Provider/token identity mismatch rejected");
            Check(FirebaseIdentityValidation.Validate("google.com",new[]{"C"},"C","A","A","A",true,true)!=null,"Wrong sign-in provider rejected");
            Check(FirebaseIdentityValidation.Validate("playgames.google.com",null,"C","A","A","A",true,true)!=null,"Unavailable token evidence rejected");
            Check(FirebaseIdentityValidation.Validate("playgames.google.com",new[]{"C"},"C","A","A","other",true,true)!=null,"Changed native identity rejected");
            Check(FirebaseIdentityValidation.Validate("playgames.google.com",new[]{"C"},"C","A","A","A",false,true)!=null,"Changed gateway generation rejected");
            Check(FirebaseIdentityValidation.Validate("playgames.google.com",new[]{"C"},"C","A","A","A",true,false)!=null,"Changed Firebase current user rejected");
            Check(FirebaseIdentityValidation.Basic(false,false,null,null)!=null&&FirebaseIdentityValidation.Basic(true,true,"B","C")!=null&&FirebaseIdentityValidation.Basic(true,false,"B",null)!=null&&FirebaseIdentityValidation.Basic(true,false,null,"C")!=null,"Missing/anonymous Firebase identity rejected");
            var binding=new FirebaseIdentity{uid="B",playId="A",firebasePlayGamesProviderId="C"};string bindingProfile=Guid.NewGuid().ToString("N");
            FirebaseAccountBinding.VerifyOrCreate(binding,bindingProfile);FirebaseAccountBinding.VerifyOrCreate(binding,bindingProfile);
            binding.uid="other";Reject(()=>FirebaseAccountBinding.VerifyOrCreate(binding,bindingProfile),"Unexpected UID rebinding rejected durably");
            binding.uid="B";binding.firebasePlayGamesProviderId="other";Reject(()=>FirebaseAccountBinding.VerifyOrCreate(binding,bindingProfile),"Unexpected provider rebinding rejected durably");
            binding.firebasePlayGamesProviderId="C";FirebaseAccountBinding.VerifyOrCreate(binding,bindingProfile);
            Check(true,"Original binding remains intact after rejected rebinding");
            string hash=FirebaseAuthenticationDiagnostics.Id("play-a");Check(hash==FirebaseAuthenticationDiagnostics.Id("play-a")&&hash!=FirebaseAuthenticationDiagnostics.Id("play-b")&&!hash.Contains("play-a"),"Diagnostic identifiers are consistently hashed");
            var claims=new Dictionary<string,object>{{"secret","must-never-log"},{"firebase",new Dictionary<string,object>{{"identities",new Dictionary<string,object>{{"playgames.google.com",new object[]{"play-a"}}}}}}};
            string observation=FirebaseAuthenticationDiagnostics.Claims(claims,"play-a");Check(observation.Contains("providerRuleIdentityMatch=True")&&!observation.Contains("play-a")&&!observation.Contains("must-never-log"),"Token diagnostics are allowlisted and hash identity values");
            Check(FirebaseAuthenticationDiagnostics.Claims(claims,"play-b").Contains("providerRuleIdentityMatch=False"),"Forged provider ID absent from token is rejected by updated rule");
            Check(FirebaseAuthenticationDiagnostics.Claims(null,"play-a").Contains("providerRuleIdentityMatch=unknown"),"Missing token evidence is not invented");
            Check(!new FirebaseGateway().Supported,"Unity Editor never requests production Firebase authentication");
            long startingCoins=EconomyService.Coins;var originalStock=PowerUpInventory.EconomyStore.quantities.ToArray();Check(RemoteRewardLedger.Claims.Length==0,"Old inventory loads without a remote ledger and retains its balances");
            var installation=Guid.NewGuid().ToString("N");
            Check(RemoteRewardLedger.Prepare("firebase-a","play-a",installation,Grant("atomic"),out var intent,out _),"Intent saved before requesting reservation");
            string op=intent.operationId;PowerUpInventory.ReloadCloudCache();Check(RemoteRewardLedger.Find("firebase-a","atomic").operationId==op,"Intent survives a full inventory cache reload");
            Check(!RemoteRewardLedger.Prepare("firebase-a","play-a",Guid.NewGuid().ToString("N"),Grant("atomic"),out _,out _),"Restored foreign-installation intent cannot take over a pending reservation");
            var wrong=Reservation(intent);wrong.installationId=Guid.NewGuid().ToString("N");Check(!RemoteRewardLedger.Apply(intent,wrong,out _),"Reservation from another installation is rejected");
            Check(EconomyService.Coins==startingCoins,"Invalid reservations do not credit currency");
            Check(RemoteRewardLedger.Apply(intent,Reservation(intent),out _),"All seven reward types apply atomically");
            Check(EconomyService.Coins==startingCoins+15&&EconomyService.Diamonds==EconomyConfig.Values.startingDiamonds+2,"Currency amounts are additive");
            for(int i=0;i<4;i++)Check(PowerUpInventory.EconomyStore.quantities[i]==originalStock[i]+1,"Regular power-up credited exactly once: "+i);
            Check(PowerUpInventory.EconomyStore.autoSolvers==1,"Independent Auto Solver inventory receives its reward");
            long delivered=EconomyService.Coins;Check(RemoteRewardLedger.Apply(intent,Reservation(intent),out _)&&EconomyService.Coins==delivered,"Duplicate application grants nothing twice");
            Check(RemoteRewardLedger.Prepare("firebase-a","play-a",installation,Grant("rollback"),out var rolledBack,out _),"Rollback-test intent saved");var serverApplied=Reservation(rolledBack);serverApplied.state="applied";
            Check(!RemoteRewardLedger.Apply(rolledBack,serverApplied,out _)&&EconomyService.Coins==delivered,"An already applied server receipt with missing local delivery is never regranted after rollback");
            // Remove only this deliberately synthetic rollback fixture before service-level inbox tests.
            PowerUpInventory.TransactEconomy(s=>{s.remoteRewards.claims.RemoveAll(c=>c.rewardId=="rollback");return true;},out _);
            var expired=Grant("expired");expired.expiresSeconds=expired.createdSeconds;Check(!RemoteRewardLedger.Prepare("firebase-a","play-a",installation,expired,out _,out _),"New expired grants are rejected");
            var badTimestamp=Grant("bad_timestamp");badTimestamp.expiresSeconds=long.MaxValue;Check(!badTimestamp.Valid,"Out-of-range timestamps are rejected before UI/date conversion");
            var negative=Grant("negative");negative.amounts[0]=-1;Check(!RemoteRewardLedger.Prepare("firebase-a","play-a",installation,negative,out _,out _),"Negative grants are rejected");
            Reject(()=>FirebaseGateway.Amounts(new Dictionary<string,object>{{"unexpected",1L}}),"Unknown reward types rejected");
            var floatMap=RemoteGrant.Keys.ToDictionary(k=>k,k=>(object)0L);floatMap["coins"]=1.5;Reject(()=>FirebaseGateway.Amounts(floatMap),"Floating point reward quantities rejected");
            Check(RemoteRewardLedger.Prepare("firebase-a","play-a",installation,Grant("capacity"),out var full,out _),"Capacity-test intent is durable");
            PowerUpInventory.TransactEconomy(s=>{s.quantities[0]=EconomyConfig.Values.maximumStock[0];return true;},out _);long before=EconomyService.Coins;
            Check(!RemoteRewardLedger.Apply(full,Reservation(full),out _)&&EconomyService.Coins==before&&!RemoteRewardLedger.Find("firebase-a","capacity").Applied,"Full inventory leaves the entire reward pending without partial currency");
            PowerUpInventory.TransactEconomy(s=>{s.quantities[0]=4;return true;},out _);
            string temporary=PowerUpInventory.StorePath+".tmp";Directory.CreateDirectory(temporary);
            Check(!RemoteRewardLedger.Apply(full,Reservation(full),out _)&&EconomyService.Coins==before&&!RemoteRewardLedger.Find("firebase-a","capacity").Applied,"Disk failure rolls back balance and receipt together");Directory.Delete(temporary);
            Check(RemoteRewardLedger.Apply(full,Reservation(full),out _),"Pending reward recovers after capacity and disk issue resolved");
            var metadata=CloudProfileStorage.Metadata();metadata.ownerId="play-a";var snapshot=CloudSnapshotCodec.Capture(metadata,"play-a",Application.version);var encoded=CloudSnapshotCodec.Encode(snapshot,true,24000000,3000000,out _);var decoded=CloudSnapshotCodec.Decode(encoded,"play-a",24000000,3000000);
            var recovered=JsonUtility.FromJson<PowerUpInventory.Store>(decoded.payload.files.Single(f=>f.name==CloudSnapshotCodec.Inventory).json);
            Check(recovered.remoteRewards.claims.Any(c=>c.rewardId=="capacity"&&c.Applied),"Google Play Games cloud snapshot contains durable applied claim receipts");
            Reject(()=>RemoteRewardLedger.Validate(recovered.remoteRewards,recovered.economy.profileId,"other-player"),"Remote receipts cannot cross Play Games accounts on restore");
            // Pure transaction fixtures represent completed historical delivery before
            // the controlled gateway tests begin; they need no network recovery.
            RemoteRewardLedger.Acknowledged(RemoteRewardLedger.Find("firebase-a","atomic"),out _);RemoteRewardLedger.Acknowledged(RemoteRewardLedger.Find("firebase-a","capacity"),out _);
            var auth=GooglePlayGamesManager.Instance;var play=new PlayAuth();auth.ConfigureVerification(play);auth.AuthenticateOnStartup();
            var cloud=CloudSaveService.Instance;cloud.enabled=false;cloud.ConfigureVerification(new Cloud(),"play-a");
            var gateway=new Gateway();service.ConfigureVerification(gateway,new FirebaseIdentity{uid="firebase-a",playId="play-a",firebasePlayGamesProviderId="provider-c",displayName="Tester"});
            Check(service.ProfileBound,"Claims require verified Firebase, Play Games and local cloud owner continuity");
            cloud.Metadata.ownerId="play-b";Check(!service.CanClaim,"A mismatched local cloud owner blocks all Firebase claims");cloud.Metadata.ownerId="play-a";
            service.configuration.remoteRewardsEnabled=false;Check(!service.CanClaim,"Remote reward module can be disabled independently");service.configuration.remoteRewardsEnabled=true;
            gateway.grants.Add(Grant("network"));service.Grants.AddRange(gateway.grants);gateway.failReserve=true;before=EconomyService.Coins;var failed=service.Claim("network");while(!failed.IsCompleted)yield return null;
            Check(!failed.Result&&EconomyService.Coins==before&&RemoteRewardLedger.Find("firebase-a","network")?.state=="intent","Network failure preserves intent and grants no reward");
            gateway.failReserve=false;gateway.failAck=true;var interrupted=service.Claim("network");while(!interrupted.IsCompleted)yield return null;
            Check(!interrupted.Result&&EconomyService.Coins==before+15&&RemoteRewardLedger.Find("firebase-a","network").state=="applied","Failed server acknowledgement retains delivered local receipt");
            Check(!(bool)typeof(FirebasePlayerService).GetField("recoveryChecked",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(service),"Failed acknowledgement rearms bounded background recovery");
            PowerUpInventory.ReloadCloudCache();gateway.failAck=false;typeof(FirebasePlayerService).GetMethod("RecoverAcknowledgements",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(service,null);while(service.Busy)yield return null;
            Check(RemoteRewardLedger.Find("firebase-a","network").state=="acknowledged"&&EconomyService.Coins==before+15,"Background recovery acknowledges a durable reward without regranting");
            var retry=service.Claim("network");while(!retry.IsCompleted)yield return null;
            Check(retry.Result&&EconomyService.Coins==before+15&&RemoteRewardLedger.Find("firebase-a","network").state=="acknowledged","Retry after restart only acknowledges and never duplicates credit");
            gateway.grants=new List<RemoteGrant>{Grant("all-one",3)};gateway.nextGrant=Grant("all-two",4);service.RefreshInbox();while(service.Busy)yield return null;
            Check(service.HasMore,"Large inbox is paginated rather than permanently watched");
            before=EconomyService.Coins;var all=service.ClaimAll();while(!all.IsCompleted)yield return null;
            Check(all.Result&&EconomyService.Coins==before+7,"Claim All fetches remaining pages and uses the same validated per-grant pipeline");
            service.Grants.Add(Grant("switch"));gateway.delayReserve=true;before=EconomyService.Coins;var pending=service.Claim("switch");var duplicate=service.Claim("switch");Check(duplicate.IsCompleted&&!duplicate.Result,"Concurrent duplicate button press is rejected");
            play.id="play-b";auth.RefreshAuthenticatedIdentity();gateway.pending.SetResult(gateway.receipts["firebase-a/switch"]);while(!pending.IsCompleted)yield return null;
            Check(!pending.Result&&EconomyService.Coins==before&&service.Identity==null&&service.Grants.Count==0,"Late old-account callback cannot grant inventory or expose old inbox content");
            play.id="play-a";auth.RefreshAuthenticatedIdentity();gateway.delayReserve=false;service.ConfigureVerification(gateway,new FirebaseIdentity{uid="firebase-a",playId="play-a",firebasePlayGamesProviderId="provider-c",displayName="Tester"});
            Check(!service.ProfileBound,"Account switching blocks Firebase until cloud discovery has completed again");
            // The controlled cloud provider is disabled in this fixture; explicitly
            // complete its simulated discovery before testing summary synchronization.
            typeof(CloudSaveService).GetProperty("DiscoveryComplete").GetSetMethod(true).Invoke(cloud,new object[]{true});
            service.SynchronizeProfile();while(service.Busy)yield return null;int writes=gateway.writes;service.SynchronizeProfile();while(service.Busy)yield return null;Check(gateway.writes==writes&&writes==1,"Unchanged summary does not cause repeated Firestore writes");
            var view=ui.GetComponentInChildren<RewardInboxUI>(true);Check(view!=null&&view.rowPrefab!=null&&view.rewardCard!=null&&view.inbox!=null&&view.claimPopup!=null&&view.resultPopup!=null,"All new authored screen references and reusable prefabs are configured");
            long revision=PowerUpInventory.Revision;ui.PreviewRewardInbox();yield return null;Check(view.IsOpen&&!ui.NotificationsAllowed&&!ui.CloudSafePoint&&!ui.AppUpdateSafePoint,"Inbox coordinates with notifications and other cloud/update modal workflows");
            ui.PreviewRemoteRewardClaimPopup();yield return null;Check(view.claimPopup.activeSelf&&view.rewardIcons.childCount==7,"Claim preview displays all existing currency and power-up sprites");
            ui.PreviewRemoteRewardResultPopup();yield return null;Check(view.resultPopup.activeSelf&&PowerUpInventory.Revision==revision,"All previews leave inventory and persistence untouched");view.CloseForNavigation();
            Check(ui.GetComponentsInChildren<FirebaseDevelopment>(true).Length==1,"Exactly one Development Tools diagnostics section authored");
            service.ConfigureVerification(new Gateway{failInit=true},null);service.Authenticate();while(service.Busy)yield return null;Check(service.AuthenticationStatus=="Not authenticated"&&ui.IsBuilt,"Initialization failure is isolated from the playable UI");
            var delayed=new Gateway{delayAuth=true};service.ConfigureVerification(delayed,null);service.Authenticate();while(delayed.pendingAuth==null&&service.Busy)yield return null;
            Check(delayed.pendingAuth!=null,"Controlled credential exchange can be delayed");
            play.id="play-b";auth.RefreshAuthenticatedIdentity();delayed.pendingAuth.SetResult(new FirebaseIdentity{uid="firebase-a",playId="play-a",firebasePlayGamesProviderId="provider-c"});while(service.Busy)yield return null;
            Check(service.Identity==null&&!service.ProfileBound,"Successful stale credential exchange cannot bind a switched account");
            play.id="play-a";auth.RefreshAuthenticatedIdentity();service.ConfigureVerification(new Gateway{playId="other-player"},null);service.Authenticate();while(service.Busy)yield return null;
            Check(service.Identity==null,"Firebase gateway continuity mismatch remains fail-closed");
            cloud.Metadata.ownerId="play-a";typeof(CloudSaveService).GetProperty("DiscoveryComplete").GetSetMethod(true).Invoke(cloud,new object[]{true});
            service.ConfigureVerification(new Gateway(),null);service.Authenticate();while(service.Busy)yield return null;
            Check(service.Identity?.uid=="firebase-a"&&service.Identity.firebasePlayGamesProviderId=="provider-c"&&service.ProfileBound,"Fresh authentication accepts distinct native, Firebase UID and provider namespaces into the verified native-owned profile");
            service.ConfigureVerification(new Gateway{uid="unexpected-firebase"},null);service.Authenticate();while(service.Busy)yield return null;
            Check(!service.ProfileBound&&!service.CanClaim,"Unexpected Firebase rebinding blocks remote operations despite a successful exchange");
        }
    }
}
#endif

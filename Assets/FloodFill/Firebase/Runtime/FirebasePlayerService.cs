using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using FloodFill.CloudSave;
using FloodFill.PlatformServices;
using FloodFill.ThreeD;
using UnityEngine;
namespace FloodFill.RemoteServices
{
    [DefaultExecutionOrder(-1900)] public sealed class FirebasePlayerService:MonoBehaviour
    {
        public static FirebasePlayerService Instance{get;private set;}
        public FirebaseConfiguration configuration;
        public string InitializationStatus{get;private set;}="Not initialized";
        public string AuthenticationStatus{get;private set;}="Waiting for Play Games";
        public string Status{get;private set;}="Rewards require an online Play Games account.";
        public string ProfileStatus{get;private set;}="Not synchronized";
        public string Role{get;private set;}="Player";
        public string LastSyncUtc{get;private set;}="Never";
        public FirebaseIdentity Identity{get;private set;}
        public List<RemoteGrant> Grants{get;}=new List<RemoteGrant>();
        public Dictionary<string,string> ServerReceipts{get;}=new Dictionary<string,string>();
        public event Action Changed;
        public bool Busy=>claimBusy||networkBusy;
        public bool ClaimBusy=>claimBusy;
        public bool HasMore=>!string.IsNullOrEmpty(cursor);
        readonly Dictionary<string,RemoteClaim> claimIndex=new Dictionary<string,RemoteClaim>();
        long indexedRevision=-1;string indexedPath,indexedUid;double nextPendingCount;int pendingCount;
        void IndexClaims()
        {
            long revision=ThreeD.PowerUps.PowerUpInventory.Revision;string path=ThreeD.PowerUps.PowerUpInventory.StorePath,uid=Identity?.uid;
            if(revision==indexedRevision&&path==indexedPath&&uid==indexedUid)return;
            claimIndex.Clear();foreach(var claim in RemoteRewardLedger.Claims)if(claim.uid==uid&&claim.profileId==RemoteRewardLedger.ProfileId)claimIndex[claim.rewardId]=claim;
            indexedRevision=revision;indexedPath=path;indexedUid=uid;nextPendingCount=0;
        }
        RemoteClaim LocalClaim(string id){IndexClaims();return id!=null&&claimIndex.TryGetValue(id,out var claim)?claim:null;}
        public bool PendingIntent(string id)=>Identity!=null&&LocalClaim(id)?.state=="intent";
        public int PendingCount
        {
            get
            {
                if(configuration?.remoteRewardsEnabled!=true||Identity==null)return 0;
                if(Now>=nextPendingCount){IndexClaims();pendingCount=Grants.Count(g=>(g.enabled&&!g.Expired||claimIndex.TryGetValue(g.id,out var intent)&&intent.state=="intent")&&!(claimIndex.TryGetValue(g.id,out var local)&&local.Applied||ServerReceipts.TryGetValue(g.id,out var state)&&state=="applied"));nextPendingCount=Now+.5;}
                return pendingCount;
            }
        }
        public bool Online=>Application.internetReachability!=NetworkReachability.NotReachable;
        public bool Delivered(string id)=>Identity!=null&&(LocalClaim(id)?.Applied==true||ServerReceipts.TryGetValue(id,out var state)&&state=="applied");
        bool NativeProfileReady
        {
            get{var cloud=CloudSaveService.Instance;return configuration!=null&&configuration.integrationEnabled&&configuration.authenticationEnabled&&Identity!=null&&auth?.IsAuthenticated==true&&auth.PlayerId==Identity.playId&&gateway.IdentityMatches(Identity.uid,Identity.playId,Identity.firebasePlayGamesProviderId)&&cloud?.Metadata?.ownerId==Identity.playId&&cloud.DiscoveryComplete&&!cloud.PendingDecision&&!cloud.Busy&&CloudProfileStorage.RoutingError==null&&RemoteRewardLedger.ProfileId!=null;}
        }
        string bindingContext,attemptedBindingContext;
        string BindingContext=>Context==null?null:Context+"|"+Identity.firebasePlayGamesProviderId;
        public bool ProfileBound{get{VerifyProfileBinding();return NativeProfileReady&&bindingContext==BindingContext;}}
        void VerifyProfileBinding()
        {
            if(!NativeProfileReady||attemptedBindingContext==BindingContext)return;
            attemptedBindingContext=BindingContext;bindingContext=null;
            try{FirebaseAccountBinding.VerifyOrCreate(Identity,RemoteRewardLedger.ProfileId);bindingContext=BindingContext;}
            catch(Exception error){ProfileStatus="Firebase account binding blocked";Failure(error);}
        }
        internal int AnnouncementAccountGeneration=>generation;
        internal Firebase.Firestore.FirebaseFirestore AnnouncementDatabase()
        {
            if(!ProfileBound||!(gateway is FirebaseGateway sdk))throw new InvalidOperationException("A verified Firebase profile is required.");
            return sdk.VerifiedDatabase(Identity);
        }
        public bool CanClaim=>configuration!=null&&configuration.integrationEnabled&&configuration.authenticationEnabled&&configuration.remoteRewardsEnabled&&Online&&ProfileBound&&!Busy;
        IFirebaseGateway gateway;GooglePlayGamesManager auth;bool stopping,networkBusy,claimBusy,initialized,dirty=true,recoveryChecked,roleLoaded;
        int generation,retries,syncFailures,refreshFailures,recoveryFailures;double nextAuth,nextSync,nextRefresh,nextPoll,nextRecovery;string observedPlayer,observedProfile,installation,cursor,lastSummary;Task initTask;
        double Now=>Time.realtimeSinceStartupAsDouble;
        string Context=>Identity==null?null:Identity.uid+"|"+Identity.playId+"|"+ProfilePaths.PersistentPath+"|"+RemoteRewardLedger.ProfileId;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]static void ResetStatics(){Instance=null;}
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]static void Bootstrap()
        {if(Instance!=null)return;var prefab=Resources.Load<GameObject>("FirebasePlayerService");if(prefab!=null)Instantiate(prefab).name="FirebasePlayerService";}
        void Awake(){if(Instance!=null&&Instance!=this){Destroy(gameObject);return;}Instance=this;DontDestroyOnLoad(gameObject);configuration=configuration!=null?configuration:FirebaseConfiguration.Asset;gateway=new FirebaseGateway();}
        void Start(){CloudPersistenceEvents.Committed+=Committed;Attach();}
        void Committed(bool session){if(!session){dirty=true;nextPendingCount=0;}}
        void Attach()
        {
            if(auth==GooglePlayGamesManager.Instance)return;
            if(auth!=null){auth.AuthenticationStateChanged-=AuthenticationChanged;auth.PlayerIdentityChanged-=IdentityChanged;}
            auth=GooglePlayGamesManager.Instance;
            if(auth!=null){auth.AuthenticationStateChanged+=AuthenticationChanged;auth.PlayerIdentityChanged+=IdentityChanged;}
        }
        void AuthenticationChanged(GooglePlayGamesAuthenticationState state){if(state!=GooglePlayGamesAuthenticationState.Authenticated||observedPlayer!=auth?.PlayerId)IdentityChanged();}
        void IdentityChanged(){bindingContext=attemptedBindingContext=null;generation++;nextPendingCount=0;indexedRevision=-1;claimIndex.Clear();Identity=null;observedPlayer=auth?.IsAuthenticated==true?auth.PlayerId:null;observedProfile=null;Grants.Clear();ServerReceipts.Clear();Role="Player";ProfileStatus="Waiting for a verified player profile";LastSyncUtc="Never";cursor=null;recoveryChecked=roleLoaded=false;lastSummary=null;dirty=true;retries=syncFailures=refreshFailures=recoveryFailures=0;nextAuth=0;gateway.SignOut();AuthenticationStatus="Waiting for verified Play Games identity";Changed?.Invoke();}
        void Update()
        {
            if(stopping||Now<nextPoll)return;nextPoll=Now+.5;Attach();
            if(configuration==null||!configuration.integrationEnabled){InitializationStatus="Disabled";if(Identity!=null)IdentityChanged();return;}
            if(!gateway.Supported){InitializationStatus="Android device only — previews do not access Firebase";return;}
            if(!configuration.authenticationEnabled){if(Identity!=null)IdentityChanged();AuthenticationStatus="Disabled";return;}
            string active=auth?.IsAuthenticated==true?auth.PlayerId:null;
            if(active!=observedPlayer)IdentityChanged();
            if(!Online){Status="Offline. Your game remains available; reconnect to view or claim new rewards.";return;}
            if(Identity==null){if(active!=null&&!networkBusy&&Now>=nextAuth&&retries<=configuration.automaticRetries)Authenticate();return;}
            if(!gateway.IdentityMatches(Identity.uid,Identity.playId,Identity.firebasePlayGamesProviderId)){IdentityChanged();return;}
            VerifyProfileBinding();if(!ProfileBound)return;
            string current=Context;
            if(current!=observedProfile){generation++;observedProfile=current;Grants.Clear();ServerReceipts.Clear();cursor=null;recoveryChecked=false;dirty=true;lastSummary=null;nextSync=nextRefresh=0;Changed?.Invoke();}
            if(Busy)return;
            // Recovery never invents a new reservation. Only the exact persisted operation may resume.
            if(configuration.remoteRewardsEnabled&&!recoveryChecked&&Now>=nextRecovery&&recoveryFailures<=configuration.automaticRetries){recoveryChecked=true;RecoverAcknowledgements();return;}
            if(configuration.profileSynchronizationEnabled&&dirty&&Now>=nextSync&&syncFailures<=configuration.automaticRetries){SyncProfile();return;}
            if(configuration.remoteRewardsEnabled&&Now>=nextRefresh&&refreshFailures<=configuration.automaticRetries&&FindAnyObjectByType<MobileUI>()?.RemoteRewardsRefreshAllowed==true)Fetch(false);
        }
        async Task Wait(Task task)
        {
            if(await Task.WhenAny(task,Task.Delay(TimeSpan.FromSeconds(Math.Max(5,configuration.networkTimeout))))!=task)
            {
                // The SDK request may still finish. Observe late faults without logging
                // credentials; its generation/context must be revalidated before any use.
                _=task.ContinueWith(t=>{var observed=t.Exception;},TaskContinuationOptions.OnlyOnFaulted);
                throw new TimeoutException();
            }
            await task;
        }
        bool Current(int epoch,string context)=>!stopping&&this!=null&&epoch==generation&&context==Context&&ProfileBound&&configuration.integrationEnabled&&configuration.authenticationEnabled;
        string SafeError(Exception error)=>error is InvalidOperationException?error.Message:error is TimeoutException?"Request timed out. Pending claim information is preserved; retry when connected.":"Firebase request failed ("+error.GetType().Name+"). Check connectivity, configuration and Firestore rules.";
        void Failure(Exception error){if(Identity!=null&&FirebaseGateway.AuthenticationExpired(error))IdentityChanged();Status=SafeError(error);if(configuration.developmentLogging&&DevelopmentAllowed)Debug.LogWarning("[Firebase] "+Status);Changed?.Invoke();}
        // Shared dependency task: Messaging does not start another Firebase app or auth flow.
        public Task EnsureDependenciesAsync()
        {
            if(initTask==null||initTask.IsFaulted||initTask.IsCanceled)initTask=gateway.Initialize();
            return initTask;
        }
        public async void Authenticate()
        {
            if(Identity!=null||networkBusy||stopping||configuration==null||!configuration.integrationEnabled||!configuration.authenticationEnabled||!gateway.Supported||auth?.IsAuthenticated!=true||!Online)return;
            networkBusy=true;int epoch=generation;string player=auth.PlayerId;AuthenticationStatus="Authenticating silently";Changed?.Invoke();
            FirebaseAuthenticationDiagnostics.Log("serviceBegin epoch="+epoch+" requested="+FirebaseAuthenticationDiagnostics.Id(player));
            try
            {
                InitializationStatus="Checking dependencies";await Wait(EnsureDependenciesAsync());initialized=true;InitializationStatus="Ready";
                if(stopping||epoch!=generation||auth.PlayerId!=player||!configuration.integrationEnabled||!configuration.authenticationEnabled)return;
                var task=gateway.Authenticate(player);await Wait(task);var identity=await task;
                if(stopping||epoch!=generation||auth?.IsAuthenticated!=true||auth.PlayerId!=player||!configuration.integrationEnabled||!configuration.authenticationEnabled){FirebaseAuthenticationDiagnostics.Log("serviceDiscard epoch="+epoch+" generation="+generation+" playerChanged="+(auth?.PlayerId!=player)+" stopping="+stopping);gateway.SignOut();return;}
                if(identity?.playId!=player||string.IsNullOrEmpty(identity.uid)||!gateway.IdentityMatches(identity.uid,player,identity.firebasePlayGamesProviderId))throw new InvalidOperationException("Firebase account continuity could not be verified.");
                if(string.IsNullOrEmpty(identity.displayName))identity.displayName=auth.DisplayName;
                Identity=identity;bindingContext=attemptedBindingContext=null;VerifyProfileBinding();AuthenticationStatus="Authenticated with Play Games";retries=0;observedProfile=null;dirty=true;
            }
            catch(Exception error){FirebaseAuthenticationDiagnostics.Log("serviceFailure epoch="+epoch+" generation="+generation+" generationChanged="+(epoch!=generation)+" playerChanged="+(auth?.PlayerId!=player)+" active="+FirebaseAuthenticationDiagnostics.Id(auth?.PlayerId)+" errorType="+error.GetType().Name);if(epoch==generation){if(!initialized)InitializationStatus="Unavailable";AuthenticationStatus="Not authenticated";retries++;nextAuth=Now+Math.Min(configuration.maximumRetryDelay,configuration.retryDelay*Math.Pow(2,Math.Min(retries,10)));Failure(error);}}
            finally{networkBusy=false;Changed?.Invoke();}
        }
        public void RetryAuthentication(){if(!DevelopmentAllowed)return;retries=0;nextAuth=0;if(Identity==null)Authenticate();}
        public void SynchronizeProfile(){syncFailures=0;nextSync=0;SyncProfile();}
        async void SyncProfile()
        {
            if(Busy||!ProfileBound||!Online||!configuration.profileSynchronizationEnabled)return;
            networkBusy=true;int epoch=generation;string context=Context;nextSync=Now+Math.Max(30,configuration.profileSyncInterval);
            try
            {
                var summary=FirebasePlayerSummary.Capture(Identity);string fingerprint=JsonUtility.ToJson(summary);
                if(fingerprint==lastSummary&&roleLoaded){dirty=false;return;}
                if(fingerprint!=lastSummary)
                {
                    ProfileStatus="Synchronizing client-reported summary";await Wait(gateway.Synchronize(Identity,summary.Fields()));
                    if(!Current(epoch,context))return;lastSummary=fingerprint;LastSyncUtc=DateTime.UtcNow.ToString("O");ProfileStatus="Synchronized (client-reported)";
                }
                if(!roleLoaded){var role=gateway.Role(Identity.uid);await Wait(role);if(Current(epoch,context)){Role=await role;roleLoaded=true;}}
                syncFailures=0;dirty=JsonUtility.ToJson(FirebasePlayerSummary.Capture(Identity))!=fingerprint;
            }
            catch(Exception error){if(Current(epoch,context)){dirty=true;ProfileStatus="Pending retry";syncFailures++;nextSync=Now+Backoff(syncFailures);Failure(error);}}
            finally{networkBusy=false;Changed?.Invoke();}
        }
        double Backoff(int attempts)=>Math.Min(configuration.maximumRetryDelay,Math.Max(5,configuration.retryDelay)*Math.Pow(2,Math.Min(attempts,10)));
        public void RefreshInbox(){refreshFailures=recoveryFailures=0;nextRecovery=0;recoveryChecked=false;if(Identity==null){retries=0;nextAuth=0;Authenticate();}Fetch(false);}
        public void LoadMore()=>Fetch(true);
        async void Fetch(bool more)
        {
            if(configuration?.remoteRewardsEnabled!=true){Status="Remote rewards are currently disabled.";Changed?.Invoke();return;}
            if(Busy||!ProfileBound||!Online||!configuration.remoteRewardsEnabled){Status="Sign in and finish cloud profile restoration while online to view rewards.";Changed?.Invoke();return;}
            if(more&&!HasMore)return;
            networkBusy=true;int epoch=generation;string context=Context;Status="Loading rewards…";Changed?.Invoke();nextRefresh=Now+Math.Max(30,configuration.rewardRefreshInterval);
            try
            {
                var task=gateway.Rewards(Identity.uid,more?cursor:null);await Wait(task);var page=await task;if(!Current(epoch,context))return;
                if(!more){Grants.Clear();ServerReceipts.Clear();}foreach(var grant in page.grants){Grants.RemoveAll(g=>g.id==grant.id);Grants.Add(grant);}foreach(var receipt in page.receiptStates)ServerReceipts[receipt.Key]=receipt.Value;cursor=page.nextCursor;
                foreach(var pending in RemoteRewardLedger.Claims.Where(c=>c.uid==Identity.uid&&c.profileId==RemoteRewardLedger.ProfileId&&c.state!="acknowledged"))if(!Grants.Any(g=>g.id==pending.rewardId))Grants.Add(pending.grant);
                nextPendingCount=0;refreshFailures=0;Status=Grants.Count==0?"No rewards yet.":"Rewards ready. Choose a reward to view and claim it.";
            }
            catch(Exception error){if(Current(epoch,context)){refreshFailures++;nextRefresh=Now+Backoff(refreshFailures);Failure(error);}}
            finally{networkBusy=false;Changed?.Invoke();}
        }
        string Installation()
        {
            if(installation!=null)return installation;
            string path=Path.Combine(ProfilePaths.DevicePath,"firebase-installation-id-v1.txt");
            if(File.Exists(path)){installation=File.ReadAllText(path);if(!Guid.TryParseExact(installation,"N",out _))throw new InvalidOperationException("Installation identifier needs recovery. Claim reservations have been preserved.");}
            else{installation=Guid.NewGuid().ToString("N");CloudProfileStorage.AtomicText(path,installation);}return installation;
        }
        public Task<bool> Claim(string id)=>ClaimMany(new[]{id});
        public async Task<bool> ClaimAll()
        {
            if(!CanClaim){Status="An online, verified player profile is required.";Changed?.Invoke();return false;}
            // Only this explicit action reads the remaining own-inbox pages. Background
            // refresh stays bounded; Claim All must not silently mean only the first page.
            if(HasMore)
            {
                networkBusy=true;int epoch=generation;string context=Context;Status="Loading remaining rewards…";Changed?.Invoke();
                try
                {
                    int pages=0;
                    while(HasMore)
                    {
                        if(++pages>500)throw new InvalidOperationException("This inbox needs support before claiming further rewards.");
                        var task=gateway.Rewards(Identity.uid,cursor);await Wait(task);var page=await task;if(!Current(epoch,context))return false;
                        foreach(var grant in page.grants){Grants.RemoveAll(g=>g.id==grant.id);Grants.Add(grant);}
                        foreach(var receipt in page.receiptStates)ServerReceipts[receipt.Key]=receipt.Value;cursor=page.nextCursor;
                    }
                }
                catch(Exception error){if(Current(epoch,context))Failure(error);return false;}
                finally{networkBusy=false;nextPendingCount=0;Changed?.Invoke();}
            }
            return await ClaimMany(Grants.Where(g=>(g.enabled&&!g.Expired||PendingIntent(g.id))&&!Delivered(g.id)).Select(g=>g.id).ToArray());
        }
        async Task<bool> ClaimMany(string[] ids)
        {
            if(!CanClaim||ids==null||ids.Length==0){Status="An online, verified player profile and a pending reward are required.";Changed?.Invoke();return false;}
            claimBusy=true;int epoch=generation;string context=Context;bool complete=true;
            try
            {
                foreach(string id in ids.Distinct())
                {
                    if(!Current(epoch,context)||!Online){complete=false;break;}
                    var grant=Grants.FirstOrDefault(g=>g.id==id);if(grant==null||!grant.Valid)throw new InvalidOperationException("Refresh the reward inbox first.");
                    if(!RemoteRewardLedger.Prepare(Identity.uid,Identity.playId,Installation(),grant,out var claim,out var error))throw new InvalidOperationException(error??"Claim intent could not be saved.");
                    if(claim.state=="acknowledged")continue;
                    var reservation=gateway.Reserve(claim);await Wait(reservation);if(!Current(epoch,context))return false;
                    if(!RemoteRewardLedger.Apply(claim,await reservation,out error))throw new InvalidOperationException(error);
                    CloudSaveService.Instance?.RequestSynchronization();
                    ServerReceipts[id]="applied";dirty=true;Status="Reward delivered and saved on this device.";Changed?.Invoke();
                    await Wait(gateway.Acknowledge(claim));if(!Current(epoch,context))return false;
                    if(!RemoteRewardLedger.Acknowledged(claim,out error))throw new InvalidOperationException(error??"Delivery saved; acknowledgement will retry.");
                }
                if(complete){Status="Rewards delivered and saved.";CloudSaveService.Instance?.RequestSynchronization();}
            }
            catch(Exception error){complete=false;if(Current(epoch,context)){recoveryChecked=false;recoveryFailures++;nextRecovery=Now+Backoff(recoveryFailures);Failure(error);}}
            finally{claimBusy=false;Changed?.Invoke();}
            return complete;
        }
        async void RecoverAcknowledgements()
        {
            if(Busy||!ProfileBound||!Online)return;
            var claims=RemoteRewardLedger.Claims.Where(c=>c.uid==Identity.uid&&c.profileId==RemoteRewardLedger.ProfileId&&c.state=="applied").ToArray();
            if(claims.Length==0){recoveryFailures=0;return;}networkBusy=true;int epoch=generation;string context=Context;
            try{foreach(var c in claims){await Wait(gateway.Acknowledge(c));if(!Current(epoch,context))return;if(!RemoteRewardLedger.Acknowledged(c,out var error))throw new InvalidOperationException(error);}recoveryFailures=0;Status="Previously delivered rewards finished synchronization.";CloudSaveService.Instance?.RequestSynchronization();}
            catch(Exception error){if(Current(epoch,context)){Failure(error);recoveryChecked=false;recoveryFailures++;nextRecovery=Now+Backoff(recoveryFailures);}}
            finally{networkBusy=false;Changed?.Invoke();}
        }
        public string Diagnostics()=>!DevelopmentAllowed?"Development diagnostics are unavailable.":"FIREBASE\nInitialization: "+InitializationStatus+"\nAuthentication: "+AuthenticationStatus+"\nFirebase UID: "+(Identity?.uid??"Unavailable")+"\nFirebase provider ID: "+(Identity?.firebasePlayGamesProviderId??"Unavailable")+"\nPlay Games Player ID: "+(auth?.PlayerId??"Unavailable")+"\nRole (server assigned): "+Role+"\nProfile: "+ProfileStatus+"\nLast sync: "+LastSyncUtc+"\nPending (loaded): "+PendingCount+"\nInterrupted/local pending: "+RemoteRewardLedger.Claims.Count(c=>c.state!="acknowledged")+"\n"+string.Join("\n",RemoteRewardLedger.Claims.Where(c=>c.state!="acknowledged").Take(5).Select(c=>c.rewardId+": "+c.state+" / operation "+c.operationId+" / installation "+c.installationId))+"\n"+Status;
        public static bool DevelopmentAllowed
        {
            get{
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                return true;
#else
                return false;
#endif
            }
        }
        void OnApplicationQuit(){stopping=true;generation++;}
        void OnDestroy()
        {if(Instance!=this)return;stopping=true;generation++;CloudPersistenceEvents.Committed-=Committed;if(auth!=null){auth.AuthenticationStateChanged-=AuthenticationChanged;auth.PlayerIdentityChanged-=IdentityChanged;}Changed=null;Instance=null;}
#if UNITY_EDITOR
        public void ConfigureVerification(IFirebaseGateway value,FirebaseIdentity identity)
        {if(!Application.isBatchMode||!ProfilePaths.IsIsolatedRoot(ProfilePaths.EditorTestRoot))throw new InvalidOperationException("Isolated verification required.");gateway=value;Identity=identity;observedPlayer=identity?.playId??auth?.PlayerId;observedProfile=Context;bindingContext=attemptedBindingContext=null;VerifyProfileBinding();}
#endif
    }
}

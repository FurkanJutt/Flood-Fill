using System;
using System.Collections;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using FloodFill.ThreeD.Economy;
using FloodFill.PlatformServices;
using FloodFill.ThreeD;
using FloodFill.ThreeD.PowerUps;
using FloodFill.ThreeD.Achievements;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace FloodFill.CloudSave
{
    [DefaultExecutionOrder(-2050)]
    public sealed class CloudSaveService:MonoBehaviour
    {
        public static CloudSaveService Instance{get;private set;}
        [SerializeField] CloudSaveConfiguration configuration;
        public CloudSaveConfiguration Configuration=>configuration;
        public CloudSyncState State{get;private set;}=CloudSyncState.WaitingForAuthentication;
        public string Status{get;private set;}="Connecting to Google Play Games...";
        public CloudSyncMetadata Metadata{get;private set;}
        public CloudSnapshot Local{get;private set;}
        public CloudSnapshot[] RemoteVersions{get;private set;}=Array.Empty<CloudSnapshot>();
        public bool Busy=>operation!=null||profileReload!=null&&!profileReload.isDone;
        public bool PendingDecision=>Metadata!=null&&(Metadata.restorePending||Metadata.conflictPending);
        public bool StartupDecisionPending=>PendingDecision&&!deferredDecision&&!startupReleased;
        public bool DiscoveryComplete{get;private set;}
        public bool DecisionMayShow=>Available&&!Busy&&Owner==Metadata?.ownerId&&PendingDecision&&!deferredDecision;
        public bool Available=>configuration!=null&&configuration.cloudSavingEnabled&&provider!=null&&provider.Supported;
        public int SerializedBytes{get;private set;}
        public long LocalSaveBytes{get;private set;}
        public int CompressedBytes{get;private set;}
        public double SerializationMilliseconds{get;private set;}
        public event Action Changed;
        public CloudOperationDiagnostics OperationDiagnostics{get;}=new CloudOperationDiagnostics();
        bool inspectRequested;
        public string LocalValidationResult{get;private set;}="Not checked";
        ICloudSaveProvider provider;GooglePlayGamesManager auth;
        readonly System.Random retryRandom=new System.Random();
        string automaticSdkChoice;
        readonly ConcurrentQueue<Action> callbacks=new ConcurrentQueue<Action>();
        AsyncOperation profileReload;
        Coroutine operation;int generation,dirtySerial,decisionSerial=-1;bool stopping,subscribed,sessionOnly=true,sessionCheckpointReady,force,rerun,deferredDecision,startupReleased,networkWasReachable;
        double dirtyAt,nextAttempt,lastUpload=-100000,nextCheckpoint;
        string account,pendingAccount,expectedLocal,expectedRemote,choice;int chosenRemote;
        byte[][] remoteBytes=Array.Empty<byte[]>();
        double Now=>CloudOperationDiagnostics.MonotonicSeconds();
        string Owner=>auth!=null&&auth.IsAuthenticated?auth.PlayerId:null;
        static string PendingPath(int index)=>Path.Combine(ProfilePaths.PersistentPath,"cloud-remote-"+index+".bin");
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics(){Instance=null;}
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] static void Bootstrap()
        {
            if(Instance!=null)return;var prefab=Resources.Load<GameObject>("CloudSaveService");if(prefab!=null)Instantiate(prefab).name="CloudSaveService";
        }
        void Awake()
        {if(Instance!=null&&Instance!=this){Destroy(gameObject);return;}Instance=this;DontDestroyOnLoad(gameObject);configuration=configuration!=null?configuration:CloudSaveConfiguration.Asset;provider=new GooglePlaySavedGamesProvider(Post,ObserveProvider);}
        void Start()
        {
            try{Metadata=CloudProfileStorage.Metadata();CloudProfileStorage.SaveMetadata(Metadata);LoadPending();}
            catch(Exception error){SetState(CloudSyncState.Error,error.Message);return;}
            CloudPersistenceEvents.Committed+=LocalCommitted;subscribed=true;AttachAuthentication();networkWasReachable=Application.internetReachability!=NetworkReachability.NotReachable;nextCheckpoint=Now+(configuration?.sessionCheckpointInterval??60);
            if(!Available){DiscoveryComplete=true;SetState(CloudSyncState.Unsupported,"Cloud backup is available on Android. Progress is saved on this device.");}
        }
        void AttachAuthentication()
        {
            if(auth==GooglePlayGamesManager.Instance)return;
            if(auth!=null){auth.AuthenticationStateChanged-=AuthChanged;auth.PlayerIdentityChanged-=IdentityChanged;}
            auth=GooglePlayGamesManager.Instance;if(auth!=null){auth.AuthenticationStateChanged+=AuthChanged;auth.PlayerIdentityChanged+=IdentityChanged;}
        }
        void AuthChanged(GooglePlayGamesAuthenticationState state)
        {
            if(stopping)return;
            if(!Available){DiscoveryComplete=true;SetState(CloudSyncState.Unsupported,"Cloud backup is available on Android. Progress is saved on this device.");return;}
            if(state==GooglePlayGamesAuthenticationState.Authenticated){IdentityChanged();return;}
            if(Busy)CancelOperation();account=null;
            if(state!=GooglePlayGamesAuthenticationState.Authenticating){DiscoveryComplete=true;SetState(state==GooglePlayGamesAuthenticationState.Offline?CloudSyncState.Offline:CloudSyncState.WaitingForAuthentication,"Progress is saved on this device. Sign in to back it up.");}
        }
        void IdentityChanged()
        {
            string owner=Owner;if(string.IsNullOrEmpty(owner)||owner==account)return;
            CancelOperation();generation++;account=owner;DiscoveryComplete=false;deferredDecision=false;startupReleased=false;nextAttempt=0;
            if(Metadata==null)return;
            if(!string.IsNullOrEmpty(Metadata.ownerId)&&Metadata.ownerId!=owner){pendingAccount=owner;SetState(CloudSyncState.WaitingForSafePoint,"Your Play Games account changed. Waiting to open its separate profile.");return;}
            if(string.IsNullOrEmpty(Metadata.ownerId))
            {
                Metadata.ownerId=owner;
                try{CloudProfileStorage.SaveMetadata(Metadata);}
                catch(Exception error){Metadata.ownerId=null;account=null;Fail("Profile ownership could not be saved: "+error.Message,true);return;}
            }
            force=true;rerun=true;
        }
        void LocalCommitted(bool session)
        {
            if(stopping||Metadata==null)return;dirtySerial++;dirtyAt=Now;sessionOnly&=session;
            if(!Metadata.dirty){Metadata.dirty=true;Persist();}
        }
        void Update()
        {
            while(callbacks.TryDequeue(out var action))try{action();}catch(Exception error){OperationDiagnostics.MarkFailed();CancelOperation();Fail(error.Message);}
            if(stopping||Metadata==null)return;AttachAuthentication();
            if(profileReload!=null&&!profileReload.isDone)return;
            if(Available&&Owner!=account&&!string.IsNullOrEmpty(Owner)&&Now>=nextAttempt&&Metadata.retries<configuration.maximumAutomaticRetries)IdentityChanged();
            if(operation!=null&&OperationDiagnostics.Expired)
            {
                string stage=OperationDiagnostics.Stage;double elapsed=OperationDiagnostics.RequestElapsed;
                OperationDiagnostics.End(true);CancelOperation();
                Fail("Cloud request timed out at "+stage+" after "+elapsed.ToString("F3")+" seconds (configured "+OperationDiagnostics.Timeout.ToString("F3")+" seconds). Progress remains on this device.");
            }
            if(!Busy&&!string.IsNullOrEmpty(pendingAccount)&&Now>=nextAttempt&&Metadata.retries<configuration.maximumAutomaticRetries&&SafeToApply()) {StartOperation(SwitchAccount(pendingAccount),"SwitchAccount");return;}
            if(Available&&Now>=nextCheckpoint)
            {
                nextCheckpoint=Now+configuration.sessionCheckpointInterval;
                var activeGame=FindAnyObjectByType<GameManager>();
                if(activeGame!=null&&activeGame.CloudHasActiveSession){FlushLocal();LocalCommitted(true);sessionCheckpointReady=true;}
            }
            if(!Available||!string.IsNullOrEmpty(pendingAccount)||Busy||ThreeD.Advertisements.AdvertisementService.Instance?.CloudRewardTransactionPending==true)return;
            if(PendingDecision&&decisionSerial!=dirtySerial&&SafeToApply())
            {
                try{FlushLocal();Local=Capture();decisionSerial=dirtySerial;Persist();Changed?.Invoke();}
                catch(Exception error){Fail(error.Message,true);return;}
            }
            bool reachable=Application.internetReachability!=NetworkReachability.NotReachable;
            if(reachable&&!networkWasReachable){auth?.RefreshAfterConnectivityReturns();nextAttempt=0;Metadata.retries=0;force=true;rerun=true;}
            networkWasReachable=reachable;
            if(string.IsNullOrEmpty(Owner))return;
            if(inspectRequested)
            {inspectRequested=false;StartOperation(InspectMetadataRoutine(),"InspectCloudMetadata");return;}
            if(!reachable){SetState(CloudSyncState.Offline,"Offline — progress saved on this device.");return;}
            if(PendingDecision&&!force){if(State==CloudSyncState.WaitingForSafePoint&&SafeToApply())force=true;else return;}
            if(Metadata.retries>=configuration.maximumAutomaticRetries&&!force)return;
            if(Now<nextAttempt)return;
            bool due=force||rerun||Metadata.dirty&&configuration.automaticSynchronization&&Now-dirtyAt>=configuration.debounceSeconds&&Now-lastUpload>=configuration.minimumUploadInterval&&(!sessionOnly||sessionCheckpointReady);
            if(due){force=rerun=false;StartOperation(Synchronize(),"ValidateLocalSnapshot");}
        }
        // Existing profile metadata remains the sole cloud dirty-state authority.
        public void CheckpointForAppUpdate()
        {
            if(Metadata==null)throw new InvalidOperationException("Cloud profile is not initialized.");
            Metadata.dirty=true;dirtySerial++;sessionOnly=false;dirtyAt=Now;
            CloudProfileStorage.SaveMetadata(Metadata);
        }
        public void RequestSynchronization()
        {
            if(!Available){SetState(CloudSyncState.Unsupported,"Cloud backup requires an authenticated Android device.");return;}
            if(string.IsNullOrEmpty(Owner)){auth?.ManuallyAuthenticate();return;}
            Metadata.retries=0;force=true;nextAttempt=0;if(Busy)rerun=true;
        }
        public void InspectMetadata()
        {
            if(!DeveloperAllowed)return;
            if(!Available||string.IsNullOrEmpty(Owner)){Status="Cloud metadata inspection requires an authenticated Android device.";Changed?.Invoke();return;}
            inspectRequested=true;
        }
        IEnumerator InspectMetadataRoutine()
        {
            yield return null;int token=++generation;string owner=Owner;
            if(!(provider is ICloudMetadataInspector inspector)){Fail("This provider does not support read-only metadata inspection.",true);Finish();yield break;}
            CloudMetadataResult result=null;
            try{inspector.Inspect(configuration.Slot,value=>Post(()=>{if(Current(token,owner)&&result==null)result=value;}));}
            catch(Exception error){Fail(error.Message);Finish();yield break;}
            while(result==null){if(!Current(token,owner))yield break;yield return null;}
            if(result.error!=null){Fail(result.error);Finish();yield break;}
            ObserveProvider(new CloudProviderDiagnostic{stage="InspectCloudMetadata",detail="Read-only inspection completed; no open/create/commit performed",freshness=result.freshness,discovery=result.exists?"Slot exists":"Slot absent"});
            Status=result.exists?"Cloud metadata inspected: save found.":"Cloud metadata inspected: no save found.";Changed?.Invoke();Finish();
        }
        public void RetryAuthentication()=>auth?.ManuallyAuthenticate();
        public void DecideLater(){deferredDecision=true;startupReleased=true;Persist();Changed?.Invoke();}
        public void ReopenDecision(){deferredDecision=false;Changed?.Invoke();}
        public void ConfirmSelection(bool device,int remoteIndex,string displayedLocalHash,string displayedRemoteHash)
        {
            if(Busy||!PendingDecision||remoteIndex<0||remoteIndex>=RemoteVersions.Length)return;
            choice=device?"device":"cloud";chosenRemote=remoteIndex;expectedLocal=displayedLocalHash;expectedRemote=displayedRemoteHash;
            force=true;nextAttempt=0;deferredDecision=false;
        }
        public void Post(Action action){if(!stopping)callbacks.Enqueue(action);}
        bool Current(int token,string owner)
        {
            if(stopping||token!=generation)return false;auth?.RefreshAuthenticatedIdentity();return token==generation&&Owner==owner&&Metadata?.ownerId==owner;
        }
        internal static bool CanInitializeEmpty(CloudReadResult read,CloudSyncMetadata metadata,bool pending)
            =>read.error==null&&read.exists&&read.empty&&read.data!=null&&read.data.Length==0&&read.handle!=null&&!read.HasConflict&&!pending&&string.IsNullOrEmpty(metadata.remoteId)&&string.IsNullOrEmpty(metadata.baselineId);
        IEnumerator Synchronize()
        {
            // Yield first so StartCoroutine assigns the operation handle before synchronous fake/SDK callbacks.
            yield return null;int token=++generation;string owner=Owner;
            if(string.IsNullOrEmpty(owner)||Metadata.ownerId!=owner){Finish();yield break;}
            CloudReadResult read=null;CloudSnapshot local=null;int serial=dirtySerial;string selected=choice;choice=null;
            string sdkChoice=automaticSdkChoice;automaticSdkChoice=null;
            if(selected!=null&&remoteBytes.Length==2)
            {
                string a=GooglePlaySavedGamesProvider.ByteHash(remoteBytes[0]),b=GooglePlaySavedGamesProvider.ByteHash(remoteBytes[1]);
                sdkChoice=GooglePlaySavedGamesProvider.ByteHash(remoteBytes[chosenRemote])+"|"+a+"|"+b;
            }
            string captureError=null;
            try{FlushLocal();}catch(Exception error){captureError=error.Message;}
            if(captureError!=null){Fail(captureError,true);Finish();yield break;}
            yield return CaptureAsync((snapshot,error)=>{local=snapshot;captureError=error;});
            if(local==null)
            {
                if(captureError=="changed")rerun=true;
                else{Local=null;yield return InspectRecoveryCloud(token,owner,selected,sdkChoice,captureError);}
                Finish();yield break;
            }
            Local=local;serial=dirtySerial;
            try
            {
                if(configuration.Validate()!=null||CloudProfileStorage.RoutingError!=null)throw new InvalidDataException(configuration.Validate()??CloudProfileStorage.RoutingError);
                Persist();
                if(selected!=null&&local.contentHash!=expectedLocal){choice=null;SetPending(RemoteVersions,remoteBytes,true);Finish();yield break;}
                SetState(CloudSyncState.Checking,"Checking cloud save...");
                AdvanceStage("FetchRemoteMetadata","Remote discovery requested");
                provider.Read(configuration.Slot,sdkChoice,result=>Post(()=>{if(Current(token,owner)&&read==null)read=result;}));
            }
            catch(Exception error){Fail(error.Message);Finish();yield break;}
            while(read==null){if(!Current(token,owner))yield break;yield return null;}
            if(!Current(token,owner))yield break;
            if(read.error!=null){Fail(read.error,read.error.StartsWith("Play Games account changed",StringComparison.Ordinal));Finish();yield break;}
            if(read.empty)
            {
                if(!CanInitializeEmpty(read,Metadata,PendingDecision)){Fail("An existing cloud backup is unexpectedly empty or unreadable. It will not be replaced.",true);Finish();yield break;}
                // Confirmed fresh empty slot, not existing progress. Retain its opened handle.
                read.exists=false;
            }
            if(serial!=dirtySerial)
            {
                yield return CaptureAsync((snapshot,error)=>{local=snapshot;captureError=error;});
                if(local==null){if(captureError=="changed")rerun=true;else Fail(captureError??"Local snapshot unavailable.",true);Finish();yield break;}
                Local=local;serial=dirtySerial;
            }
            CloudSnapshot remote=null,otherVersion=null;
            if(read.exists)
            {
                AdvanceStage("ValidateRemoteSnapshot","Downloaded snapshot validation started");
                var rules=JsonUtility.FromJson<EconomyValues>(JsonUtility.ToJson(EconomyConfig.Values));
                var decode=Background(()=>new[]{CloudSnapshotCodec.Decode(read.data,owner,configuration.maximumExpandedBytes,configuration.maximumCloudBytes,rules),read.HasConflict?CloudSnapshotCodec.Decode(read.conflictData,owner,configuration.maximumExpandedBytes,configuration.maximumCloudBytes,rules):null});
                while(!decode.IsCompleted){if(!Current(token,owner))yield break;yield return null;}
                if(decode.IsFaulted){Fail(decode.Exception.GetBaseException().Message,true);Finish();yield break;}
                remote=decode.Result[0];otherVersion=decode.Result[1];
            }
            try
            {
                if(read.exists)
                {
                    Metadata.remoteId=remote.snapshotId;
                    if(read.HasConflict)
                    {
                        var other=otherVersion;
                        if(remote.contentHash==other.contentHash||other.ancestors.Contains(remote.snapshotId)||remote.ancestors.Contains(other.snapshotId))
                        {
                            var winner=other.ancestors.Contains(remote.snapshotId)?1:0;
                            // Reopen instead of retaining a native conflict resolver in UI state.
                            string a=GooglePlaySavedGamesProvider.ByteHash(read.data),b=GooglePlaySavedGamesProvider.ByteHash(read.conflictData);
                            automaticSdkChoice=(winner==0?a:b)+"|"+a+"|"+b;force=true;
                            Finish();yield break;
                        }
                        SetPending(new[]{remote,other},new[]{read.data,read.conflictData},true);Finish();yield break;
                    }
                }
                else if(PendingDecision||!string.IsNullOrEmpty(Metadata.remoteId))throw new InvalidDataException("The previous cloud save could not be found in fresh metadata. It will not be replaced automatically.");
                DiscoveryComplete=true;
                // Re-capture after a remote read: gameplay may have legitimately advanced during it.
                if(selected!=null)
                {
                    if(local.contentHash!=expectedLocal||remote==null||remote.contentHash!=expectedRemote){SetPending(remote==null?RemoteVersions:new[]{remote},remote==null?remoteBytes:new[]{read.data},true);Finish();yield break;}
                    if(!SafeToApply()){SetPending(new[]{remote},new[]{read.data},true);SetState(CloudSyncState.WaitingForSafePoint,"Waiting for a safe moment to apply your selection.");Finish();yield break;}
                    CloudProfileStorage.PreserveBackup(local,configuration.retainedBackups);CloudProfileStorage.PreserveBackup(remote,configuration.retainedBackups);
                }
                CloudDecision decision=selected=="device"?CloudDecision.Upload:selected=="cloud"?CloudDecision.Restore:CloudConflictPolicy.Compare(local,remote,Metadata);
                if(decision==CloudDecision.Identical){AcceptBaseline(remote,serial,false);Finish();yield break;}
                if(decision==CloudDecision.AskRestore||decision==CloudDecision.Conflict)
                {SetPending(new[]{remote},new[]{read.data},decision==CloudDecision.Conflict);Finish();yield break;}
                if(decision==CloudDecision.Restore)
                {
                    if(!SafeToApply()){SetPending(new[]{remote},new[]{read.data},false);SetState(CloudSyncState.WaitingForSafePoint,"A backup is ready. Waiting for a safe moment to restore it.");Finish();yield break;}
                    Apply(remote);Finish();yield break;
                }
            }
            catch(Exception error){DiscoveryComplete=true;Fail(error.Message,true);Finish();yield break;}
            // Complete-snapshot upload, never per-file uploads.
            byte[] encoded=null;string uploadError=null;bool committed=false;
            AdvanceStage("SerializeSnapshot","Serialization started");
            var encode=Background(()=>
            {
                var watch=System.Diagnostics.Stopwatch.StartNew();byte[] bytes=CloudSnapshotCodec.Encode(local,configuration.compression,configuration.maximumExpandedBytes,configuration.maximumCloudBytes,out int expanded);watch.Stop();return (bytes,expanded,watch.Elapsed.TotalMilliseconds);
            });
            while(!encode.IsCompleted){if(!Current(token,owner))yield break;yield return null;}
            if(encode.IsFaulted){Fail(encode.Exception.GetBaseException().Message,true);Finish();yield break;}
            encoded=encode.Result.bytes;SerializedBytes=encode.Result.expanded;CompressedBytes=encoded.Length;SerializationMilliseconds=encode.Result.TotalMilliseconds;
            AdvanceStage("SerializeSnapshot","Serialization completed; expanded="+SerializedBytes+" compressed="+CompressedBytes+" elapsedMs="+SerializationMilliseconds.ToString("F3"));
            try
            {
                if(ThreeD.Advertisements.AdvertisementService.Instance?.CloudRewardTransactionPending==true){rerun=true;Finish();yield break;}
                AdvanceStage("CommitSnapshot","Upload started");
                SetState(CloudSyncState.Saving,"Saving progress...");
                provider.Commit(configuration.Slot,read.handle,encoded,local.snapshotId,error=>Post(()=>{if(Current(token,owner)&&!committed){uploadError=error;committed=true;}}));
            }
            catch(Exception error){Fail(error.Message,true);Finish();yield break;}
            while(!committed){if(!Current(token,owner))yield break;yield return null;}
            if(uploadError!=null){Fail(uploadError);Finish();yield break;}
            AdvanceStage("CommitSnapshot","Upload callback succeeded; confirmation still required");
            // Commit may have queued an offline write in Play Games. Confirm the exact
            // snapshot through fresh server metadata before reporting a successful backup.
            AdvanceStage("ConfirmRemoteCommit","Fresh read-back confirmation started");
            CloudReadResult confirmation=null;
            provider.Read(configuration.Slot,null,result=>Post(()=>{if(Current(token,owner)&&confirmation==null)confirmation=result;}));
            while(confirmation==null){if(!Current(token,owner))yield break;yield return null;}
            CloudSnapshot confirmed=null;
            if(confirmation.error==null&&confirmation.exists&&!confirmation.HasConflict)
            {
                var rules=JsonUtility.FromJson<EconomyValues>(JsonUtility.ToJson(EconomyConfig.Values));
                var decoded=Background(()=>CloudSnapshotCodec.Decode(confirmation.data,owner,configuration.maximumExpandedBytes,configuration.maximumCloudBytes,rules));
                while(!decoded.IsCompleted){if(!Current(token,owner))yield break;yield return null;}
                if(decoded.IsFaulted){Fail(decoded.Exception.GetBaseException().Message,true);Finish();yield break;}confirmed=decoded.Result;
            }
            try
            {
                if(confirmation.error!=null||!confirmation.exists||confirmation.HasConflict)throw new IOException(confirmation.error??"Cloud changed during upload confirmation; progress is waiting to synchronize.");
                if(confirmed.snapshotId!=local.snapshotId||confirmed.contentHash!=local.contentHash)throw new IOException("A newer cloud state appeared during upload confirmation. It will be inspected before another upload.");
                AdvanceStage("ConfirmRemoteCommit","Exact remote snapshot confirmed");
                lastUpload=Now;Metadata.lastUploadUtc=DateTime.UtcNow.ToString("O");AcceptBaseline(confirmed,serial,true);
            }
            catch(Exception error){Fail(error.Message);}
            Finish();
        }
        IEnumerator InspectRecoveryCloud(int token,string owner,string selection,string sdkChoice,string localError)
        {
            Metadata.lastError="Local save needs recovery: "+localError;Persist();SetState(CloudSyncState.Checking,"Checking whether a valid cloud backup is available for recovery...");
            CloudReadResult read=null;provider.Read(configuration.Slot,sdkChoice,result=>Post(()=>{if(Current(token,owner)&&read==null)read=result;}));
            while(read==null){if(!Current(token,owner))yield break;yield return null;}
            if(read.error!=null||!read.exists){Fail(read.error??"Local save needs recovery and no cloud backup is available. All local files were preserved.",true);yield break;}
            var rules=JsonUtility.FromJson<EconomyValues>(JsonUtility.ToJson(EconomyConfig.Values));
            var decoded=Background(()=>new[]{CloudSnapshotCodec.Decode(read.data,owner,configuration.maximumExpandedBytes,configuration.maximumCloudBytes,rules),read.HasConflict?CloudSnapshotCodec.Decode(read.conflictData,owner,configuration.maximumExpandedBytes,configuration.maximumCloudBytes,rules):null});
            while(!decoded.IsCompleted){if(!Current(token,owner))yield break;yield return null;}
            if(decoded.IsFaulted){Fail(decoded.Exception.GetBaseException().Message,true);yield break;}
            var remote=decoded.Result[0];DiscoveryComplete=true;
            if(read.HasConflict){SetPending(new[]{remote,decoded.Result[1]},new[]{read.data,read.conflictData},true);yield break;}
            if(selection=="cloud"&&remote.contentHash==expectedRemote&&SafeToApply())
            {
                try{Apply(remote);}catch(Exception error){Fail(error.Message,true);}yield break;
            }
            SetPending(new[]{remote},new[]{read.data},false);
        }
        static Task<T> Background<T>(Func<T> work)
        {
            var task=Task.Run(work);
            _=task.ContinueWith(failed=>{var observed=failed.Exception;},TaskContinuationOptions.OnlyOnFaulted);
            return task;
        }
        IEnumerator CaptureAsync(Action<CloudSnapshot,string> completed)
        {
            int capturedSerial=dirtySerial;string root=ProfilePaths.PersistentPath,owner=Metadata.ownerId;
            CloudPayload preferences=null;CloudSyncMetadata staged=null;EconomyValues rules=null;string error=null;
            try
            {
                preferences=CloudSnapshotCodec.CapturePayload(false);
                staged=JsonUtility.FromJson<CloudSyncMetadata>(JsonUtility.ToJson(Metadata));
                rules=JsonUtility.FromJson<EconomyValues>(JsonUtility.ToJson(EconomyConfig.Values));
            }
            catch(Exception exception){error=exception.Message;}
            if(error!=null){completed(null,error);yield break;}
            string applicationVersion=Application.version;int maximumExpanded=configuration.maximumExpandedBytes;
            AdvanceStage("ValidateLocalSnapshot","Local capture/validation started");
            var task=Background(()=>
            {
                preferences.files=CloudSnapshotCodec.ReadFiles(root,maximumExpanded,preferences.files);
                var snapshot=CloudSnapshotCodec.FromPayload(staged,owner,applicationVersion,preferences);
                CloudSnapshotCodec.ValidatePayload(snapshot.payload,rules);return snapshot;
            });
            while(!task.IsCompleted)yield return null;
            if(task.IsFaulted){completed(null,task.Exception.GetBaseException().Message);yield break;}
            if(capturedSerial!=dirtySerial||root!=ProfilePaths.PersistentPath||owner!=Metadata.ownerId){completed(null,"changed");yield break;}
            Metadata.modifiedUtc=staged.modifiedUtc;Metadata.currentHash=staged.currentHash;Metadata.currentId=staged.currentId;Metadata.ancestors=staged.ancestors;Metadata.revision=staged.revision;Metadata.dirty|=staged.dirty;
            LocalSaveBytes=task.Result.payload.files.Sum(file=>(long)System.Text.Encoding.UTF8.GetByteCount(file.json))+task.Result.payload.preferences.Sum(pref=>(long)System.Text.Encoding.UTF8.GetByteCount(pref.value));
            AdvanceStage("ValidateLocalSnapshot","Local validation completed; bytes="+LocalSaveBytes);
            completed(task.Result,null);
        }
        void FlushLocal()
        {
            bool old=CloudPersistenceEvents.Suppressed;CloudPersistenceEvents.Suppressed=true;
            try{FindAnyObjectByType<GameManager>()?.FlushCloudCheckpoint();PowerUpInventory.RecoverPendingSession();AchievementService.Instance?.Flush();PlayerPrefs.Save();}
            finally{CloudPersistenceEvents.Suppressed=old;}
        }
        CloudSnapshot Capture()
        {
            bool old=CloudPersistenceEvents.Suppressed;CloudPersistenceEvents.Suppressed=true;
            try{return CloudSnapshotCodec.Capture(Metadata,Metadata.ownerId,Application.version);}finally{CloudPersistenceEvents.Suppressed=old;}
        }
        void AcceptBaseline(CloudSnapshot snapshot,int capturedSerial,bool uploaded)
        {
            Metadata.baselineId=snapshot.snapshotId;Metadata.baselineHash=snapshot.contentHash;Metadata.remoteId=snapshot.snapshotId;
            if(dirtySerial==capturedSerial){Metadata.currentId=snapshot.snapshotId;Metadata.currentHash=snapshot.contentHash;Metadata.ancestors=snapshot.ancestors.ToList();Metadata.dirty=false;sessionOnly=true;sessionCheckpointReady=false;}
            else Metadata.dirty=true;
            Metadata.restorePending=Metadata.conflictPending=false;Metadata.retries=0;Metadata.lastError=null;Metadata.lastResult=uploaded?"Backup confirmed by fresh server metadata.":"Local and cloud contents match.";
            RemoteVersions=Array.Empty<CloudSnapshot>();remoteBytes=Array.Empty<byte[]>();ClearPendingFiles();Persist();
            SetState(Metadata.dirty?CloudSyncState.Idle:CloudSyncState.UpToDate,Metadata.dirty?"Changes waiting to synchronize.":uploaded?"Progress backed up.":"Up to date.");
            nextCheckpoint=Now+configuration.sessionCheckpointInterval;
        }
        void SetPending(CloudSnapshot[] versions,byte[][] bytes,bool conflict)
        {
            if(versions==null||versions.Length==0)throw new InvalidDataException("No validated cloud snapshot is available for this decision.");
            RemoteVersions=versions;remoteBytes=bytes;decisionSerial=dirtySerial;Metadata.conflictPending=conflict;Metadata.restorePending=!conflict;Metadata.pendingRemoteId=versions[0].snapshotId;Metadata.pendingRemoteHash=versions[0].contentHash;
            for(int i=0;i<bytes.Length;i++)WriteBinary(PendingPath(i),bytes[i]);
            DiscoveryComplete=true;Persist();SetState(conflict?CloudSyncState.Conflict:CloudSyncState.RestoreAvailable,conflict?"Save conflict detected.":"Restore available.");
        }
        void LoadPending()
        {
            if(!PendingDecision||string.IsNullOrEmpty(Metadata.ownerId))return;
            var snapshots=new System.Collections.Generic.List<CloudSnapshot>();var bytes=new System.Collections.Generic.List<byte[]>();
            for(int i=0;i<2;i++)if(File.Exists(PendingPath(i)))
            {var data=File.ReadAllBytes(PendingPath(i));snapshots.Add(CloudSnapshotCodec.Decode(data,Metadata.ownerId,configuration.maximumExpandedBytes,configuration.maximumCloudBytes));bytes.Add(data);}
            RemoteVersions=snapshots.ToArray();remoteBytes=bytes.ToArray();
        }
        static void WriteBinary(string path,byte[] bytes)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));using(var stream=new FileStream(path+".tmp",FileMode.Create,FileAccess.Write,FileShare.None)){stream.Write(bytes,0,bytes.Length);stream.Flush(true);}
            if(File.Exists(path))File.Replace(path+".tmp",path,null);else File.Move(path+".tmp",path);
        }
        void ClearPendingFiles(){for(int i=0;i<2;i++)if(File.Exists(PendingPath(i)))File.Delete(PendingPath(i));}
        public bool SafeToApply()
        {
            var ui=FindAnyObjectByType<MobileUI>();return ui!=null&&ui.CloudSafePoint&&!SceneManager.GetSceneByName("SplashScreen").isLoaded;
        }
        void Apply(CloudSnapshot source)
        {
            CloudSnapshotCodec.Validate(source,Metadata.ownerId);
            if(Local!=null)CloudProfileStorage.PreserveBackup(Local,configuration.retainedBackups);
            else CloudProfileStorage.PreserveRawRecovery(Metadata.ownerId,configuration.retainedBackups,configuration.maximumExpandedBytes);
            CloudProfileStorage.PreserveBackup(source,configuration.retainedBackups);
            var restored=CloudSnapshotCodec.PrepareRestore(source,out var warning);
            var metadata=new CloudSyncMetadata{ownerId=source.ownerId,saveId=source.saveId,installationId=Metadata.installationId,createdUtc=source.createdUtc,modifiedUtc=source.modifiedUtc,currentId=source.snapshotId,currentHash=restored.contentHash,baselineId=source.snapshotId,baselineHash=source.contentHash,ancestors=source.ancestors.ToList(),revision=source.localRevision,lastDownloadUtc=DateTime.UtcNow.ToString("O"),lastResult=warning??"Cloud progress restored.",dirty=restored.contentHash!=source.contentHash};
            string directory=CloudProfileStorage.Stage(restored,metadata,true);FindAnyObjectByType<GameManager>()?.DetachForCloudProfileChange();
            ActivateProfile(directory,()=>{Metadata=metadata;CloudProfileStorage.SaveMetadata(metadata);ReloadRuntime();});Local=restored;RemoteVersions=Array.Empty<CloudSnapshot>();remoteBytes=Array.Empty<byte[]>();startupReleased=true;DiscoveryComplete=true;
            SetState(CloudSyncState.UpToDate,warning??"Progress restored.");CloudProfileStorage.PruneStagedGenerations(configuration.retainedBackups);
        }
        IEnumerator SwitchAccount(string owner)
        {
            yield return null;
            if(!SafeToApply()){Finish();yield break;}
            FindAnyObjectByType<MobileUI>()?.GetComponentInChildren<CloudSaveUI>(true)?.OpenProfileChange();
            try
            {
                bool fresh=false;
                SetState(CloudSyncState.SwitchingProfile,"Opening this account's separate progress...");FlushLocal();Local=Capture();CloudProfileStorage.PreserveBackup(Local,configuration.retainedBackups);Persist();
                if(!CloudProfileStorage.TryAccount(owner,out var directory))
                {
                    var metadata=new CloudSyncMetadata{ownerId=owner,installationId=Metadata.installationId,saveId=Guid.NewGuid().ToString("N"),createdUtc=DateTime.UtcNow.ToString("O")};
                    directory=CloudProfileStorage.Stage(new CloudSnapshot(),metadata,false);fresh=true;
                }
                FindAnyObjectByType<GameManager>()?.DetachForCloudProfileChange();
                ActivateProfile(directory,()=>
                {
                    Metadata=CloudProfileStorage.Metadata();
                    if(Metadata.ownerId!=owner)throw new InvalidDataException("Archived profile account ownership is inconsistent.");
                    if(fresh)ThreeD.Tutorial.TutorialStartup.Store(new ThreeD.Tutorial.TutorialProfile{nextLevel=1,pendingTransition="launch:1"});
                    ReloadRuntime();
                });
                pendingAccount=null;RemoteVersions=Array.Empty<CloudSnapshot>();remoteBytes=Array.Empty<byte[]>();LoadPending();force=true;nextAttempt=Now+1;DiscoveryComplete=false;
            }
            catch(Exception error){Fail(error.Message,true);}
            Finish();
        }
        void ActivateProfile(string directory,Action initialize)
        {
            string previousDirectory=CloudProfileStorage.DirectoryId;var previousMetadata=Metadata;
            try{CloudProfileStorage.Activate(directory);initialize();}
            catch(Exception activationError)
            {
                // A complete old generation remains untouched until activation and runtime refresh succeed.
                try
                {
                    CloudProfileStorage.Activate(previousDirectory);Metadata=previousMetadata;
                    CloudProfileStorage.SaveMetadata(previousMetadata);ReloadRuntime();
                }
                catch(Exception rollbackError)
                {
                    throw new InvalidDataException("Profile activation failed. Recovery generations were preserved; restart the game. "+activationError.Message+" Recovery: "+rollbackError.Message,activationError);
                }
                throw new InvalidDataException("Profile activation failed; the previous local profile was restored. "+activationError.Message,activationError);
            }
        }
        void ReloadRuntime()
        {
            PowerUpInventory.ReloadCloudCache();SessionPersistence.ReloadCloudCache();LevelProgression.Reload();AchievementService.Instance?.ReloadCloudProfile();
            ThreeD.Tutorial.TutorialStartup.Capture();
            profileReload=SceneManager.LoadSceneAsync("FloodFill3DDemo",LoadSceneMode.Single);
        }
        void Persist(){try{if(Metadata!=null)CloudProfileStorage.SaveMetadata(Metadata);}catch(Exception error){SetState(CloudSyncState.Error,"Local synchronization metadata could not be saved: "+error.Message);}}
        void SetState(CloudSyncState state,string text){if(State==state&&Status==text)return;State=state;Status=text;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if(configuration!=null&&configuration.diagnosticLogging)Debug.Log("[CloudSave] "+state+": "+CloudOperationDiagnostics.Safe(text));
#endif
            Changed?.Invoke();}
        void Fail(string message,bool permanent=false)
        {
            LogOperation("Failure: "+message);OperationDiagnostics.MarkFailed();
            DiscoveryComplete=true;if(Metadata==null){SetState(CloudSyncState.Error,message);return;}
            Metadata.dirty=true;Metadata.lastError=message;Metadata.lastResult="Synchronization did not complete.";Metadata.retries++;
            nextAttempt=Now+Math.Min(configuration.maximumRetrySeconds,configuration.initialRetrySeconds*Math.Pow(2,Math.Min(10,Metadata.retries-1)))*(.9+retryRandom.NextDouble()*.2);
            if(permanent)Metadata.retries=configuration.maximumAutomaticRetries;
            LogOperation("Retry reason="+message+"; next retry in "+Math.Max(0,nextAttempt-Now).ToString("F3")+"s");
            Persist();SetState(permanent?CloudSyncState.Error:CloudSyncState.RetryLater,permanent?message:"Unable to synchronize. Will retry later.");
        }
        void StartOperation(IEnumerator routine,string stage)
        {
            if(Busy||OperationDiagnostics.Active)return;
            // Start the deadline before StartCoroutine can yield or invoke any callback.
            OperationDiagnostics.Begin(configuration.requestTimeout,stage);
            LogOperation("Operation started; monotonicStart="+OperationDiagnostics.StartedAt.ToString("F3"));
            operation=StartCoroutine(routine);
        }
        void AdvanceStage(string stage,string detail)
        {OperationDiagnostics.Advance(stage);LogOperation(detail);}
        void ObserveProvider(CloudProviderDiagnostic value)
        {
            if(!OperationDiagnostics.Active)return;
            OperationDiagnostics.Observe(value);
            LogOperation(value.detail+(value.sdkStatus==null?"":" status="+value.sdkStatus)+(value.exceptionType==null?"":" exception="+value.exceptionType+" message="+value.exceptionMessage));
        }
        void LogOperation(string detail)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if(configuration?.diagnosticLogging==true)Debug.Log("[CloudSave] Op="+OperationDiagnostics.OperationId+" Stage="+OperationDiagnostics.Stage+" elapsed="+OperationDiagnostics.Elapsed.ToString("F3")+"s requestElapsed="+OperationDiagnostics.RequestElapsed.ToString("F3")+"s timeout="+OperationDiagnostics.Timeout.ToString("F3")+"s "+CloudOperationDiagnostics.Safe(detail));
#endif
        }
        void Finish(){LogOperation("Operation completed");OperationDiagnostics.End();operation=null;}
        void CancelOperation(){generation++;provider?.Cancel();if(operation!=null)StopCoroutine(operation);operation=null;LogOperation("Operation canceled; stale callbacks rejected");OperationDiagnostics.End();}
        void OnApplicationPause(bool paused)
        {
            if(Metadata==null)return;
            if(paused){try{FlushLocal();Metadata.dirty=true;Persist();}catch(Exception error){Fail(error.Message);}force=true;}
            else{auth?.RefreshAuthenticatedIdentity();nextAttempt=0;Metadata.retries=0;force=true;}
        }
        void OnApplicationFocus(bool focused){if(focused){auth?.RefreshAuthenticatedIdentity();if(Metadata!=null){Metadata.retries=0;nextAttempt=0;force=true;}}}
        void OnApplicationQuit(){stopping=true;Persist();}
        void OnDestroy()
        {
            if(Instance!=this)return;stopping=true;CancelOperation();if(subscribed)CloudPersistenceEvents.Committed-=LocalCommitted;
            if(auth!=null){auth.AuthenticationStateChanged-=AuthChanged;auth.PlayerIdentityChanged-=IdentityChanged;}Instance=null;
        }
        public static IEnumerator WaitForStartupDiscovery()
        {
            var service=Instance;if(service==null||!service.Available)yield break;double deadline=CloudOperationDiagnostics.MonotonicSeconds()+service.configuration.startupDiscoveryTimeout;
            while(!service.DiscoveryComplete&&CloudOperationDiagnostics.MonotonicSeconds()<deadline)yield return null;
            if(!service.DiscoveryComplete){service.startupReleased=true;yield break;}
            while(service.StartupDecisionPending)yield return null;
        }
        public void ValidateLocal()
        {
            if(!DeveloperAllowed)return;
            try
            {
                // Validate independently: no provider/authentication call, no network error or retry mutation.
                FlushLocal();var candidate=Capture();CloudSnapshotCodec.ValidatePayload(candidate.payload);Local=candidate;
                LocalValidationResult="Valid";Status="Local save validated.";Changed?.Invoke();
            }
            catch(Exception error){LocalValidationResult=CloudOperationDiagnostics.Safe(error.Message);Changed?.Invoke();}
        }
        public void ExportDiagnosticBackup(){if(!DeveloperAllowed)return;try{FlushLocal();Local=Capture();CloudProfileStorage.PreserveBackup(Local,configuration.retainedBackups);SetState(State,"Recovery backup exported to this device's cloud-profiles-v1/backups folder.");}catch(Exception error){Fail(error.Message,true);}}
        public bool DeveloperAllowed{
            get{
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                return true;
#else
                return false;
#endif
            }
        }
        public string Diagnostics()=>"SDK: installed Google Play Games 2.3.0\nAuthentication: "+auth?.State+"\nPlayer: "+Owner+"\nProfile owner: "+Metadata?.ownerId+"\nSlot: "+configuration?.Slot+"\nRevision: "+Metadata?.revision+"\nLocal snapshot: "+Metadata?.currentId+"\nBaseline: "+Metadata?.baselineId+"\nRemote: "+Metadata?.remoteId+"\nSchema: 1\nLocal data: "+LocalSaveBytes+" bytes\nSerialized: "+SerializedBytes+" bytes; compressed: "+CompressedBytes+" bytes\nSerialization: "+SerializationMilliseconds.ToString("0.00")+" ms\nState: "+State+"; dirty: "+Metadata?.dirty+"\nLast upload: "+Metadata?.lastUploadUtc+"\nLast download: "+Metadata?.lastDownloadUtc+"\nResult: "+Metadata?.lastResult+"\nError: "+Metadata?.lastError+"\nRetries: "+Metadata?.retries+"\nOperation: "+OperationDiagnostics.OperationId+" / "+OperationDiagnostics.Stage+"\nLast failed stage: "+OperationDiagnostics.FailedStage+"\nTimeout: "+configuration?.requestTimeout+" s; request: "+OperationDiagnostics.RequestElapsed.ToString("F3")+" s; operation: "+OperationDiagnostics.Elapsed.ToString("F3")+" s\nSDK status: "+OperationDiagnostics.SdkStatus+"\nNative exception: "+OperationDiagnostics.ExceptionType+"\nNative message: "+OperationDiagnostics.ExceptionMessage+"\nIdentity: "+OperationDiagnostics.Identity+"\nMetadata freshness: "+OperationDiagnostics.Freshness+"\nMetadata result: "+OperationDiagnostics.Discovery+"\nLocal validation: "+LocalValidationResult+"\nNext retry: "+Math.Max(0,nextAttempt-Now).ToString("F1")+" s\nRestore pending: "+Metadata?.restorePending+"; conflict pending: "+Metadata?.conflictPending;
#if UNITY_EDITOR
        internal void ConfigureVerification(ICloudSaveProvider fake,string owner)
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new InvalidOperationException();CancelOperation();provider=fake;account=owner;Metadata.ownerId=owner;Metadata.retries=0;nextAttempt=0;
        }
#endif
    }
}

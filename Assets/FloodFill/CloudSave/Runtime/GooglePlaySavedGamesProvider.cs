using System;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using GooglePlayGames;
using GooglePlayGames.BasicApi;
using GooglePlayGames.BasicApi.SavedGame;
#endif
namespace FloodFill.CloudSave
{
    /// <summary>The SDK is reused as installed. No new native dependency or alternative resolver.</summary>
    public sealed class GooglePlaySavedGamesProvider:ICloudSaveProvider,ICloudMetadataInspector
    {
        readonly Action<Action> dispatch;readonly Action<CloudProviderDiagnostic> diagnostics;int generation;
        public GooglePlaySavedGamesProvider(Action<Action> mainThread,Action<CloudProviderDiagnostic> observer=null){dispatch=mainThread;diagnostics=observer;}
        void Trace(string stage,string detail,string status=null)
        {diagnostics?.Invoke(new CloudProviderDiagnostic{stage=stage,detail=detail,sdkStatus=status});}
        public void Inspect(string slot,Action<CloudMetadataResult> completed)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            Cancel();int operation=generation;
            ProbeFreshMetadata(slot,(error,fresh)=>{if(operation==generation)completed(new CloudMetadataResult{error=error,exists=fresh?.exists==true,freshness=error==null?"Fresh":"Unconfirmed"});});
#else
            completed(new CloudMetadataResult{error="Google Play Saved Games requires an authenticated Android device.",freshness="Unavailable"});
#endif
        }
        public bool Supported{
            get{
#if UNITY_ANDROID && !UNITY_EDITOR
                return true;
#else
                return false;
#endif
            }
        }
        public void Cancel()
        {
            generation++;
#if UNITY_ANDROID && !UNITY_EDITOR
            foreach(var request in nativeRequests.ToArray())request.Cancel();
#endif
        }
        public void Read(string slot,string chosenConflictChecksum,Action<CloudReadResult> completed)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            Cancel();int operation=generation;bool finished=false;
            Action<CloudReadResult> finish=result=>{if(operation!=generation||finished)return;finished=true;completed(result);};
            ProbeFreshMetadata(slot,(error,fresh)=>{
                if(operation!=generation)return;
                if(error!=null){finish(new CloudReadResult{error=error});return;}
                if(!fresh.exists){finish(new CloudReadResult{exists=false});return;}
                Open(slot,operation,chosenConflictChecksum,fresh,finish);
            });
#else
            completed(new CloudReadResult{error="Google Play Saved Games requires an authenticated Android device."});
#endif
        }
        public void Commit(string slot,object handle,byte[] data,string snapshotId,Action<string> completed)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            int operation=generation;
            Action<ISavedGameMetadata> commit=metadata=>{
                if(operation!=generation)return;
                var update=new SavedGameMetadataUpdate.Builder().WithUpdatedDescription("Flood Fill snapshot "+snapshotId).Build();
                Trace("CommitSnapshot","SDK commit initiated");
                PlayGamesPlatform.Instance.SavedGame.CommitUpdate(metadata,update,data,(status,_)=>{if(operation==generation){Trace("CommitSnapshot","SDK callback completed",status.ToString());completed(status==SavedGameRequestStatus.Success?null:"Saved Games commit: "+status);}});
            };
            if(handle is ISavedGameMetadata opened&&opened.IsOpen)
            {
                VerifyNativeIdentity(error=>{if(operation!=generation)return;if(error!=null){completed(error);return;}commit(opened);});return;
            }
            // Creation is used only after a fresh absence check. Recheck again here:
            // a second device may have created a slot while this device prepared data.
            ProbeFreshMetadata(slot,(error,fresh)=>{
                if(operation!=generation)return;
                if(error!=null||fresh.exists){completed(error??"Cloud save changed before creation; rediscovery required.");return;}
                Trace("OpenSnapshot","SDK create-open initiated only after fresh absence");
                PlayGamesPlatform.Instance.SavedGame.OpenWithManualConflictResolution(slot,DataSource.ReadNetworkOnly,true,(resolver,a,bytesA,b,bytesB)=>{
                    if(operation!=generation)return;
                    completed("Cloud save changed during creation; conflict must be inspected first.");generation++;
                },(status,metadata)=>{
                    if(operation!=generation)return;
                    Trace("OpenSnapshot","SDK callback completed",status.ToString());
                    if(status!=SavedGameRequestStatus.Success){completed("Saved Games open: "+status);return;}
                    Trace("ReadSnapshot","SDK read initiated (creation race check)");
                    PlayGamesPlatform.Instance.SavedGame.ReadBinaryData(metadata,(read,bytes)=>{
                        if(operation!=generation)return;
                        Trace("ReadSnapshot","SDK callback completed",read.ToString());
                        if(read!=SavedGameRequestStatus.Success){completed("Saved Games creation verification read: "+read);return;}
                        var checkedRead=OpenedContents(true,bytes,metadata,true,metadata.Description);
                        if(checkedRead.error!=null){completed(checkedRead.error);return;}
                        if(!checkedRead.empty){completed("Cloud save is no longer empty; rediscovery required.");return;}
                        commit(metadata);
                    });
                });
            });
#else
            completed("Google Play Saved Games is unavailable on this platform.");
#endif
        }
        // SDK 2.3.0 AndroidJavaConverter constructs a UTC epoch without DateTimeKind.Utc.
        // An Unspecified value here is UTC, not the device's local wall clock.
        internal static long SdkUnixMilliseconds(DateTime value)
        {
            if(value.Kind==DateTimeKind.Unspecified)value=DateTime.SpecifyKind(value,DateTimeKind.Utc);
            return new DateTimeOffset(value.ToUniversalTime()).ToUnixTimeMilliseconds();
        }
        internal static bool MetadataMatches(long nativeMilliseconds,string nativeDescription,DateTime sdkTimestamp,string sdkDescription)
            =>nativeMilliseconds==SdkUnixMilliseconds(sdkTimestamp)&&string.Equals(nativeDescription??"",sdkDescription??"",StringComparison.Ordinal);
        internal static CloudReadResult OpenedContents(bool readSucceeded,byte[] data,object handle,bool metadataMatches,string description)
        {
            if(!readSucceeded)return new CloudReadResult{error="Saved Games binary read failed; remote state is unknown."};
            if(data==null)return new CloudReadResult{error="Saved Games returned no binary data; remote state is unknown."};
            if(!metadataMatches)return new CloudReadResult{error="Cloud metadata changed during read; retrying discovery is required."};
            if(data.Length==0&&!string.IsNullOrEmpty(description))return new CloudReadResult{error="Cloud snapshot data is empty but its metadata describes existing content. Backup preserved."};
            return new CloudReadResult{exists=true,empty=data.Length==0,data=data,handle=handle};
        }
#if UNITY_ANDROID && !UNITY_EDITOR
        sealed class FreshMetadata {public bool exists;public string description;public long modified;}
        // Installed v2.3.0's ReadNetworkOnly can fall back to cache, and its C# wrapper
        // discards AnnotatedData.isStale(). Inspect that flag before treating a slot as
        // absent or permitting any write. This bridge uses the SDK's existing Java API.
        void ProbeFreshMetadata(string slot,Action<string,FreshMetadata> completed)
        {
            VerifyNativeIdentity(error=>{if(error!=null)completed(error,null);else LoadFreshMetadata(slot,completed);});
        }
        readonly List<NativeTaskRequest> nativeRequests=new List<NativeTaskRequest>();
        void RegisterNative(string stage,string method,Func<AndroidJavaObject> create,Action<AndroidJavaObject> success,Action<string> failure)
        {
            Trace(stage,"Native request initiated: "+method);
            NativeTaskRequest request=null;
            try
            {
                if(nativeRequests.Count>=16)throw new InvalidOperationException("Previous native requests have not completed. Close and reopen the game before retrying.");
                request=new NativeTaskRequest(this,generation,stage,create(),success,failure);
                nativeRequests.Add(request);request.Register();Trace(stage,"Native OnCompleteListener registered and retained");
            }
            catch(Exception error)
            {
                request?.Dispose();NativeError(stage,error,failure);
            }
        }
        void NativeError(string stage,Exception error,Action<string> failed)
        {
            string type=error is NativeFailure native?native.type:error.GetType().Name;
            string message=CloudOperationDiagnostics.Safe(error.Message);
            string status=error is NativeFailure n?n.code:null;
            diagnostics?.Invoke(new CloudProviderDiagnostic{stage=stage,detail="Native request failed",exceptionType=type,exceptionMessage=message,sdkStatus=status,identity=stage=="VerifyNativeIdentity"?"Unconfirmed":null,freshness=stage=="FetchRemoteMetadata"?"Unconfirmed":null,discovery=stage=="FetchRemoteMetadata"?"Request failed":null});
            failed(stage+": "+type+": "+message+(status==null?"":" (API status "+status+")"));
        }
        sealed class NativeFailure:Exception
        {
            public readonly string type,code;
            public NativeFailure(string name,string message,string status):base(message){type=name;code=status;}
        }
        static void EnsureTaskSucceeded(AndroidJavaObject task)
        {
            if(task.Call<bool>("isSuccessful"))return;
            if(task.Call<bool>("isCanceled"))throw new NativeFailure("Canceled","Android Task was canceled.","Canceled");
            using(var exception=task.Call<AndroidJavaObject>("getException"))
            {
                if(exception==null)throw new NativeFailure("NativeTaskFailure","Android Task failed without an exception.","Unavailable");
                string type;using(var klass=exception.Call<AndroidJavaObject>("getClass"))type=klass.Call<string>("getName");
                string message=exception.Call<string>("getMessage"),status=null;
                using(var apiException=new AndroidJavaClass("com.google.android.gms.common.api.ApiException"))
                    if(AndroidJNI.IsInstanceOf(exception.GetRawObject(),apiException.GetRawClass()))status=exception.Call<int>("getStatusCode").ToString(System.Globalization.CultureInfo.InvariantCulture);
                throw new NativeFailure(type,message??"Android Task failed.",status);
            }
        }
        [UnityEngine.Scripting.Preserve]
        sealed class NativeTaskProxy:AndroidJavaProxy
        {
            readonly NativeTaskRequest request;
            public NativeTaskProxy(NativeTaskRequest owner):base("com.google.android.gms.tasks.OnCompleteListener"){request=owner;}
            [UnityEngine.Scripting.Preserve]
            public void onComplete(AndroidJavaObject task)=>request.Deliver(task);
        }
        sealed class NativeTaskRequest:IDisposable
        {
            readonly GooglePlaySavedGamesProvider owner;readonly int generation;readonly string stage;
            readonly Action<AndroidJavaObject> success;readonly Action<string> failure;
            readonly CloudCallbackGate gate;AndroidJavaObject task;NativeTaskProxy proxy;bool disposed;
            public NativeTaskRequest(GooglePlaySavedGamesProvider provider,int token,string name,AndroidJavaObject nativeTask,Action<AndroidJavaObject> ok,Action<string> fail)
            {owner=provider;generation=token;stage=name;task=nativeTask;success=ok;failure=fail;gate=new CloudCallbackGate(token);proxy=new NativeTaskProxy(this);}
            public void Register(){using(task.Call<AndroidJavaObject>("addOnCompleteListener",proxy)){};}
            public void Deliver(AndroidJavaObject callbackTask)
            {
                if(disposed){callbackTask.Dispose();return;}
                // Retain the callback wrapper until main-thread processing, then dispose it exactly once.
                owner.dispatch(()=>
                {
                    using(callbackTask)
                    {
                        try
                        {
                            if(!gate.TryComplete(owner.generation))return;
                            owner.Trace(stage,"Native callback completed; successful="+callbackTask.Call<bool>("isSuccessful"));
                            EnsureTaskSucceeded(callbackTask);success(callbackTask);
                        }
                        catch(Exception error){owner.NativeError(stage,error,failure);}
                        finally{Dispose();}
                    }
                });
            }
            public void Cancel()
            {
                // Google Tasks do not expose listener removal/cancel. Keep a bounded inert proxy
                // until its callback arrives, so a late Java callback never targets a collected proxy.
                gate.Cancel();task?.Dispose();task=null;
            }
            public void Dispose()
            {
                if(disposed)return;disposed=true;gate.Cancel();owner.nativeRequests.Remove(this);task?.Dispose();task=null;proxy=null;
            }
        }
        void LoadFreshMetadata(string slot,Action<string,FreshMetadata> completed)
        {
            RegisterNative("FetchRemoteMetadata","SnapshotsClient.load(true)",()=>
            {
                using(var unity=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using(var activity=unity.GetStatic<AndroidJavaObject>("currentActivity"))
                using(var games=new AndroidJavaClass("com.google.android.gms.games.PlayGames"))
                using(var client=games.CallStatic<AndroidJavaObject>("getSnapshotsClient",activity))return client.Call<AndroidJavaObject>("load",true);
            },task=>
            {
                var fresh=new FreshMetadata();
                using(var annotated=task.Call<AndroidJavaObject>("getResult"))
                {
                    bool stale=annotated.Call<bool>("isStale");
                    diagnostics?.Invoke(new CloudProviderDiagnostic{stage="FetchRemoteMetadata",detail="Native metadata freshness received",freshness=stale?"Stale — rejected":"Fresh"});
                    using(var buffer=annotated.Call<AndroidJavaObject>("get"))
                    {
                        try
                        {
                            if(stale)throw new InvalidOperationException("Saved Games returned stale metadata; remote absence is not established.");
                            int count=buffer.Call<int>("getCount");
                            for(int i=0;i<count;i++)using(var item=buffer.Call<AndroidJavaObject>("get",i))
                                if(item.Call<string>("getUniqueName")==slot){fresh.exists=true;fresh.description=item.Call<string>("getDescription");fresh.modified=item.Call<long>("getLastModifiedTimestamp");break;}
                        }
                        finally{buffer.Call("release");}
                    }
                }
                diagnostics?.Invoke(new CloudProviderDiagnostic{stage="FetchRemoteMetadata",detail="Remote discovery completed",discovery=fresh.exists?"Slot exists (fresh)":"Slot absent (fresh)",sdkStatus="Native Task Success"});
                completed(null,fresh);
            },error=>completed(error,null));
        }
        void VerifyNativeIdentity(Action<string> completed)
        {
            string expected;
            try{expected=PlayGamesPlatform.Instance.GetUserId();}
            catch(Exception error){NativeError("VerifyNativeIdentity",error,completed);return;}
            RegisterNative("VerifyNativeIdentity","PlayersClient.getCurrentPlayer(true)",()=>
            {
                using(var unity=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using(var activity=unity.GetStatic<AndroidJavaObject>("currentActivity"))
                using(var games=new AndroidJavaClass("com.google.android.gms.games.PlayGames"))
                using(var client=games.CallStatic<AndroidJavaObject>("getPlayersClient",activity))return client.Call<AndroidJavaObject>("getCurrentPlayer",true);
            },task=>
            {
                using(var annotated=task.Call<AndroidJavaObject>("getResult"))
                {
                    if(annotated.Call<bool>("isStale"))throw new InvalidOperationException("Fresh player identity unavailable; cloud changes are suspended.");
                    using(var player=annotated.Call<AndroidJavaObject>("get"))
                    {
                        bool match=CloudOperationDiagnostics.SamePlayer(expected,player.Call<string>("getPlayerId"));
                        diagnostics?.Invoke(new CloudProviderDiagnostic{stage="VerifyNativeIdentity",detail="Compared SDK Player.getPlayerId with fresh Player.getPlayerId",identity=match?"Match (same Player.getPlayerId namespace)":"Mismatch — blocked",sdkStatus="Native Task Success"});
                        completed(match?null:"Play Games account changed. Close and reopen the game to refresh the platform session before synchronizing.");
                    }
                }
            },error=>completed(error));
        }
        void Open(string slot,int operation,string choice,FreshMetadata fresh,Action<CloudReadResult> completed)
        {
            Trace("OpenSnapshot","SDK open initiated");
            PlayGamesPlatform.Instance.SavedGame.OpenWithManualConflictResolution(slot,DataSource.ReadNetworkOnly,true,(resolver,a,dataA,b,dataB)=>{
                if(operation!=generation)return;
                Trace("OpenSnapshot","SDK conflict callback completed","Conflict");
                string hashA=ByteHash(dataA),hashB=ByteHash(dataB);
                var expected=(choice??"").Split('|');
                if(expected.Length==3&&(expected[1]==hashA&&expected[2]==hashB||expected[1]==hashB&&expected[2]==hashA)&&(expected[0]==hashA||expected[0]==hashB)){resolver.ChooseMetadata(expected[0]==hashA?a:b);return;}
                // Do not keep a resolver in UI state. Candidate data is retained locally;
                // the slot is reopened and hashes revalidated after the player decides.
                completed(new CloudReadResult{exists=true,data=dataA,conflictData=dataB});
            },(status,metadata)=>{
                if(operation!=generation)return;
                Trace("OpenSnapshot","SDK callback completed",status.ToString());
                if(status!=SavedGameRequestStatus.Success){completed(new CloudReadResult{error="Saved Games open: "+status});return;}
                DateTime sdkTimestamp=metadata.LastModifiedTimestamp;string description=metadata.Description;
                bool matches=!string.IsNullOrEmpty(choice)||MetadataMatches(fresh.modified,fresh.description,sdkTimestamp,description);
                Trace("OpenSnapshot","Metadata comparison: nativeMs="+fresh.modified+" sdkUtcMs="+SdkUnixMilliseconds(sdkTimestamp)+" sdkKind="+sdkTimestamp.Kind+" descriptionEqual="+string.Equals(fresh.description??"",description??"",StringComparison.Ordinal)+" match="+matches);
                // Read the opened snapshot before classifying empty/data/error. A changed timestamp
                // still prevents writes, while an SDK representation difference no longer does.
                Trace("ReadSnapshot","SDK read initiated");
                PlayGamesPlatform.Instance.SavedGame.ReadBinaryData(metadata,(read,data)=>{
                    if(operation!=generation)return;
                    Trace("ReadSnapshot","SDK callback completed",read.ToString());
                    completed(read==SavedGameRequestStatus.Success?OpenedContents(true,data,metadata,matches,description):new CloudReadResult{error="Saved Games read: "+read});
                });
            });
        }
#endif
        public static string ByteHash(byte[] bytes)
        {if(bytes==null)return "";using(var sha=System.Security.Cryptography.SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();}
    }
}

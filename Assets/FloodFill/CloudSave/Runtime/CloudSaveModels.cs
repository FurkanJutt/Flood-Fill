using System;
using System.Collections.Generic;
using UnityEngine;
namespace FloodFill.CloudSave
{
    [CreateAssetMenu(menuName="Flood Fill/Cloud Save Configuration")]
    public sealed class CloudSaveConfiguration:ScriptableObject
    {
        public const string PrimarySlot="floodfill_player_save";
        public bool cloudSavingEnabled=true,automaticSynchronization=true,compression=true,diagnosticLogging=true;
        [SerializeField,HideInInspector] string primarySlot=PrimarySlot;
        public string Slot=>primarySlot;
        [Min(1)] public float debounceSeconds=5,minimumUploadInterval=15,sessionCheckpointInterval=60;
        [Min(1)] public float startupDiscoveryTimeout=8,requestTimeout=40,initialRetrySeconds=5,maximumRetrySeconds=300;
        [Range(1,12)] public int maximumAutomaticRetries=6;
        [Range(100000,3000000)] public int maximumCloudBytes=3000000;
        [Range(1000000,64000000)] public int maximumExpandedBytes=32000000;
        [Range(2,8)] public int retainedBackups=3;
        public string Validate()=>primarySlot!=PrimarySlot?"Primary slot differs from the established slot. Restore the configured slot before syncing.":maximumCloudBytes>3000000||maximumExpandedBytes<maximumCloudBytes||debounceSeconds<1||requestTimeout<1||maximumAutomaticRetries<1?"Invalid cloud save limits.":null;
        public static CloudSaveConfiguration Asset=>Resources.Load<CloudSaveConfiguration>("CloudSaveConfiguration");
    }
    [Serializable] public sealed class CloudEntry {public string name,json;}
    [Serializable] public sealed class CloudPreference {public string key,value;public bool integer;}
    [Serializable] public sealed class CloudPayload {public List<CloudEntry> files=new List<CloudEntry>();public List<CloudPreference> preferences=new List<CloudPreference>();public List<string> completedAchievementIds=new List<string>();}
    [Serializable] public sealed class CloudSummary
    {
        public int completedLevels,earnedStars,completedAchievements;public long coins,diamonds;
        public bool meaningful,tutorialCompleted;public string modifiedUtc;
        public string Display(bool currency=true)=>$"Levels: {completedLevels:N0}   Stars: {earnedStars:N0}\n"+(currency?$"Coins: {coins:N0}   Diamonds: {diamonds:N0}\n":"")+$"Achievements: {completedAchievements:N0}\nSaved: {DateLabel(modifiedUtc)}";
        static string DateLabel(string utc)=>DateTime.TryParse(utc,out var date)?date.ToLocalTime().ToString("g"):"Not backed up yet";
    }
    [Serializable] public sealed class CloudSnapshot
    {
        public int schemaVersion=1;public string saveId,snapshotId,parentId,ownerId,installationId,createdUtc,modifiedUtc,applicationVersion,checksum,contentHash;
        public long localRevision;public List<string> ancestors=new List<string>();public CloudSummary summary=new CloudSummary();public CloudPayload payload=new CloudPayload();
    }
    [Serializable] public sealed class CloudSyncMetadata
    {
        public int version=1;public string ownerId,saveId,installationId,createdUtc,modifiedUtc,currentId,currentHash,baselineId,baselineHash,lastUploadUtc,lastDownloadUtc,remoteId,lastResult,lastError;
        public List<string> ancestors=new List<string>();public long revision;public bool dirty=true,restorePending,conflictPending;
        public int retries;public string pendingRemoteId,pendingRemoteHash;
    }
    public enum CloudSyncState {Unsupported,WaitingForAuthentication,Offline,Idle,Checking,Saving,UpToDate,RestoreAvailable,Conflict,WaitingForSafePoint,RetryLater,Error,SwitchingProfile}
    public enum CloudDecision {Identical,Upload,Restore,AskRestore,Conflict}
    public static class CloudConflictPolicy
    {
        public static CloudDecision Compare(CloudSnapshot local,CloudSnapshot remote,CloudSyncMetadata meta)
        {
            if(remote==null)return CloudDecision.Upload;
            if(local.ownerId!=remote.ownerId)throw new InvalidOperationException("Account ownership mismatch.");
            if(local.contentHash==remote.contentHash)return CloudDecision.Identical;
            if(string.IsNullOrEmpty(meta.baselineId))return local.summary.meaningful?CloudDecision.Conflict:CloudDecision.AskRestore;
            bool localUnchanged=local.contentHash==meta.baselineHash,remoteUnchanged=remote.snapshotId==meta.baselineId&&remote.contentHash==meta.baselineHash;
            if(localUnchanged)return remote.ancestors.Contains(meta.baselineId)||remote.parentId==meta.baselineId?CloudDecision.Restore:CloudDecision.Conflict;
            if(remoteUnchanged)return local.summary.completedLevels<remote.summary.completedLevels||local.summary.earnedStars<remote.summary.earnedStars||remote.summary.tutorialCompleted&&!local.summary.tutorialCompleted?CloudDecision.Conflict:CloudDecision.Upload;
            // An ancestor alone is insufficient when both sides changed from the same baseline.
            if(remote.ancestors.Contains(local.snapshotId))return CloudDecision.Restore;
            if(local.ancestors.Contains(remote.snapshotId)&&remote.contentHash==meta.baselineHash)return CloudDecision.Upload;
            return CloudDecision.Conflict;
        }
    }
    public sealed class CloudReadResult
    {
        public string error;public bool exists,empty;public byte[] data,conflictData;public object handle;
        public bool HasConflict=>conflictData!=null;
    }
    public interface ICloudSaveProvider
    {
        bool Supported{get;}
        void Read(string slot,string chosenConflictChecksum,Action<CloudReadResult> completed);
        void Commit(string slot,object handle,byte[] data,string snapshotId,Action<string> completed);
        void Cancel();
    }
    /// <summary>Hooks are raised only after an existing local write succeeds.</summary>
    public static class CloudPersistenceEvents
    {
        public static event Action<bool> Committed;
        public static bool Suppressed;
        public static void Notify(bool session=false)
        {
            if(Suppressed||Committed==null)return;
            foreach(Action<bool> callback in Committed.GetInvocationList())
                try{callback(session);}catch(Exception error){Debug.LogWarning("[CloudSave] Local transaction is committed; cloud notification failed ("+error.GetType().Name+").");}
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset(){Committed=null;Suppressed=false;}
    }
}

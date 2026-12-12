using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using FloodFill.ThreeD;
using FloodFill.ThreeD.PowerUps;
using FloodFill.ThreeD.Economy;
using FloodFill.ThreeD.Achievements;
using FloodFill.ThreeD.Goals;
using UnityEngine;
namespace FloodFill.CloudSave
{
    public static class CloudSnapshotCodec
    {
        static readonly System.Collections.Concurrent.ConcurrentDictionary<string,byte> validDefinitions=new System.Collections.Concurrent.ConcurrentDictionary<string,byte>();
        public const string Inventory="power-up-inventory-v1.json",Achievements="flood-fill-achievements-v1.json",Session="flood-fill-3d-session-v1.json";
        public static readonly string[] PreferenceKeys={"FloodFill3D.LevelCatalog.v1","FloodFill3D.CampaignLevel","FloodFill3D.CampaignRandomSizeLevel","FloodFill3D.CampaignRandomSizeIndex","FloodFill3D.AutoSolverCount.v1","FloodFill3D.FreshOnboardingAfterReset.v1","FloodFill.Notifications.PendingMessages.v1",FloodFill.Account.AccountProfile.UsernameKey};
        public static bool AllowedFile(string name)=>name==Inventory||name==Achievements||name==Session||Regex.IsMatch(name??"",@"\Anumbered-levels-v1/[0-2]_[0-3]_(?:[1-9]|[1-9][0-9]|100)\.json\z");
        public static bool IntegerPreference(string name)=>name!="FloodFill3D.LevelCatalog.v1"&&name!="FloodFill.Notifications.PendingMessages.v1"&&name!=FloodFill.Account.AccountProfile.UsernameKey;
        public static string ContentHash(CloudPayload payload)=>CloudProfileStorage.Hash(JsonUtility.ToJson(payload));
        public static CloudPayload CapturePayload(bool includeFiles=true)
        {
            PowerUpInventory.RecoverPendingSession();AchievementService.Instance?.Flush();
            if(PlayerPrefs.HasKey(ProfilePaths.Key("FloodFill3D.LevelCatalog.v1")+".UnreadableBackup"))throw new InvalidDataException("An unsupported local progression catalog was preserved. It will not be replaced by an automatic default cloud backup.");
            if(!PowerUpInventory.CloudCheckpointDurable)throw new InvalidDataException("Inventory changes are not durably saved locally. The last cloud backup was preserved.");
            var payload=new CloudPayload();string root=ProfilePaths.PersistentPath;
            payload.files.Add(new CloudEntry{name=Inventory,json=JsonUtility.ToJson(PowerUpInventory.EconomyStore)});
            var achievement=AchievementService.Instance;
            if(achievement?.Engine!=null)
            {
                if(!achievement.CloudCheckpointDurable||achievement.Persistence.DurableJson==null)throw new InvalidDataException("Achievement changes could not be saved locally. The last cloud backup was preserved.");
                payload.files.Add(new CloudEntry{name=Achievements,json=achievement.Persistence.DurableJson});
                var completed=new HashSet<string>(achievement.Engine.Data.tiers.Where(t=>t.completed).Select(t=>t.tierId));
                payload.completedAchievementIds=achievement.Engine.Catalog.achievements.Where(d=>d.enabled&&d.tiers.Count>0&&d.tiers.All(t=>completed.Contains(t.id))).Select(d=>d.id).OrderBy(id=>id,StringComparer.Ordinal).ToList();
            }
            if(includeFiles)payload.files=ReadFiles(root,32000000,payload.files);
            foreach(string key in PreferenceKeys.OrderBy(k=>k,StringComparer.Ordinal))
            {
                string actual=ProfilePaths.Key(key);if(!PlayerPrefs.HasKey(actual))continue;
                bool integer=IntegerPreference(key);payload.preferences.Add(new CloudPreference{key=key,integer=integer,value=integer?PlayerPrefs.GetInt(actual).ToString(System.Globalization.CultureInfo.InvariantCulture):PlayerPrefs.GetString(actual)});
            }
            payload.files=payload.files.OrderBy(f=>f.name,StringComparer.Ordinal).ToList();return payload;
        }
        public static System.Collections.Generic.List<CloudEntry> ReadFiles(string root,int maximumBytes,System.Collections.Generic.List<CloudEntry> authorities=null)
        {
            var payload=new CloudPayload();
            if(authorities!=null)payload.files.AddRange(authorities);
            foreach(string name in new[]{Inventory,Achievements,Session})if(!payload.files.Any(f=>f.name==name))ReadEntry(root,name,payload);
            string levels=Path.Combine(root,"numbered-levels-v1");
            if(Directory.Exists(levels))foreach(string path in Directory.GetFiles(levels,"*.json").OrderBy(p=>p,StringComparer.Ordinal))
            {string name="numbered-levels-v1/"+Path.GetFileName(path);if(AllowedFile(name))ReadEntry(root,name,payload);}
            if(payload.files.Sum(f=>(long)Encoding.UTF8.GetByteCount(f.json))>maximumBytes)throw new InvalidDataException("The complete local profile exceeds the safe snapshot allocation limit.");
            return payload.files.OrderBy(f=>f.name,StringComparer.Ordinal).ToList();
        }
        static void ReadEntry(string root,string name,CloudPayload payload)
        {
            string path=Path.Combine(root,name);if(!File.Exists(path))return;
            if(new FileInfo(path).Length>24000000)throw new InvalidDataException("A local gameplay file exceeds the safe snapshot limit. Local data was preserved.");
            payload.files.Add(new CloudEntry{name=name,json=File.ReadAllText(path)});
        }
        public static CloudSnapshot Capture(CloudSyncMetadata meta,string owner,string applicationVersion)
        {
            return FromPayload(meta,owner,applicationVersion,CapturePayload());
        }
        public static CloudSnapshot FromPayload(CloudSyncMetadata meta,string owner,string applicationVersion,CloudPayload payload)
        {
            string hash=ContentHash(payload);
            if(meta.currentHash!=hash||string.IsNullOrEmpty(meta.currentId))
            {
                if(!string.IsNullOrEmpty(meta.currentId)){meta.ancestors.Insert(0,meta.currentId);meta.ancestors=meta.ancestors.Distinct().Take(64).ToList();}
                meta.revision=checked(meta.revision+1);meta.currentId=Guid.NewGuid().ToString("N");meta.currentHash=hash;meta.modifiedUtc=DateTime.UtcNow.ToString("O");meta.dirty=true;
            }
            var snapshot=new CloudSnapshot{saveId=meta.saveId,snapshotId=meta.currentId,parentId=meta.ancestors.FirstOrDefault(),ancestors=new List<string>(meta.ancestors),ownerId=owner,installationId=meta.installationId,localRevision=meta.revision,createdUtc=meta.createdUtc,modifiedUtc=meta.modifiedUtc??meta.createdUtc,applicationVersion=applicationVersion,contentHash=hash,payload=payload};
            snapshot.summary=Summary(payload);snapshot.summary.modifiedUtc=snapshot.modifiedUtc;Seal(snapshot);return snapshot;
        }
        public static void Seal(CloudSnapshot snapshot){snapshot.summary=Summary(snapshot.payload);snapshot.summary.modifiedUtc=snapshot.modifiedUtc;snapshot.checksum="";snapshot.checksum=CloudProfileStorage.Hash(JsonUtility.ToJson(snapshot));}
        public static byte[] Encode(CloudSnapshot snapshot,bool compress,int maximumExpanded,int maximumCloud,out int expanded)
        {
            var frozen=JsonUtility.FromJson<CloudSnapshot>(JsonUtility.ToJson(snapshot));Seal(frozen);byte[] text=Encoding.UTF8.GetBytes(JsonUtility.ToJson(frozen));expanded=text.Length;
            if(expanded>maximumExpanded)throw new InvalidDataException("The complete save exceeds the expanded snapshot limit. Nothing was truncated.");
            using(var output=new MemoryStream())
            {
                output.Write(new byte[]{70,70,67,83,1,(byte)(compress?1:0)},0,6);byte[] length=BitConverter.GetBytes(text.Length);output.Write(length,0,4);
                if(compress){using(var gzip=new GZipStream(output,System.IO.Compression.CompressionLevel.Optimal,true))gzip.Write(text,0,text.Length);}else output.Write(text,0,text.Length);
                if(output.Length>maximumCloud)throw new InvalidDataException("The complete cloud save exceeds the 3 MB service/configured limit. The previous backup was preserved.");
                return output.ToArray();
            }
        }
        public static CloudSnapshot Decode(byte[] bytes,string expectedOwner,int maximumExpanded,int maximumCloud,EconomyValues rules=null)
        {
            if(bytes==null||bytes.Length<11||bytes.Length>maximumCloud||bytes[0]!=70||bytes[1]!=70||bytes[2]!=67||bytes[3]!=83)throw new InvalidDataException("Cloud save is empty or invalid.");
            if(bytes[4]!=1)throw new InvalidDataException("Cloud save format requires a newer game version.");
            if(bytes[5]>1)throw new InvalidDataException("Unknown compression format.");
            int length=BitConverter.ToInt32(bytes,6);if(length<2||length>maximumExpanded)throw new InvalidDataException("Expanded save exceeds the safe allocation limit.");
            byte[] text=new byte[length];using(var input=new MemoryStream(bytes,10,bytes.Length-10))
            using(var decoded=bytes[5]==1?(Stream)new GZipStream(input,CompressionMode.Decompress):input)
            {int read=0,count;while(read<length&&(count=decoded.Read(text,read,length-read))>0)read+=count;if(read!=length||decoded.ReadByte()!=-1)throw new InvalidDataException("Cloud save length is inconsistent.");}
            var snapshot=JsonUtility.FromJson<CloudSnapshot>(new UTF8Encoding(false,true).GetString(text));
            Validate(snapshot,expectedOwner,rules);return snapshot;
        }
        public static void Validate(CloudSnapshot snapshot,string owner,EconomyValues rules=null)
        {
            if(snapshot==null||snapshot.schemaVersion!=1)throw new InvalidDataException("This cloud save requires an unsupported/newer game version.");
            if(string.IsNullOrEmpty(owner)||snapshot.ownerId!=owner)throw new InvalidDataException("Cloud save belongs to a different player account.");
            if(!Guid.TryParseExact(snapshot.snapshotId,"N",out _)||!Guid.TryParseExact(snapshot.saveId,"N",out _)||string.IsNullOrEmpty(snapshot.installationId)||snapshot.localRevision<0||snapshot.ancestors==null||snapshot.ancestors.Count>64||snapshot.ancestors.Any(a=>!Guid.TryParseExact(a,"N",out _)))throw new InvalidDataException("Invalid snapshot identity or ancestry.");
            if(!DateTime.TryParse(snapshot.createdUtc,out _)||!DateTime.TryParse(snapshot.modifiedUtc,out _))throw new InvalidDataException("Invalid snapshot timestamps.");
            string checksum=snapshot.checksum;snapshot.checksum="";string actual=CloudProfileStorage.Hash(JsonUtility.ToJson(snapshot));snapshot.checksum=checksum;
            if(checksum!=actual||snapshot.payload==null||snapshot.contentHash!=ContentHash(snapshot.payload))throw new InvalidDataException("Cloud save integrity check failed.");
            ValidatePayload(snapshot.payload,rules);
            var rewardStore=JsonUtility.FromJson<PowerUpInventory.Store>(snapshot.payload.files.Single(f=>f.name==Inventory).json);
            FloodFill.RemoteServices.RemoteRewardLedger.Validate(rewardStore.remoteRewards,rewardStore.economy.profileId,owner);
            // UI summaries are derived from authoritative content, never trusted independently.
            var summary=Summary(snapshot.payload);summary.modifiedUtc=snapshot.modifiedUtc;
            if(JsonUtility.ToJson(snapshot.summary)!=JsonUtility.ToJson(summary))throw new InvalidDataException("Cloud progress summary does not match its authoritative content.");
        }
        public static void ValidatePayload(CloudPayload payload,EconomyValues rules=null)
        {
            if(payload?.files==null||payload.preferences==null||payload.completedAchievementIds==null||payload.completedAchievementIds.Count>10000||payload.files.Count>1203||payload.preferences.Count>PreferenceKeys.Length)throw new InvalidDataException("Invalid snapshot entries.");
            Unique(payload.completedAchievementIds,"completed achievement");
            Unique(payload.files.Select(f=>f?.name),"file");Unique(payload.preferences.Select(f=>f?.key),"preference");
            foreach(var file in payload.files)if(!AllowedFile(file.name)||string.IsNullOrEmpty(file.json)||file.json.Length>24000000)throw new InvalidDataException("Unexpected or oversized gameplay file.");
            foreach(var pref in payload.preferences)
            {
                if(!PreferenceKeys.Contains(pref.key)||pref.value==null||pref.integer!=IntegerPreference(pref.key)||pref.value.Length>4000000)throw new InvalidDataException("Unexpected gameplay preference.");
                if(pref.key==FloodFill.Account.AccountProfile.UsernameKey&&!FloodFill.Account.AccountProfile.ValidStoredName(pref.value))throw new InvalidDataException("Invalid account username.");
                if(pref.integer&&!int.TryParse(pref.value,out _))throw new InvalidDataException("Invalid integer preference.");
            }
            var inventory=payload.files.FirstOrDefault(f=>f.name==Inventory);if(inventory==null)throw new InvalidDataException("Inventory and economy checkpoint are required.");
            var store=JsonUtility.FromJson<PowerUpInventory.Store>(inventory.json);ValidateInventory(store,rules??EconomyConfig.Values);
            var catalog=payload.preferences.FirstOrDefault(p=>p.key==PreferenceKeys[0]);if(catalog!=null)
            {
                var data=JsonUtility.FromJson<LevelProgression.Catalog>(catalog.value);
                if(data?.version!=1||data.levels?.Length!=1200||data.scoreRecords==null||data.unlockedDifficulties?.Length!=12||data.unlockedCustomModes?.Length!=3)throw new InvalidDataException("Invalid or unsupported progression catalog.");
                foreach(var level in data.levels)if(level!=null&&(level.stars<0||level.stars>3||level.economyStars<0||level.economyStars>3||level.bestMoves<0))throw new InvalidDataException("Invalid level progression.");
            }
            var achievement=payload.files.FirstOrDefault(f=>f.name==Achievements);if(achievement!=null)
            {
                var data=JsonUtility.FromJson<AchievementSaveData>(achievement.json);
                if(data?.version!=1||data.levels==null||data.receipts==null||data.tiers==null||data.activeDays==null||data.activeSeconds<0)throw new InvalidDataException("Invalid achievement checkpoint.");
                foreach(string id in payload.completedAchievementIds)if(!data.tiers.Any(t=>t.achievementId==id&&t.completed))throw new InvalidDataException("Completed achievement summary has no supporting tier record.");
                Unique(data.receipts.Select(r=>r?.attemptId),"achievement receipt");Unique(data.tiers.Select(t=>t?.tierId),"achievement tier");
            }
            foreach(var file in payload.files.Where(f=>f.name.StartsWith("numbered-levels-v1/",StringComparison.Ordinal)))
            {
                string identity=CloudProfileStorage.Hash(file.name+file.json);
                if(validDefinitions.ContainsKey(identity))continue;
                if(!SessionPersistence.ValidateCloudDefinition(file.name,file.json,out string error))throw new InvalidDataException(error);
                if(validDefinitions.Count>4096)validDefinitions.Clear();validDefinitions.TryAdd(identity,0);
            }
            // Incompatible session data is quarantined at restore, without sacrificing valid progression.
        }
        static void ValidateInventory(PowerUpInventory.Store store,EconomyValues rules)
        {
            if(store?.version!=1||store.revision<0||store.quantities?.Length!=4||store.developmentStock?.Length!=4||store.autoSolvers<0||store.developmentAutoSolvers<0||store.developmentAutoSolvers>store.autoSolvers)throw new InvalidDataException("Invalid inventory checkpoint.");
            for(int i=0;i<4;i++)if(store.quantities[i]<0||store.quantities[i]>rules.maximumStock[i]||store.developmentStock[i]<0||store.developmentStock[i]>store.quantities[i])throw new InvalidDataException("Invalid power-up quantities.");
            var e=store.economy;if(e?.schemaVersion!=1||!e.initialized||string.IsNullOrEmpty(e.profileId)||e.coins<0||e.coins>rules.maximumCoins||e.diamonds<0||e.diamonds>rules.maximumDiamonds||e.owedCoins<0||e.owedDiamonds<0||e.levels==null||e.rewards==null||e.history==null||e.revision<0)throw new InvalidDataException("Invalid economy checkpoint.");
            FloodFill.RemoteServices.RemoteRewardLedger.Validate(store.remoteRewards,e.profileId);
            Unique(e.levels.Select(l=>l?.id),"level reward");Unique(e.rewards.Select(r=>r?.id),"achievement reward");Unique(e.history.Select(r=>r?.id),"economy transaction");
            foreach(var reward in e.rewards)if(reward.contents==null||!reward.contents.Valid||string.IsNullOrEmpty(reward.tierId))throw new InvalidDataException("Invalid pending reward contents.");
            var ads=store.advertisements;if(ads!=null)
            {
                if(ads.version!=1||ads.completed==null||(ads.completed.Length!=5&&ads.completed.Length!=6)||ads.completed.Any(c=>c<0)||ads.completed.Sum(n=>(long)n)!=ads.total||ads.solverProgress<0||ads.transactions==null||ads.latestUtcTicks<0||ads.latestUtcTicks>DateTime.MaxValue.Ticks)throw new InvalidDataException("Invalid advertisement reward ledger.");
                Unique(ads.transactions.Select(t=>t?.id),"advertisement transaction");foreach(var ticket in ads.transactions)if(ticket.placement<0||ticket.placement>5||ticket.quantity<1||ticket.solverRequirement<1||ticket.delivered&&!ticket.earned)throw new InvalidDataException("Invalid advertisement receipt.");
            }
            if(store.tutorial!=null&&(store.tutorial.version!=1||store.tutorial.nextLevel<1||store.tutorial.nextLevel>6))throw new InvalidDataException("Unsupported tutorial profile.");
        }
        static void Unique(IEnumerable<string> values,string label)
        {var set=new HashSet<string>(StringComparer.Ordinal);foreach(string id in values)if(string.IsNullOrEmpty(id)||!set.Add(id))throw new InvalidDataException("Invalid or duplicate "+label+" identifier.");}
        public static bool CompatibleSession(SessionSaveData saved,long inventoryRevision)
        {
            if(saved==null||saved.version!=1||saved.powerUpRevision>inventoryRevision||saved.moveCount<0||saved.currentMoveBudget<1||saved.currentMoveBudget>1000000||saved.scoring!=null&&!string.IsNullOrEmpty(saved.scoring.id)&&saved.scoring.moveAllowance!=saved.currentMoveBudget)return false;
            var board=saved.board;if(board?.voxels==null||board.width<1||board.width>20||board.height<1||board.height>20||board.depth<1||board.depth>20||board.voxels.Length<1||board.voxels.Length>8000)return false;
            var cells=new HashSet<int>();foreach(var cell in board.voxels)if(cell==null||cell.x<0||cell.x>=board.width||cell.y<0||cell.y>=board.height||cell.z<0||cell.z>=board.depth||cell.colorIndex<0||cell.colorIndex>=6||!cells.Add((cell.x*20+cell.y)*20+cell.z))return false;
            return true;
        }
        public static CloudSnapshot PrepareRestore(CloudSnapshot source,out string warning)
        {
            var copy=JsonUtility.FromJson<CloudSnapshot>(JsonUtility.ToJson(source));warning=null;
            var inventory=copy.payload.files.Single(f=>f.name==Inventory);var store=JsonUtility.FromJson<PowerUpInventory.Store>(inventory.json);
            var entry=copy.payload.files.FirstOrDefault(f=>f.name==Session);
            if(entry!=null)
            {
                SessionSaveData session=null;try{session=JsonUtility.FromJson<SessionSaveData>(entry.json);}catch(Exception){}
                if(!CompatibleSession(session,store.revision)){copy.payload.files.Remove(entry);warning="The saved level is incompatible. Other progress was restored; the original snapshot is preserved in the recovery backup.";}
            }
            if(store.hasPendingSession&&!CompatibleSession(store.pendingSession,store.revision))
            {store.hasPendingSession=false;store.pendingSession=null;inventory.json=JsonUtility.ToJson(store);warning="An incompatible pending level was quarantined. Inventory and progression were preserved.";}
            copy.contentHash=ContentHash(copy.payload);Seal(copy);return copy;
        }
        public static CloudSummary Summary(CloudPayload payload)
        {
            var result=new CloudSummary();var entry=payload.files.FirstOrDefault(f=>f.name==Inventory);
            if(entry!=null)
            {
                var store=JsonUtility.FromJson<PowerUpInventory.Store>(entry.json);var economy=store?.economy;
                result.coins=economy?.coins??0;result.diamonds=economy?.diamonds??0;result.tutorialCompleted=store?.tutorial?.completed==true;
                result.meaningful=store?.tutorial?.nextLevel>1||store?.tutorial?.completed==true&&store.tutorial.migrated==false||economy?.levels?.Any(l=>l.first||l.stars>0)==true||economy?.rewards?.Count>0||economy?.history?.Any(h=>h.reason!=null&&(h.reason.Contains("purchase")||h.reason.Contains("claim")||h.reason.Contains("solver consumed")))==true||store?.advertisements?.total>0;
            }
            var catalog=payload.preferences.FirstOrDefault(p=>p.key==PreferenceKeys[0]);if(catalog!=null)
            {var data=JsonUtility.FromJson<LevelProgression.Catalog>(catalog.value);if(data?.levels!=null)foreach(var level in data.levels)if(level?.completed==true){result.completedLevels++;result.earnedStars+=level.stars;}}
            var achievement=payload.files.FirstOrDefault(f=>f.name==Achievements);if(achievement!=null)
            {var data=JsonUtility.FromJson<AchievementSaveData>(achievement.json);result.completedAchievements=payload.completedAchievementIds?.Count??0;}
            var session=payload.files.FirstOrDefault(f=>f.name==Session);if(session!=null)try{result.meaningful|=JsonUtility.FromJson<SessionSaveData>(session.json)?.moveCount>0;}catch(Exception){}
            result.meaningful|=result.completedLevels>0||result.completedAchievements>0;return result;
        }
    }
}

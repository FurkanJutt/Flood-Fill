using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using FloodFill.ThreeD;
using UnityEngine;
namespace FloodFill.CloudSave
{
    /// <summary>Generation-directory commits: the pointer is replaced only after every file and preference has been staged.</summary>
    public static class CloudProfileStorage
    {
        [Serializable] sealed class Pointer {public int version=1;public string directory="legacy";}
        static string root,cachedDirectory;
        public static bool IsGameplayPreference(string key)=>CloudSnapshotCodec.PreferenceKeys.Contains(key);
        static string DeviceRoot=>ProfilePaths.DevicePath;
        static string Control=>Path.Combine(DeviceRoot,"cloud-profiles-v1");
#if UNITY_EDITOR
        public static void ForgetRoutingAfterLocalReset(){root=null;cachedDirectory=null;RoutingError=null;}
#endif
        public static string DirectoryId {get{Ensure(DeviceRoot);return cachedDirectory;}}
        public static string ResolvePath(string deviceRoot){Ensure(deviceRoot);return cachedDirectory=="legacy"?deviceRoot:Path.Combine(deviceRoot,"cloud-profiles-v1",cachedDirectory);}
        public static string PreferenceKey(string original,string key)=>IsGameplayPreference(key)&&DirectoryId!="legacy"?"FloodFill.CloudProfile."+DirectoryId+"."+original:original;
        static void Ensure(string deviceRoot)
        {
            if(root==deviceRoot&&cachedDirectory!=null)return;root=deviceRoot;cachedDirectory="legacy";RoutingError=null;
            string pointer=Path.Combine(deviceRoot,"cloud-profiles-v1","active.json");
            if(!File.Exists(pointer))return;
            Exception failure=null;
            foreach(var file in new[]{pointer,pointer+".bak"})try
            {
                var value=JsonUtility.FromJson<Pointer>(File.ReadAllText(file));
                if(value?.version!=1||!ValidDirectory(value.directory))throw new InvalidDataException("Invalid local profile pointer.");
                if(value.directory!="legacy"&&!File.Exists(Path.Combine(deviceRoot,"cloud-profiles-v1",value.directory,"complete")))throw new InvalidDataException("Incomplete staged profile.");
                cachedDirectory=value.directory;return;
            }
            catch(Exception error){failure=error;}
            // Never initialize defaults over a damaged pointer. Keep the legacy files intact
            // and report the failure; all destructive cloud actions remain unavailable.
            RoutingError=failure?.Message??"Local profile routing unavailable.";
        }
        public static string RoutingError{get;private set;}
        static bool ValidDirectory(string id)=>id=="legacy"||Guid.TryParseExact(id,"N",out _);
        public static bool IsRestored=>DirectoryId!="legacy"&&File.Exists(Path.Combine(ProfilePaths.PersistentPath,"restored"));
        public static string Hash(string text){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-","").ToLowerInvariant();}
        public static void AtomicText(string path,string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));string temporary=path+".tmp";
            using(var stream=new FileStream(temporary,FileMode.Create,FileAccess.Write,FileShare.None)){byte[] bytes=Encoding.UTF8.GetBytes(text);stream.Write(bytes,0,bytes.Length);stream.Flush(true);}
            if(File.Exists(path))File.Replace(temporary,path,path+".bak");else File.Move(temporary,path);
        }
        public static CloudSyncMetadata Metadata()
        {
            string path=Path.Combine(ProfilePaths.PersistentPath,"cloud-sync-v1.json");
            if(File.Exists(path))
            {
                var meta=JsonUtility.FromJson<CloudSyncMetadata>(File.ReadAllText(path));
                if(meta==null||meta.version!=1||meta.ancestors==null||meta.revision<0)throw new InvalidDataException("Unsupported local cloud metadata; uploads suspended.");
                return meta;
            }
            return new CloudSyncMetadata{saveId=Guid.NewGuid().ToString("N"),installationId=InstallationId(),createdUtc=DateTime.UtcNow.ToString("O")};
        }
        static string InstallationId()
        {
            string path=Path.Combine(Control,"installation.txt");if(File.Exists(path))return File.ReadAllText(path);
            string id=Guid.NewGuid().ToString("N");AtomicText(path,id);return id;
        }
        public static void SaveMetadata(CloudSyncMetadata metadata)
        {
            AtomicText(Path.Combine(ProfilePaths.PersistentPath,"cloud-sync-v1.json"),JsonUtility.ToJson(metadata));
            if(!string.IsNullOrEmpty(metadata.ownerId))AtomicText(Path.Combine(Control,"accounts",Hash(metadata.ownerId)+".json"),JsonUtility.ToJson(new Pointer{directory=DirectoryId}));
        }
        public static string Stage(CloudSnapshot snapshot,CloudSyncMetadata metadata,bool restored)
        {
            string id=Guid.NewGuid().ToString("N"),directory=Path.Combine(Control,id);Directory.CreateDirectory(directory);
            foreach(var entry in snapshot.payload.files){string path=Path.Combine(directory,entry.name);Directory.CreateDirectory(Path.GetDirectoryName(path));AtomicText(path,entry.json);}
            // Preferences for an inactive generation cannot affect the currently active profile.
            foreach(var pref in snapshot.payload.preferences)
            {
                string key="FloodFill.CloudProfile."+id+"."+ProfilePaths.UnroutedKey(pref.key);
                if(pref.integer)PlayerPrefs.SetInt(key,int.Parse(pref.value,System.Globalization.CultureInfo.InvariantCulture));else PlayerPrefs.SetString(key,pref.value);
            }
            PlayerPrefs.Save();AtomicText(Path.Combine(directory,"cloud-sync-v1.json"),JsonUtility.ToJson(metadata));
            if(restored)AtomicText(Path.Combine(directory,"restored"),snapshot.snapshotId??"");
            AtomicText(Path.Combine(directory,"complete"),"1");return id;
        }
        public static void Activate(string directory)
        {
            if(!ValidDirectory(directory)||directory!="legacy"&&!File.Exists(Path.Combine(Control,directory,"complete")))throw new InvalidDataException("Incomplete profile generation.");
            AtomicText(Path.Combine(Control,"active.json"),JsonUtility.ToJson(new Pointer{directory=directory}));cachedDirectory=directory;
        }
        public static bool TryAccount(string owner,out string directory)
        {
            directory=null;string path=Path.Combine(Control,"accounts",Hash(owner)+".json");if(!File.Exists(path))return false;
            var pointer=JsonUtility.FromJson<Pointer>(File.ReadAllText(path));if(pointer?.version!=1||!ValidDirectory(pointer.directory))throw new InvalidDataException("Invalid account profile archive.");
            string folder=pointer.directory=="legacy"?DeviceRoot:Path.Combine(Control,pointer.directory);
            var metadata=JsonUtility.FromJson<CloudSyncMetadata>(File.ReadAllText(Path.Combine(folder,"cloud-sync-v1.json")));
            if(metadata?.version!=1||metadata.ownerId!=owner)throw new InvalidDataException("Account archive ownership does not match. The active profile was preserved.");
            directory=pointer.directory;return true;
        }
        public static void PreserveRawRecovery(string owner,int retained,int maximumBytes)
        {
            var raw=new CloudPayload();string path=ProfilePaths.PersistentPath;
            long total=0;
            string levels=Path.Combine(path,"numbered-levels-v1");
            var files=new[]{CloudSnapshotCodec.Inventory,CloudSnapshotCodec.Achievements,CloudSnapshotCodec.Session}.Select(name=>Path.Combine(path,name)).Where(File.Exists);
            if(Directory.Exists(levels))files=files.Concat(Directory.GetFiles(levels,"*.json"));
            foreach(var file in files)
            {
                string relative=file.Substring(path.Length+1).Replace('\\','/');if(!CloudSnapshotCodec.AllowedFile(relative))continue;
                total+=new FileInfo(file).Length;if(total>maximumBytes)throw new InvalidDataException("The damaged local profile is too large for the bounded recovery backup. Original files were preserved.");
                raw.files.Add(new CloudEntry{name=relative,json=Convert.ToBase64String(File.ReadAllBytes(file))});
            }
            foreach(string key in CloudSnapshotCodec.PreferenceKeys)
            {
                string actual=ProfilePaths.Key(key);if(!PlayerPrefs.HasKey(actual))continue;bool integer=CloudSnapshotCodec.IntegerPreference(key);
                raw.preferences.Add(new CloudPreference{key=key,integer=integer,value=integer?PlayerPrefs.GetInt(actual).ToString():PlayerPrefs.GetString(actual)});
            }
            string folder=Path.Combine(Control,"raw-recovery",Hash(owner??"guest"));Directory.CreateDirectory(folder);
            AtomicText(Path.Combine(folder,DateTime.UtcNow.Ticks+".json"),JsonUtility.ToJson(raw));
            foreach(var old in new DirectoryInfo(folder).GetFiles("*.json").OrderByDescending(f=>f.Name).Skip(retained))old.Delete();
        }
        public static void PreserveBackup(CloudSnapshot snapshot,int count)
        {
            string folder=Path.Combine(Control,"backups",Hash(snapshot.ownerId??"guest"));Directory.CreateDirectory(folder);
            AtomicText(Path.Combine(folder,DateTime.UtcNow.Ticks+".json"),JsonUtility.ToJson(snapshot));
            foreach(var old in new DirectoryInfo(folder).GetFiles("*.json").OrderByDescending(f=>f.Name).Skip(count))old.Delete();
        }
        public static void PruneStagedGenerations(int retained)
        {
            // Active, account-owned and recent recovery generations are never removed.
            if(!Directory.Exists(Control))return;
            var protectedIds=new System.Collections.Generic.HashSet<string>{DirectoryId};
            string accounts=Path.Combine(Control,"accounts");if(Directory.Exists(accounts))foreach(string file in Directory.GetFiles(accounts,"*.json"))try{protectedIds.Add(JsonUtility.FromJson<Pointer>(File.ReadAllText(file)).directory);}catch(Exception){}
            var candidates=new DirectoryInfo(Control).GetDirectories().Where(d=>ValidDirectory(d.Name)&&!protectedIds.Contains(d.Name)).OrderByDescending(d=>d.CreationTimeUtc).Skip(retained).ToArray();
            foreach(var candidate in candidates)
            {
                foreach(string key in CloudSnapshotCodec.PreferenceKeys)PlayerPrefs.DeleteKey("FloodFill.CloudProfile."+candidate.Name+"."+ProfilePaths.UnroutedKey(key));
                candidate.Delete(true);
            }
            PlayerPrefs.Save();
        }
    }
}

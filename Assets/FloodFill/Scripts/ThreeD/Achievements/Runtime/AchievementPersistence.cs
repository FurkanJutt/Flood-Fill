using System;
using System.IO;
using UnityEngine;
namespace FloodFill.ThreeD.Achievements
{
    public sealed class AchievementPersistence
    {
        public string Path {get;}
        public bool Writable {get;private set;}=true;
        public string LastError {get;private set;}
        public string DurableJson {get;private set;}
        public AchievementPersistence(string path){Path=path;}
        public AchievementSaveData Load()
        {
            bool existed=false;
            foreach(string path in new[]{Path,Path+".bak"})
            {
                if(!File.Exists(path))continue;existed=true;
                try
                {
                    var data=JsonUtility.FromJson<AchievementSaveData>(File.ReadAllText(path));
                    if(data!=null&&data.version==1&&data.tiers!=null&&data.levels!=null&&data.receipts!=null&&data.activeDays!=null){Normalize(data);DurableJson=JsonUtility.ToJson(data);return data;}
                }
                catch(Exception e){LastError=e.Message;}
            }
            if(existed){Writable=false;LastError="Achievement data could not be recovered; original files preserved. "+LastError;Debug.LogWarning(LastError);}
            return new AchievementSaveData();
        }
        private static void Normalize(AchievementSaveData data)
        {
            if(data.statistics==null)data.statistics=new System.Collections.Generic.List<AchievementStatistics>();
            foreach(var p in data.tiers)
            {
                if(p.uniqueKeys==null)p.uniqueKeys=new System.Collections.Generic.List<string>();if(p.claimedRewardIds==null)p.claimedRewardIds=new System.Collections.Generic.List<string>();if(p.recentColors==null)p.recentColors=new System.Collections.Generic.List<int>();if(p.colorCounts==null||p.colorCounts.Length!=6)p.colorCounts=new int[6];
            }
            foreach(var r in data.receipts)if(r.pending==null)r.pending=new System.Collections.Generic.List<AchievementDeferred>();
            foreach(var r in data.levels){if(r.earnedGoals==null)r.earnedGoals=new System.Collections.Generic.List<string>();if(r.assignedGoals==null)r.assignedGoals=new System.Collections.Generic.List<string>();}
            foreach(var s in data.statistics)
            {
                if(s.powerUses==null||s.powerUses.Length<4)Array.Resize(ref s.powerUses,4);if(s.powerDirectCubes==null||s.powerDirectCubes.Length<4)Array.Resize(ref s.powerDirectCubes,4);if(s.powerConnectedCubes==null||s.powerConnectedCubes.Length<4)Array.Resize(ref s.powerConnectedCubes,4);if(s.powerMergedRegions==null||s.powerMergedRegions.Length<4)Array.Resize(ref s.powerMergedRegions,4);
            }
        }
        public bool Save(AchievementSaveData data)
        {
            if(!Writable)return false;
            try
            {
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path));string temp=Path+".tmp";
                string json=JsonUtility.ToJson(data);File.WriteAllText(temp,json);
                if(File.Exists(Path))File.Replace(temp,Path,Path+".bak");else File.Move(temp,Path);
                DurableJson=json;LastError=null;FloodFill.CloudSave.CloudPersistenceEvents.Notify();return true;
            }
            catch(Exception e){LastError=e.Message;Debug.LogWarning("Achievement save failed: "+e.Message);return false;}
        }
    }
}

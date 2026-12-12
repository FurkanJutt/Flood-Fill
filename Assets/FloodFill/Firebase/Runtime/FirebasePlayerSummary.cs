using System;
using System.Collections.Generic;
using System.Linq;
using FloodFill.ThreeD;
using FloodFill.ThreeD.Achievements;
using FloodFill.ThreeD.Economy;
using UnityEngine;
namespace FloodFill.RemoteServices
{
    [Serializable] public sealed class FirebasePlayerSummary
    {
        public string displayName,username,photoUrl,version,buildVersion,platform,operatingSystem,device;
        public bool tutorialCompleted;
        public int completedLevels,stars,goals,achievementMilestones,achievementIdsWithEarnedMilestones;
        public int[] byMode=new int[3],byDifficulty=new int[4];
        public long totalScore,coins,diamonds;public int[] inventory=new int[5];
        public static FirebasePlayerSummary Capture(FirebaseIdentity identity)
        {
            var r=new FirebasePlayerSummary{displayName=identity.displayName??"",username=FloodFill.Account.AccountProfile.Username,photoUrl=identity.photoUrl??"",version=Application.version,platform=Application.platform.ToString(),operatingSystem=SystemInfo.operatingSystem,device=SystemInfo.deviceModel,tutorialCompleted=ThreeD.Tutorial.TutorialStartup.Profile?.completed==true,coins=EconomyService.Coins,diamonds=EconomyService.Diamonds};
#if UNITY_ANDROID && !UNITY_EDITOR
            try{using(var player=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))using(var activity=player.GetStatic<AndroidJavaObject>("currentActivity"))using(var manager=activity.Call<AndroidJavaObject>("getPackageManager"))using(var package=manager.Call<AndroidJavaObject>("getPackageInfo",Application.identifier,0))r.buildVersion=package.Get<int>("versionCode").ToString();}catch{r.buildVersion="";}
#endif
            for(int m=0;m<3;m++)for(int d=0;d<4;d++)for(int l=1;l<=LevelProgression.LevelCount;l++)
            {var level=LevelProgression.Get(m,d,l);if(level.completed){r.completedLevels++;r.byMode[m]++;r.byDifficulty[d]++;}r.stars+=level.stars;r.goals+=level.earnedGoalIds?.Length??0;}
            var inventory=ThreeD.PowerUps.PowerUpInventory.EconomyStore;for(int i=0;i<4;i++)r.inventory[i]=inventory.quantities[i];r.inventory[4]=inventory.autoSolvers;
            var tiers=AchievementService.Instance?.Engine?.Data?.tiers;if(tiers!=null){r.achievementMilestones=tiers.Count(t=>t.completed);r.achievementIdsWithEarnedMilestones=tiers.Where(t=>t.completed).Select(t=>t.achievementId).Distinct().Count();}
            var catalog=JsonUtility.FromJson<LevelProgression.Catalog>(PlayerPrefs.GetString(ProfilePaths.Key("FloodFill3D.LevelCatalog.v1"),"{}"));
            if(catalog?.scoreRecords!=null)foreach(var group in catalog.scoreRecords.Where(s=>!s.assisted).GroupBy(s=>s.key))r.totalScore=checked(r.totalScore+group.Max(s=>(long)s.bestScore));
            return r;
        }
        public Dictionary<string,object> Fields()=>new Dictionary<string,object>
        {
            {"displayName",displayName},{"username",username},{"photoUrl",photoUrl},
            {"application",new Dictionary<string,object>{{"version",version},{"buildVersion",buildVersion??""},{"platform",platform},{"operatingSystem",operatingSystem},{"device",device}}},
            {"summary",new Dictionary<string,object>{{"clientReported",true},{"tutorialCompleted",tutorialCompleted},{"completedLevels",completedLevels},{"byMode",byMode.Select(n=>(object)(long)n).ToArray()},{"byDifficulty",byDifficulty.Select(n=>(object)(long)n).ToArray()},{"stars",stars},{"optionalGoals",goals},{"achievementMilestones",achievementMilestones},{"achievementIdsWithEarnedMilestones",achievementIdsWithEarnedMilestones},{"totalScore",totalScore},{"coins",coins},{"diamonds",diamonds},{"inventory",inventory.Select(n=>(object)(long)n).ToArray()}}}
        };
    }
}

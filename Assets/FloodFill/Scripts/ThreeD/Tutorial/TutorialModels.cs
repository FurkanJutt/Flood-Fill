using System;
using System.IO;
using UnityEngine;
using FloodFill.ThreeD.PowerUps;
namespace FloodFill.ThreeD.Tutorial
{
    public enum TutorialContext { None, Onboarding, Practice, OrdinaryNumbered, Custom, DevelopmentTesting }
    [Serializable] public sealed class TutorialState
    {
        public int version=1, definitionVersion=1, level=1, introducedMask, consumedMask;
        public int curriculumVersion;
        public TutorialContext context;
        public string attemptId, step="objective", completedSteps="", pendingTransition;
        public int[] practiceStock;
        public int hintColor=-1;
        public int[] hintTargets;
        public bool hintPresented, independentPromptDismissed;
        public TutorialState Copy()=>JsonUtility.FromJson<TutorialState>(JsonUtility.ToJson(this));
    }
    [Serializable] public sealed class TutorialProfile
    {
        public int version=1, nextLevel=1;
        public int curriculumVersion, returnAfterMerge, returnAfterBlast;
        public bool pendingMergeLesson, pendingBlastLesson;
        public bool initialized, completed, migrated, solverTutorialRewardGranted;
        public string pendingTransition;
    }
    /// <summary>Captured before Awake can create inventory, achievements or preference headers.</summary>
    public static class TutorialStartup
    {
        public const string FreshResetKey="FloodFill3D.FreshOnboardingAfterReset.v1";
        public static bool ExistingProfile {get;private set;}
        public static void RequestFreshOnboarding()
        {PlayerPrefs.SetInt(ProfilePaths.Key(FreshResetKey),1);PlayerPrefs.Save();}
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void Capture()
        {
            ExistingProfile=false; TutorialManager.Instance=null;
            bool resetPending=PlayerPrefs.GetInt(ProfilePaths.Key(FreshResetKey),0)==1;
            string root=ProfilePaths.PersistentPath;
            try
            {
                foreach(string name in new[]{"power-up-inventory-v1.json","power-up-inventory-v1.json.bak","flood-fill-achievements-v1.json","flood-fill-achievements-v1.json.bak","flood-fill-3d-session-v1.json","flood-fill-3d-session-v1.json.bak"})
                    ExistingProfile|=File.Exists(Path.Combine(root,name));
                ExistingProfile|=Directory.Exists(Path.Combine(root,"numbered-levels-v1"));
                foreach(string key in new[]{"FloodFill3D.LevelCatalog.v1","FloodFill3D.CampaignLevel","FloodFill3D.SetupMode","FloodFill3D.AutoSolverCount.v1"})ExistingProfile|=PlayerPrefs.HasKey(ProfilePaths.Key(key));
            }
            catch(Exception){ExistingProfile=true;} // Unreadable data is never a fresh installation.
            // Reset is explicit provenance. Default headers recreated by inspectors/services do not
            // turn the reset profile back into an existing-player migration.
            if(resetPending)ExistingProfile=false;
            if(!ExistingProfile&&Store(new TutorialProfile{nextLevel=1,pendingTransition="launch:1"})&&resetPending)
            {PlayerPrefs.DeleteKey(ProfilePaths.Key(FreshResetKey));PlayerPrefs.Save();}
        }
        public static TutorialProfile Profile=>PowerUpInventory.EconomyStore.tutorial?.initialized==true?PowerUpInventory.EconomyStore.tutorial:null;
        public static bool CompleteWithSolverReward()
        {
            // Previously completed/migrated profiles do not receive a new starter grant.
            if(Profile?.completed==true)return true;
            if(!PowerUpInventory.EnsureAutoSolver())return false;
            return PowerUpInventory.TransactEconomy(store=>
            {
                var profile=store.tutorial??new TutorialProfile();
                if(!profile.solverTutorialRewardGranted)
                {
                    store.autoSolvers=checked(store.autoSolvers+1);
                    profile.solverTutorialRewardGranted=true;
                    Economy.EconomyRules.Audit(store.economy,"tutorial.solver-starter","solver tutorial completion");
                }
                profile.initialized=true;profile.completed=true;profile.nextLevel=6;profile.pendingTransition=null;
                store.tutorial=profile;return true;
            },out _);
        }
        public static bool Store(TutorialProfile profile)
        {if(!profile.initialized)profile.curriculumVersion=3;profile.initialized=true;return PowerUpInventory.TransactEconomy(s=>{s.tutorial=profile;return true;},out _);}
    }
    public static class TutorialRecovery
    {
        public static void Checkpoint(SessionSaveData saved)
        {
            var state=saved?.tutorial;
            if(state?.context!=TutorialContext.Onboarding||state.version!=1)return;
            var profile=TutorialStartup.Profile;
            if(profile==null||profile.completed)return;
            int next=saved.gameState==(int)GameManager.GameState.Won?state.level+1:state.level;
            string intent=saved.gameState==(int)GameManager.GameState.Won?next>6?"complete":"launch:"+next:null;
            if(profile.nextLevel==Math.Min(6,next)&&profile.pendingTransition==intent)return;
            var changed=JsonUtility.FromJson<TutorialProfile>(JsonUtility.ToJson(profile));changed.nextLevel=Math.Min(6,next);changed.pendingTransition=intent;
            // Completion is finalized by the existing result/navigation action (or cold recovery).
            TutorialStartup.Store(changed);
        }
    }
    public static class TutorialPolicy
    {
        public static TutorialManager Owner=>TutorialManager.Instance;
        public static bool Active=>Owner!=null&&Owner.Active;
        public static bool Practice=>Active&&Owner.State.context==TutorialContext.Practice;
        public static bool Mandatory=>Active&&Owner.State.step!="independent";
        public static int IntroducedMask(int level)
        {int mask=0;for(int i=0;i<4;i++)if(LessonFor((PowerUpKind)i)<=level)mask|=1<<i;return mask;}
        public static int LessonFor(PowerUpKind kind)=>kind==PowerUpKind.ColorBlast?2:kind==PowerUpKind.ColorMerge?4:(int)kind+2;
        public static PowerUpKind PowerForLesson(int level)=>level==2?PowerUpKind.ColorBlast:level==4?PowerUpKind.ColorMerge:(PowerUpKind)(level-2);
        public static bool Visible(PowerUpKind kind)=>!Active||Owner.State.level>=LessonFor(kind)&&(kind!=PowerUpKind.ColorMerge||TutorialStartup.Profile?.pendingMergeLesson!=true||Owner.State.level==4)&&(kind!=PowerUpKind.ColorBlast||TutorialStartup.Profile?.pendingBlastLesson!=true||Owner.State.level==2);
        public static bool Free(PowerUpKind kind)=>Active&&(Practice||Owner.Demonstration(kind));
        public static bool Stock(PowerUpKind kind)=>Practice?(Owner.Demonstration(kind)||Quantity(kind)>0):Free(kind)||PowerUpInventory.Available(kind);
        public static int Quantity(PowerUpKind kind)=>Practice&&Owner.State.practiceStock?.Length==4?Owner.State.practiceStock[(int)kind]:PowerUpInventory.Quantity(kind);
        public static bool ShowFree(PowerUpKind kind)=>Active&&Owner.Demonstration(kind);
        public static bool AllowPower(PowerUpKind kind)=>Visible(kind)&&(!Mandatory||Owner.AllowsPower(kind));
        public static bool SolverVisible=>!Active||Owner.State.level>=6;
        public static bool AllowColor(int color)=>!Mandatory||Owner.AllowsColor(color);
        public static bool AllowTarget(VoxelCell cell)=>!Mandatory||Owner.AllowsTarget(cell);
        public static void Activity()=>Owner?.Activity(true);
    }
}

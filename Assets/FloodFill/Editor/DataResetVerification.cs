using System;
using System.IO;
using System.Linq;
using FloodFill.Development.AutoSolver;
using FloodFill.ThreeD;
using FloodFill.ThreeD.Achievements;
using FloodFill.ThreeD.Economy;
using FloodFill.ThreeD.PowerUps;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace FloodFill.EditorTools
{
    public static class DataResetVerification
    {
        private static string profile,company,product,sentinel;
        private static int checks;
        private static double deadline;
        private static void Check(bool value,string message){checks++;if(!value)throw new Exception(message);}
        public static void BeginBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Use an isolated /tmp project.");
            company=PlayerSettings.companyName;product=PlayerSettings.productName;
            PlayerSettings.companyName="DataResetVerification";PlayerSettings.productName=Guid.NewGuid().ToString("N");
            try
            {
                profile=Path.Combine(ProfilePaths.TestBase,"reset-all-"+Guid.NewGuid().ToString("N"));ProfilePaths.SetEditorTestRoot(profile);Directory.CreateDirectory(profile);
                sentinel=Path.Combine("UserSettings","reset-external-sentinel.txt");File.WriteAllText(sentinel,"keep");
                PowerUpInventory.ResetCacheForVerification();LevelProgression.Reload();LevelProgression.RecordTestingCompletion(0,0,1,2,3,new[]{"goal"},10);
                Check(EconomyService.Ensure(),"Seed economy");PowerUpInventory.Add(PowerUpKind.ColorMerge,20);AutoSolverInventory.Add(7);
                PlayerPrefs.SetInt("FloodFill3D.ShowCurrentBlock",1);PlayerPrefs.SetFloat("FloodFill.Audio.Master",.1f);PlayerPrefs.SetString("reset-sentinel","old preference");PlayerPrefs.Save();
                var settings=Resources.Load<AchievementSettings>("FloodAchievements");var engine=new AchievementEngine(settings.database.Load(),new AchievementSaveData());
                var first=engine.Catalog.achievements.First(d=>d.enabled);engine.Progress(first,first.tiers[0]).completed=true;
                Check(new AchievementPersistence(Path.Combine(profile,Path.GetFileName(settings.saveFileName))).Save(engine.Data),"Seed achievements");
                foreach(string file in new[]{"flood-fill-3d-session-v1.json","flood-fill-3d-session-v1.json.bak","flood-fill-3d-session-v1.json.tmp","power-up-inventory-v1.json.bak","power-up-inventory-v1.json.tmp","campaign-backup-old/recover.json","numbered-levels-v1/0_0_1.json"})
                {string path=Path.Combine(profile,file);Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllText(path,"old data");}
                AutoSolverSummaryStore.Shared.Data.attempts.Add(new AutoSolverAttempt{id="reset fixture",outcome="Won"});AutoSolverSummaryStore.Shared.Save();
                File.WriteAllText(AutoSolverSummaryStore.Shared.FilePath+".bak","old summary");File.WriteAllText(AutoSolverSummaryStore.Shared.FilePath+".tmp","old summary");
                var cloudGeneration=FloodFill.CloudSave.CloudProfileStorage.Stage(new FloodFill.CloudSave.CloudSnapshot(),new FloodFill.CloudSave.CloudSyncMetadata(),false);
                FloodFill.CloudSave.CloudProfileStorage.Activate(cloudGeneration);
                DataMenu.ResetActiveProfile();
                Check(FloodFill.CloudSave.CloudProfileStorage.DirectoryId=="legacy","Reset clears cloud profile routing and all local account generations while preserving remote backups");
                Check(!Directory.EnumerateFileSystemEntries(profile).Any(),"All profile saves, corrupt copies, backups, and generated levels removed");
                Check(!PlayerPrefs.HasKey("reset-sentinel")&&!PlayerPrefs.HasKey("FloodFill3D.ShowCurrentBlock"),"Player preferences reset");
                Check(LevelProgression.Get(0,0,1).completed==false&&Enumerable.Range(0,3).All(m=>Enumerable.Range(0,4).All(d=>Enumerable.Range(1,100).All(l=>!LevelProgression.Get(m,d,l).completed))),"All 1200 completion records reset");
                Check(AutoSolverSummaryStore.Shared.Data.attempts.Count==0&&new[]{"",".bak",".tmp"}.All(s=>!File.Exists(AutoSolverSummaryStore.Shared.FilePath+s)),"Solver summary and its cached history reset");Check(File.ReadAllText(sentinel)=="keep","Unrelated editor files preserved");
                Check(EconomyService.Coins==EconomyService.Config.startingCoins&&EconomyService.Diamonds==EconomyService.Config.startingDiamonds&&EconomyService.Rewards.Count==0,"Wallet and pending rewards reset to install defaults");
                for(int i=0;i<4;i++)Check(PowerUpInventory.Quantity((PowerUpKind)i)==EconomyService.Config.startingStock[i],"Default inventory restored: "+i);
                Check(AutoSolverInventory.Count==EconomyService.Config.startingStock[4],"Auto solver stock reset");
                DataMenu.ResetActiveProfile();Check(!File.Exists(SessionPersistence.SavePath),"Repeated reset stays clean and removes recreated inventory");
                // Reproduce the reported path: defaults can be recreated before the next launch.
                LevelProgression.Reload();var recreatedBalance=EconomyService.Coins;
                Check(PlayerPrefs.GetInt(ProfilePaths.Key(FloodFill.ThreeD.Tutorial.TutorialStartup.FreshResetKey))==1,"Explicit reset intent survives recreated default catalog and wallet");
                EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
                EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");deadline=EditorApplication.timeSinceStartup+90;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
            }
            catch(Exception e){Fail(e);}
        }
        private static void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>deadline)throw new Exception("New install startup timed out.");if(!Application.isPlaying)return;
                var ui=UnityEngine.Object.FindAnyObjectByType<MobileUI>();var achievements=AchievementService.Instance;
                var tutorial=FloodFill.ThreeD.Tutorial.TutorialManager.Instance;
                if(ui==null||!ui.IsBuilt||achievements==null||!achievements.Ready||tutorial==null||!tutorial.Active||!tutorial.game.CanInteract)return;
                var state=new SerializedObject(ui);var menu=(GameObject)state.FindProperty("menu").objectReferenceValue;var continueButton=(GameObject)state.FindProperty("continueButton").objectReferenceValue;
                Check(!menu.activeInHierarchy,"Reset bypasses Main Menu");Check(!continueButton.activeInHierarchy,"Old Continue is not offered after reset");
                Check(!FloodFill.ThreeD.Tutorial.TutorialStartup.ExistingProfile&&tutorial.State.context==FloodFill.ThreeD.Tutorial.TutorialContext.Onboarding&&tutorial.State.level==1&&tutorial.State.step=="objective","Reset starts initial onboarding Level 1 despite recreated headers");
                Check(!PlayerPrefs.HasKey(ProfilePaths.Key(FloodFill.ThreeD.Tutorial.TutorialStartup.FreshResetKey)),"Reset marker is cleared only after onboarding intent is durable");
                Check(!achievements.Engine.Data.tiers.Any(t=>t.completed),"Achievements start at zero");Check(SessionPersistence.TryLoad(out var resumed)&&resumed.tutorial?.context==FloodFill.ThreeD.Tutorial.TutorialContext.Onboarding&&resumed.numberedLevel==1&&resumed.moveCount==0,"Only the new tutorial checkpoint exists");
                Check(FloodFill.ThreeD.Tutorial.TutorialStartup.Profile?.completed==false&&FloodFill.ThreeD.Tutorial.TutorialStartup.Profile?.migrated==false,"Reset profile is not marked as a migrated existing player");
                Check(LevelProgression.Unlocked(0,0,1)&&!LevelProgression.Unlocked(0,0,2)&&!LevelProgression.CustomUnlocked,"Campaign and Custom locks match fresh install");
                var validate=typeof(DataMenu).GetMethod("CanReset",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static);Check(!(bool)validate.Invoke(null,null),"Reset menu disabled during Play Mode");
                File.WriteAllText("/tmp/DataResetVerification.txt","PASS: "+checks+" checks; full profile and backup deletion, preferences, 1200 progression records, achievements, currency and stock defaults, summary cache, repeat reset, protected unrelated files, fresh onboarding startup after recreated default headers, no old Continue, fresh unlocks, and Play Mode guard.\n");
                EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();EditorApplication.delayCall+=()=>{PlayerSettings.companyName=company;PlayerSettings.productName=product;EditorApplication.Exit(0);};
            }
            catch(Exception e){Fail(e);}
        }
        private static void Fail(Exception e)
        {Debug.LogException(e);File.WriteAllText("/tmp/DataResetVerification.txt","FAIL: "+e);EditorApplication.update-=Tick;PlayerSettings.companyName=company;PlayerSettings.productName=product;EditorApplication.Exit(1);}
    }
}

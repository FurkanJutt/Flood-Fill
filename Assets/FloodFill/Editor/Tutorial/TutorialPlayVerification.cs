using System;
using System.IO;
using System.Linq;
using FloodFill.ThreeD;
using FloodFill.ThreeD.Tutorial;
using FloodFill.ThreeD.PowerUps;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UPLGamz.SplashScreen;
namespace FloodFill.EditorTools
{
    public static class TutorialPlayVerification
    {
        static string original,inventory,catalog,session,firstRun,expectedStartScene,expectedEditorScene;
        static bool fromSplash,earlySplash;static int warmFrame=-1;static int checks,stage;static double deadline;
        static string StableInventory(string json)=>System.Text.RegularExpressions.Regex.Replace(System.Text.RegularExpressions.Regex.Replace(json,@"(""latestUtcTicks""\s*:\s*)[0-9]+","$1{clock}"),@"(""revision""\s*:\s*)[0-9]+","$1{revision}");
        static void Check(bool ok,string name){checks++;if(!ok)throw new Exception(name);}
        public static void BeginBatch()=>Begin(false,false);
        public static void BeginFromSplashBatch()=>Begin(true,false);
        public static void BeginDuringSplashBatch()=>Begin(true,true);
        static void Begin(bool splash,bool early)
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Disposable project required.");
            string previousSelection=SessionState.GetString("FloodFill.SelectedEconomyTestRoot","");
            try
            {
                SessionState.SetString("FloodFill.SelectedEconomyTestRoot",Path.Combine(Application.dataPath,"invalid-profile"));
                bool blockedPath=false,blockedPrefs=false;
                try{var ignored=ProfilePaths.DevicePath;}catch(InvalidOperationException){blockedPath=true;}
                try{ProfilePaths.UnroutedKey("FloodFill3D.LevelCatalog.v1");}catch(InvalidOperationException){blockedPrefs=true;}
                Check(blockedPath&&blockedPrefs,"Invalid disposable profile cannot silently write real files or preferences");
            }
            finally{SessionState.SetString("FloodFill.SelectedEconomyTestRoot",previousSelection);}
            fromSplash=splash;earlySplash=early;
            original=Path.Combine(ProfilePaths.TestBase,"tutorial-preserved-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(original);ProfilePaths.SetEditorTestRoot(original);PowerUpInventory.ResetCacheForVerification();LevelProgression.ClearProfileCache();
            var fixture=PowerUpInventory.ReadIsolatedTestProfile(original);fixture.economy.coins=12345;fixture.stock[0]=19;PowerUpInventory.SaveIsolatedTestProfile(original,fixture.economy,fixture.stock,out _);
            TutorialStartup.Store(new TutorialProfile{completed=true,migrated=true,nextLevel=6});
            LevelProgression.Record(0,0,1,3,3);LevelProgression.Record(0,0,2,2,3);LevelProgression.Record(0,0,3,3,3);
            File.WriteAllText(SessionPersistence.SavePath,"ordinary-save-preserve-byte-for-byte");session=File.ReadAllText(SessionPersistence.SavePath);inventory=File.ReadAllText(PowerUpInventory.StorePath);catalog=PlayerPrefs.GetString(ProfilePaths.Key("FloodFill3D.LevelCatalog.v1"));
            expectedEditorScene=splash?"Assets/SplashScreen/Scenes/SplashScreen.unity":"Assets/FloodFill/Scenes/FloodFill3DDemo.unity";
            EditorSceneManager.OpenScene(expectedEditorScene);
            if(splash)EditorSceneManager.playModeStartScene=AssetDatabase.LoadAssetAtPath<SceneAsset>(expectedEditorScene);
            expectedStartScene=AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene);
            EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
            deadline=EditorApplication.timeSinceStartup+150;EditorApplication.update+=Tick;
            if(early)
            {
                // Build a healthy installed profile first. The original fixture deliberately has
                // old completed levels with no economy ledger; normal startup reconciles those.
                // That ordinary first-load housekeeping must precede the byte-preservation baseline.
                EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");
                EditorSceneManager.playModeStartScene=AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");
                stage=-3;EditorApplication.EnterPlaymode();
            }
            else {stage=-1;EditorApplication.EnterPlaymode();}
        }
        static int CountMainScenes()
        {
            int count=0;for(int i=0;i<SceneManager.sceneCount;i++)if(SceneManager.GetSceneAt(i).path=="Assets/FloodFill/Scenes/FloodFill3DDemo.unity")count++;
            return count;
        }
        static void CheckSingleTutorialScene()
        {
            Check(CountMainScenes()==1&&SceneManager.sceneCount==1,"Tutorial run contains exactly one main scene and no splash scene");
            Check(UnityEngine.Object.FindObjectsByType<GameManager>(FindObjectsInactive.Include).Length==1,"Tutorial run has exactly one gameplay manager");
            Check(AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene)=="Assets/FloodFill/Scenes/FloodFill3DDemo.unity","Tutorial temporarily overrides the splash Play Mode start scene");
        }
        static void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Play Tutorial verification timeout.");
                if(stage==-3)
                {
                    if(!Application.isPlaying)return;var owner=TutorialManager.Instance;
                    if(owner==null||!owner.game.IsReady||!owner.ui.IsBuilt)return;
                    if(warmFrame<0){warmFrame=Time.frameCount;return;}if(Time.frameCount<=warmFrame+2)return;
                    stage=-2;EditorApplication.ExitPlaymode();return;
                }
                if(stage==-2)
                {
                    if(EditorApplication.isPlayingOrWillChangePlaymode)return;
                    EditorSceneManager.OpenScene(expectedEditorScene);
                    EditorSceneManager.playModeStartScene=AssetDatabase.LoadAssetAtPath<SceneAsset>(expectedEditorScene);
                    stage=-1;EditorApplication.EnterPlaymode();return;
                }
                if(stage==-1)
                {
                    if(!Application.isPlaying)return;
                    if(earlySplash)
                    {
                        var splash=UnityEngine.Object.FindAnyObjectByType<SplashScreenController>();
                        if(splash==null||splash.Phase!=SplashScreenController.SplashPhase.Playing)return;
                        Check(SceneManager.GetActiveScene().name=="SplashScreen"&&!SceneManager.GetSceneByPath("Assets/FloodFill/Scenes/FloodFill3DDemo.unity").isLoaded,"Early command starts while splash preload is still gated");
                    }
                    else
                    {
                        if(UnityEngine.Object.FindAnyObjectByType<SplashScreenController>()!=null)return;
                        var owner=TutorialManager.Instance;if(owner==null||!owner.game.IsReady||!owner.ui.IsBuilt)return;
                        Check(!owner.Active&&TutorialStartup.Profile.completed,"Original completed profile reaches its normal menu through splash");
                        Check(CountMainScenes()==1,"Original splash loads one main scene");
                    }
                    // Capture the baseline after any ordinary startup housekeeping, before the tool runs.
                    inventory=File.ReadAllText(PowerUpInventory.StorePath);catalog=PlayerPrefs.GetString(ProfilePaths.Key("FloodFill3D.LevelCatalog.v1"));
                    session=File.ReadAllText(SessionPersistence.SavePath);
                    stage=0;TutorialPlaySession.Play();return;
                }
                if(stage==0)
                {
                    if(!Application.isPlaying)return;var t=TutorialManager.Instance;if(t==null||!t.Active||!t.game.CanInteract)return;
                    CheckSingleTutorialScene();
                    Check(ProfilePaths.EditorTestRoot!=original&&ProfilePaths.IsIsolatedRoot(ProfilePaths.EditorTestRoot),"Play Tutorial uses a separate disposable profile");
                    Check(t.State.context==TutorialContext.Onboarding&&t.State.level==1&&t.State.step=="objective","Full tutorial starts despite completed onboarding and numbered progress");
                    Check(t.configuration.definitionVersion==Resources.Load<TutorialConfiguration>("FloodTutorial").definitionVersion,"New run uses varied lesson definitions");
                    Check(t.configuration.lessons.Select(l=>string.Join(",",l.colors)).Distinct().Count()==6,"Each lesson has a distinct color layout");
                    var undo=t.configuration.Lesson(5);Check(!undo.colors.Contains(undo.color),"Undo demonstration color is absent from the board");
                    Check(Directory.GetFiles(Path.GetFullPath(Path.Combine(Application.dataPath,"..","UserSettings","TutorialPreviewBackups")),"profile.json",SearchOption.AllDirectories).Any(),"Preview backs up the original profile before switching");
                    firstRun=ProfilePaths.EditorTestRoot;t.Acknowledge();stage=1;TutorialPlaySession.Play();return;
                }
                if(stage==1)
                {
                    if(!Application.isPlaying||ProfilePaths.EditorTestRoot==firstRun)return;
                    var t=TutorialManager.Instance;if(t==null||!t.Active||!t.game.CanInteract)return;
                    CheckSingleTutorialScene();
                    Check(t.State.level==1&&t.State.step=="objective","Play Tutorial restarts from lesson 1 even while another tutorial is playing");
                    Check(ProfilePaths.EditorTestRoot!=firstRun,"Repeated command gets a fresh disposable profile");stage=2;t.ui.LevelSelectionHome();return;
                }
                if(stage==2)
                {
                    if(!Application.isPlaying||ProfilePaths.EditorTestRoot!=original||TutorialPlaySession.IsPreviewActive)return;
                    var owner=TutorialManager.Instance;if(owner==null||!owner.ui.IsBuilt||!owner.game.IsReady)return;
                    Check(!owner.Active,"Returning to menus exits preview and resumes original completed onboarding");
                    Check(LevelProgression.Completed(0,0)==3,"Original completed levels restored during normal Play Mode");
                    stage=3;EditorApplication.ExitPlaymode();return;
                }
                if(Application.isPlaying||EditorApplication.isPlayingOrWillChangePlaymode)return;
                Check(AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene)==expectedStartScene,"Original Play Mode start scene restored");
                Check(SceneManager.sceneCount==1&&SceneManager.GetActiveScene().path==expectedEditorScene,"Original Editor scene setup restored without an added main scene");
                Check(ProfilePaths.EditorTestRoot==original,"Original profile selection restored after Stop");
                Check(StableInventory(File.ReadAllText(PowerUpInventory.StorePath))==StableInventory(inventory),"Real wallet, stock and onboarding flags unchanged");
                Check(File.ReadAllText(SessionPersistence.SavePath)==session,"Ordinary Continue unchanged");
                Check(PlayerPrefs.GetString(ProfilePaths.Key("FloodFill3D.LevelCatalog.v1"))==catalog,"Real campaign progress unchanged");
                File.WriteAllText("/tmp/FloodTutorialPlayVerification.txt","PASS: "+checks+" checks; splash="+fromSplash+", early="+earlySplash+"; single main scene and restored start-scene override; independent launch despite prior completion, varied boards, absent Undo color, profile restoration and byte-identical campaign/Continue and unchanged wallet, inventory, tutorial flags (excluding normal startup ad clock/revision).\n");EditorApplication.update-=Tick;EditorApplication.Exit(0);
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText("/tmp/FloodTutorialPlayVerification.txt","FAIL: "+e);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
        }
    }
}

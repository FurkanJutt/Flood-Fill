using System;
using System.IO;
using FloodFill.ThreeD;
using FloodFill.ThreeD.PowerUps;
using FloodFill.ThreeD.Tutorial;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace FloodFill.EditorTools
{
    public static class TutorialSelectionVerification
    {
        static int stage,lesson=1,checks;static double deadline;
        static string inventory,catalog,checkpoint;
        static void Check(bool value,string name){checks++;if(!value)throw new Exception(name);}
        public static void BeginBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Disposable project required.");
            string root=Path.Combine(ProfilePaths.TestBase,"tutorial-selection-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);ProfilePaths.SetEditorTestRoot(root);PowerUpInventory.ResetCacheForVerification();LevelProgression.ClearProfileCache();
            TutorialStartup.Store(new TutorialProfile{completed=true,migrated=true,nextLevel=6});
            for(int level=1;level<=6;level++)LevelProgression.Record(0,0,level,3,3);
            File.WriteAllText(SessionPersistence.SavePath,"preserve-ordinary-checkpoint");
            EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
            EditorSceneManager.playModeStartScene=null;EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");
            deadline=EditorApplication.timeSinceStartup+120;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
        }
        static void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Tutorial selection timed out at stage "+stage);
                if(!Application.isPlaying)return;
                var t=TutorialManager.Instance;if(t==null||!t.game.IsReady||!t.ui.IsBuilt)return;
                DG.Tweening.DOTween.CompleteAll();
                if(stage==0)
                {
                    if(t.Active||Time.frameCount<10)return;
                    inventory=File.ReadAllText(PowerUpInventory.StorePath);catalog=PlayerPrefs.GetString(ProfilePaths.Key("FloodFill3D.LevelCatalog.v1"));checkpoint=File.ReadAllText(SessionPersistence.SavePath);
                    t.ui.StartSelectedLevel(0,0,lesson);stage=1;return;
                }
                if(stage==1)
                {
                    if(t.game.IsLoading||t.game.BoardManager.IsStartAnimationPlaying||!t.presenter.panel.activeInHierarchy)return;
                    Check(t.Active&&t.State.context==TutorialContext.Practice&&t.State.level==lesson,"Selecting Easy Full Grid lesson "+lesson+" launches its tutorial in safe practice context");
                    Check(t.State.definitionVersion==t.configuration.definitionVersion,"Selection uses current authored lesson definition");
                    Check(t.State.step==(lesson==1?"objective":"intro"),"Lesson introduction is shown");
                    Check(File.ReadAllText(SessionPersistence.SavePath)==checkpoint,"Tutorial selection preserves ordinary Continue");
                    t.ExitPractice();
                    Check(PlayerPrefs.GetString(ProfilePaths.Key("FloodFill3D.LevelCatalog.v1"))==catalog,"Tutorial replay preserves campaign progress");
                    Check(File.ReadAllText(PowerUpInventory.StorePath)==inventory,"Tutorial replay preserves inventory, rewards and onboarding flags");
                    if(lesson++<6){t.ui.StartSelectedLevel(0,0,lesson);return;}
                    t.ui.StartSelectedLevel(0,0,7);stage=2;return;
                }
                if(t.game.IsLoading||t.game.BoardManager.IsStartAnimationPlaying)return;
                Check(!t.Active&&t.game.NumberedLevel==7,"Level 7 remains an ordinary generated level");
                File.WriteAllText("/tmp/FloodTutorialSelectionVerification.txt","PASS: "+checks+" checks; six level-selection lessons show authored introductions; replay preserves campaign, inventory and Continue; Level 7 remains ordinary.");
                EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();EditorApplication.delayCall+=()=>EditorApplication.Exit(0);
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText("/tmp/FloodTutorialSelectionVerification.txt","FAIL: "+e);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
        }
    }
}

using System;
using System.IO;
using System.Linq;
using FloodFill.ThreeD;
using FloodFill.ThreeD.Tutorial;
using FloodFill.ThreeD.PowerUps;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace FloodFill.EditorTools
{
    public static class TutorialPlayVerification
    {
        static string original,inventory,catalog,session,firstRun;static int checks,stage;static double deadline;
        static void Check(bool ok,string name){checks++;if(!ok)throw new Exception(name);}
        public static void BeginBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Disposable project required.");
            original=Path.Combine(ProfilePaths.TestBase,"tutorial-preserved-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(original);ProfilePaths.SetEditorTestRoot(original);PowerUpInventory.ResetCacheForVerification();LevelProgression.ClearProfileCache();
            var fixture=PowerUpInventory.ReadIsolatedTestProfile(original);fixture.economy.coins=12345;fixture.stock[0]=19;PowerUpInventory.SaveIsolatedTestProfile(original,fixture.economy,fixture.stock,out _);
            TutorialStartup.Store(new TutorialProfile{completed=true,migrated=true,nextLevel=6});
            LevelProgression.Record(0,0,1,3,3);LevelProgression.Record(0,0,2,2,3);LevelProgression.Record(0,0,3,3,3);
            File.WriteAllText(SessionPersistence.SavePath,"ordinary-save-preserve-byte-for-byte");session=File.ReadAllText(SessionPersistence.SavePath);inventory=File.ReadAllText(PowerUpInventory.StorePath);catalog=PlayerPrefs.GetString(ProfilePaths.Key("FloodFill3D.LevelCatalog.v1"));
            EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
            deadline=EditorApplication.timeSinceStartup+90;EditorApplication.update+=Tick;TutorialPlaySession.Play();
        }
        static void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Play Tutorial verification timeout.");
                if(stage==0)
                {
                    if(!Application.isPlaying)return;var t=TutorialManager.Instance;if(t==null||!t.Active||!t.game.CanInteract)return;
                    Check(ProfilePaths.EditorTestRoot!=original&&ProfilePaths.IsIsolatedRoot(ProfilePaths.EditorTestRoot),"Play Tutorial uses a separate disposable profile");
                    Check(t.State.context==TutorialContext.Onboarding&&t.State.level==1&&t.State.step=="objective","Full tutorial starts despite completed onboarding and numbered progress");
                    Check(t.configuration.definitionVersion==2,"New run uses varied lesson definitions");
                    Check(t.configuration.lessons.Select(l=>string.Join(",",l.colors)).Distinct().Count()==6,"Each lesson has a distinct color layout");
                    var undo=t.configuration.Lesson(5);Check(!undo.colors.Contains(undo.color),"Undo demonstration color is absent from the board");
                    firstRun=ProfilePaths.EditorTestRoot;t.Acknowledge();stage=1;TutorialPlaySession.Play();return;
                }
                if(stage==1)
                {
                    if(!Application.isPlaying||ProfilePaths.EditorTestRoot==firstRun)return;
                    var t=TutorialManager.Instance;if(t==null||!t.Active||!t.game.CanInteract)return;
                    Check(t.State.level==1&&t.State.step=="objective","Play Tutorial restarts from lesson 1 even while another tutorial is playing");
                    Check(ProfilePaths.EditorTestRoot!=firstRun,"Repeated command gets a fresh disposable profile");stage=2;EditorApplication.ExitPlaymode();return;
                }
                if(Application.isPlaying||EditorApplication.isPlayingOrWillChangePlaymode)return;
                Check(ProfilePaths.EditorTestRoot==original,"Original profile selection restored after Stop");
                Check(File.ReadAllText(PowerUpInventory.StorePath)==inventory,"Real wallet, stock and onboarding flags unchanged");
                Check(File.ReadAllText(SessionPersistence.SavePath)==session,"Ordinary Continue unchanged");
                Check(PlayerPrefs.GetString(ProfilePaths.Key("FloodFill3D.LevelCatalog.v1"))==catalog,"Real campaign progress unchanged");
                File.WriteAllText("/tmp/FloodTutorialPlayVerification.txt","PASS: "+checks+" checks; independent launch despite prior completion, varied boards, absent Undo color, profile restoration and byte-identical progress/inventory/Continue.\n");EditorApplication.update-=Tick;EditorApplication.Exit(0);
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText("/tmp/FloodTutorialPlayVerification.txt","FAIL: "+e);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
        }
    }
}

using System;
using System.Collections;
using System.IO;
using System.Reflection;
using FloodFill.ThreeD;
using FloodFill.ThreeD.PowerUps;
using FloodFill.ThreeD.Tutorial;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace FloodFill.EditorTools
{
    public static class RuntimeLevelSeedVerification
    {
        static IEnumerator routine;static int run,checks;static bool switching;
        static double deadline;static string[] roots;static int[,] seeds=new int[2,2];static string[,] hashes=new string[2,2];
        static void Check(bool ok,string message){checks++;if(!ok)throw new Exception(message);}
        public static void BeginBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Disposable project required.");
            PlayerSettings.companyName="FloodVerification";PlayerSettings.productName="RuntimeSeedDisposable";
            roots=new[]{Path.Combine(ProfilePaths.TestBase,"random-player-a-"+Guid.NewGuid().ToString("N")),Path.Combine(ProfilePaths.TestBase,"random-player-b-"+Guid.NewGuid().ToString("N"))};
            EditorSceneManager.playModeStartScene=null;EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
            EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");deadline=EditorApplication.timeSinceStartup+240;
            EditorApplication.update+=Tick;StartRun();
        }
        static void StartRun()
        {
            string root=roots[run==1?1:0];bool fresh=!Directory.Exists(root);Directory.CreateDirectory(root);ProfilePaths.SetEditorTestRoot(root);
            PowerUpInventory.ResetCacheForVerification();LevelProgression.ClearProfileCache();SessionPersistence.ClearNumberedDefinitionCache();
            if(fresh)
            {
                TutorialStartup.Store(new TutorialProfile{completed=true,migrated=true});
                for(int mode=0;mode<2;mode++)for(int level=1;level<10;level++)LevelProgression.Record(mode,0,level,3,3);
            }
            UnityEngine.Random.InitState(12345); // Identical shared RNG state must not produce identical player seeds.
            switching=false;routine=Run();EditorApplication.EnterPlaymode();
        }
        static void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Runtime level seed verification timeout at run "+run);
                if(!Application.isPlaying){if(switching&&!EditorApplication.isPlayingOrWillChangePlaymode)StartRun();return;}
                if(switching)return;
                EditorApplication.QueuePlayerLoopUpdate();if(routine.MoveNext())return;
                if(run++<2){switching=true;EditorApplication.ExitPlaymode();return;}
                File.WriteAllText("/tmp/FloodRuntimeLevelSeedVerification.txt","PASS: "+checks+" checks; different players receive different Easy Level 10 seeds/layouts in Full Grid and Random Shape; random creation behind loading; replay and cold reload preserve definitions; Continue preserves exact moved board; cloud validation passes; corrupt definitions are preserved without rerolling.");
                EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();EditorApplication.delayCall+=()=>EditorApplication.Exit(0);
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText("/tmp/FloodRuntimeLevelSeedVerification.txt","FAIL after "+checks+": "+e);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
        }
        static IEnumerator Run()
        {
            MobileUI ui;GameManager game;
            while((ui=UnityEngine.Object.FindAnyObjectByType<MobileUI>())==null||!ui.IsBuilt||(game=UnityEngine.Object.FindAnyObjectByType<GameManager>())==null||!game.IsReady)yield return null;
            for(int mode=0;mode<2;mode++)
            {
                string path=SessionPersistence.LevelPath(mode,0,10);
                Check(File.Exists(path)==(run==2),"Only previously generated levels have a persistent definition before selection");
                ui.StartSelectedLevel(mode,0,10);
                Check(game.IsLoading,"First selection/replay enters loading before showing a board");
                if(run!=2)Check(!File.Exists(path),"A new level is not bound before generation/validation completes");
                while(game.IsLoading||!game.CanInteract)yield return null;
                var definition=game.ActiveLevelDefinition;
                Check(definition!=null&&File.Exists(path)&&definition.seed==game.BoardManager.LastGenerationSeed,"Prepared board seed is saved with its immutable definition");
                string json=File.ReadAllText(path),hash=definition.boardHash;int seed=definition.seed;
                Check(SessionPersistence.ValidateCloudDefinition("numbered-levels-v1/"+SessionPersistence.LevelId(mode,0,10)+".json",json,out _),"Random-seed definition validates for cloud storage");
                if(run<2){seeds[run,mode]=seed;hashes[run,mode]=hash;}
                else Check(seed==seeds[0,mode]&&hash==hashes[0,mode],"Cold reload restores the original player's exact board");
                if(run==1)Check(seed!=seeds[0,mode]&&hash!=hashes[0,mode],"Two players at the same level have distinct seeds and board layouts");
                game.RestartCurrentGame();while(game.IsLoading||!game.CanInteract)yield return null;
                Check(game.ActiveLevelDefinition.seed==seed&&game.ActiveLevelDefinition.boardHash==hash&&File.ReadAllText(path)==json,"Restart reuses the saved board without rewriting it");
                game.SelectColor((game.BoardManager.StartingVoxel.ColorIndex+1)%6);
                typeof(GameManager).GetMethod("HandleVoxelClicked",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(game,new object[]{game.BoardManager.StartingVoxel});
                while(!game.CanInteract||Time.time<game.BoardManager.VisualsSettledAt)yield return null;
                Check(game.MoveCount==1,"Random board accepts an actual move");
                game.BoardManager.TryCapturePersistentState(out var moved);string movedJson=JsonUtility.ToJson(moved);
                ui.ExecuteAuthoredAction(UIAction.ReturnToMenu,0);
                Check(game.ContinueSavedGame(),"Continue loads the randomized level session");ui.EnterTutorialHUD();
                while(game.IsLoading||!game.CanInteract)yield return null;
                game.BoardManager.TryCapturePersistentState(out var continued);
                Check(game.MoveCount==1&&JsonUtility.ToJson(continued)==movedJson&&game.ActiveLevelDefinition.seed==seed,"Continue restores exact board, move count and original random seed");
                ui.ExecuteAuthoredAction(UIAction.ReturnToMenu,0);
                if(run==0&&mode==0)
                {
                    File.WriteAllText(path,"deliberately damaged definition");SessionPersistence.ClearNumberedDefinitionCache();
                    ui.StartSelectedLevel(mode,0,10);while(game.IsLoading)yield return null;
                    Check(!string.IsNullOrEmpty(game.LoadingError)&&File.ReadAllText(path)=="deliberately damaged definition","Damaged saved definitions fail safely instead of choosing a new seed");
                    File.WriteAllText(path,json);SessionPersistence.ClearNumberedDefinitionCache();ui.ExecuteAuthoredAction(UIAction.ReturnToMenu,0);
                }
            }
        }
    }
}

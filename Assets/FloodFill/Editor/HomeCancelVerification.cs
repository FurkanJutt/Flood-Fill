using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using FloodFill.ThreeD;
using FloodFill.ThreeD.PowerUps;
using FloodFill.ThreeD.Tutorial;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.EditorTools
{
    public static class HomeCancelVerification
    {
        static IEnumerator routine;static double deadline;static int checks;
        static double Now=>EditorApplication.timeSinceStartup;
        static GameObject Screen(MobileUI ui,string field)=>(GameObject)typeof(MobileUI).GetField(field,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(ui);
        static void Check(bool value,string message){checks++;if(!value)throw new Exception(message);}
        static void Click(MobileUI ui,string screen,UIAction action)=>Screen(ui,screen).GetComponentsInChildren<UIActionBinding>(true).Single(b=>b.action==action).GetComponent<Button>().onClick.Invoke();
        public static void BeginBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Disposable project required.");
            PlayerSettings.companyName="FloodVerification";PlayerSettings.productName="HomeCancelDisposable";
            string root=Path.Combine(ProfilePaths.TestBase,"home-cancel-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);ProfilePaths.SetEditorTestRoot(root);
            PowerUpInventory.ResetCacheForVerification();LevelProgression.ClearProfileCache();TutorialStartup.Store(new TutorialProfile{completed=true,migrated=true});
            for(int level=1;level<=6;level++)LevelProgression.Record(0,0,level,3,3);
            EditorSceneManager.playModeStartScene=null;EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
            EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");routine=Run();deadline=Now+120;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
        }
        static void Tick()
        {
            try
            {
                if(Now>deadline)throw new Exception("Home cancellation test timeout.");
                if(!Application.isPlaying)return;
                EditorApplication.QueuePlayerLoopUpdate();if(routine.MoveNext())return;
                File.WriteAllText("/tmp/FloodHomeCancelVerification.txt","PASS: "+checks+" checks; animated Back restores HUD/input/clock, repeated Back is safe, board and checkpoint preserved, Pause origin stays paused, Quit Back returns to menu.");
                EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();EditorApplication.delayCall+=()=>EditorApplication.Exit(0);
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText("/tmp/FloodHomeCancelVerification.txt","FAIL after "+checks+": "+e);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
        }
        static IEnumerator Run()
        {
            MobileUI ui;GameManager game;
            while((ui=UnityEngine.Object.FindAnyObjectByType<MobileUI>())==null||!ui.IsBuilt||(game=UnityEngine.Object.FindAnyObjectByType<GameManager>())==null||!game.IsReady)yield return null;
            ui.StartSelectedLevel(0,0,7);while(!game.CanInteract)yield return null;
            game.SelectColor((game.BoardManager.StartingVoxel.ColorIndex+1)%6);
            typeof(GameManager).GetMethod("HandleVoxelClicked",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(game,new object[]{game.BoardManager.StartingVoxel});
            while(!game.CanInteract||Time.time<game.BoardManager.VisualsSettledAt)yield return null;
            int moves=game.MoveCount;Check(moves==1,"Fixture has one committed move");
            game.BoardManager.TryCapturePersistentState(out var board);string original=JsonUtility.ToJson(board);
            for(int repeat=0;repeat<2;repeat++)
            {
                Click(ui,"hud",UIAction.Home);var prompt=Screen(ui,"homeConfirmation");var motion=prompt.GetComponent<PromptMotion>();
                Check(prompt.activeInHierarchy&&!game.CanInteract,"Home opens confirmation and pauses input");
                double opening=Now+.4;while(Now<opening)yield return null;
                double elapsed=game.ElapsedSeconds;
                Click(ui,"homeConfirmation",UIAction.CancelHome);Click(ui,"homeConfirmation",UIAction.CancelHome);
                Check(motion!=null&&motion.IsClosing&&prompt.activeInHierarchy,"Back runs real shrink-out animation");
                Check(!game.CanInteract&&game.ElapsedSeconds==elapsed,"Input and clock remain paused when closing starts");
                while(prompt.activeInHierarchy)yield return null;
                Check(Screen(ui,"hud").activeInHierarchy&&game.CanInteract&&!game.IsGamePaused,"Back restores HUD and gameplay after closing");
                game.BoardManager.TryCapturePersistentState(out board);Check(JsonUtility.ToJson(board)==original&&game.MoveCount==moves,"Back preserves board and moves");
                Check(SessionPersistence.TryLoad(out var saved)&&saved.moveCount==moves,"Continue checkpoint remains valid");
                double resumed=Now+.2;while(Now<resumed)yield return null;
                Check(game.ElapsedSeconds>elapsed,"Elapsed clock resumes");
            }
            Click(ui,"hud",UIAction.Pause);Click(ui,"pause",UIAction.Home);
            while(!Screen(ui,"homeConfirmation").activeInHierarchy)yield return null;
            Click(ui,"homeConfirmation",UIAction.CancelHome);while(Screen(ui,"homeConfirmation").activeInHierarchy)yield return null;
            Check(Screen(ui,"pause").activeInHierarchy&&!game.CanInteract&&game.IsGamePaused,"Back from Pause origin restores Pause without resuming");
            Click(ui,"pause",UIAction.Resume);while(!game.CanInteract)yield return null;
            Check(Screen(ui,"hud").activeInHierarchy,"Pause Resume still works");
            ui.ExecuteAuthoredAction(UIAction.ReturnToMenu,0);Click(ui,"menu",UIAction.Quit);
            Click(ui,"homeConfirmation",UIAction.CancelHome);while(Screen(ui,"homeConfirmation").activeInHierarchy)yield return null;
            Check(Screen(ui,"menu").activeInHierarchy,"Quit cancellation still returns to main menu");
        }
    }
}

using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Linq;
using UnityEngine.UI;
using FloodFill.ThreeD;
using FloodFill.ThreeD.Economy;
using FloodFill.ThreeD.PowerUps;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace FloodFill.EditorTools
{
    public static class RestartPromptMotionVerification
    {
        static IEnumerator routine;static int checks;static double deadline;
        static double Now=>EditorApplication.timeSinceStartup;
        static void Check(bool value,string label){checks++;if(!value)throw new Exception(label);Debug.Log("[RestartMotion Verify] "+label);}
        public static void BeginBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Disposable project required.");
            string root=Path.Combine(ProfilePaths.TestBase,"restart-motion-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);ProfilePaths.SetEditorTestRoot(root);
            PowerUpInventory.ResetCacheForVerification();LevelProgression.ClearProfileCache();EconomyService.Ensure();
            FloodFill.ThreeD.Tutorial.TutorialStartup.Store(new FloodFill.ThreeD.Tutorial.TutorialProfile{completed=true,migrated=true});
            EditorApplication.isPaused=false;EditorSceneManager.playModeStartScene=null;EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
            EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");routine=Run();deadline=Now+150;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
        }
        static void Tick()
        {
            try
            {
                if(Now>deadline)throw new Exception("Restart animation timeout.");
                if(!Application.isPlaying)return;EditorApplication.QueuePlayerLoopUpdate();if(routine.MoveNext())return;
                File.WriteAllText("/tmp/FloodRestartMotionVerification.txt","PASS: "+checks+" checks. Real unfinished save; pop-in and visible shrink-out; unscaled timing; Back preserves save; navigation cancels pending restart; repeated Confirm restarts once after close; authored scale restored; in-game Solver popup, Cancel, interrupted activation and single-stock completed playback verified.");
                EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();EditorApplication.delayCall+=()=>EditorApplication.Exit(0);
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText("/tmp/FloodRestartMotionVerification.txt","FAIL after "+checks+": "+e);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
        }
        static IEnumerator Run()
        {
            MobileUI ui;GameManager game;
            while((ui=UnityEngine.Object.FindAnyObjectByType<MobileUI>())==null||!ui.IsBuilt||(game=UnityEngine.Object.FindAnyObjectByType<GameManager>())==null||!game.IsReady)yield return null;
            ui.StartSelectedLevel(0,0,1);while(!game.CanInteract)yield return null;
            game.SelectColor((game.CurrentPlayerColor+1)%6);typeof(GameManager).GetMethod("HandleVoxelClicked",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(game,new object[]{game.BoardManager.StartingVoxel});
            while(!game.CanInteract)yield return null;Check(game.MoveCount==1,"Fixture contains one actual committed move");
            ui.ExecuteAuthoredAction(UIAction.ReturnToMenu,0);string saved=File.ReadAllText(SessionPersistence.SavePath);
            ui.OpenLevelSelection();var levels=(LevelSelection)new SerializedObject(ui).FindProperty("levelSelection").objectReferenceValue;levels.Select(0,0);Time.timeScale=0;
            levels.StartLevel(1);var motion=levels.restartPrompt.GetComponent<PromptMotion>();
            Check(motion!=null&&levels.restartPrompt.activeSelf&&motion.card.localScale.x<1,"Matching saved level opens pop-in prompt");
            double settle=Now+.3;while(Now<settle)yield return null;
            Check(motion.card.localScale==Vector3.one,"Pop-in finishes at authored scale while paused");
            levels.restartBack.onClick.Invoke();levels.restartBack.onClick.Invoke();Check(motion.IsClosing&&!levels.navigationContent.interactable,"Back animates before restoring navigation");
            double closing=Now+motion.closeDuration*.6;while(Now<closing)yield return null;
            Check(levels.restartPrompt.activeSelf&&motion.card.localScale.x<.8f&&levels.restartPrompt.GetComponent<CanvasGroup>().alpha>.9f,"Inward shrink remains visible before fading");
            while(levels.restartPrompt.activeSelf)yield return null;
            Check(levels.navigationContent.interactable&&File.ReadAllText(SessionPersistence.SavePath)==saved&&game.MoveCount==1,"Back preserves save and restores navigation");
            levels.StartLevel(1);levels.restartContinue.onClick.Invoke();ui.ExecuteAuthoredAction(UIAction.Menu,0);double cancel=Now+.35;while(Now<cancel)yield return null;
            Check(!game.IsLoading&&game.MoveCount==1&&File.ReadAllText(SessionPersistence.SavePath)==saved,"Navigation cancels an unfinished closing callback");
            ui.OpenLevelSelection();levels.Select(0,0);levels.StartLevel(1);levels.restartContinue.onClick.Invoke();levels.restartContinue.onClick.Invoke();
            Check(!game.IsLoading&&game.MoveCount==1,"Confirm waits for shrink-out before restarting");
            while(levels.restartPrompt.activeSelf)yield return null;Time.timeScale=1;while(!game.CanInteract)yield return null;
            Check(game.NumberedLevel==1&&game.MoveCount==0,"Confirmed level restarts once after animation completes");
            Check(motion.card.localScale==Vector3.one,"Closing restores authored popup scale");
            Check(AutoSolverInventory.Add(1),"Solver stock fixture added");
            var solverButton=ui.GetComponentsInChildren<UIActionBinding>(true).Single(b=>b.action==UIAction.PromptAutoSolver).GetComponent<Button>();
            while(!solverButton.IsInteractable())yield return null;
            var prompt=(GameObject)new SerializedObject(ui).FindProperty("autoSolverConfirmation").objectReferenceValue;
            string checkpoint=File.ReadAllText(SessionPersistence.SavePath);int moves=game.MoveCount;
            Time.timeScale=0;ui.ExecuteAuthoredAction(UIAction.PromptAutoSolver,0);var solverMotion=prompt.GetComponent<PromptMotion>();
            Check(solverMotion!=null&&prompt.activeSelf&&solverMotion.card.localScale.x<1,"In-game Solver confirmation pops in");
            double solverOpen=Now+.32;while(Now<solverOpen)yield return null;
            Check(solverMotion.card.localScale==Vector3.one,"Solver prompt pop-in completes while paused");
            ui.ExecuteAuthoredAction(UIAction.CancelAutoSolver,0);ui.ExecuteAuthoredAction(UIAction.CancelAutoSolver,0);
            Check(prompt.activeSelf&&solverMotion.IsClosing&&AutoSolverInventory.Count==1,"Cancel animates without consuming Solver stock");
            while(prompt.activeSelf)yield return null;
            Check(game.CanInteract&&game.MoveCount==moves&&AutoSolverInventory.Count==1&&File.ReadAllText(SessionPersistence.SavePath)==checkpoint,"Cancel preserves board, stock and checkpoint");
            while(!solverButton.IsInteractable())yield return null;
            ui.ExecuteAuthoredAction(UIAction.PromptAutoSolver,0);ui.ExecuteAuthoredAction(UIAction.ConfirmAutoSolver,0);ui.ExecuteAuthoredAction(UIAction.Pause,0);
            double interrupt=Now+.35;while(Now<interrupt)yield return null;
            Check(AutoSolverInventory.Count==1&&game.MoveCount==moves,"Navigation cancels pending Solver activation");
            ui.ExecuteAuthoredAction(UIAction.Resume,0);while(!game.CanInteract||!solverButton.IsInteractable())yield return null;
            ui.ExecuteAuthoredAction(UIAction.PromptAutoSolver,0);ui.ExecuteAuthoredAction(UIAction.ConfirmAutoSolver,0);ui.ExecuteAuthoredAction(UIAction.ConfirmAutoSolver,0);
            Check(prompt.activeSelf&&solverMotion.IsClosing&&AutoSolverInventory.Count==1&&game.MoveCount==moves,"Confirm waits for shrink-out before activation");
            while(prompt.activeSelf)yield return null;
            while(AutoSolverInventory.Count>0)yield return null;Time.timeScale=1;
            Check(AutoSolverInventory.Count==0,"Confirmed playback consumes one Solver after animation");
            while(game.State==GameManager.GameState.Playing)yield return null;
            Check(game.State==GameManager.GameState.Won&&AutoSolverInventory.Count==0,"Solver completes normally after animated confirmation");
        }
    }
}

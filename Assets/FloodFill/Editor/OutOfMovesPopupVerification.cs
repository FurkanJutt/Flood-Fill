using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using FloodFill.ThreeD;
using FloodFill.ThreeD.Advertisements;
using FloodFill.ThreeD.Economy;
using FloodFill.ThreeD.PowerUps;
using FloodFill.ThreeD.Solver;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;
namespace FloodFill.EditorTools
{
    public static class OutOfMovesPopupVerification
    {
        static readonly Stack<IEnumerator> routines=new Stack<IEnumerator>();static double deadline;static int checks;
        static double Now=>EditorApplication.timeSinceStartup;
        const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
        static void Check(bool value,string text){if(!value)throw new Exception(text);checks++;Debug.Log("[Out of Moves Verify] "+text);}
        public static void BeginBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Disposable verification project required");
            PlayerSettings.companyName="FloodFillVerification";PlayerSettings.productName="OutOfMovesVerification";
            string profile=Path.Combine(ProfilePaths.TestBase,"out-of-moves-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(profile);ProfilePaths.SetEditorTestRoot(profile);PowerUpInventory.ResetCacheForVerification();LevelProgression.ClearProfileCache();EconomyService.Ensure();FloodFill.ThreeD.Tutorial.TutorialStartup.Store(new FloodFill.ThreeD.Tutorial.TutorialProfile{completed=true,migrated=true});
            EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;EditorSceneManager.playModeStartScene=null;EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");routines.Clear();routines.Push(Run());deadline=Now+180;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
        }
        static void Tick()
        {
            try
            {
                if(Now>deadline)throw new Exception("Out of Moves verification timed out");if(!Application.isPlaying)return;EditorApplication.QueuePlayerLoopUpdate();
                while(routines.Count>0){var top=routines.Peek();if(!top.MoveNext()){routines.Pop();continue;}if(top.Current is IEnumerator nested){routines.Push(nested);continue;}return;}
                File.WriteAllText("/tmp/OutOfMovesVerification.txt","PASS: "+checks+" checks. Actual move-limit losses, stats, partial capture, responsive layouts, replay seed, Home, Levels, and unchanged victory route. Isolated test profile.");EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();EditorApplication.delayCall+=()=>EditorApplication.Exit(0);
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText("/tmp/OutOfMovesVerification.txt","FAIL after "+checks+": "+e);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
        }
        static IEnumerator Wait(float seconds){double end=Now+seconds;while(Now<end)yield return null;}
        static Button Action(OutOfMovesPopup popup,UIAction action)=>popup.GetComponentsInChildren<UIActionBinding>(true).Single(b=>b.action==action).GetComponent<Button>();
        static IEnumerator Lose(GameManager game,OutOfMovesPopup popup)
        {
            while(!game.CanInteract)yield return null;
            var absent=Enumerable.Range(0,game.PowerUpColorCount).Where(i=>!game.BoardManager.HasColor(i)).Take(2).ToArray();
            // With a full palette, alternating only two colors leaves the other
            // color regions untouched, so this is still a genuine failed attempt.
            if(absent.Length!=2)absent=new[]{0,1};
            int index=0;while(game.State==GameManager.GameState.Playing)
            {
                if(!game.CanInteract){yield return null;continue;}
                game.SelectColor(absent[index++%2]);typeof(GameManager).GetMethod("HandleVoxelClicked",Flags).Invoke(game,new object[]{game.BoardManager.StartingVoxel});yield return null;
            }
            while(!game.IsResultReady||!popup.gameObject.activeInHierarchy)yield return null;
            Check(game.State==GameManager.GameState.Lost&&game.MoveCount==game.CurrentMoveBudget,"Actual move budget produces a loss and displays the authored popup");
        }
        static IEnumerator Run()
        {
            MobileUI ui;GameManager game;while((ui=Object.FindAnyObjectByType<MobileUI>())==null||!ui.IsBuilt||(game=Object.FindAnyObjectByType<GameManager>())==null||!game.IsReady)yield return null;
            AdvertisementConfiguration.Asset.interstitialEnabled=false;
            var popup=ui.GetComponentInChildren<OutOfMovesPopup>(true);Check(popup!=null,"Updated GameResults resolves in the actual scene");
            Check(popup.heroGlow.sprite.name=="Glossy Blue UI Assets Sheet_1"&&popup.transform.Find("Content/PopupCard/Hourglass").GetComponent<Image>().sprite.name=="Glossy Blue UI Assets Sheet_0","Supplied hourglass and blue glow sprites are assigned");
            var leaf=popup.transform.Find("Content/PopupCard/LeftLaurel").GetComponent<Image>();var mirrored=popup.transform.Find("Content/PopupCard/RightLaurel");
            Check(leaf.sprite.name=="Glossy Blue UI Assets Sheet_2"&&mirrored.localScale.x<0,"Supplied silver branch is mirrored for the right side");
            Check(popup.GetComponentsInChildren<Button>(true).Length==3&&Action(popup,UIAction.Result)!=null&&Action(popup,UIAction.ReturnToMenu)!=null&&Action(popup,UIAction.Levels)!=null,"Exactly Play Again, Home and Levels actions are present");
            Check(ui.EditorPreviewLabel(popup.gameObject)=="Out of Moves","Existing inspector preview exposes the updated screen");
            ui.StartSelectedLevel(0,0,1);while(!game.CanInteract)yield return null;
            int seed=game.BoardManager.LastGenerationSeed;long coins=EconomyService.Coins,diamonds=EconomyService.Diamonds;
            yield return Lose(game,popup);yield return Wait(.9f);
            Check(popup.level.text=="LEVEL 1"&&popup.title.text=="OUT OF MOVES"&&popup.primaryLabel.text=="PLAY AGAIN","Live title, level and primary action are correct");
            Check(popup.moves.text=="<color=#FFDA42>"+game.MoveCount+"</color> / "+game.CurrentMoveBudget&&popup.score.text==game.Score.ToString("N0"),"Moves, allowance and final score come from the failed attempt");
            int count=game.BoardManager.CapturedVoxelCount,total=game.BoardManager.TotalVoxelCount;
            Check(popup.captured.text==count.ToString("N0")+" / "+total.ToString("N0")&&Mathf.Abs(popup.captureFill.fillAmount-(float)count/total)<.0001f,"Capture count and bar agree with the board");
            Check(EconomyService.Coins==coins&&EconomyService.Diamonds==diamonds,"Presenting a loss does not grant victory rewards");
            popup.SetValues(20,17,17,300,295,296);Check(popup.capturedPercentage.text=="99.66%"&&popup.captureFill.fillAmount<1,"Near-complete failure never rounds to 100 percent");
            popup.SetValues(0,0,0,0,0,0);Check(popup.level.text=="CUSTOM LEVEL"&&popup.capturedPercentage.text=="0%","Custom and empty-board display is well defined");popup.Present(game);
            var fixture=new GameObject("Responsive Layout Fixture",typeof(RectTransform));var frame=(RectTransform)fixture.transform;
            try
            {
                foreach(var size in new[]{new Vector2(720,1280),new Vector2(1080,2400),new Vector2(1536,2048),new Vector2(1920,1080)})
                {
                    frame.sizeDelta=size;var instance=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/FloodFill/Prefabs/UI/GameResults.prefab"),frame,false);instance.SetActive(true);instance.GetComponent<PromptMotion>().FinishOpening();
                    var fit=instance.GetComponentInChildren<UIFit>();fit.SendMessage("LateUpdate");var card=(RectTransform)instance.transform.Find("Content/PopupCard");var corners=new Vector3[4];card.GetWorldCorners(corners);
                    Check(corners.All(p=>{var q=frame.InverseTransformPoint(p);return q.x>=frame.rect.xMin-.1f&&q.x<=frame.rect.xMax+.1f&&q.y>=frame.rect.yMin-.1f&&q.y<=frame.rect.yMax+.1f;}),"Popup fits without cropping at "+size);
                    Object.DestroyImmediate(instance);
                }
            }
            finally{Object.DestroyImmediate(fixture);}
            Action(popup,UIAction.Result).onClick.Invoke();while(!game.CanInteract)yield return null;
            Check(!popup.gameObject.activeSelf&&game.NumberedLevel==1&&game.MoveCount==0&&game.BoardManager.LastGenerationSeed==seed,"Play Again restarts the same level and seed");
            yield return Lose(game,popup);yield return Wait(.7f);Action(popup,UIAction.ReturnToMenu).onClick.Invoke();yield return Wait(.4f);
            var menu=(GameObject)new SerializedObject(ui).FindProperty("menu").objectReferenceValue;Check(menu.activeSelf&&!popup.gameObject.activeSelf,"Home returns to the main menu");
            ui.StartSelectedLevel(0,0,1);yield return Lose(game,popup);yield return Wait(.7f);Action(popup,UIAction.Levels).onClick.Invoke();yield return Wait(.5f);
            Check(ui.GetComponentInChildren<LevelSelection>(true).gameObject.activeSelf&&!popup.gameObject.activeSelf,"Levels opens existing level selection");
            ui.StartSelectedLevel(0,0,1);while(!game.CanInteract)yield return null;
            var solution=game.LastSolverResult;Check(solution!=null&&solution.SolutionValidated,"Replay has a validated winning solution for regression check");
            game.BoardManager.TryCreateSolverSnapshot(out var snapshot);RegionGraph.TryBuild(snapshot,out var graph);
            for(int i=0;i<solution.BestColorSequence.Length;i++)
            {
                while(!game.CanInteract)yield return null;
                int logical=graph.RepresentativeLogicalIndices[solution.BestRegionSequence[i]];var cell=game.BoardManager.GetCell(logical%snapshot.Width,logical/snapshot.Width%snapshot.Height,logical/(snapshot.Width*snapshot.Height));
                game.SelectColor(solution.BestColorSequence[i]);typeof(GameManager).GetMethod("HandleVoxelClicked",Flags).Invoke(game,new object[]{cell});yield return null;
                if(game.State==GameManager.GameState.Won)break;
            }
            while(!game.IsResultReady)yield return null;yield return Wait(.3f);
            var victory=ui.GetComponentInChildren<VictoryPopup>(true);Check(game.State==GameManager.GameState.Won&&victory.gameObject.activeSelf&&!popup.gameObject.activeSelf,"Actual victory still uses the original victory popup");
        }
    }
}

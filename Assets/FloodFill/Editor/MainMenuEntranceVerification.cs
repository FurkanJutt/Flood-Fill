using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DG.Tweening;
using FloodFill.ThreeD;
using FloodFill.ThreeD.Advertisements;
using FloodFill.ThreeD.PowerUps;
using FloodFill.ThreeD.Economy;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.EditorTools
{
    public static class MainMenuEntranceVerification
    {
        static IEnumerator routine;static int checks;static double deadline;
        static double Now=>EditorApplication.timeSinceStartup;
        static void Check(bool value,string name){checks++;if(!value)throw new Exception(name);Debug.Log("[MenuEntrance Verify] "+name);}
        public static void BeginBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Disposable project required.");
            string root=Path.Combine(ProfilePaths.TestBase,"menu-entrance-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
            ProfilePaths.SetEditorTestRoot(root);PowerUpInventory.ResetCacheForVerification();LevelProgression.ClearProfileCache();EconomyService.Ensure();
            FloodFill.ThreeD.Tutorial.TutorialStartup.Store(new FloodFill.ThreeD.Tutorial.TutorialProfile{completed=true,migrated=true});
            EditorApplication.isPaused=false;EditorSceneManager.playModeStartScene=null;EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
            EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");routine=Run();deadline=Now+120;
            EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
        }
        static void Tick()
        {
            try
            {
                if(Now>deadline)throw new Exception("Menu entrance verification timeout.");
                if(!Application.isPlaying)return;EditorApplication.QueuePlayerLoopUpdate();
                if(routine.MoveNext())return;
                File.WriteAllText("/tmp/FloodMainMenuEntranceVerification.txt","PASS: "+checks+" checks. Authored component coverage; Quit first; staggered bottom-up entrance; controls remain enabled; immediate navigation cancels/restores; replay and tween ownership; unscaled animation; authored layout/scale and inventory preserved; achievements, level grid, custom screen entries/rebinds and whole Settings panel pop-in/out verified.");
                EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();EditorApplication.delayCall+=()=>EditorApplication.Exit(0);
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText("/tmp/FloodMainMenuEntranceVerification.txt","FAIL after "+checks+": "+e);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
        }
        static IEnumerator Run()
        {
            MobileUI ui;GameManager game;
            while((ui=UnityEngine.Object.FindAnyObjectByType<MobileUI>())==null||!ui.IsBuilt||(game=UnityEngine.Object.FindAnyObjectByType<GameManager>())==null||!game.IsReady||AdvertisementService.Instance?.Initialized!=true)yield return null;
            double settle=Now+.4;while(Now<settle||AdvertisementService.Instance.FullScreenActive)yield return null;
            var menu=(GameObject)new SerializedObject(ui).FindProperty("menu").objectReferenceValue;
            var motion=menu.GetComponent<MainMenuEntrance>();Check(motion!=null,"Main menu has authored entrance controller");
            var buttons=menu.GetComponentsInChildren<Button>(true);var quit=buttons.Single(b=>b.GetComponent<UIActionBinding>()?.action==UIAction.Quit);
            Check(buttons.All(b=>motion.elements.Contains(b.transform)),"Every main-menu button participates, including Solver advertisement");
            Check(motion.elements.Any(t=>t.name=="FLOOD FILL Title")&&motion.elements.Any(t=>t.name=="A COLORFUL SPATIAL PUZZLE"),"Title and subtitle participate");
            Check(motion.elements.Any(t=>t.name=="CoinBalance")&&motion.elements.Any(t=>t.name=="DiamondBalance"),"Both currency components participate");
            ui.ExecuteAuthoredAction(UIAction.Help,0);
            var scales=motion.elements.ToDictionary(t=>t,t=>t.localScale);
            var positions=motion.elements.ToDictionary(t=>t,t=>((RectTransform)t).anchoredPosition);
            int stock=AutoSolverInventory.Count;Time.timeScale=0;ui.ExecuteAuthoredAction(UIAction.Menu,0);
            Check(motion.IsAnimating&&quit.transform.localScale==Vector3.zero,"Opening menu starts entrance with Quit hidden at zero scale");
            double first=Now+motion.stagger*.45;while(Now<first)yield return null;
            Check(quit.transform.localScale.x>0,"Quit starts popping before other components");
            Check(motion.elements.Where(t=>t!=quit.transform&&t.gameObject.activeInHierarchy).All(t=>t.localScale==Vector3.zero),"Remaining components wait for their stagger slot");
            Check(quit.IsInteractable(),"Entrance does not disable visible controls");
            ui.ExecuteAuthoredAction(UIAction.Help,0);
            Check(!motion.IsAnimating&&motion.elements.All(t=>t.localScale==scales[t]),"Immediate navigation cancels and restores all menu scales");
            ui.ExecuteAuthoredAction(UIAction.Menu,0);double end=Now+motion.elements.Length*motion.stagger+motion.popDuration+.15;
            DOTween.Kill(quit.transform);
            while(Now<end)yield return null;
            Check(!motion.IsAnimating&&motion.elements.All(t=>t.localScale==scales[t]),"Replayed entrance completes at authored scales despite button feedback tween cancellation");
            Check(motion.elements.All(t=>((RectTransform)t).anchoredPosition==positions[t]),"Authored layout positions unchanged");
            Check(AutoSolverInventory.Count==stock,"Menu animation does not modify inventory");
            Time.timeScale=1;
            var serialized=new SerializedObject(ui);
            var custom=(GameObject)serialized.FindProperty("setup").objectReferenceValue;
            var settings=(GameObject)serialized.FindProperty("settings").objectReferenceValue;
            var levels=(LevelSelection)serialized.FindProperty("levelSelection").objectReferenceValue;
            var achievements=(FloodFill.ThreeD.Achievements.AchievementScreen)serialized.FindProperty("achievementScreen").objectReferenceValue;
            var show=typeof(MobileUI).GetMethod("Show",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
            foreach(var screen in new[]{achievements.gameObject,levels.gameObject,custom})
            {
                System.Action open=()=>{if(screen==achievements.gameObject)ui.OpenAchievements();else if(screen==levels.gameObject)ui.OpenLevelSelection();else if(screen==settings)ui.ExecuteAuthoredAction(UIAction.Settings,0);else show.Invoke(ui,new object[]{custom});};
                Time.timeScale=0;open();var entrance=screen.GetComponent<ScreenEntrance>();
                Check(entrance!=null&&entrance.IsAnimating&&entrance.elements.Length>0,"Screen starts shared entrance: "+screen.name);
                if(screen==levels.gameObject)
                {
                    var tiles=levels.grid.GetComponentsInChildren<LevelButton>();
                    Check(entrance.rowGroup==levels.grid&&tiles.All(t=>t.transform.localScale==Vector3.zero),"Level grid uses row-based entrance");
                    var ordered=tiles.OrderByDescending(t=>((RectTransform)t.transform).anchoredPosition.y).ThenBy(t=>((RectTransform)t.transform).anchoredPosition.x).ToArray();
                    var tween=(Sequence)typeof(ScreenEntrance).GetField("animation",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(entrance);
                    Check(tween.Duration()<entrance.popDuration+(entrance.elements.Length-1)*entrance.stagger,"Row batching makes the screen open faster than individual tile staggering");
                    while(ordered[0].transform.localScale==Vector3.zero)yield return null;
                    Check(ordered.Take(5).All(t=>t.transform.localScale==ordered[0].transform.localScale),"All five buttons in the first row pop in together");
                    Check(ordered[0].transform.localScale.x>ordered[5].transform.localScale.x,"Second row starts after the first row");
                }
                if(screen==achievements.gameObject)Check(achievements.content.GetComponentsInChildren<FloodFill.ThreeD.Achievements.AchievementCard>().Any(c=>c.transform.localScale==Vector3.zero),"Visible pooled achievement cards enter individually");
                var elements=(Transform[])entrance.elements.Clone();
                ui.ExecuteAuthoredAction(UIAction.Menu,0);
                Check(!entrance.IsAnimating&&elements.All(t=>t.localScale.x>0),"Fast navigation restores every entry: "+screen.name);
                var rest=elements.ToDictionary(t=>t,t=>t.localScale);var authored=elements.ToDictionary(t=>t,t=>((RectTransform)t).anchoredPosition);
                open();double completed=Now+entrance.elements.Length*entrance.stagger+entrance.popDuration+.2;
                while(Now<completed)yield return null;
                Check(!entrance.IsAnimating&&elements.All(t=>t.localScale==rest[t]),"Screen entry completes while paused: "+screen.name);
                Check(elements.All(t=>((RectTransform)t).anchoredPosition==authored[t]),"Screen layout preserved: "+screen.name);
                open();
                if(screen==achievements.gameObject)achievements.Rebuild();
                else if(screen==levels.gameObject)levels.SetPage(1);
                else if(screen==settings)ui.ExecuteAuthoredAction(UIAction.SettingsBack,0);
                else typeof(MobileUI).GetMethod("RefreshChoices",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(ui,null);
                Check(!entrance.IsAnimating&&elements.All(t=>t.localScale==rest[t]),"Rebinding screen content restores animated scales: "+screen.name);
                ui.ExecuteAuthoredAction(UIAction.Menu,0);Time.timeScale=1;
            }
            Time.timeScale=0;ui.ExecuteAuthoredAction(UIAction.Settings,0);
            var panelMotion=settings.GetComponent<PromptMotion>();
            Check(panelMotion!=null&&settings.GetComponent<ScreenEntrance>()==null&&panelMotion.card==settings.transform,"Settings uses whole-panel motion instead of staggered child entries");
            var children=settings.GetComponentsInChildren<UnityEngine.UI.Selectable>(true);
            var childScales=children.ToDictionary(t=>t,t=>t.transform.localScale);
            Check(settings.transform.localScale.x<1,"Whole Settings panel begins pop-in together");
            double opened=Now+.32;while(Now<opened)yield return null;
            Check(settings.transform.localScale==Vector3.one&&children.All(t=>t.transform.localScale==childScales[t]),"Panel pop-in completes without scaling individual controls");
            ui.ExecuteAuthoredAction(UIAction.SettingsBack,0);ui.ExecuteAuthoredAction(UIAction.SettingsBack,0);
            Check(settings.activeSelf&&panelMotion.IsClosing,"Settings Back runs pop-out before navigating");
            double halfway=Now+panelMotion.closeDuration*.6;while(Now<halfway)yield return null;
            Check(settings.activeSelf&&settings.transform.localScale.x<.8f&&settings.GetComponent<CanvasGroup>().alpha>.9f,"Whole panel visibly shrinks before fading");
            while(settings.activeSelf)yield return null;
            Check(menu.activeInHierarchy&&settings.transform.localScale==Vector3.one,"Panel close restores scale and returns to main menu");Time.timeScale=1;
            ui.StartSelectedLevel(0,0,1);while(!game.CanInteract)yield return null;
            ui.ExecuteAuthoredAction(UIAction.Pause,0);Time.timeScale=0;ui.ExecuteAuthoredAction(UIAction.Settings,0);
            Check(settings.GetComponent<PromptMotion>()!=null&&settings.transform.localScale.x<1,"Whole Settings panel also animates when opened from pause");
            ui.ExecuteAuthoredAction(UIAction.SettingsBack,0);while(settings.activeSelf)yield return null;
            var pause=(GameObject)serialized.FindProperty("pause").objectReferenceValue;
            Check(pause.activeInHierarchy&&!settings.activeSelf&&!game.CanInteract,"Settings Back returns to paused gameplay without resuming it");Time.timeScale=1;
        }
    }
}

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
        static float PanelScale(PromptMotion motion)=>motion.card.GetComponent<UIFit>()!=null?motion.card.GetComponent<UIFit>().PresentationScale:motion.card.localScale.x;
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
                File.WriteAllText("/tmp/FloodMainMenuEntranceVerification.txt","PASS: "+checks+" checks. Authored component coverage; Quit first; staggered bottom-up entrance; controls remain enabled; immediate navigation cancels/restores; replay and tween ownership; unscaled animation; authored layout/scale and inventory preserved; achievements, level grid, custom screen entries/rebinds and whole Settings panel, How to Play, Quit and Pause panel transitions and pause restart confirmation/save preservation and stationary backdrops with post-collapse fades verified.");
                EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();EditorApplication.delayCall+=()=>EditorApplication.Exit(0);
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText("/tmp/FloodMainMenuEntranceVerification.txt","FAIL after "+checks+": "+e);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
        }
        static IEnumerator Run()
        {
            MobileUI ui;GameManager game;
            while((ui=UnityEngine.Object.FindAnyObjectByType<MobileUI>())==null||!ui.IsBuilt||(game=UnityEngine.Object.FindAnyObjectByType<GameManager>())==null||!game.IsReady||AdvertisementService.Instance?.Initialized!=true)yield return null;
            double settle=Now+.4;while(Now<settle||AdvertisementService.Instance.FullScreenActive)yield return null;
            var originalSettingsScales=ui.GetComponentInChildren<SettingsPanel>(true).GetComponentsInChildren<Transform>(true).ToDictionary(t=>t,t=>t.localScale);
            var menu=(GameObject)new SerializedObject(ui).FindProperty("menu").objectReferenceValue;
            var motion=menu.GetComponent<MainMenuEntrance>();Check(motion!=null,"Main menu has authored entrance controller");
            var buttons=menu.GetComponentsInChildren<Button>(true);var quit=buttons.Single(b=>b.GetComponent<UIActionBinding>()?.action==UIAction.Quit);
            Check(buttons.All(b=>motion.elements.Contains(b.transform)),"Every main-menu button participates, including Solver advertisement");
            Check(motion.elements.Any(t=>t.name=="FLOOD FILL Title")&&motion.elements.Any(t=>t.name=="A COLORFUL SPATIAL PUZZLE"),"Title and subtitle participate");
            Check(motion.elements.Any(t=>t.name=="CoinBalance")&&motion.elements.Any(t=>t.name=="DiamondBalance"),"Both currency components participate");
            ui.ExecuteAuthoredAction(UIAction.Help,0);
            var scales=motion.elements.ToDictionary(t=>t,t=>t.localScale);
            var positions=motion.elements.ToDictionary(t=>t,t=>((RectTransform)t).anchoredPosition);
            int stock=AutoSolverInventory.Count;Time.timeScale=0;ui.ExecuteAuthoredAction(UIAction.Menu,0);while(!menu.activeInHierarchy)yield return null;
            Check(motion.IsAnimating&&quit.transform.localScale.x<1,"Opening menu starts entrance with Quit hidden at zero scale");
            double first=Now+motion.stagger*.45;while(Now<first)yield return null;
            Check(quit.transform.localScale.x>0,"Quit starts popping before other components");
            Check(motion.elements.Where(t=>t!=quit.transform&&t.gameObject.activeInHierarchy).All(t=>t.localScale==Vector3.zero),"Remaining components wait for their stagger slot");
            Check(quit.IsInteractable(),"Entrance does not disable visible controls");
            ui.ExecuteAuthoredAction(UIAction.Help,0);
            Check(!motion.IsAnimating&&motion.elements.All(t=>t.localScale==scales[t]),"Immediate navigation cancels and restores all menu scales");
            ui.ExecuteAuthoredAction(UIAction.Menu,0);while(!menu.activeInHierarchy)yield return null;double end=Now+motion.elements.Length*motion.stagger+motion.popDuration+.15;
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
                ui.ExecuteAuthoredAction(UIAction.Menu,0);while(!menu.activeInHierarchy)yield return null;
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
                ui.ExecuteAuthoredAction(UIAction.Menu,0);while(!menu.activeInHierarchy)yield return null;Time.timeScale=1;
            }
            Time.timeScale=0;ui.ExecuteAuthoredAction(UIAction.Settings,0);
            var panelMotion=settings.GetComponent<PromptMotion>();
            Check(panelMotion!=null&&settings.GetComponent<ScreenEntrance>()==null&&panelMotion.card!=settings.transform&&panelMotion.card.IsChildOf(settings.transform),"Settings uses whole-panel motion instead of staggered child entries");
            var children=settings.GetComponentsInChildren<UnityEngine.UI.Selectable>(true);
            var settingElements=panelMotion.componentGroups.SelectMany(g=>g.elements).ToArray();
            var childScales=children.ToDictionary(t=>t,t=>originalSettingsScales[t.transform]);
            Check(settings.transform.localScale==Vector3.one&&PanelScale(panelMotion)<1,"Settings content pops in while backdrop remains full screen");
            var settingsButtons=panelMotion.buttonElements.Where(t=>t.gameObject.activeInHierarchy).ToArray();
            Check(settingsButtons.All(t=>t.localScale==Vector3.zero)&&settings.GetComponent<SettingsPanel>()!=null,"Settings buttons and grouped rows wait for panel opening");
            double settingsStart=Now;while(Now<settingsStart+.12)yield return null;
            Check(settingsButtons.All(t=>t.localScale==Vector3.zero),"Settings buttons remain hidden until panel finishes opening");
            Check(panelMotion.componentGroups.Length==7&&settingElements.All(t=>t.localScale==Vector3.zero),"All updated setting rows wait for the panel opening");
            Check(panelMotion.componentGroups.Skip(1).Take(3).All(g=>g.elements[0].GetComponentInChildren<Slider>(true)!=null&&g.elements[0].GetComponentsInChildren<TMPro.TMP_Text>(true).Length>=2),"Each volume row groups its label, percentage and slider");
            var settingsSequence=(Sequence)typeof(PromptMotion).GetField("animation",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(panelMotion);
            settingsSequence.Goto(panelMotion.openDuration+panelMotion.buttonStagger+.01f,true);
            var volumeGroup=panelMotion.componentGroups[1].elements;
            Check(volumeGroup[0].localScale.x>0&&volumeGroup.All(t=>t.localScale==volumeGroup[0].localScale)&&panelMotion.componentGroups[2].elements.All(t=>t.localScale==Vector3.zero),"A setting's label, percentage and slider pop together before the next row");
            double opened=settingsStart+panelMotion.openDuration+(panelMotion.buttonElements.Length+panelMotion.componentGroups.Length)*panelMotion.buttonStagger+panelMotion.buttonPopDuration+.1;while(Now<opened)yield return null;
            Check(settings.transform.localScale==Vector3.one&&PanelScale(panelMotion)==1&&children.All(t=>t.transform.localScale==childScales[t]),"Settings panel and delayed button entrance finish with authored control scales");
            Check(settingElements.All(t=>t.localScale==originalSettingsScales[t]),"Every grouped settings label and control restores its authored scale");
            ui.ExecuteAuthoredAction(UIAction.SettingsBack,0);ui.ExecuteAuthoredAction(UIAction.SettingsBack,0);
            Check(settings.activeSelf&&panelMotion.IsClosing,"Settings Back runs pop-out before navigating");
            double closeStart=Now;double halfway=closeStart+panelMotion.closeDuration*.6;while(Now<halfway)yield return null;
            Check(settings.activeSelf&&settings.transform.localScale==Vector3.one&&PanelScale(panelMotion)<.8f&&settings.GetComponent<CanvasGroup>().alpha>.9f,"Content shrinks while the full-screen backdrop stays fixed and opaque");
            double fadeStart=closeStart+panelMotion.closeDuration+.02;while(Now<fadeStart)yield return null;
            Check(settings.activeSelf&&settings.transform.localScale==Vector3.one&&PanelScale(panelMotion)<.01f&&settings.GetComponent<CanvasGroup>().alpha<1&&settings.GetComponent<CanvasGroup>().alpha>0,"Backdrop fades quickly only after content has collapsed");
            while(settings.activeSelf)yield return null;
            Check(menu.activeInHierarchy&&settings.transform.localScale==Vector3.one,"Panel close restores scale and returns to main menu");Time.timeScale=1;
            var hud=(GameObject)new SerializedObject(ui).FindProperty("hud").objectReferenceValue;
            var hudEntrance=hud.GetComponent<ScreenEntrance>();
            Check(hudEntrance!=null&&!hudEntrance.collectOnOpen&&hudEntrance.elements.Length>=10,"HUD has authored grouped entrance controls");
            var hudScales=hudEntrance.elements.ToDictionary(t=>t,t=>t.localScale);
            var hudPositions=hudEntrance.elements.ToDictionary(t=>t,t=>((RectTransform)t).anchoredPosition);
            ui.StartSelectedLevel(0,0,1);while(!game.CanInteract||!hud.activeInHierarchy)yield return null;
            Check(hudEntrance.IsAnimating,"Entering gameplay starts HUD entrance");
            Time.timeScale=0;
            foreach(var button in hud.GetComponentsInChildren<Button>())DOTween.Kill(button.transform);
            double hudEnd=Now+hudEntrance.elements.Length*hudEntrance.stagger+hudEntrance.popDuration+.2;
            while(Now<hudEnd)yield return null;
            Check(!hudEntrance.IsAnimating&&hudEntrance.elements.All(t=>t.localScale==hudScales[t]),"HUD entrance restores scales while paused and tolerates button feedback");
            Check(hudEntrance.elements.All(t=>((RectTransform)t).anchoredPosition==hudPositions[t]),"HUD entrance preserves authored layout");
            var instruction=hud.GetComponentsInChildren<TMPro.TMP_Text>(true).Single(t=>t.text.Contains("Choose a color"));
            var hand=hud.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="TouchHint");
            Check(instruction.gameObject.activeSelf&&hand.gameObject.activeSelf,"Initial color guidance is visible before first selection");
            ui.ExecuteAuthoredAction(UIAction.Color,(game.SelectedColorIndex+1)%game.PowerUpColorCount);
            Check(!instruction.gameObject.activeSelf&&!hand.gameObject.activeSelf,"First palette selection hides instruction and hand without requiring a move");
            ui.SetPowerUpInstruction("Select a block and a blast color.");
            Check(instruction.gameObject.activeSelf&&hand.gameObject.activeSelf,"Action-specific power-up instructions can reveal guidance again");
            ui.RestorePowerUpInstruction();game.RefreshPowerUpUI();
            Check(!instruction.gameObject.activeSelf&&!hand.gameObject.activeSelf,"Restoring normal gameplay keeps dismissed guidance hidden");
            ui.SetPowerUpInstruction("Added ×1 Color Blast. Press its button to use it.");
            double messageEnd=Now+2.2;while(Now<messageEnd)yield return null;
            Check(!instruction.gameObject.activeSelf&&!hand.gameObject.activeSelf,"Added-stock message expires after two unscaled seconds");
            game.PowerUps.Select(PowerUpKind.ColorBlast);
            Check(game.PowerUps.IsTargeting&&instruction.gameObject.activeSelf,"Selecting a power-up shows active targeting guidance");
            double targetingEnd=Now+2.2;while(Now<targetingEnd)yield return null;
            Check(instruction.gameObject.activeSelf&&hand.gameObject.activeSelf,"Active power-up instructions remain visible beyond the brief-message timeout");
            game.PowerUps.CancelActivePowerUp();
            Check(!instruction.gameObject.activeSelf&&!hand.gameObject.activeSelf,"Ending power-up use clears guidance immediately");
            ui.ExecuteAuthoredAction(UIAction.Pause,0);Time.timeScale=0;ui.ExecuteAuthoredAction(UIAction.Settings,0);while(!settings.activeSelf)yield return null;
            Check(settings.GetComponent<PromptMotion>()!=null&&settings.transform.localScale==Vector3.one&&PanelScale(settings.GetComponent<PromptMotion>())<1,"Whole Settings panel also animates when opened from pause");
            ui.ExecuteAuthoredAction(UIAction.SettingsBack,0);while(settings.activeSelf)yield return null;
            var pause=(GameObject)serialized.FindProperty("pause").objectReferenceValue;
            Check(pause.activeInHierarchy&&!settings.activeSelf&&!game.CanInteract,"Settings Back returns to paused gameplay without resuming it");
            var pauseMotion=pause.GetComponent<PromptMotion>();
            Check(pauseMotion!=null&&pauseMotion.card!=pause.transform&&pauseMotion.card.IsChildOf(pause.transform)&&pause.transform.localScale==Vector3.one&&PanelScale(pauseMotion)<1,"Pause opens as one complete panel");
            Check(pauseMotion.buttonElements.Length==4&&pauseMotion.buttonElements.All(t=>t.localScale==Vector3.zero),"Pause buttons wait hidden for the panel opening");
            double pauseStart=Now;while(Now<pauseStart+.12)yield return null;
            Check(pauseMotion.buttonElements.All(t=>t.localScale==Vector3.zero),"Pause buttons do not animate during panel pop-in");
            double pauseOpen=pauseStart+.32;while(Now<pauseOpen)yield return null;
            Check(pause.transform.localScale==Vector3.one&&PanelScale(pauseMotion)==1,"Pause finishes pop-in with stationary backdrop");
            Check(pauseMotion.buttonElements[0].localScale.x>0&&pauseMotion.buttonElements.Last().localScale==Vector3.zero,"Pause buttons pop in one by one after the panel");
            while(Now<pauseStart+.7)yield return null;
            Check(pauseMotion.buttonElements.All(t=>t.localScale==Vector3.one),"Pause button entrance completes while time is paused");
            ui.ExecuteAuthoredAction(UIAction.Resume,0);ui.ExecuteAuthoredAction(UIAction.Resume,0);
            Check(pause.activeSelf&&pauseMotion.IsClosing&&!game.CanInteract,"Resume waits for pause close and ignores repeated clicks");
            while(pause.activeSelf)yield return null;
            Check(game.CanInteract,"Gameplay resumes only after pause closes");
            Time.timeScale=1;game.SelectColor((game.CurrentPlayerColor+1)%6);
            typeof(GameManager).GetMethod("HandleVoxelClicked",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(game,new object[]{game.BoardManager.StartingVoxel});
            while(!game.CanInteract)yield return null;Check(game.MoveCount==1,"Pause restart fixture has a real committed move");
            Time.timeScale=0;ui.ExecuteAuthoredAction(UIAction.Pause,0);
            string beforeRestart=File.ReadAllText(SessionPersistence.SavePath);
            ui.ExecuteAuthoredAction(UIAction.Restart,0);ui.ExecuteAuthoredAction(UIAction.Restart,0);
            Check(pause.activeSelf&&pauseMotion.IsClosing&&!game.IsLoading,"Restart waits for pause close");
            var restartPopup=(GameObject)serialized.FindProperty("pauseRestartConfirmation").objectReferenceValue;
            while(!restartPopup.activeSelf)yield return null;
            Check(!game.IsLoading&&game.MoveCount==1&&!game.CanInteract,"Pause Restart opens confirmation without restarting or resuming");
            ui.ExecuteAuthoredAction(UIAction.Restart,0);
            Check(restartPopup.activeSelf&&!game.IsLoading&&game.MoveCount==1,"A repeated restart action cannot bypass the open confirmation");
            Check(restartPopup.GetComponentsInChildren<TMPro.TMP_Text>(true).Any(t=>t.text=="This will restart the level.\nAre you sure you want to continue?"),"Pause restart confirmation has the requested warning");
            ui.ExecuteAuthoredAction(UIAction.CancelPauseRestart,0);ui.ExecuteAuthoredAction(UIAction.CancelPauseRestart,0);
            Check(restartPopup.activeSelf&&restartPopup.GetComponent<PromptMotion>().IsClosing,"Back closes restart confirmation with animation");
            while(restartPopup.activeSelf)yield return null;
            Check(pause.activeSelf&&!game.CanInteract&&game.MoveCount==1&&File.ReadAllText(SessionPersistence.SavePath)==beforeRestart,"Back preserves save and progress and returns to paused menu");
            ui.ExecuteAuthoredAction(UIAction.Restart,0);while(!restartPopup.activeSelf)yield return null;
            ui.ExecuteAuthoredAction(UIAction.ConfirmPauseRestart,0);ui.ExecuteAuthoredAction(UIAction.ConfirmPauseRestart,0);
            Check(restartPopup.activeSelf&&!game.IsLoading&&game.MoveCount==1,"Continue waits for restart confirmation to close");
            while(restartPopup.activeSelf)yield return null;Time.timeScale=1;while(!game.CanInteract)yield return null;
            Check(game.NumberedLevel==1&&game.MoveCount==0,"Confirmed pause restart completes once after animation");
            ui.ExecuteAuthoredAction(UIAction.Pause,0);Time.timeScale=0;ui.ExecuteAuthoredAction(UIAction.Home,0);
            var homePopup=(GameObject)serialized.FindProperty("homeConfirmation").objectReferenceValue;
            Check(pause.activeSelf&&pauseMotion.IsClosing&&!homePopup.activeSelf,"Home confirmation waits for pause to close");
            while(!homePopup.activeSelf)yield return null;
            ui.ExecuteAuthoredAction(UIAction.CancelHome,0);while(homePopup.activeSelf)yield return null;
            Check(pause.activeSelf&&!game.CanInteract,"Home Cancel returns to animated pause without resuming gameplay");
            ui.ExecuteAuthoredAction(UIAction.ReturnToMenu,0);while(!menu.activeInHierarchy)yield return null;Time.timeScale=0;
            var help=(GameObject)serialized.FindProperty("howTo").objectReferenceValue;
            var quitPrompt=(GameObject)serialized.FindProperty("homeConfirmation").objectReferenceValue;
            ui.ExecuteAuthoredAction(UIAction.Help,0);var helpMotion=help.GetComponent<PromptMotion>();
            Check(helpMotion!=null&&helpMotion.card!=help.transform&&helpMotion.card.IsChildOf(help.transform)&&help.transform.localScale==Vector3.one&&PanelScale(helpMotion)<1,"How to Play pops in as one complete panel");
            Check(helpMotion.buttonElements.Length==7&&helpMotion.buttonElements.All(t=>t.localScale==Vector3.zero),"How to Play buttons wait for panel opening");
            double helpStart=Now;while(Now<helpStart+.12)yield return null;
            Check(helpMotion.buttonElements.All(t=>t.localScale==Vector3.zero),"How to Play buttons remain hidden during panel pop-in");
            double helpOpen=helpStart+.32;while(Now<helpOpen)yield return null;
            Check(helpMotion.buttonElements[0].localScale.x>0&&helpMotion.buttonElements.Last().localScale==Vector3.zero,"How to Play buttons follow panel opening in sequence");
            while(Now<helpStart+.8)yield return null;
            Check(helpMotion.buttonElements.All(t=>t.localScale==Vector3.one),"How to Play button entrance restores all authored scales");
            ui.ExecuteAuthoredAction(UIAction.Menu,0);ui.ExecuteAuthoredAction(UIAction.Menu,0);
            Check(help.activeSelf&&helpMotion.IsClosing&&!menu.activeSelf,"How to Play Back waits for shrink-out");
            while(help.activeSelf)yield return null;
            Check(menu.activeInHierarchy&&help.transform.localScale==Vector3.one,"How to Play closes and restores its scale");
            ui.ExecuteAuthoredAction(UIAction.Quit,0);var quitMotion=quitPrompt.GetComponent<PromptMotion>();
            Check(quitMotion!=null&&quitPrompt.activeSelf&&quitMotion.card.localScale.x<1,"Quit confirmation pops in");
            double quitOpen=Now+.32;while(Now<quitOpen)yield return null;
            ui.ExecuteAuthoredAction(UIAction.CancelHome,0);ui.ExecuteAuthoredAction(UIAction.CancelHome,0);
            Check(quitPrompt.activeSelf&&quitMotion.IsClosing,"Quit Cancel starts reverse animation and handles repeated taps");
            while(quitPrompt.activeSelf)yield return null;
            Check(menu.activeInHierarchy&&quitMotion.card.localScale==Vector3.one,"Quit Cancel returns to menu after animation");
            ui.ExecuteAuthoredAction(UIAction.Quit,0);ui.ExecuteAuthoredAction(UIAction.ConfirmHome,0);
            Check(quitPrompt.activeSelf&&quitMotion.IsClosing,"Quit confirmation waits for closing animation before its action");
            while(quitPrompt.activeSelf)yield return null;
            Check(menu.activeInHierarchy,"Quit action completes after reverse animation (Application.Quit is ignored in Editor)");
            Time.timeScale=1;
        }
    }
}

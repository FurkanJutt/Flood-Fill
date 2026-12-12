using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using FloodFill.ThreeD;
using FloodFill.ThreeD.Audio;
using FloodFill.ThreeD.Economy;
using FloodFill.ThreeD.PowerUps;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.EditorTools
{
    public static class SettingsPanelVerification
    {
        static IEnumerator routine;static double deadline;static int checks;
        static readonly Stack<IEnumerator> routines=new Stack<IEnumerator>();
        static double Now=>EditorApplication.timeSinceStartup;
        static void Check(bool value,string label){if(!value)throw new Exception(label);checks++;Debug.Log("[Settings Verify] "+label);}
        public static void BeginBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Disposable verification project required");
            string root=Path.Combine(ProfilePaths.TestBase,"settings-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);ProfilePaths.SetEditorTestRoot(root);
            PowerUpInventory.ResetCacheForVerification();LevelProgression.ClearProfileCache();EconomyService.Ensure();FloodFill.ThreeD.Tutorial.TutorialStartup.Store(new FloodFill.ThreeD.Tutorial.TutorialProfile{completed=true,migrated=true});
            EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;EditorSceneManager.playModeStartScene=null;EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");
            routine=Run();routines.Clear();routines.Push(routine);deadline=Now+100;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
        }
        static void Tick()
        {
            try{if(Now>deadline)throw new Exception("Settings test timeout");if(!Application.isPlaying)return;EditorApplication.QueuePlayerLoopUpdate();if(Advance())return;File.WriteAllText("/tmp/SettingsPanelVerification.txt","PASS: "+checks+" checks: saved audio controls, responsive collapse, rapid toggle reversal, fixed Back, staggered Sound/Camera/Cloud navigation, integrated cloud actions, live camera preferences, persistence and pause return.");EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();EditorApplication.delayCall+=()=>EditorApplication.Exit(0);}
            catch(Exception e){Debug.LogException(e);File.WriteAllText("/tmp/SettingsPanelVerification.txt","FAIL after "+checks+": "+e);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
        }
        static bool Advance()
        {
            while(routines.Count>0)
            {
                var top=routines.Peek();if(!top.MoveNext()){routines.Pop();continue;}
                if(top.Current is IEnumerator nested){routines.Push(nested);continue;}
                return true;
            }
            return false;
        }
        static IEnumerator Wait(float seconds){double end=Now+seconds;while(Now<end)yield return null;}
        static Button ActionButton(Transform root,UIAction action)=>root.GetComponentsInChildren<UIActionBinding>(true).Single(b=>b.action==action).GetComponent<Button>();
        static IEnumerator Run()
        {
            MobileUI ui;GameManager game;while((ui=UnityEngine.Object.FindAnyObjectByType<MobileUI>())==null||!ui.IsBuilt||(game=UnityEngine.Object.FindAnyObjectByType<GameManager>())==null||!game.IsReady)yield return null;
            yield return Wait(.4f);Time.timeScale=0;
            var audio=AudioManager.Instance;audio.SetMusicEnabled(true);audio.SetSfxEnabledFromUI(true);audio.SetMusicVolume(.37f);audio.SetSfxVolume(.64f);
            var panel=ui.GetComponentInChildren<SettingsPanel>(true);var authoredScales=panel.generalRows.ToDictionary(t=>t,t=>t.localScale);
            ui.ExecuteAuthoredAction(UIAction.Settings,0);
            Check(panel!=null&&panel.isActiveAndEnabled,"Updated Settings prefab is configured in the actual game scene");
            Check(panel.generalRows.Length==9&&panel.cameraRows.Length==4&&panel.soundRows.Length==3&&panel.cloudRows.Length==4,"Main (including Account and Application Updates), Sound, Camera and Cloud pages contain their authored settings groups");
            Check(ActionButton(panel.transform,UIAction.CameraOptions)!=null&&ActionButton(panel.transform,UIAction.DevelopmentTools)!=null&&ActionButton(panel.transform,UIAction.CloudSave)!=null,"New Camera Options and Development Tools buttons have valid bindings");
            var developmentEntry=ActionButton(panel.transform,UIAction.DevelopmentTools);
            var applyVisibility=typeof(MobileUI).GetMethod("ApplyDevelopmentToolsVisibility",BindingFlags.Instance|BindingFlags.NonPublic);
            applyVisibility.Invoke(ui,new object[]{false});
            Check(!developmentEntry.gameObject.activeSelf&&developmentEntry.GetComponentsInChildren<TMPro.TMP_Text>(true).All(t=>!t.gameObject.activeInHierarchy),"Release visibility hides the entire dispatcher-bound Development Tools entry and text");
            panel.PrepareOpen();
            Check(developmentEntry.gameObject.activeSelf,"Opening Settings restores Development Tools in the Editor");
            var back=ActionButton(panel.transform,UIAction.SettingsBack).GetComponent<RectTransform>();var backPosition=back.anchoredPosition;
            yield return Wait(.9f);
            Check(panel.generalRows.All(t=>t.localScale==authoredScales[t]),"All updated setting components finish their grouped entrance at authored scales");
            var cameraButton=ActionButton(panel.transform,UIAction.CameraOptions);
            Check(ActionButton(panel.transform,UIAction.SoundSettings).GetComponent<Image>().sprite==cameraButton.GetComponent<Image>().sprite&&ActionButton(panel.transform,UIAction.CloudSave).GetComponent<Image>().sprite==cameraButton.GetComponent<Image>().sprite,"Sound and Cloud navigation reuse the Camera button sprite");
            ActionButton(panel.transform,UIAction.SoundSettings).onClick.Invoke();yield return Wait(.9f);
            Check(panel.CurrentPage==SettingsPanel.Page.Sound&&panel.soundPage.gameObject.activeSelf&&!panel.generalPage.gameObject.activeSelf&&!panel.cameraPage.gameObject.activeSelf&&!panel.cloudPage.gameObject.activeSelf,"Sound opens as its own sliding page without leaving another settings page visible");
            Check(panel.soundRows.All(r=>Mathf.Abs(r.anchoredPosition.x)<.01f)&&back.anchoredPosition==backPosition,"All sound components finish their staggered slide while Back remains fixed");
            float sfxY=panel.sound.row.anchoredPosition.y;float cameraY=panel.generalRows[2].anchoredPosition.y;
            float musicX=panel.music.sliderGroup.localPosition.x,soundX=panel.sound.sliderGroup.localPosition.x;
            panel.music.toggle.isOn=false;yield return Wait(.08f);
            Check(Mathf.Approximately(panel.music.sliderGroup.localPosition.x,musicX),"Music slider keeps its X position during hide animation");
            yield return Wait(.27f);
            Check(!audio.enableMusic&&!panel.music.sliderGroup.gameObject.activeSelf,"Music toggle disables audio and hides its volume component");
            Check(Mathf.Abs(panel.sound.row.anchoredPosition.y-sfxY-panel.music.collapseHeight)<.01f,"Sound toggle moves up to close the hidden music-slider space");
            panel.sound.toggle.isOn=false;yield return Wait(.35f);
            Check(!panel.sound.sliderGroup.gameObject.activeSelf&&Mathf.Abs(panel.generalRows[2].anchoredPosition.y-cameraY)<.01f,"Sound slider collapse does not move the main navigation page");
            panel.sound.toggle.isOn=true;yield return Wait(.08f);
            Check(Mathf.Approximately(panel.sound.sliderGroup.localPosition.x,soundX),"Sound effects reveal vertically without horizontal drift");
            panel.sound.toggle.isOn=false;yield return Wait(.3f);
            Check(back.anchoredPosition==backPosition,"Audio collapse keeps Back fixed");
            panel.music.toggle.isOn=true;
            Check(panel.music.sliderGroup.gameObject.activeSelf&&panel.music.sliderGroup.localScale.x<1,"Enabling music starts the slider reveal from its toggle");
            yield return Wait(.08f);
            Check(Mathf.Approximately(panel.music.sliderGroup.localPosition.x,musicX),"Music slider keeps its X position during reveal animation");
            yield return Wait(.27f);
            Check(panel.music.sliderGroup.localScale==Vector3.one&&Mathf.Abs(audio.musicVolume-.37f)<.001f,"Reveal restores the slider and preserves its previous volume");
            panel.music.toggle.isOn=false;panel.music.toggle.isOn=true;panel.music.toggle.isOn=false;panel.music.toggle.isOn=true;yield return Wait(.35f);
            Check(panel.music.sliderGroup.gameObject.activeSelf&&panel.music.sliderGroup.localScale==Vector3.one,"Rapid toggle reversal completes in the latest requested state");
            ActionButton(panel.transform,UIAction.SettingsBack).onClick.Invoke();yield return Wait(.9f);
            Check(panel.CurrentPage==SettingsPanel.Page.General&&!panel.soundPage.gameObject.activeSelf,"Back reverses Sound page navigation without closing Settings");
            ActionButton(panel.transform,UIAction.CameraOptions).onClick.Invoke();yield return Wait(.15f);
            Check(panel.CameraPage&&panel.IsTransitioning&&back.anchoredPosition==backPosition,"Camera button starts page transition while Back stays fixed");
            yield return Wait(.9f);
            Check(panel.cameraPage.gameObject.activeSelf&&!panel.generalPage.gameObject.activeSelf&&!panel.IsTransitioning,"General components slide out before camera components finish sliding in");
            Check(panel.cameraRows.All(t=>Mathf.Abs(t.anchoredPosition.x)<.01f),"All camera rows arrive in their authored positions");
            float panX=panel.cameraPan.sliderGroup.localPosition.x;
            panel.rotation.value=2;panel.zoom.value=1.8f;panel.pan.value=.6f;panel.panEnabled.isOn=false;
            var rig=UnityEngine.Object.FindAnyObjectByType<OrbitCameraController>();
            Check(Mathf.Approximately(rig.UserSettings.rotation,2)&&Mathf.Approximately(rig.UserSettings.zoom,1.8f)&&Mathf.Approximately(rig.UserSettings.pan,.6f)&&!rig.UserSettings.panEnabled,"Camera controls apply rotation, zoom, pan speed and pan enablement immediately");
            Check(!panel.pan.interactable,"Pan sensitivity disables when camera pan is off");
            yield return Wait(.3f);
            Check(!panel.cameraPan.sliderGroup.gameObject.activeSelf,"Turning camera pan off animates and hides the complete sensitivity component");
            Check(Mathf.Approximately(panel.cameraPan.sliderGroup.localPosition.x,panX),"Pan sensitivity hide preserves its X position");
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;var yaw=typeof(OrbitCameraController).GetField("yaw",flags);var orbit=typeof(OrbitCameraController).GetMethod("Orbit",flags);rig.SetInputEnabled(true);float before=(float)yaw.GetValue(rig);float baseSpeed=(float)typeof(OrbitCameraController).GetField("orbitSensitivity",flags).GetValue(rig);orbit.Invoke(rig,new object[]{new Vector2(10,0)});
            Check(Mathf.Abs((float)yaw.GetValue(rig)-before-10*baseSpeed*2)<.001f,"Rotation gesture uses the chosen sensitivity multiplier");
            var position=typeof(OrbitCameraController).GetField("targetPosition",flags);var oldPosition=(Vector3)position.GetValue(rig);typeof(OrbitCameraController).GetMethod("Pan",flags).Invoke(rig,new object[]{new Vector2(30,20)});
            Check((Vector3)position.GetValue(rig)==oldPosition,"Disabling pan prevents camera panning");rig.SetInputEnabled(false);
            panel.panEnabled.isOn=true;
            Check(panel.cameraPan.sliderGroup.gameObject.activeSelf&&panel.cameraPan.sliderGroup.localScale.x<1,"Enabling pan reveals sensitivity from the toggle");
            yield return Wait(.08f);
            Check(Mathf.Approximately(panel.cameraPan.sliderGroup.localPosition.x,panX),"Pan sensitivity reveal has no horizontal movement");
            yield return Wait(.22f);
            Check(panel.cameraPan.sliderGroup.localScale==Vector3.one&&Mathf.Approximately(panel.pan.value,.6f),"Pan sensitivity reveal preserves its value and authored size");
            panel.panEnabled.isOn=false;panel.panEnabled.isOn=true;panel.panEnabled.isOn=false;panel.panEnabled.isOn=true;yield return Wait(.3f);
            Check(panel.cameraPan.sliderGroup.gameObject.activeSelf&&panel.cameraPan.sliderGroup.localScale==Vector3.one,"Rapid pan toggle changes settle at the latest state");
            rig.SetInputEnabled(true);
            oldPosition=(Vector3)position.GetValue(rig);float distance=(float)typeof(OrbitCameraController).GetField("distance",flags).GetValue(rig);float panBase=(float)typeof(OrbitCameraController).GetField("panSensitivity",flags).GetValue(rig);
            typeof(OrbitCameraController).GetMethod("Pan",flags).Invoke(rig,new object[]{new Vector2(30,20)});
            Check(Mathf.Abs(((Vector3)position.GetValue(rig)-oldPosition).magnitude-distance*panBase*.6f/Mathf.Max(1,Screen.height)*new Vector2(30,20).magnitude)<.001f,"Pan gestures use the chosen sensitivity multiplier");
            var distanceField=typeof(OrbitCameraController).GetField("distance",flags);float minimum=(float)typeof(OrbitCameraController).GetMethod("GetMinimumOutsideDistance",flags).Invoke(rig,null);distanceField.SetValue(rig,minimum+2);
            var maxDistanceField=typeof(OrbitCameraController).GetField("maximumDistance",flags);float oldMax=(float)maxDistanceField.GetValue(rig);maxDistanceField.SetValue(rig,minimum+20);
            typeof(OrbitCameraController).GetMethod("Zoom",flags).Invoke(rig,new object[]{.001f});float zoomBase=(float)typeof(OrbitCameraController).GetField("zoomSensitivity",flags).GetValue(rig);
            Check(Mathf.Approximately((float)distanceField.GetValue(rig),minimum+2-.001f*zoomBase*1.8f),"Zoom gestures use the chosen sensitivity multiplier");
            maxDistanceField.SetValue(rig,oldMax);
            panel.panEnabled.isOn=false;rig.SetInputEnabled(false);
            ActionButton(panel.transform,UIAction.SettingsBack).onClick.Invoke();yield return Wait(.9f);
            Check(panel.gameObject.activeSelf&&!panel.CameraPage&&panel.generalPage.gameObject.activeSelf&&!panel.cameraPage.gameObject.activeSelf,"Back reverses camera navigation without closing Settings");
            Check(back.anchoredPosition==backPosition,"Back remains fixed after both page transitions");
            ActionButton(panel.transform,UIAction.CameraOptions).onClick.Invoke();ActionButton(panel.transform,UIAction.SettingsBack).onClick.Invoke();yield return Wait(1);
            Check(!panel.CameraPage&&!panel.IsTransitioning&&panel.generalPage.gameObject.activeSelf,"Back reverses an interrupted camera transition safely");
            ActionButton(panel.transform,UIAction.CloudSave).onClick.Invoke();yield return Wait(.9f);
            var cloudPage=panel.cloudPage.GetComponent<FloodFill.CloudSave.CloudSettingsPage>();
            Check(panel.CurrentPage==SettingsPanel.Page.Cloud&&panel.cloudPage.gameObject.activeSelf&&!panel.generalPage.gameObject.activeSelf&&panel.cloudRows.Where(r=>r.gameObject.activeSelf).All(r=>Mathf.Abs(r.anchoredPosition.x)<.01f),"Cloud settings and actions slide in together on their own page");
            Check(cloudPage.status.text.Contains("Google Play Games")&&cloudPage.sync.onClick.GetPersistentTarget(0)==cloudPage&&cloudPage.retry.onClick.GetPersistentTarget(0)==cloudPage,"Cloud status refresh and existing sync/sign-in actions are wired to the integrated page");
            Check(Mathf.Abs(((RectTransform)cloudPage.review.transform).anchoredPosition.x)<.01f,"Initially hidden cloud actions retain their on-screen position for later activation");
            Check(!ui.GetComponentInChildren<FloodFill.CloudSave.CloudSaveUI>(true).settingsPanel.activeSelf&&back.anchoredPosition==backPosition,"Cloud navigation uses the Settings page and keeps the shared Back button fixed");
            ActionButton(panel.transform,UIAction.SettingsBack).onClick.Invoke();yield return Wait(.9f);
            Check(panel.CurrentPage==SettingsPanel.Page.General&&!panel.cloudPage.gameObject.activeSelf,"Back reverses the Cloud page slide without closing Settings");
            ActionButton(panel.transform,UIAction.CloudSave).onClick.Invoke();ActionButton(panel.transform,UIAction.SettingsBack).onClick.Invoke();yield return Wait(.9f);
            Check(panel.generalPage.gameObject.activeSelf&&!panel.cloudPage.gameObject.activeSelf&&!panel.soundPage.gameObject.activeSelf&&!panel.IsTransitioning,"Rapid Cloud navigation and Back leave only the requested page visible");
            panel.OpenNotifications();yield return Wait(.9f);
            Check(panel.CurrentPage==SettingsPanel.Page.Notifications&&panel.notificationsPage.gameObject.activeSelf&&panel.notificationsRows.All(r=>Mathf.Abs(r.anchoredPosition.x)<.01f)&&back.anchoredPosition==backPosition,"Notification settings slide in with the shared fixed Back control");
            ActionButton(panel.transform,UIAction.SettingsBack).onClick.Invoke();yield return Wait(.9f);
            Check(panel.CurrentPage==SettingsPanel.Page.General&&!panel.notificationsPage.gameObject.activeSelf,"Back reverses the Notifications page without closing Settings");
            ActionButton(panel.transform,UIAction.SettingsBack).onClick.Invoke();yield return Wait(.5f);
            var saved=CameraPreferences.Load();Check(!panel.gameObject.activeSelf&&saved.rotation==2&&Mathf.Approximately(saved.zoom,1.8f)&&!saved.panEnabled,"Closing Settings persists camera preferences");
            ui.ExecuteAuthoredAction(UIAction.Settings,0);yield return Wait(.9f);
            Check(!panel.CameraPage&&panel.music.sliderGroup.gameObject.activeSelf&&!panel.sound.sliderGroup.gameObject.activeSelf,"Reopening Settings starts at General and preserves audio slider visibility within Sound");
            panel.gameObject.GetComponent<PromptMotion>().Open();ui.ExecuteAuthoredAction(UIAction.CameraOptions,0);yield return Wait(1);
            Check(panel.cameraRows.All(t=>t.localScale==Vector3.one)&&back.localScale.x>.99f,"Opening camera options during entrance never leaves controls scaled down");
            Check(!panel.cameraPan.sliderGroup.gameObject.activeSelf,"Saved pan-off preference keeps sensitivity hidden after reopening camera options");
            ui.ExecuteAuthoredAction(UIAction.SettingsBack,0);yield return Wait(1);ui.ExecuteAuthoredAction(UIAction.SettingsBack,0);yield return Wait(.5f);Time.timeScale=1;
            game.StartNumberedLevel(0,0,1);ui.EnterTutorialHUD();while(!game.CanInteract)yield return null;ui.ExecuteAuthoredAction(UIAction.Pause,0);yield return Wait(.6f);ui.ExecuteAuthoredAction(UIAction.Settings,0);while(!panel.gameObject.activeSelf)yield return null;
            ui.ExecuteAuthoredAction(UIAction.CameraOptions,0);yield return Wait(1);ui.ExecuteAuthoredAction(UIAction.SettingsBack,0);yield return Wait(1);ui.ExecuteAuthoredAction(UIAction.SettingsBack,0);yield return Wait(.5f);
            var pause=(GameObject)new SerializedObject(ui).FindProperty("pause").objectReferenceValue;Check(pause.activeSelf&&!game.CanInteract,"Settings opened from Pause returns to Pause after camera navigation");
            Time.timeScale=1;
        }
    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
    public static class ResumeAudioVerification
    {
        static IEnumerator routine;static readonly Stack<IEnumerator> stack=new Stack<IEnumerator>();static double deadline;static bool observe;static int checks;
        static bool verifyLatency;
        static double Now=>EditorApplication.timeSinceStartup;
        static void Check(bool condition,string message){if(!condition)throw new Exception(message);checks++;Debug.Log("[Resume Audio] "+message);}
        public static void ObserveBatch(){observe=true;Begin();}
        public static void BeginBatch(){observe=false;Begin();}
        public static void LatencyBatch(){observe=false;verifyLatency=true;Begin();}
        static void Begin()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Disposable verification project required");
            PlayerSettings.companyName="FloodFillVerification";PlayerSettings.productName="ResumeAudioVerification";
            string root=Path.Combine(ProfilePaths.TestBase,"resume-audio-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);ProfilePaths.SetEditorTestRoot(root);PowerUpInventory.ResetCacheForVerification();LevelProgression.ClearProfileCache();EconomyService.Ensure();FloodFill.ThreeD.Tutorial.TutorialStartup.Store(new FloodFill.ThreeD.Tutorial.TutorialProfile{completed=true,migrated=true});
            EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;EditorSceneManager.playModeStartScene=null;EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");routine=Run();stack.Clear();stack.Push(routine);deadline=Now+90;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
        }
        static void Tick()
        {
            try{if(Now>deadline)throw new Exception("Resume audio timeout");if(!Application.isPlaying)return;EditorApplication.QueuePlayerLoopUpdate();if(Advance())return;File.AppendAllText("/tmp/ResumeAudioVerification.txt","PASS: "+checks+" checks\n");EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();EditorApplication.delayCall+=()=>EditorApplication.Exit(0);}
            catch(Exception e){Debug.LogException(e);File.AppendAllText("/tmp/ResumeAudioVerification.txt","FAIL: "+e+"\n");EditorApplication.update-=Tick;EditorApplication.Exit(1);}
        }
        static bool Advance(){while(stack.Count>0){var top=stack.Peek();if(!top.MoveNext()){stack.Pop();continue;}if(top.Current is IEnumerator nested){stack.Push(nested);continue;}return true;}return false;}
        static IEnumerator Wait(float seconds){double end=Now+seconds;while(Now<end)yield return null;}
        static Dictionary<Sound,int> Snapshot(AudioManager audio)=>Enum.GetValues(typeof(Sound)).Cast<Sound>().ToDictionary(s=>s,s=>audio.SoundStartCount(s));
        static IEnumerator Run()
        {
            File.WriteAllText("/tmp/ResumeAudioVerification.txt",observe?"BEFORE FIX\n":"AFTER FIX\n");
            MobileUI ui;GameManager game;while((ui=UnityEngine.Object.FindAnyObjectByType<MobileUI>())==null||!ui.IsBuilt||(game=UnityEngine.Object.FindAnyObjectByType<GameManager>())==null||!game.IsReady)yield return null;
            var audio=AudioManager.Instance;audio.SetSfxEnabledFromUI(true);audio.SetMasterVolume(1);audio.SetSfxVolume(1);
            if(verifyLatency)yield return AudioLatencyVerification.Run(ui,audio);
            ui.StartSelectedLevel(0,0,1);while(!game.CanInteract)yield return null;yield return Wait(1);
            var pause=(GameObject)new SerializedObject(ui).FindProperty("pause").objectReferenceValue;
            var resume=pause.GetComponentsInChildren<UIActionBinding>(true).Single(b=>b.action==UIAction.Resume).GetComponent<Button>();
            for(int cycle=0;cycle<(observe?1:2);cycle++)
            {
                ui.ExecuteAuthoredAction(UIAction.Pause,0);yield return Wait(.8f);
                Check(pause.activeSelf&&!game.CanInteract,"Pause fixture is active");
                var before=Snapshot(audio);int resumeEvents=0,popupCloses=0;Action<bool> handler=value=>{if(!value)resumeEvents++;};Action<bool> popupHandler=value=>{if(!value)popupCloses++;};AudioSignals.PauseChanged+=handler;AudioSignals.PopupChanged+=popupHandler;
                resume.onClick.Invoke();if(cycle==1){resume.onClick.Invoke();resume.onClick.Invoke();}
                if(!observe)Check(audio.SoundStartCount(Sound.Resume)==before[Sound.Resume]+1,"Resume cue starts synchronously with the press, before animation or a later frame");
                Check(pause.activeSelf&&!game.CanInteract,"Resume waits for pause closing animation");
                yield return Wait(.8f);AudioSignals.PauseChanged-=handler;AudioSignals.PopupChanged-=popupHandler;
                var delta=Snapshot(audio).ToDictionary(p=>p.Key,p=>p.Value-before[p.Key]);
                string report="Cycle "+cycle+": "+string.Join(", ",delta.Where(p=>p.Value>0).Select(p=>p.Key+"="+p.Value));Debug.Log("[Resume Audio] "+report);File.AppendAllText("/tmp/ResumeAudioVerification.txt",report+"\n");
                Check(!pause.activeSelf&&game.CanInteract&&resumeEvents==1,"One resume state change returns to playable HUD");
                if(!observe)
                {
                    Check(delta.Values.Sum()==1&&delta[Sound.Resume]==1,"Exactly one dedicated Resume cue plays, including repeated clicks");
                    Check(delta[Sound.ButtonConfirm]==0&&delta[Sound.PopupClose]==0&&popupCloses==0,"Resume has no extra button-confirm or popup-close sound request");
                }
            }
            if(!observe)
            {
                ui.ExecuteAuthoredAction(UIAction.Pause,0);yield return Wait(.8f);
                int popupOpens=0;Action<bool> popupHandler=value=>{if(value)popupOpens++;};AudioSignals.PopupChanged+=popupHandler;
                ui.ExecuteAuthoredAction(UIAction.Settings,0);yield return Wait(1.1f);AudioSignals.PopupChanged-=popupHandler;
                var settings=(GameObject)new SerializedObject(ui).FindProperty("settings").objectReferenceValue;
                Check(settings.activeSelf&&!game.CanInteract,"Pause-to-Settings stays paused");
                Check(popupOpens==1,"Other popup navigation retains its audio event (popup clip is optional)");
                ui.ExecuteAuthoredAction(UIAction.SettingsBack,0);yield return Wait(.8f);
                Check(pause.activeSelf&&!game.CanInteract,"Settings Back returns to paused menu");
            }
        }
    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using FloodFill.ThreeD;
using FloodFill.ThreeD.Audio;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.EditorTools
{
    public static class AudioLatencyVerification
    {
        static double Now=>EditorApplication.timeSinceStartup;
        static IEnumerator Wait(float value){double end=Now+value;while(Now<end)yield return null;}
        static void Check(bool value,string text){if(!value)throw new Exception(text);File.AppendAllText("/tmp/AudioLatencyVerification.txt","PASS: "+text+"\n");}
        public static IEnumerator Run(MobileUI ui,AudioManager audio)
        {
            File.WriteAllText("/tmp/AudioLatencyVerification.txt","");
            var serialized=new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/AudioManager.asset")[0]);
            Check(serialized.FindProperty("m_RequestedDSPBufferSize").intValue==256,"Project requests a 256-sample audio buffer");
            var configuration=UnityEngine.AudioSettings.GetConfiguration();UnityEngine.AudioSettings.GetDSPBufferSize(out int length,out int buffers);
            File.AppendAllText("/tmp/AudioLatencyVerification.txt",$"Editor audio configuration: {configuration.dspBufferSize} samples, {configuration.sampleRate} Hz; {length} x {buffers} DSP ring buffers. Device/acoustic latency is not measured in headless mode.\n");
            var clips=new HashSet<AudioClip>();foreach(Sound sound in Enum.GetValues(typeof(Sound))){var cue=audio.SoundSettings(sound);if(cue?.clip!=null)clips.Add(cue.clip);if(cue?.alternateClips!=null)foreach(var clip in cue.alternateClips)if(clip!=null)clips.Add(clip);}
            Check(clips.All(c=>c.loadState==AudioDataLoadState.Loaded&&c.loadType==AudioClipLoadType.DecompressOnLoad),"All assigned effects are loaded and decompressed before interaction");
            var prepared=(Dictionary<AudioClip,AudioClip>)typeof(AudioManager).GetField("uiFeedbackClips",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(audio);
            Check(prepared.Count>0,"Startup prepares the UI sound cache");
            float largestOnset=0;
            foreach(var clip in prepared.Values.Distinct())
            {
                var pcm=new float[clip.samples*clip.channels];if(!clip.GetData(pcm,0))throw new Exception("Cached cue PCM unavailable");
                int first=Array.FindIndex(pcm,s=>Mathf.Abs(s)>.001f);if(first>=0)largestOnset=Mathf.Max(largestOnset,1000f*first/clip.channels/clip.frequency);
            }
            Check(largestOnset<20,"Cached UI cues remove leading silence (worst onset "+largestOnset.ToString("0.0")+" ms)");
            yield return Wait(.3f);
            var help=ui.GetComponentsInChildren<UIActionBinding>(true).Single(b=>b.action==UIAction.Help).GetComponent<Button>();
            int count=audio.TotalSoundStarts,frame=Time.frameCount;help.onClick.Invoke();
            Check(audio.TotalSoundStarts==count+1&&Time.frameCount==frame,"Real button click starts its cue before the callback returns");
            ui.ExecuteAuthoredAction(UIAction.Menu,0);yield return Wait(.8f);
            ui.ExecuteAuthoredAction(UIAction.Settings,0);yield return Wait(.9f);
            var owner=new SerializedObject(ui);var toggle=(Toggle)owner.FindProperty("musicAudioToggle").objectReferenceValue;
            count=audio.TotalSoundStarts;toggle.isOn=!toggle.isOn;
            Check(audio.TotalSoundStarts==count+1,"Real toggle change starts its cue synchronously");
            yield return Wait(.3f);
            var slider=(Slider)owner.FindProperty("masterAudioSlider").objectReferenceValue;
            count=audio.TotalSoundStarts;slider.value=slider.value>.5f?.45f:.8f;
            Check(audio.TotalSoundStarts==count+1,"Real slider interaction starts its cue synchronously");
            ui.ExecuteAuthoredAction(UIAction.SettingsBack,0);yield return Wait(.8f);
            audio.SetMasterVolume(1);audio.SetSfxVolume(1);audio.SetSfxEnabledFromUI(true);yield return Wait(.3f);
        }
    }
}

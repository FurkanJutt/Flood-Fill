using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FloodFill.ThreeD.Audio;
using FloodFill.ThreeD.PowerUps;
using UnityEditor;
using UnityEngine;
namespace FloodFill.EditorTools
{
    public static class AudioLatencySetup
    {
        public static void InstallBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Disposable authoring project required");
            var report=new List<string>();
            var settings=new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/AudioManager.asset")[0]);
            var requested=settings.FindProperty("m_RequestedDSPBufferSize");
            report.Add("Audio buffer request: "+requested.intValue+" -> 256 samples; previous actual buffer "+settings.FindProperty("m_DSPBufferSize").intValue+" samples.");
            requested.intValue=256;settings.ApplyModifiedPropertiesWithoutUndo();
            var audio=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/FloodFill/Audio/FloodAudioManager.prefab").GetComponent<AudioManager>();
            var clips=new HashSet<AudioClip>();
            foreach(Sound sound in Enum.GetValues(typeof(Sound)))
            {
                var cue=audio.SoundSettings(sound);if(cue==null)continue;
                if(cue.clip!=null)clips.Add(cue.clip);foreach(var clip in cue.alternateClips??Array.Empty<AudioClip>())if(clip!=null)clips.Add(clip);
            }
            var powers=new SerializedObject(Resources.Load<PowerUpSettings>("FloodPowerUps"));var iterator=powers.GetIterator();
            while(iterator.Next(true))if(iterator.propertyType==SerializedPropertyType.ObjectReference&&iterator.objectReferenceValue is AudioClip clip)clips.Add(clip);
            foreach(var clip in clips)
            {
                string path=AssetDatabase.GetAssetPath(clip);var importer=(AudioImporter)AssetImporter.GetAtPath(path);var sample=importer.defaultSampleSettings;
                bool changed=!sample.preloadAudioData||sample.loadType!=AudioClipLoadType.DecompressOnLoad||importer.loadInBackground;
                sample.preloadAudioData=true;sample.loadType=AudioClipLoadType.DecompressOnLoad;importer.defaultSampleSettings=sample;importer.loadInBackground=false;
                foreach(string platform in new[]{"Android","iPhone"})if(importer.ContainsSampleSettingsOverride(platform)){var data=importer.GetOverrideSampleSettings(platform);data.preloadAudioData=true;data.loadType=AudioClipLoadType.DecompressOnLoad;importer.SetOverrideSampleSettings(platform,data);changed=true;}
                if(changed){importer.SaveAndReimport();report.Add("Preload/decompress effect: "+path);}
                clip.LoadAudioData();var samples=new float[Mathf.Min(clip.samples,clip.frequency*2)*clip.channels];
                if(clip.GetData(samples,0)){int first=Array.FindIndex(samples,s=>Mathf.Abs(s)>=.001f);report.Add(clip.name+": source onset "+(first<0?-1:1000f*first/clip.channels/clip.frequency).ToString("0.0")+" ms (UI clips are trimmed by the existing startup cache).");}
            }
            report.Add("Audited "+clips.Count+" effects. Music import settings unchanged.");
            AssetDatabase.SaveAssets();File.WriteAllLines("/tmp/AudioLatencySetup.txt",report);EditorApplication.Exit(0);
        }
    }
}

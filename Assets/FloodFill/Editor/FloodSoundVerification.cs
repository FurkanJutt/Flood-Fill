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
using Object=UnityEngine.Object;
namespace FloodFill.EditorTools
{
    public static class FloodSoundVerification
    {
        static readonly Stack<IEnumerator> routines=new Stack<IEnumerator>();static double deadline;static int checks;
        const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
        static double Now=>EditorApplication.timeSinceStartup;
        static object Get(object value,string name)=>value.GetType().GetField(name,Flags).GetValue(value);
        static AudioSource Source(AudioManager audio){var voice=Get(audio,"spreadVoice");return voice==null?null:(AudioSource)Get(voice,"Source");}
        static void UpdateWave(AudioManager audio)=>typeof(AudioManager).GetMethod("UpdateFlood",Flags).Invoke(audio,null);
        static void Check(bool value,string text){if(!value)throw new Exception(text);checks++;Debug.Log("[Flood Sound Verify] "+text);}
        public static void BeginBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Disposable verification project required");
            PlayerSettings.companyName="FloodFillVerification";PlayerSettings.productName="FloodSoundVerification";
            string profile=Path.Combine(ProfilePaths.TestBase,"flood-sound-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(profile);ProfilePaths.SetEditorTestRoot(profile);PowerUpInventory.ResetCacheForVerification();LevelProgression.ClearProfileCache();EconomyService.Ensure();FloodFill.ThreeD.Tutorial.TutorialStartup.Store(new FloodFill.ThreeD.Tutorial.TutorialProfile{completed=true,migrated=true});
            EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;EditorSceneManager.playModeStartScene=null;EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");routines.Clear();routines.Push(Run());deadline=Now+120;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
        }
        static void Tick()
        {
            try{if(Now>deadline)throw new Exception("Flood sound verification timeout");if(!Application.isPlaying)return;EditorApplication.QueuePlayerLoopUpdate();while(routines.Count>0){var top=routines.Peek();if(!top.MoveNext()){routines.Pop();continue;}if(top.Current is IEnumerator nested){routines.Push(nested);continue;}return;}File.WriteAllText("/tmp/FloodSoundVerification.txt","PASS: "+checks+" checks. Real single/multi-block board events, one-shot vs seamless loop, DSP scheduling, slow-frame continuity, voice pressure, delayed callback, pause/resume, app/ad suspension, cancellation and mute. Headless native-audio checks; physical-device playback not recorded.");EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();EditorApplication.delayCall+=()=>EditorApplication.Exit(0);}
            catch(Exception e){Debug.LogException(e);File.WriteAllText("/tmp/FloodSoundVerification.txt","FAIL after "+checks+": "+e);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
        }
        static IEnumerator Wait(float seconds){double end=Now+seconds;while(Now<end)yield return null;}
        static void Restore(VoxelBoardManager board,Color[] colors,int width,bool single)
        {
            var cells=new VoxelSaveData[width];for(int i=0;i<width;i++)cells[i]=new VoxelSaveData{x=i,y=0,z=0,colorIndex=single?(i==0?0:2):(i<width-1?0:1),captured=single?i==0:i<width-1,starting=i==0};
            Check(board.RestorePersistentState(new VoxelBoardSaveData{width=width,height=1,depth=1,volumeMode=0,currentPlayerColor=0,voxels=cells},colors),"Deterministic board restored for audio fixture");
        }
        static IEnumerator Run()
        {
            GameManager game;AudioManager audio;while((game=Object.FindAnyObjectByType<GameManager>())==null||!game.IsReady||(audio=AudioManager.Instance)==null)yield return null;
            audio.SetSfxEnabled(true);audio.SetMasterVolume(.2f);audio.SetSfxVolume(.4f);Time.timeScale=1;yield return Wait(.3f);
            var board=game.BoardManager;var colors=(Color[])Get(game,"colors");
            Restore(board,colors,2,true);AudioSignals.Wave observed=default;Action<AudioSignals.Wave> handler=w=>observed=w;AudioSignals.FloodStarted+=handler;
            int before=audio.SoundStartCount(Sound.BlockColorChange);Check(board.RecolorConnectedRegion(board.StartingVoxel,1),"Actual single block recolor accepted");AudioSignals.FloodStarted-=handler;
            var single=Source(audio);
            Check(observed.AffectedCubes==1&&observed.DspStartTime>=0,"Board reports exactly one affected block and an onset clock");
            Check(single!=null&&!single.loop&&single.clip.name=="Color Change Hit"&&single.clip.length<=.17f,"One changed block selects one short non-looping hit");
            Check(audio.SoundStartCount(Sound.BlockColorChange)==before+1,"Single hit reserves its voice at the board event");
            yield return Wait(.12f);Check(Source(audio)!=null&&Mathf.Approximately(Source(audio).pitch,audio.blockColorChange.pitch),"Single block does not use the multi-block pitch sweep");
            yield return Wait(.4f);Check(Source(audio)==null&&audio.SoundStartCount(Sound.BlockColorChange)==before+1,"Single block stops without repeating through visual settle");
            Restore(board,colors,33,false);AudioSignals.FloodStarted+=handler;before=audio.SoundStartCount(Sound.BlockColorChange);Check(board.RecolorConnectedRegion(board.StartingVoxel,1),"Actual long flood recolor accepted");AudioSignals.FloodStarted-=handler;
            var loop=Source(audio);Check(observed.AffectedCubes>1&&loop!=null&&loop.loop&&loop.clip.name=="Color Spread Loop","Multiple blocks use one continuous prepared loop");
            Check(Math.Abs((double)Get(audio,"spreadScheduledAtDsp")-(observed.DspStartTime+observed.FirstWaveStart/Time.timeScale))<.04,"Wave onset uses the board's original DSP timestamp");
            yield return Wait(.2f);loop=Source(audio);float speed=loop.pitch;int starts=audio.SoundStartCount(Sound.BlockColorChange);
            System.Threading.Thread.Sleep(120);
            Check(loop.isPlaying&&audio.SoundStartCount(Sound.BlockColorChange)==starts,"Native loop keeps running through a stalled rendered frame without restarting");
            yield return Wait(.3f);Check(Source(audio)==loop&&loop.pitch>=speed,"The same wave source continues and accelerates");
            Check((float)Get(audio,"waveEnd")<=(float)Get(audio,"waveLastStart")+audio.spreadFadeOutSeconds+.001,"Wave tail ends near the last block rather than waiting for all visual settling");
            AudioSignals.ResetLevel();Check(Source(audio)==null&&!loop.isPlaying,"Restart/reset cancels the wave source immediately");
            var original=audio.blockColorChange.clip;var constant=AudioClip.Create("Seam test signal",44100,1,44100,false);var pcm=Enumerable.Repeat(.01f,44100).ToArray();constant.SetData(pcm,0);
            audio.blockColorChange.clip=constant;audio.RefreshAudioSettings();var loops=(Dictionary<AudioClip,AudioClip>)Get(audio,"spreadLoops");var clip=loops[constant];var prepared=new float[clip.samples*clip.channels];clip.GetData(prepared,0);
            Check(prepared.All(v=>Mathf.Abs(v-.01f)<.00001f),"Overlap preparation adds no forced silence at loop seams");
            audio.blockColorChange.clip=original;audio.RefreshAudioSettings();Object.Destroy(constant);
            audio.StopAllAudio();yield return Wait(.3f);audio.audioSourcePoolSize=4;audio.RefreshAudioSettings();
            var tone=AudioClip.Create("Voice pressure test",44100,1,44100,false);for(int i=0;i<pcm.Length;i++)pcm[i]=Mathf.Sin(i*2*Mathf.PI*440/44100)*.01f;tone.SetData(pcm,0);
            foreach(var sound in new[]{Sound.LevelStarted,Sound.LevelCompleted,Sound.LevelFailed,Sound.FloodProgress}){var cue=audio.SoundSettings(sound);cue.clip=tone;cue.minimumInterval=0;Check(audio.PlaySound(sound),"Occupy a pooled voice: "+sound);}
            before=audio.SoundStartCount(Sound.BlockColorChange);AudioSignals.BeginFlood(new AudioSignals.Wave(20,5,1.2f,.5f,.065f,.1f));
            Check(Source(audio)!=null&&audio.SoundStartCount(Sound.BlockColorChange)==before+1&&audio.ActiveSfxCount<=4,"Busy pool cannot defer the wave onset or allocate extra sources");
            AudioSignals.ResetLevel();yield return Wait(.2f);
            before=audio.SoundStartCount(Sound.BlockColorChange);AudioSignals.BeginFlood(new AudioSignals.Wave(20,0,1,.5f,.065f,.07f,AudioSettings.dspTime-.15));
            Check(Source(audio)!=null&&!(bool)Get(audio,"spreadScheduled")&&audio.SoundStartCount(Sound.BlockColorChange)==before+1,"A late board callback starts now instead of adding anticipation delay again");
            AudioSignals.ResetLevel();AudioSignals.BeginFlood(new AudioSignals.Wave(20,0,1,.5f,.065f,.15f));var pending=Source(audio);Time.timeScale=0;UpdateWave(audio);yield return Wait(.25f);
            Check(!pending.isPlaying&&(bool)Get(audio,"spreadNeedsSchedule"),"Pausing before scheduled onset prevents a late cue during pause");
            starts=audio.SoundStartCount(Sound.BlockColorChange);Time.timeScale=1;UpdateWave(audio);yield return Wait(.2f);
            Check(Source(audio)==pending&&pending.isPlaying&&audio.SoundStartCount(Sound.BlockColorChange)==starts,"Resuming schedules the remaining delay without a second logical sound");
            Time.timeScale=0;UpdateWave(audio);yield return Wait(.05f);Check(!pending.isPlaying,"A playing wave pauses with scaled animation time");Time.timeScale=1;UpdateWave(audio);yield return Wait(.05f);Check(pending.isPlaying,"Playing wave resumes without restarting");
            AudioSignals.ResetLevel();AudioSignals.BeginFlood(new AudioSignals.Wave(20,0,1,.5f,.065f,.15f));pending=Source(audio);audio.SetAdvertisementSuspended(true);yield return Wait(.25f);
            Check(!pending.isPlaying,"App/ad audio suspension cancels pending native onset");audio.SetAdvertisementSuspended(false);yield return Wait(.1f);Check(Source(audio)!=null&&Source(audio).isPlaying,"Wave audio restores after suspension");
            AudioSignals.ResetLevel();AudioSignals.BeginFlood(new AudioSignals.Wave(20,0,1,.5f,.065f,.15f));pending=Source(audio);AudioSignals.ResetLevel();yield return Wait(.25f);Check(Source(audio)==null&&!pending.isPlaying,"Cancelling a scheduled wave leaves no delayed sound behind");
            audio.SetSfxEnabled(false);before=audio.SoundStartCount(Sound.BlockColorChange);AudioSignals.BeginFlood(new AudioSignals.Wave(1,0,.44f,.07f,.065f,.07f));yield return Wait(.2f);Check(Source(audio)==null&&audio.SoundStartCount(Sound.BlockColorChange)==before,"Muted single-block changes create no voice");
            audio.SetSfxEnabled(true);AudioSignals.BeginFlood(new AudioSignals.Wave(0,0,.5f,.2f,.06f));Check(Source(audio)==null,"Zero changed blocks create no wave sound");
            audio.StopAllAudio();yield return Wait(.3f);Object.Destroy(tone);Time.timeScale=1;
        }
    }
}

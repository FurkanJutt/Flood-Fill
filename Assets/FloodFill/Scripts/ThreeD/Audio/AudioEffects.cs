using System;
using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;

namespace FloodFill.ThreeD.Audio
{
    public sealed partial class AudioManager
    {
        private sealed class Voice
        {
            internal AudioSource Source;
            internal Sound Kind;
            internal bool Active,Stopping,WasPlaying,ToggleFeedback,HasStarted;
            internal double RequestedAt;
            internal float Age,Gain,Scale,PitchScale,MaximumAge;
            internal int StartFrame;
        }
        private Voice[] voices;
        private bool poolResizePending;
        private readonly float[] lastSoundAt=new float[22];
        private bool soundTimesInitialized;
        private readonly int[] soundStartCounts=new int[22];
        private Voice spreadVoice;
        private bool spreadPaused,spreadSingle,spreadScheduled,spreadNeedsSchedule;
        private float spreadScheduleScale;
        private double spreadInitialDspStart=double.NaN,spreadScheduledAtDsp;
        private readonly Dictionary<AudioClip,AudioClip> spreadLoops=new Dictionary<AudioClip,AudioClip>();
        private readonly Dictionary<AudioClip,AudioClip> spreadHits=new Dictionary<AudioClip,AudioClip>();
        private float preparedSpreadOffset,preparedSpreadLength;
        private static readonly ProfilerMarker SpreadStartMarker=new ProfilerMarker("FloodAudio.StartSpread");
        private static readonly ProfilerMarker SpreadUpdateMarker=new ProfilerMarker("FloodAudio.UpdateSpread");
        public int SoundStartCount(Sound kind)=>soundStartCounts[(int)kind];
        private void ResizePool()
        {
            int size=Mathf.Clamp(audioSourcePoolSize,4,24);
            if(voices!=null&&voices.Length==size){poolResizePending=false;return;}
            if(voices!=null&&size<voices.Length)
            {
                bool retiring=false;
                for(int i=size;i<voices.Length;i++)if(voices[i].Active){voices[i].Stopping=true;retiring=true;}
                if(retiring){poolResizePending=true;return;}
            }
            poolResizePending=false;
            var replacement=new Voice[size];int kept=voices==null?0:Math.Min(size,voices.Length);
            for(int i=0;i<kept;i++)replacement[i]=voices[i];
            for(int i=kept;i<size;i++){var source=gameObject.AddComponent<AudioSource>();ConfigureSource(source,false);replacement[i]=new Voice{Source=source};}
            if(voices!=null)for(int i=size;i<voices.Length;i++){voices[i].Source.Stop();Destroy(voices[i].Source);}
            voices=replacement;
            if(!soundTimesInitialized){Array.Fill(lastSoundAt,float.NegativeInfinity);soundTimesInitialized=true;}
        }
        public SoundSettings SoundSettings(Sound sound)
        {
            switch(sound)
            {
                case Sound.ButtonClick:return buttonClick;case Sound.ButtonBack:return buttonBack;case Sound.ButtonConfirm:return buttonConfirm;
                case Sound.ButtonCancel:return buttonCancel;case Sound.ToggleOn:return toggleOn;case Sound.ToggleOff:return toggleOff;
                case Sound.Slider:return sliderInteraction;case Sound.PopupOpen:return popupOpen;case Sound.PopupClose:return popupClose;
                case Sound.ColorSelected:return colorSelected;case Sound.BlockColorChange:return blockColorChange;case Sound.FloodProgress:return floodProgress;
                case Sound.FloodEnd:return floodEnd;case Sound.LargeCapture:return largeCapture;case Sound.LevelStarted:return levelStarted;
                case Sound.LevelCompleted:return levelCompleted;case Sound.LevelFailed:return levelFailed;
                case Sound.PowerUp:return powerUpCue;case Sound.Restart:return restartLevel;case Sound.Pause:return pauseSound;case Sound.Resume:return resumeSound;default:return null;
            }
        }
        private static bool IsFloodSound(Sound kind)=>kind==Sound.BlockColorChange||kind==Sound.FloodProgress||kind==Sound.FloodEnd||kind==Sound.LargeCapture;
        private readonly SoundSettings powerUpCue=new SoundSettings{volume=.65f,minimumInterval=.035f,maximumInstances=2,randomPitch=.01f};
        public bool PlayPowerUpClip(AudioClip clip)
        {
            if(clip==null)return false;
            powerUpCue.clip=clip;return PlaySound(Sound.PowerUp);
        }
        public bool PlaySound(Sound kind,float volumeScale=1f,float pitchScale=1f)
            =>PlaySoundInternal(kind,volumeScale,pitchScale,false);
        private bool PlaySoundInternal(Sound kind,float volumeScale,float pitchScale,bool toggleFeedback,float maximumDuration=0f,float clipOffset=0f,AudioClip offsetClip=null)
        {
            if(!Application.isPlaying||Instance!=this||(!enableSoundEffects&&!toggleFeedback)||voices==null||appSuspended)return false;
            var settings=SoundSettings(kind);if(settings==null)return false;
            float now=Time.unscaledTime;bool interaction=IsUIFeedback(kind);
            if(interaction&&(lastUIFeedbackFrame==Time.frameCount||now-lastUIFeedbackAt<Mathf.Max(0,uiFeedbackMinimumInterval)))return false;
            if(now-lastSoundAt[(int)kind]<Mathf.Max(0,settings.minimumInterval))return false;
            int count=0,flood=0,available=-1,feedbackSlot=-1;
            for(int i=0;i<voices.Length;i++)
            {
                if(voices[i]!=spreadVoice&&voices[i].Active&&!voices[i].WasPlaying&&VoiceFinished(voices[i]))
                {voices[i].Source.Stop();voices[i].Source.clip=null;voices[i].Active=false;}
                if(!voices[i].Active){if(available<0&&i<Mathf.Clamp(audioSourcePoolSize,4,24))available=i;continue;}
                if(IsUIFeedback(voices[i].Kind))feedbackSlot=i;
                if(voices[i].Kind==kind)count++;if(IsFloodSound(voices[i].Kind))flood++;
            }
            if(interaction&&feedbackSlot>=0)available=feedbackSlot;
            if((!interaction&&count>=Mathf.Max(1,settings.maximumInstances))||available<0||(IsFloodSound(kind)&&flood>=Mathf.Clamp(maximumSimultaneousFloodSounds,1,4)))return false;
            var clip=settings.ChooseClip();
            if(clip==null&&(kind==Sound.ButtonBack||kind==Sound.ButtonConfirm||kind==Sound.ButtonCancel||kind==Sound.ToggleOn||kind==Sound.ToggleOff||kind==Sound.Slider))clip=buttonClick.ChooseClip();
            if(clip==null)return false;
            // A Play/Start confirmation can precede asynchronous level readiness by
            // many frames. Treat that matching clip as the launch cue for this level,
            // rather than playing it again when calculation completes.
            if(kind==Sound.LevelStarted&&clip==levelStartConfirmationClip)return false;
            var originalClip=clip;
            if(interaction&&uiFeedbackClips.TryGetValue(clip,out var prepared))clip=prepared;
            if(kind<=Sound.PopupClose)
                for(int i=0;i<voices.Length;i++)
                    if(voices[i].Active&&voices[i].Source.clip==clip&&voices[i].StartFrame==Time.frameCount)return false;
            var voice=voices[available];if(voice.Active)voice.Source.Stop();voice.HasStarted=false;voice.RequestedAt=Time.realtimeSinceStartupAsDouble;voice.Source.loop=false;voice.Kind=kind;voice.Active=true;voice.Stopping=false;voice.WasPlaying=false;voice.Age=0;voice.Gain=1;
            voice.MaximumAge=interaction?Mathf.Max(.05f,maximumDuration>0?Mathf.Min(maximumDuration,uiFeedbackMaximumDuration):uiFeedbackMaximumDuration):Mathf.Max(0,maximumDuration);
            voice.ToggleFeedback=toggleFeedback;
            voice.Source.outputAudioMixerGroup=toggleFeedback&&feedbackGroup!=null?feedbackGroup:effectsGroup;
            voice.StartFrame=Time.frameCount;voice.Scale=Mathf.Clamp(volumeScale,0,1.3f);voice.PitchScale=pitchScale;
            voice.Source.clip=clip;
            if(clipOffset>0&&(offsetClip==null||clip==offsetClip))voice.Source.time=Mathf.Clamp(clipOffset,0,Mathf.Max(0,clip.length-.001f));
            voice.Source.pitch=Mathf.Clamp(settings.pitch*pitchScale+AudioRandom.Range(-settings.randomPitch,settings.randomPitch),.25f,2f);
            // Preserve short cue attacks: starting at zero until the next frame can
            // entirely mute a tiny UI click. Cue fades shape release/tails instead.
            float initialBus=VoiceBusGain(voice);
            voice.Source.volume=Mathf.Clamp01(settings.volume*voice.Scale*initialBus);
            voice.Source.Play();
            if(voice.MaximumAge>0)voice.Source.SetScheduledEndTime(AudioSettings.dspTime+voice.MaximumAge);
            lastSoundAt[(int)kind]=now;
            if(interaction){lastUIFeedbackAt=now;lastUIFeedbackFrame=Time.frameCount;}
            if(kind==Sound.ButtonConfirm&&!levelHasStarted&&game!=null&&(game.IsLoading||!menuContext&&game.State==GameManager.GameState.Calculating))
                levelStartConfirmationClip=originalClip;
            TotalSoundStarts++;soundStartCounts[(int)kind]++;
            return true;
        }
        private void UpdateVoices(float dt)
        {
            for(int i=0;i<voices.Length;i++)
            {
                var v=voices[i];if(!v.Active||v==spreadVoice)continue;
                if(v.Source.isPlaying)v.HasStarted=true;
                if(VoiceFinished(v)){v.Source.Stop();v.Active=false;v.Source.clip=null;continue;}
                var settings=SoundSettings(v.Kind);v.Age+=dt;
                if(v.MaximumAge>0&&v.Age>=v.MaximumAge)
                {v.Source.volume=0;v.Source.Stop();v.Source.clip=null;v.Active=false;continue;}
                float ramp=Mathf.Max(.005f,settings.fadeDuration);
                v.Gain=Mathf.MoveTowards(v.Gain,v.Stopping?0:1,dt/ramp);
                // Tail ramp prevents hard edges even for clips without their own fade-out.
                float remaining=Mathf.Max(0,v.Source.clip.length-v.Source.time)/Mathf.Max(.25f,v.Source.pitch);
                if(v.MaximumAge>0)remaining=Mathf.Min(remaining,Mathf.Max(0,v.MaximumAge-v.Age));
                float tail=Mathf.Clamp01(remaining/ramp);
                float fallback=VoiceBusGain(v);
                v.Source.volume=Mathf.Clamp01(settings.volume*v.Scale*v.Gain*tail*fallback);
                if(v.Stopping&&v.Gain<=0){v.Source.Stop();v.Source.clip=null;v.Active=false;}
            }
            if(poolResizePending)ResizePool();
        }
        private float VoiceBusGain(Voice voice)
        {
            if(mixer==null)return masterVolume*(voice.ToggleFeedback||enableSoundEffects?soundEffectsVolume:0);
            return voice.ToggleFeedback?soundEffectsVolume:1f;
        }
        private void RefreshActiveVoices()
        {
            var counts=new int[22];int floodCount=0;
            for(int i=0;i<voices.Length;i++)
            {
                var voice=voices[i];if(!voice.Active)continue;
                var settings=SoundSettings(voice.Kind);
                counts[(int)voice.Kind]++;
                if(counts[(int)voice.Kind]>Mathf.Max(1,settings.maximumInstances))voice.Stopping=true;
                if(IsFloodSound(voice.Kind)&&++floodCount>Mathf.Clamp(maximumSimultaneousFloodSounds,1,4))voice.Stopping=true;
                // Let a currently sounding clip finish; subsequent events use new assignments.
                voice.Source.pitch=Mathf.Clamp(settings.pitch*voice.PitchScale,.25f,2f);
                voice.Source.outputAudioMixerGroup=voice.ToggleFeedback&&feedbackGroup!=null?feedbackGroup:effectsGroup;
            }
            for(int i=0;i<2;i++)musicSources[i].outputAudioMixerGroup=musicGroup;
            UpdateVoices(0);
        }
        private void RefreshFloodClipBindings()
        {
            if(floodStartOffsetClip!=blockColorChange.clip)
            {if(floodStartOffsetClip!=null)floodStartClipOffset=0;floodStartOffsetClip=blockColorChange.clip;}
            int count=blockColorChange.clip!=null?1:0;
            bool matches=blockColorChange.clip==null||spreadLoops.ContainsKey(blockColorChange.clip);
            var alternatives=blockColorChange.alternateClips;
            if(alternatives!=null)
                for(int i=0;i<alternatives.Length;i++)
                    if(alternatives[i]!=null&&alternatives[i]!=blockColorChange.clip)
                    {
                        bool duplicate=false;
                        for(int j=0;j<i;j++)if(alternatives[j]==alternatives[i]){duplicate=true;break;}
                        if(!duplicate){count++;matches&=spreadLoops.ContainsKey(alternatives[i]);}
                    }
            if(matches&&count==spreadLoops.Count&&count==spreadHits.Count&&preparedSpreadOffset==floodStartClipOffset&&preparedSpreadLength==spreadLoopSeconds)return;
            CancelFlood();DisposeSpreadClips();
            preparedSpreadOffset=floodStartClipOffset;preparedSpreadLength=spreadLoopSeconds;
            PrepareSpreadClip(blockColorChange.clip,floodStartClipOffset);
            if(alternatives!=null)for(int i=0;i<alternatives.Length;i++)PrepareSpreadClip(alternatives[i],0);
        }
        private void PrepareSpreadClip(AudioClip original,float offset)
        {
            if(original==null||spreadLoops.ContainsKey(original))return;
            if(original.loadType==AudioClipLoadType.Streaming)
            {spreadLoops.Add(original,original);spreadHits.Add(original,original);return;}
            original.LoadAudioData();
            int start=Mathf.Clamp(Mathf.RoundToInt(offset*original.frequency),0,original.samples-1);
            int frames=Mathf.Max(1,Mathf.Min(Mathf.RoundToInt(Mathf.Clamp(spreadLoopSeconds,.04f,.5f)*original.frequency),original.samples-start));
            var samples=new float[frames*original.channels];
            if(!original.GetData(samples,start)){spreadLoops.Add(original,original);spreadHits.Add(original,original);return;}
            // One block gets one transient, with tiny click-prevention fades. It
            // never repeats for the rest of the block's visual settling animation.
            var hitSamples=(float[])samples.Clone();
            int edge=Mathf.Max(1,Mathf.Min(frames/2,Mathf.RoundToInt(original.frequency*.001f)));
            for(int i=0;i<frames;i++)
            {
                float gain=Mathf.Clamp01(Mathf.Min(i,frames-1-i)/(float)edge);
                for(int channel=0;channel<original.channels;channel++)hitSamples[i*original.channels+channel]*=gain;
            }
            var hit=AudioClip.Create("Color Change Hit",frames,original.channels,original.frequency,false);
            hit.SetData(hitSamples,0);spreadHits.Add(original,hit);
            // Overlap the tail into the head instead of fading every loop boundary
            // down to zero. PCM preparation happens only at startup/settings refresh.
            int overlap=Mathf.Max(1,Mathf.Min(frames/4,Mathf.RoundToInt(original.frequency*.008f)));
            int loopFrames=frames-overlap;var loopSamples=new float[loopFrames*original.channels];
            for(int i=0;i<loopFrames;i++)for(int channel=0;channel<original.channels;channel++)
            {
                float value=samples[i*original.channels+channel];
                if(i<overlap)
                {
                    float blend=(1-Mathf.Cos(Mathf.PI*(i+.5f)/overlap))*.5f;
                    value=Mathf.Lerp(samples[(loopFrames+i)*original.channels+channel],value,blend);
                }
                loopSamples[i*original.channels+channel]=value;
            }
            var loop=AudioClip.Create("Color Spread Loop",loopFrames,original.channels,original.frequency,false);
            loop.SetData(loopSamples,0);spreadLoops.Add(original,loop);
        }
        private void DisposeSpreadClips()
        {
            foreach(var pair in spreadLoops)if(pair.Value!=null&&pair.Value!=pair.Key)Destroy(pair.Value);
            spreadLoops.Clear();
            foreach(var pair in spreadHits)if(pair.Value!=null&&pair.Value!=pair.Key)Destroy(pair.Value);
            spreadHits.Clear();
        }
        private void OnFlood(AudioSignals.Wave wave)
        {
            using(SpreadStartMarker.Auto())
            {
                CancelFlood();
                if(wave.AffectedCubes<=0)return;
                spreadSingle=wave.AffectedCubes==1;
                // Bounds are constant-size, independent of the number of cubes.
                waveStart=Time.time+Mathf.Max(0,wave.FirstWaveStart);
                spreadInitialDspStart=wave.DspStartTime>=0&&Time.timeScale>0?wave.DspStartTime+Mathf.Max(0,wave.FirstWaveStart)/Time.timeScale:double.NaN;
                waveLastStart=Time.time+Mathf.Max(wave.FirstWaveStart,wave.LastWaveStart);
                waveEnd=Time.time+Mathf.Max(wave.FirstWaveStart,wave.Duration);
                if(!spreadSingle)waveEnd=Mathf.Min(waveEnd,waveLastStart+Mathf.Max(.02f,spreadFadeOutSeconds));
                waveActive=enableSoundEffects&&blockColorChange.HasClip&&waveEnd>waveStart;
                UpdateFlood();
            }
        }
        private bool StartSpreadVoice()
        {
            if(!enableSoundEffects||appSuspended||voices==null)return false;
            var original=blockColorChange.ChooseClip();
            var cache=spreadSingle?spreadHits:spreadLoops;
            if(original==null||!cache.TryGetValue(original,out var clip))return false;
            int size=Math.Min(voices.Length,Mathf.Clamp(audioSourcePoolSize,4,24));
            Voice selected=null,victim=null;
            for(int i=0;i<size;i++)
            {
                var voice=voices[i];
                if(!voice.Active){selected=voice;break;}
                // Do not wait for a pooled voice to finish and miss the wave onset.
                // Prefer replacing an older non-UI effect over interaction feedback.
                if(victim==null||IsUIFeedback(victim.Kind)&&!IsUIFeedback(voice.Kind)||
                    IsUIFeedback(victim.Kind)==IsUIFeedback(voice.Kind)&&voice.RequestedAt<victim.RequestedAt)victim=voice;
            }
            selected=selected??victim;if(selected==null)return false;
            if(selected.Active)selected.Source.Stop();
            spreadVoice=selected;selected.Kind=Sound.BlockColorChange;selected.Active=true;
            selected.Stopping=false;selected.ToggleFeedback=false;selected.Gain=1;selected.Scale=1;
            selected.PitchScale=1;selected.Age=0;selected.MaximumAge=0;selected.WasPlaying=false;
            selected.HasStarted=false;selected.RequestedAt=Time.realtimeSinceStartupAsDouble;selected.StartFrame=Time.frameCount;
            selected.Source.clip=clip;selected.Source.loop=!spreadSingle;selected.Source.time=0;
            selected.Source.outputAudioMixerGroup=effectsGroup;
            if(spreadSingle)waveEnd=Mathf.Min(waveEnd,waveStart+Mathf.Min(clip.length,Mathf.Clamp(spreadLoopSeconds,.04f,.5f))/Mathf.Clamp(blockColorChange.pitch,.25f,2));
            ApplySpreadEnvelope();ScheduleSpreadSource();
            TotalSoundStarts++;soundStartCounts[(int)Sound.BlockColorChange]++;
            return true;
        }
        private void ScheduleSpreadSource()
        {
            float delay=Mathf.Max(0,waveStart-Time.time);spreadScheduleScale=Mathf.Max(.001f,Time.timeScale);
            double now=AudioSettings.dspTime;
            double start=double.IsNaN(spreadInitialDspStart)?now+delay/spreadScheduleScale:spreadInitialDspStart;
            spreadInitialDspStart=double.NaN;spreadScheduledAtDsp=Math.Max(now,start);
            spreadScheduled=start>now;spreadNeedsSchedule=false;
            // Reserve and schedule at the board event, rather than waiting until a
            // rendered frame happens to pass the first block's anticipation delay.
            if(spreadScheduled)spreadVoice.Source.PlayScheduled(start);
            else spreadVoice.Source.Play();
        }
        private void SuspendScheduledSpread()
        {
            if(spreadVoice==null||!spreadScheduled)return;
            if(AudioSettings.dspTime>=spreadScheduledAtDsp){spreadScheduled=false;return;}
            spreadVoice.Source.Stop();spreadScheduled=false;spreadNeedsSchedule=true;
        }
        private void ApplySpreadEnvelope()
        {
            float phase=Mathf.InverseLerp(waveStart,Mathf.Max(waveStart+.001f,waveLastStart),Time.time);
            float speed=spreadSingle?1:Mathf.Lerp(spreadStartSpeed,spreadEndSpeed,phase);
            spreadVoice.Source.pitch=Mathf.Clamp(blockColorChange.pitch*speed,.25f,2f);
            float fade=Mathf.Min(spreadFadeOutSeconds,Mathf.Max(.001f,(waveEnd-waveStart)*.4f));
            float gain=Mathf.SmoothStep(0,1,Mathf.Clamp01((waveEnd-Time.time)/Mathf.Max(.001f,fade)));
            spreadVoice.Source.volume=Mathf.Clamp01(blockColorChange.volume*gain*VoiceBusGain(spreadVoice));
        }
        private void UpdateFlood()
        {
            using(SpreadUpdateMarker.Auto())
            {
                if(!waveActive)return;
                if(!enableSoundEffects||Time.time>=waveEnd){CancelFlood();return;}
                if(Time.timeScale<=0)
                {
                    if(spreadVoice!=null&&!spreadPaused)
                    {
                        SuspendScheduledSpread();
                        if(!spreadNeedsSchedule)spreadVoice.Source.Pause();
                        spreadPaused=true;
                    }
                    return;
                }
                if(spreadPaused)
                {
                    if(spreadVoice!=null&&!spreadNeedsSchedule)spreadVoice.Source.UnPause();
                    spreadPaused=false;
                }
                if(spreadVoice==null&&!StartSpreadVoice())return;
                if(spreadNeedsSchedule)ScheduleSpreadSource();
                if(spreadScheduled&&AudioSettings.dspTime>=spreadScheduledAtDsp)spreadScheduled=false;
                if(spreadScheduled&&!Mathf.Approximately(spreadScheduleScale,Time.timeScale))
                {spreadVoice.Source.Stop();ScheduleSpreadSource();}
                if(!spreadScheduled&&spreadVoice.Source.isPlaying)spreadVoice.HasStarted=true;
                if(spreadSingle&&spreadVoice.HasStarted&&!spreadVoice.Source.isPlaying)
                {CancelFlood();return;}
                ApplySpreadEnvelope();
            }
        }
        private void CancelFlood()
        {
            waveActive=false;spreadPaused=false;spreadScheduled=false;spreadNeedsSchedule=false;
            spreadInitialDspStart=double.NaN;
            if(spreadVoice==null)return;
            spreadVoice.Source.Stop();spreadVoice.Source.loop=false;spreadVoice.Source.clip=null;
            spreadVoice.Active=false;spreadVoice.WasPlaying=false;spreadVoice=null;
        }
    }
}

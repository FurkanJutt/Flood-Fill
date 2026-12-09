using NaughtyAttributes;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FloodFill.ThreeD.Audio
{
    [DefaultExecutionOrder(-1000), DisallowMultipleComponent]
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD.Audio", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodAudioManager")]
    public sealed partial class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }
        private const string Pref="FloodFill3D.Audio.";
        [BoxGroup("Mixer Routing")] [SerializeField] private AudioMixer mixer;
        [BoxGroup("Mixer Routing")] [SerializeField] private AudioMixerGroup musicGroup;
        [BoxGroup("Mixer Routing")] [SerializeField] private AudioMixerGroup effectsGroup;
        [BoxGroup("Mixer Routing"),Tooltip("Master routing for the SFX mute control confirmation only.")] [SerializeField] private AudioMixerGroup feedbackGroup;
        [BoxGroup("Master Settings"),Range(0,1)] public float masterVolume=1f;
        [BoxGroup("Master Settings"),Range(0,1)] public float musicVolume=.65f;
        [BoxGroup("Master Settings"),Range(0,1)] public float soundEffectsVolume=.8f;
        [BoxGroup("Master Settings")] public bool enableMusic=true;
        [BoxGroup("Master Settings")] public bool enableSoundEffects=true;
        [BoxGroup("Master Settings"),Min(.01f)] public float defaultFadeDuration=.5f;
        [BoxGroup("Master Settings"),Min(.01f)] public float defaultCrossfadeDuration=1.75f;
        [BoxGroup("Master Settings"),Range(4,24)] public int audioSourcePoolSize=12;
        [BoxGroup("Master Settings")] public AnimationCurve fadeCurve=AnimationCurve.EaseInOut(0,0,1,1);
        [BoxGroup("Main Menu Music")] public AudioClip mainMenuMusic;
        [BoxGroup("Main Menu Music"),Range(0,1)] public float mainMenuMusicMultiplier=.8f;
        [BoxGroup("Main Menu Music"),Min(.01f)] public float mainMenuFadeIn=1.5f;
        [BoxGroup("Main Menu Music"),Min(.01f)] public float mainMenuFadeOut=1.5f;
        [BoxGroup("Gameplay Music")] public AudioClip normalMusic;
        [BoxGroup("Gameplay Music")] public AudioClip mediumMusic;
        [BoxGroup("Gameplay Music")] public AudioClip hardMusic;
        [BoxGroup("Gameplay Music"),Range(0,1)] public float normalMusicMultiplier=.7f;
        [BoxGroup("Gameplay Music"),Range(0,1)] public float mediumMusicMultiplier=.7f;
        [BoxGroup("Gameplay Music"),Range(0,1)] public float hardMusicMultiplier=.7f;
        [BoxGroup("Gameplay Music"),Min(.01f)] public float gameplayCrossfadeDuration=1.75f;
        [BoxGroup("Gameplay Music"),Min(0)] public float musicTransitionCooldown=.4f;
        [BoxGroup("Gameplay Music")] public bool enableDynamicMusic=true;
        [BoxGroup("Gameplay Music"),ShowIf(nameof(enableDynamicMusic)),Range(0,1)] [Tooltip("Fraction of starting moves: 0.5 = 50%. Hard music has priority.")] public float mediumThresholdPercentage=.5f;
        [BoxGroup("Gameplay Music"),ShowIf(nameof(enableDynamicMusic)),Min(0)] public int hardThresholdMoves=10;
        [BoxGroup("Gameplay Music"),Range(0,1)] public float resultMusicDuck=.3f;

        [Foldout("UI Sound Effects"),Min(0)] public float uiFeedbackMinimumInterval=.08f;
        [Foldout("UI Sound Effects"),Min(.05f)] public float uiFeedbackMaximumDuration=.25f;
        [Foldout("UI Sound Effects")] public SoundSettings buttonClick=new SoundSettings();
        [Foldout("UI Sound Effects")] public SoundSettings buttonBack=new SoundSettings();
        [Foldout("UI Sound Effects")] public SoundSettings buttonConfirm=new SoundSettings();
        [Foldout("UI Sound Effects")] public SoundSettings buttonCancel=new SoundSettings();
        [Foldout("UI Sound Effects")] public SoundSettings toggleOn=new SoundSettings();
        [Foldout("UI Sound Effects")] public SoundSettings toggleOff=new SoundSettings();
        [Foldout("UI Sound Effects")] public SoundSettings sliderInteraction=new SoundSettings{minimumInterval=.12f,volume=.35f,maximumInstances=1};
        [Foldout("UI Sound Effects")] public SoundSettings popupOpen=new SoundSettings();
        [Foldout("UI Sound Effects")] public SoundSettings popupClose=new SoundSettings();
        [Foldout("Gameplay Sound Effects")] public SoundSettings colorSelected=new SoundSettings{maximumInstances=1};
        [Foldout("Gameplay Sound Effects"),InspectorName("Color Spread")] public SoundSettings blockColorChange=new SoundSettings{volume=.5f};
        [HideInInspector] public SoundSettings floodProgress=new SoundSettings{volume=.3f,minimumInterval=.12f,maximumInstances=2};
        [HideInInspector] public SoundSettings floodEnd=new SoundSettings{volume=.45f};
        [HideInInspector] public SoundSettings largeCapture=new SoundSettings{volume=.6f,maximumInstances=1};
        [Foldout("Gameplay Sound Effects")] public SoundSettings levelStarted=new SoundSettings();
        [Foldout("Gameplay Sound Effects")] public SoundSettings levelCompleted=new SoundSettings{maximumInstances=1};
        [Foldout("Gameplay Sound Effects")] public SoundSettings levelFailed=new SoundSettings{maximumInstances=1};
        [Foldout("Gameplay Sound Effects")] public SoundSettings restartLevel=new SoundSettings{maximumInstances=1};
        [Foldout("Gameplay Sound Effects")] public SoundSettings pauseSound=new SoundSettings{maximumInstances=1};
        [Foldout("Gameplay Sound Effects")] public SoundSettings resumeSound=new SoundSettings{maximumInstances=1};
        // Retain old serialized assignments for existing scenes; gameplay uses only Color Spread.
        [HideInInspector] public int minimumCubesForProgress=6,largeCaptureThreshold=30;
        [HideInInspector] public float minimumProgressInterval=.12f;
        [HideInInspector] public int maximumProgressSoundsPerFlood=4,maximumSimultaneousFloodSounds=2;
        [HideInInspector] public float floodProgressVolume=.45f,floodStartPlaybackSeconds=.22f,floodProgressPlaybackSeconds=.14f;
        [HideInInspector] public float floodProgressClipOffset;
        [HideInInspector] public float floodPitchVariation=.025f,floodVolumeScaling=.12f,floodPitchScaling=.05f;
        [BoxGroup("Color Spread"),Min(0),Tooltip("Start of the audible section of the primary clip; skip leading silence.")]
        public float floodStartClipOffset;
        [BoxGroup("Color Spread"),Range(.04f,.5f),Tooltip("Length of the repeating section, prepared once when settings are applied.")]
        public float spreadLoopSeconds=.16f;
        [BoxGroup("Color Spread"),Range(.25f,2f)] public float spreadStartSpeed=.8f;
        [BoxGroup("Color Spread"),Range(.25f,2f)] public float spreadEndSpeed=1.65f;
        [BoxGroup("Color Spread"),Range(.02f,.5f)] public float spreadFadeOutSeconds=.2f;
        [SerializeField,HideInInspector] private AudioClip floodStartOffsetClip;
        [SerializeField,HideInInspector] private AudioClip floodProgressOffsetClip;

        [ShowNativeProperty] public MusicState CurrentMusicState=>requestedMusic;
        [ShowNativeProperty] public string CurrentMusicClip
        {
            get
            {
                // NaughtyAttributes reads diagnostics before Awake and during reloads.
                // An array can exist while its slots/index are not initialized yet.
                if(musicSources==null||activeMusic<0||activeMusic>=musicSources.Length)return "None";
                var source=musicSources[activeMusic];
                var clip=source!=null?source.clip:null;
                return clip!=null?clip.name:"None";
            }
        }
        [ShowNativeProperty] public string CurrentGameState=>game==null?"Main menu":game.State.ToString();
        [ShowNativeProperty] public int RemainingMoves=>game==null?0:Mathf.Max(0,game.CurrentMoveBudget-game.MoveCount);
        [ShowNativeProperty] public int StartingMoveBudget=>game==null?0:game.CurrentMoveBudget;
        [ShowNativeProperty] public float CurrentMusicVolume=>enableMusic?musicVolume:0;
        [ShowNativeProperty] public float CurrentSfxVolume=>enableSoundEffects?soundEffectsVolume:0;
        [ShowNativeProperty] public bool IsCrossfading=>crossfading;
        [ShowNativeProperty] public bool IsColorSpreadPlaying=>spreadVoice!=null&&spreadVoice.Source.isPlaying;
        [ShowNativeProperty] public float ColorSpreadProgress=>waveActive?Mathf.InverseLerp(waveStart,waveLastStart,Time.time):0;
        [ShowNativeProperty] public int TotalMusicStarts { get; private set; }
        [ShowNativeProperty] public int TotalSoundStarts { get; private set; }
        [ShowNativeProperty] public int ActiveSfxCount { get {int count=0;if(voices!=null)for(int i=0;i<voices.Length;i++)if(voices[i]!=null&&voices[i].Source!=null&&voices[i].Active)count++;return count;} }
        public event System.Action SettingsChanged;
        private GameManager game;
        private AudioUIBinder ui;
        private bool ready,menuContext=true,paused,appSuspended,preview,stoppedByUser,resultHandled,levelHasStarted;
        private bool resumeFeedbackPending;
        private AudioClip levelStartConfirmationClip;
        private bool resultPending,resultWon;
        private float resultAt;
        private float duck=1f,duckTarget=1f;
        private bool waveActive;
        private float waveStart,waveEnd,waveLastStart;

        private void Awake()
        {
            if(Instance!=null&&Instance!=this){Destroy(gameObject);return;}
            Instance=this;DontDestroyOnLoad(gameObject);
            LoadSettings();RefreshFloodClipBindings();RefreshUIFeedbackClips();CreateSources();ui=new AudioUIBinder();
            AudioSignals.ManagerAvailable+=AttachGame;AudioSignals.ManagerRemoved+=DetachGame;
            AudioSignals.ColorAccepted+=OnColorSelected;AudioSignals.FloodStarted+=OnFlood;
            AudioSignals.LevelReset+=OnLevelReset;AudioSignals.RestartRequested+=OnRestart;
            AudioSignals.PauseChanged+=OnPause;AudioSignals.ResultScheduled+=OnResult;
            AudioSignals.MenuContextChanged+=OnMenu;AudioSignals.PopupChanged+=OnPopup;
            SceneManager.sceneLoaded+=OnSceneLoaded;
        }
        private void Start()
        {
            if(Instance!=this)return;
            ready=true;ApplyVolumes();FindGameOnSceneLoad();ui.Scan(true);ReevaluateMusic(true);
        }
        private void OnSceneLoaded(Scene scene,LoadSceneMode mode)
        {if(ready){FindGameOnSceneLoad();ui.Scan(true);}}
        private void FindGameOnSceneLoad()
        {
            // Scene-load discovery only, never in Update or a flood callback.
            var manager=FindAnyObjectByType<GameManager>();
            if(manager!=null)AttachGame(manager);else if(game==null){menuContext=true;ReevaluateMusic(true);}
        }
        private void AttachGame(GameManager manager)
        {
            if(game==manager)return;
            if(game!=null){game.UIChanged-=OnGameChanged;game.ManagerReady-=OnGameChanged;}
            game=manager;if(game!=null){game.UIChanged+=OnGameChanged;game.ManagerReady+=OnGameChanged;}
            levelHasStarted=false;levelStartConfirmationClip=null;resultHandled=false;OnGameChanged();
        }
        private void DetachGame(GameManager manager)
        {if(game!=manager)return;game.UIChanged-=OnGameChanged;game.ManagerReady-=OnGameChanged;game=null;OnMenu(true);}
        private void OnGameChanged()
        {
            if(game==null)return;
            // A rewarded continuation reopens play without resetting the level.
            // Release only the result latch; retain the level-start acknowledgement.
            if(game.State==GameManager.GameState.Playing&&resultHandled)
            {
                resultHandled=false;resultPending=false;
                // Let an earlier result cue fade away as play resumes, so its
                // single-instance limit cannot suppress the next outcome.
                if(voices!=null)foreach(var voice in voices)
                    if(voice.Active&&(voice.Kind==Sound.LevelFailed||voice.Kind==Sound.LevelCompleted))voice.Stopping=true;
            }
            if(!menuContext&&!levelHasStarted&&(game.State==GameManager.GameState.Playing||game.BoardManager!=null&&game.BoardManager.IsStartAnimationPlaying))
            {levelHasStarted=true;PlaySound(Sound.LevelStarted);levelStartConfirmationClip=null;}
            if(!menuContext&&(game.State==GameManager.GameState.Won||game.State==GameManager.GameState.Lost))
                OnResult(game.State==GameManager.GameState.Won);
            if(!preview)duckTarget=!menuContext&&resultHandled?resultMusicDuck:1f;
            ReevaluateMusic(false);
        }
        private void OnMenu(bool value)
        {
            if(menuContext==value){OnGameChanged();return;}
            menuContext=value;preview=false;stoppedByUser=false;
            if(value){CancelFlood();levelStartConfirmationClip=null;resultPending=false;duckTarget=1;paused=false;resumeFeedbackPending=false;}
            OnGameChanged();ReevaluateMusic(true);
        }
        private void OnLevelReset()
        {CancelFlood();resultPending=false;resultHandled=false;levelHasStarted=false;levelStartConfirmationClip=null;paused=false;resumeFeedbackPending=false;duckTarget=1;preview=false;stoppedByUser=false;}
        private void OnRestart(){CancelFlood();PlaySound(Sound.Restart);}
        private void OnPause(bool value)
        {
            if(paused==value)return;paused=value;
            bool acknowledged=!value&&resumeFeedbackPending;resumeFeedbackPending=false;
            if(!acknowledged)PlaySound(value?Sound.Pause:Sound.Resume);
        }
        public void PlayResumeFeedback()
        {
            if(!paused||resumeFeedbackPending)return;
            // Acknowledge the press now; state restoration after the panel closes
            // must not replay this cue, even when feedback is muted/rate-limited.
            resumeFeedbackPending=true;PlaySound(Sound.Resume);
        }
        private void OnPopup(bool value)=>PlaySound(value?Sound.PopupOpen:Sound.PopupClose);
        private void OnColorSelected()=>PlaySound(Sound.ColorSelected);
        private void OnResult(bool won)
        {
            if(resultHandled)return;resultHandled=true;resultPending=true;resultWon=won;
            resultAt=Time.time+(game!=null&&game.BoardManager!=null?game.BoardManager.LastRecolorAnimationDuration:0f);
            duckTarget=resultMusicDuck;
        }
        private void Update()
        {
            if(!ready||appSuspended)return;
            float dt=Mathf.Min(Time.unscaledDeltaTime,.1f);
            duck=Mathf.MoveTowards(duck,duckTarget,dt/Mathf.Max(.01f,defaultFadeDuration));
            UpdateMusic(dt);UpdateVoices(dt);UpdateFlood();ui.Scan();
            if(resultPending&&Time.time>=resultAt){resultPending=false;PlaySound(resultWon?Sound.LevelCompleted:Sound.LevelFailed);}
        }
        public void BindControl(Selectable control,string label=null,bool silent=false)=>ui?.Bind(control,label,silent);
        /// <summary>Read logo/music preferences without creating an AudioManager or loading a scene.</summary>
        public static void ReadMusicPreferences(out float master, out float music, out bool enabled)
        {
            if (Instance != null)
            { master=Instance.masterVolume;music=Instance.musicVolume;enabled=Instance.enableMusic; }
            else
            {
                master=PlayerPrefs.GetFloat(Pref+"Master",1f);
                music=PlayerPrefs.GetFloat(Pref+"Music",.65f);
                enabled=PlayerPrefs.GetInt(Pref+"MusicEnabled",1)!=0;
            }
            master=Mathf.Clamp01(master);music=Mathf.Clamp01(music);
        }
        private void LoadSettings()
        {
            masterVolume=Mathf.Clamp01(PlayerPrefs.GetFloat(Pref+"Master",masterVolume));
            musicVolume=Mathf.Clamp01(PlayerPrefs.GetFloat(Pref+"Music",musicVolume));
            soundEffectsVolume=Mathf.Clamp01(PlayerPrefs.GetFloat(Pref+"Sfx",soundEffectsVolume));
            enableMusic=PlayerPrefs.GetInt(Pref+"MusicEnabled",enableMusic?1:0)!=0;
            enableSoundEffects=PlayerPrefs.GetInt(Pref+"SfxEnabled",enableSoundEffects?1:0)!=0;
        }
        public void SaveSettings()
        {
            if(Instance!=this)return;
            PlayerPrefs.SetFloat(Pref+"Master",masterVolume);PlayerPrefs.SetFloat(Pref+"Music",musicVolume);PlayerPrefs.SetFloat(Pref+"Sfx",soundEffectsVolume);
            PlayerPrefs.SetInt(Pref+"MusicEnabled",enableMusic?1:0);PlayerPrefs.SetInt(Pref+"SfxEnabled",enableSoundEffects?1:0);PlayerPrefs.Save();
        }
        private void ApplyVolumes()
        {
            masterVolume=Mathf.Clamp01(masterVolume);musicVolume=Mathf.Clamp01(musicVolume);soundEffectsVolume=Mathf.Clamp01(soundEffectsVolume);
            if(mixer!=null){mixer.SetFloat("MasterVolume",AudioPolicy.Decibels(masterVolume));mixer.SetFloat("MusicVolume",AudioPolicy.Decibels(enableMusic?musicVolume:0));mixer.SetFloat("SfxVolume",AudioPolicy.Decibels(enableSoundEffects?soundEffectsVolume:0));}
            SettingsChanged?.Invoke();
        }
        public void SetMasterVolume(float value){masterVolume=value;ApplyVolumes();}
        public void SetMusicVolume(float value){musicVolume=value;ApplyVolumes();}
        public void SetSfxVolume(float value){soundEffectsVolume=value;ApplyVolumes();}
        public void SetMusicEnabled(bool value){enableMusic=value;ApplyVolumes();}
        public void SetSfxEnabled(bool value){enableSoundEffects=value;ApplyVolumes();}
        public void SetSfxEnabledFromUI(bool value)
        {
            if(enableSoundEffects==value)return;
            SetSfxEnabled(value);
            // Same shared cue as the music toggle. Only this control's confirmation
            // bypasses its own mute; Master and the stored SFX level still apply.
            PlaySoundInternal(value?Sound.ToggleOn:Sound.ToggleOff,1f,1f,true);
        }
        private bool applicationAudioSuspended,advertisementAudioSuspended;
        public void SetAdvertisementSuspended(bool value){advertisementAudioSuspended=value;UpdateAudioSuspension();}
        private void OnApplicationPause(bool value){applicationAudioSuspended=value;UpdateAudioSuspension();}
        private void UpdateAudioSuspension()
        {
            bool value=applicationAudioSuspended||advertisementAudioSuspended;
            if(appSuspended==value||musicSources==null)return;
            if(value){SaveSettings();CancelUIFeedback();SuspendScheduledSpread();}appSuspended=value;
            for(int i=0;i<2;i++){if(value){musicWasPlaying[i]=musicSources[i].isPlaying;if(musicWasPlaying[i])musicSources[i].Pause();}else if(musicWasPlaying[i])musicSources[i].UnPause();}
            if(voices!=null)for(int i=0;i<voices.Length;i++){if(value){voices[i].WasPlaying=voices[i].Source.isPlaying;if(voices[i].WasPlaying)voices[i].Source.Pause();}else if(voices[i].WasPlaying)voices[i].Source.UnPause();}
        }
        private void OnApplicationFocus(bool focus){if(!focus){SaveSettings();CancelUIFeedback();}}
        private void OnApplicationQuit()=>SaveSettings();
        private void OnDestroy()
        {
            if(Instance!=this)return;
            SaveSettings();SceneManager.sceneLoaded-=OnSceneLoaded;
            AudioSignals.ManagerAvailable-=AttachGame;AudioSignals.ManagerRemoved-=DetachGame;
            AudioSignals.ColorAccepted-=OnColorSelected;AudioSignals.FloodStarted-=OnFlood;
            AudioSignals.LevelReset-=OnLevelReset;AudioSignals.RestartRequested-=OnRestart;
            AudioSignals.PauseChanged-=OnPause;AudioSignals.ResultScheduled-=OnResult;
            AudioSignals.MenuContextChanged-=OnMenu;AudioSignals.PopupChanged-=OnPopup;
            if(game!=null){game.UIChanged-=OnGameChanged;game.ManagerReady-=OnGameChanged;}
            DisposeSpreadClips();DisposeUIFeedbackClips();ui?.Dispose();Instance=null;
        }
        [Button("Refresh / Reapply Audio Settings")]
        public void RefreshAudioSettings()
        {
            if(!Application.isPlaying||Instance!=this)return;
            RefreshFloodClipBindings();RefreshUIFeedbackClips();ApplyVolumes();ResizePool();RefreshActiveVoices();preview=false;stoppedByUser=false;duckTarget=!menuContext&&resultHandled?resultMusicDuck:1f;
            if(releasing)pendingMusicDuration=Mathf.Max(.01f,requestedMusic==MusicState.MainMenu?defaultCrossfadeDuration:gameplayCrossfadeDuration);
            if(crossfading){fadeElapsed=0;fadeDuration=Mathf.Max(.01f,requestedMusic==MusicState.MainMenu?defaultCrossfadeDuration:gameplayCrossfadeDuration);musicStartGain[0]=musicGain[0];musicStartGain[1]=musicGain[1];}
            ReevaluateMusic(true);
        }
        [Button("Test Main Menu Music")] public void TestMainMenuMusic()=>PreviewMusic(MusicState.MainMenu);
        [Button("Test Normal Music")] public void TestNormalMusic()=>PreviewMusic(MusicState.Normal);
        [Button("Test Medium Music")] public void TestMediumMusic()=>PreviewMusic(MusicState.Medium);
        [Button("Test Hard Music")] public void TestHardMusic()=>PreviewMusic(MusicState.Hard);
        [Button("Test Button Click")] public void TestButtonClick()=>PlaySound(Sound.ButtonClick);
        [Button("Test Color Selection")] public void TestColorSelection()=>PlaySound(Sound.ColorSelected);
        [Button("Test Flood Spread")] public void TestFloodSpread(){if(Application.isPlaying)OnFlood(new AudioSignals.Wave(20,10,1.2f,.8f,.065f));}
        [Button("Test Single Block Change")] public void TestSingleBlockChange(){if(Application.isPlaying)OnFlood(new AudioSignals.Wave(1,0,.44f,.07f,.065f,.07f));}
        [Button("Test Level Complete")] public void TestLevelComplete()=>PlaySound(Sound.LevelCompleted);
        [Button("Test Level Failed")] public void TestLevelFailed()=>PlaySound(Sound.LevelFailed);
        [Button("Return To Game Music")] public void ReturnToGameMusic(){if(!Application.isPlaying)return;preview=false;stoppedByUser=false;duckTarget=!menuContext&&resultHandled?resultMusicDuck:1f;ReevaluateMusic(true);}
        [Button("Stop All Audio")]
        public void StopAllAudio()
        {
            if(!Application.isPlaying||musicSources==null)return;
            stoppedByUser=true;preview=false;CancelFlood();resultPending=false;
            TransitionMusic(MusicState.Silent,null,0,defaultFadeDuration);
            if(voices!=null)for(int i=0;i<voices.Length;i++)if(voices[i].Active)voices[i].Stopping=true;
        }
    }
}

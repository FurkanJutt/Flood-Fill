using System;
using System.Collections.Generic;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;
using GameAudioSettings = FloodFill.ThreeD.Audio.AudioManager;

namespace UPLGamz.SplashScreen
{
    /// <summary>Launch video with existing audio preferences; no gameplay or player-profile changes.</summary>
    [DisallowMultipleComponent]
    public sealed class SplashScreenController : MonoBehaviour
    {
        [Header("Company logo")]
        [SerializeField] private VideoClip logoVideo;
        [SerializeField] private Color backgroundColor = Color.black;
        [Header("Authored scene references")]
        [SerializeField] private VideoPlayer videoPlayer;
        [SerializeField] private AudioSource videoAudio;
        [SerializeField] private RawImage videoImage;
        [SerializeField] private AspectRatioFitter aspectRatio;
        [SerializeField] private Image background;
        [SerializeField] private Camera backgroundCamera;
        [SerializeField] private RenderTexture renderTextureTemplate;
        [Header("Game reveal (after video finishes)")]
        [SerializeField] private SplashRevealTransition revealTransition;
        [Header("Transition and reliability")]
        [SerializeField] private string nextScene = "FloodFill3DDemo";
        [SerializeField, Min(1)] private float prepareTimeoutSeconds = 10;
        [SerializeField, Min(.5f)] private float firstFrameTimeoutSeconds = 2;
        [SerializeField, Min(1)] private float playbackGraceSeconds = 5;
        [SerializeField, Min(1)] private float maximumPlaybackSeconds = 60;

        private static bool launchVideoAttempted;
        private RenderTexture playbackTexture;
        private AsyncOperation gameSceneLoad;
        private Scene loadedGameScene;
        private readonly List<AudioListener> heldListeners = new List<AudioListener>();
        private readonly List<AudioSource> mutedSources = new List<AudioSource>();
        private bool sceneSubscribed, environmentHeld, playbackStarted, activationRequested, quitting;
        private bool loadingPriorityHeld;
        private UnityEngine.ThreadPriority previousLoadingPriority;
        private Coroutine revealRoutine;
        public enum SplashPhase { Preparing, Playing, FadingToBlack, ActivatingGame, RevealingGame, Finished }
        public SplashPhase Phase { get; private set; }
        private float previousTimeScale;
        private GameAudioSettings audioSettings;
        private bool subscribed, prepared, transitioning;
        private double deadline, firstFrameDeadline;
        private bool firstFramePresented;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetLaunchState() => launchVideoAttempted = false;

        private void Start()
        {
            if (background != null) background.color = backgroundColor;
            if (backgroundCamera != null) backgroundCamera.backgroundColor = backgroundColor;
            if (videoImage != null) videoImage.enabled = false;
            PreloadGameScene();
            if (launchVideoAttempted) { ContinueToGame("already played this launch"); return; }
            launchVideoAttempted = true;
            if (logoVideo == null || videoPlayer == null || videoImage == null ||
                aspectRatio == null || renderTextureTemplate == null)
            { ContinueToGame("missing video or scene reference"); return; }
            try
            {
                // Clone the authored asset: never create/release the shared project texture itself.
                playbackTexture = new RenderTexture(renderTextureTemplate) { name = "UPL Gamz Logo Playback" };
                if (!playbackTexture.Create()) { ContinueToGame("render texture unavailable"); return; }
                videoImage.texture = playbackTexture;
                videoPlayer.playOnAwake = false;
                videoPlayer.source = VideoSource.VideoClip;
                videoPlayer.clip = logoVideo;
                videoPlayer.isLooping = false;
                videoPlayer.playbackSpeed = 1;
                videoPlayer.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
                videoPlayer.waitForFirstFrame = true;
                videoPlayer.skipOnDrop = true;
                videoPlayer.renderMode = VideoRenderMode.RenderTexture;
                videoPlayer.targetTexture = playbackTexture;
                videoPlayer.aspectRatio = VideoAspectRatio.FitInside;
                videoPlayer.audioOutputMode = videoAudio != null ? VideoAudioOutputMode.AudioSource : VideoAudioOutputMode.None;
                videoPlayer.controlledAudioTrackCount = (ushort)(videoAudio != null && logoVideo.audioTrackCount > 0 ? 1 : 0);
                if (videoPlayer.controlledAudioTrackCount > 0)
                {
                    videoAudio.playOnAwake = false;
                    videoAudio.loop = false;
                    videoAudio.spatialBlend = 0;
                    videoPlayer.SetTargetAudioSource(0, videoAudio);
                    videoPlayer.EnableAudioTrack(0, true);
                }
                videoPlayer.prepareCompleted += OnPrepared;
                videoPlayer.frameReady += OnFirstFrame;
                videoPlayer.loopPointReached += OnFinished;
                videoPlayer.errorReceived += OnError;
                subscribed = true;
                videoPlayer.sendFrameReadyEvents = true;
                deadline = Time.realtimeSinceStartupAsDouble + Math.Max(1, prepareTimeoutSeconds);
                videoPlayer.Prepare();
            }
            catch (Exception error) { ContinueToGame("video setup error: " + error.Message); }
        }

        private void PreloadGameScene()
        {
            if (gameSceneLoad != null) return;
            previousLoadingPriority = Application.backgroundLoadingPriority;
            loadingPriorityHeld = true;
            Application.backgroundLoadingPriority = UnityEngine.ThreadPriority.Low;
            SceneManager.sceneLoaded += OnGameSceneLoaded; sceneSubscribed = true;
            // Load assets only. No destination Awake/OnEnable/Start may run over the video.
            gameSceneLoad = SceneManager.LoadSceneAsync(nextScene, LoadSceneMode.Additive);
            if (gameSceneLoad != null) gameSceneLoad.allowSceneActivation = false;
        }
        private void OnGameSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != nextScene && scene.path != nextScene) return;
            loadedGameScene = scene;
            SceneManager.SetActiveScene(scene);
            foreach (var root in scene.GetRootGameObjects())
                foreach (var listener in root.GetComponentsInChildren<AudioListener>(true))
                    if (listener.enabled) { heldListeners.Add(listener); listener.enabled = false; }
            // Mute game sources without pausing Unity's audio clock, which the video decoder may use.
            foreach (var source in UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include))
                if (source != videoAudio && !source.mute) { mutedSources.Add(source); source.mute = true; }
            revealRoutine = StartCoroutine(RevealAfterStartup());
        }
        private void TryBeginPlayback()
        {
            if (transitioning || playbackStarted || !prepared) return;
            BindSavedAudioSettings();
            double length = videoPlayer.length;
            double allowance = double.IsNaN(length) || double.IsInfinity(length) || length <= 0 ?
                maximumPlaybackSeconds : length + Math.Max(1, playbackGraceSeconds);
            deadline = Time.realtimeSinceStartupAsDouble + Math.Max(1, Math.Min(maximumPlaybackSeconds, allowance));
            playbackStarted = true; Phase = SplashPhase.Playing;
            firstFrameDeadline = Time.realtimeSinceStartupAsDouble + Math.Max(.5, firstFrameTimeoutSeconds);
            videoPlayer.Play();
        }

        private void BindSavedAudioSettings()
        {
            var current = GameAudioSettings.Instance;
            if (audioSettings != current)
            {
                UnbindAudioSettings(); audioSettings = current;
                if (audioSettings != null) audioSettings.SettingsChanged += ApplySavedAudioSettings;
            }
            ApplySavedAudioSettings();
        }
        private void ApplySavedAudioSettings()
        {
            if (videoAudio == null) return;
            // Shared preference reader does not instantiate the game or duplicate persistence keys.
            GameAudioSettings.ReadMusicPreferences(out float master, out float music, out bool enabled);
            videoAudio.outputAudioMixerGroup = null;
            videoAudio.volume = enabled ? master * music : 0;
            videoAudio.mute = !enabled;
        }
        private void UnbindAudioSettings()
        {
            if (audioSettings != null) audioSettings.SettingsChanged -= ApplySavedAudioSettings;
            audioSettings = null;
        }

        private void OnPrepared(VideoPlayer player)
        {
            if (transitioning) return;
            try
            {
                uint width = player.width, height = player.height;
                if (width == 0 || height == 0) { ContinueToGame("invalid video dimensions"); return; }
                double pixelAspect = player.pixelAspectRatioDenominator > 0 ?
                    player.pixelAspectRatioNumerator / (double)player.pixelAspectRatioDenominator : 1;
                aspectRatio.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                aspectRatio.aspectRatio = (float)(width * pixelAspect / height);
                // A replacement video may use different dimensions. Bound memory on mobile.
                double scale = Math.Min(1, 1920d / Math.Max(width, height));
                int textureWidth = Math.Max(16, (int)Math.Round(width * scale));
                int textureHeight = Math.Max(16, (int)Math.Round(height * scale));
                if (playbackTexture.width != textureWidth || playbackTexture.height != textureHeight)
                {
                    playbackTexture.Release();
                    playbackTexture.width = textureWidth; playbackTexture.height = textureHeight;
                    if (!playbackTexture.Create()) { ContinueToGame("render texture resize failed"); return; }
                }
                prepared = true;
                TryBeginPlayback();
            }
            catch (Exception error) { ContinueToGame("video preparation error: " + error.Message); }
        }

        private void OnFirstFrame(VideoPlayer player, long frame)
        {
            if (transitioning || frame < 0) return;
            firstFramePresented = true;
            videoImage.enabled = true;
            player.sendFrameReadyEvents = false; // No per-frame managed callback after the first decoded frame.
        }
        private void OnFinished(VideoPlayer player) => ContinueToGame("video finished");
        private void OnError(VideoPlayer player, string message) => ContinueToGame("video error: " + message);
        private void Update()
        {
            if (!transitioning && playbackStarted && !firstFramePresented && Time.realtimeSinceStartupAsDouble >= firstFrameDeadline)
                ContinueToGame("first video frame timed out");
            else if (!transitioning && deadline > 0 && Time.realtimeSinceStartupAsDouble >= deadline)
                ContinueToGame(playbackStarted ? "playback timed out" : "preparation timed out");
        }
        private void ContinueToGame(string reason)
        {
            if (transitioning) return;
            transitioning = true; Phase = SplashPhase.FadingToBlack;
            UnsubscribeVideo(); UnbindAudioSettings();
            if (videoPlayer != null) videoPlayer.sendFrameReadyEvents = false;
            if (videoAudio != null) videoAudio.Stop();
            Debug.Log("UPL Gamz splash: " + reason + ". Continuing to " + nextScene + ".", this);
            // Leave the last decoded frame intact until the curtain has covered it.
            if (revealTransition != null) revealTransition.Cover(ActivatePreparedGame, firstFramePresented);
            else ActivatePreparedGame();
        }
        private void ActivatePreparedGame()
        {
            if (activationRequested) return;
            activationRequested = true; Phase = SplashPhase.ActivatingGame;
            Cleanup(); RestoreLoadingPriority();
            previousTimeScale = Time.timeScale; environmentHeld = true;
            Time.timeScale = 0;
            if (gameSceneLoad != null) gameSceneLoad.allowSceneActivation = true;
        }
        private IEnumerator RevealAfterStartup()
        {
            // Start/initial UI layout gets its first frame while the curtain is still opaque.
            yield return null;
            SceneManager.SetActiveScene(loadedGameScene);
            if (background != null) background.enabled = false;
            if (videoImage != null) videoImage.enabled = false;
            if (backgroundCamera != null) backgroundCamera.gameObject.SetActive(false);
            foreach (var listener in heldListeners) if (listener != null) listener.enabled = true;
            heldListeners.Clear();
            Phase = SplashPhase.RevealingGame;
            revealRoutine = null;
            if (revealTransition != null) revealTransition.Reveal(FinishReveal);
            else FinishReveal();
        }
        private void FinishReveal()
        {
            Phase = SplashPhase.Finished;
            if (sceneSubscribed) { SceneManager.sceneLoaded -= OnGameSceneLoaded; sceneSubscribed = false; }
            var canvas = videoImage != null ? videoImage.GetComponentInParent<Canvas>() : null;
            if (canvas != null) canvas.enabled = false;
            RestoreEnvironment(); RestoreLoadingPriority();
            SceneManager.UnloadSceneAsync(gameObject.scene);
        }
        private void RestoreLoadingPriority()
        {
            if (!loadingPriorityHeld) return;
            loadingPriorityHeld = false;
            Application.backgroundLoadingPriority = previousLoadingPriority;
        }
        private void UnsubscribeVideo()
        {
            if (!subscribed || videoPlayer == null) return;
            videoPlayer.prepareCompleted -= OnPrepared;
            videoPlayer.frameReady -= OnFirstFrame;
            videoPlayer.loopPointReached -= OnFinished;
            videoPlayer.errorReceived -= OnError;
            subscribed = false;
        }
        private void RestoreEnvironment()
        {
            if (!environmentHeld) return;
            environmentHeld = false;
            Time.timeScale = previousTimeScale;
            foreach (var source in mutedSources) if (source != null) source.mute = false;
            mutedSources.Clear();
            foreach (var listener in heldListeners) if (listener != null) listener.enabled = true;
            heldListeners.Clear();
        }
        private void Cleanup()
        {
            UnbindAudioSettings();
            if (videoPlayer != null)
            {
                UnsubscribeVideo();
                videoPlayer.sendFrameReadyEvents = false;
                videoPlayer.Stop(); videoPlayer.targetTexture = null;
            }
            if (videoAudio != null) videoAudio.Stop();
            if (videoImage != null) { videoImage.enabled = false; videoImage.texture = null; }
            if (playbackTexture != null)
            {
                playbackTexture.Release(); Destroy(playbackTexture); playbackTexture = null;
            }
        }
        private void OnApplicationQuit() { quitting = true; }
        private void OnDisable()
        {
            if (revealRoutine != null) { StopCoroutine(revealRoutine); revealRoutine = null; }
            if (Application.isPlaying) { Cleanup(); RestoreEnvironment(); RestoreLoadingPriority(); }
        }
        private void OnDestroy()
        {
            if (sceneSubscribed) { SceneManager.sceneLoaded -= OnGameSceneLoaded; sceneSubscribed = false; }
            if (Application.isPlaying)
            {
                // Unity cannot cancel a queued scene load; do not leave its activation gate blocked.
                if (!quitting && gameSceneLoad != null && !gameSceneLoad.isDone) gameSceneLoad.allowSceneActivation = true;
                Cleanup(); RestoreEnvironment(); RestoreLoadingPriority();
            }
        }
    }
}

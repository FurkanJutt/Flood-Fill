# UPL Gamz launch splash

The configured scene is `Assets/SplashScreen/Scenes/SplashScreen.unity`. It is enabled at build index 0; `FloodFill3DDemo` follows at index 1. The Android Build Profile uses this shared scene list. Unity's built-in splash and Unity logo are disabled.

## Replace the video

Open the SplashScreen scene and select **UPL Gamz Splash Controller**. In **Splash Screen Controller → Company logo → Logo Video**, assign a VideoClip imported from your MP4. `Video/UPLGamz-Studio-Intro.mp4` is already assigned. Keep replacement splash assets in this folder.

The same component exposes **Background Color** (black), **Prepare Timeout Seconds** (10), **First Frame Timeout Seconds** (2), **Playback Grace Seconds** (5), **Maximum Playback Seconds** (60), and the destination scene name. Increase the maximum if deliberately using an intro longer than 60 seconds. Leave the authored UI, player/audio and render texture references assigned. The controller's Logo Video field is authoritative; replacing it does not require editing the VideoPlayer separately. Changes must be saved to the scene.

## Authored scene

- Splash Camera: solid background, no world rendering, AudioListener.
- Splash Canvas: topmost full-screen input-blocking background Image, GraphicRaycaster, reveal CanvasGroup, and Company Logo Video RawImage with Fit In Parent aspect sizing.
- UPL Gamz Splash Controller: controller, VideoPlayer, non-spatial AudioSource and independent SplashRevealTransition. Change **Splash Reveal Transition → Duration** to adjust the 0.25-second fade (0 disables it).
- Rendering/LogoVideo.renderTexture: authored render target template. Runtime uses a private clone, bounded to a 1920-pixel maximum dimension, and releases it after playback.

The supplied MP4 uses H.264 video with an audio track. Playback prepares first and reveals the RawImage only after receiving a decoded frame. It plays once at speed 1, with video audio, without cropping or stretching. Before playback, it prepares the video and fully loads FloodFill3DDemo additively behind the splash. Gameplay time and background audio are held, and the full-screen splash blocks input. At the video end it stops and releases the video resources, then the separate SplashRevealTransition fades only the background overlay into the already integrated game. It never pauses, fades or otherwise controls the video. Time/audio/input are restored after this short fade, then the splash unloads. There is no separate post-video hold or scene-initialization wait; necessary preparation happens before playback. Game audio sources are temporarily muted without pausing the decoder audio clock, and their original mute states are restored afterward. Missing clips, decoder/preparation errors and unscaled-time preparation/playback deadlines take the same guarded transition. A per-application flag prevents replay if the splash scene is loaded again. No gameplay, save, economy, progression or tutorial code is referenced by the runtime splash controller.

Use **Tools → Flood Fill → Splash Screen → Open Splash Screen** to edit the scene. **Configure Splash Screen** regenerates the authored scene and updates global/overridden Build Profile scene lists; it is not required after replacing Logo Video.

## Verification

Unity Editor authored and validated the scene and all video/audio/UI/texture references. Integration checks exercised actual MP4 playback to its natural end, audio routing, once-per-launch behavior, missing clip, repeated decoder-error callbacks, preparation/playback timeouts at timeScale 0, texture cleanup, aspect fit at portrait/landscape/tablet dimensions, and the existing fresh/unfinished onboarding flow after scene transitions. Tests used disposable player profiles. Native Android/iOS playback still needs device testing; desktop playback and player-script compilation do not replace that check.

Android and iOS production player-script compilation passed (65 assemblies per target), with no compilation errors. These were script-compilation checks, not signed builds or physical-device runs.

The independent reveal fade starts only after the normal video-completion callback. The tested default 0.25-second fade took 0.253 seconds in the Editor. Fifty-eight integration checks passed, including actual decoded logo pixels, advancing video frames, full visibility during playback, natural completion before the fade, seven completion/fallback paths, unscaled fade timing and resource cleanup. The decoded frame was inspected at `/tmp/UPLGamzSplashDecodedFrame.png`. Android/iOS production scripts compiled successfully. Physical-device playback remains a device test.

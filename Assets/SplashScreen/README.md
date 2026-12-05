# UPL Gamz launch splash

`Scenes/SplashScreen.unity` is build index 0, followed by FloodFill3DDemo at index 1. Unity's built-in splash is disabled. The Android profile uses the shared scene list.

## Playback and loading sequence

1. Prepare and play the assigned logo video independently of the game. Saved Master × Music gain and Music mute are read through `AudioManager.ReadMusicPreferences`, which does not instantiate an AudioManager or load a scene.
2. Preload game assets additively at low loading priority with `allowSceneActivation = false`. No destination GameObject Awake/OnEnable/Start runs over the video. The splash does not change global time scale during video playback.
3. When the video finishes, fade the authored Transition Curtain to black. Present a fully opaque frame, then allow game activation. Release video resources only after the curtain covers the last frame.
4. Let the game initialize under black. Its normal startup and initial UI layout run; gameplay time/input/background audio are held for the reveal. Fade the curtain away, restore temporary time/audio/loading settings, then unload only the splash scene.

Scene activation can still take time. That work is hidden behind stationary black rather than freezing the logo or a partly completed fade. Fade duration controls the animations, not Unity's scene initialization time. Existing gameplay/tutorial/save/progression code remains unchanged; the only addition to AudioManager is a read-only preference accessor.

## Editing

Open **Tools → Flood Fill → Splash Screen → Open Splash Screen**. Select **UPL Gamz Splash Controller**:

- **Splash Screen Controller → Logo Video:** replace the VideoClip. The project MP4 is already assigned.
- **Background Color:** initial letterbox background, black by default. The transition curtain is always black.
- **Splash Reveal Transition → Fade Out Duration / Fade In Duration:** control the two animations. Existing saved fade-in values are preserved. Defaults for newly configured scenes are 0.15 / 0.25 seconds; 0 skips the respective animation.
- Video preparation, first-frame and playback timeout settings remain configurable on the controller.

Keep the authored player/audio/RawImage/AspectRatioFitter/texture/transition references assigned. Replacing Logo Video does not require changing VideoPlayer separately. **Configure Splash Screen** regenerates the scene and build-list setup; it is not needed for ordinary Inspector edits.

## Reliability and resources

The video prepares before playback, preserves aspect ratio without cropping, plays once at speed 1 with audio, and is revealed only after a decoded frame. A per-launch flag prevents replay when revisiting this scene. Missing video, prepare/decode errors, missing first frames and playback timeouts all enter the same guarded transition. Video timeouts and fades use unscaled time. A rendered black frame precedes scene activation even when the fade-out duration is zero.

The authored render texture is cloned at runtime, bounded to a 1920-pixel maximum dimension and released once covered. Event subscriptions and coroutines are cleaned up. Temporary gameplay time, game-audio mute/listener states and loading priority are restored. The splash never changes stored audio preferences or player progression.

## Verification

Separate normal and muted launches passed 83 integration checks each in a disposable project/profile and preference namespace. Checks included visible decoded logo pixels and advancing frames while the destination remained unactivated, saved audio without a game AudioManager, aspect fit, natural completion, an opaque rendered frame before activation, a simulated main-thread activation stall under black, fade-in after startup, seven completion/fallback paths, resource cleanup and visible resumed onboarding. The actual decoded logo frame was inspected at `/tmp/UPLGamzSplashDecodedFrame.png`.

Android and iOS production scripts compiled successfully (65 assemblies each). This is desktop integration and player-script compilation evidence; physical-device playback/performance still needs device testing.

using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace UPLGamz.SplashScreen.Editor
{
    public static class SplashSceneSetup
    {
        public const string ScenePath = "Assets/SplashScreen/Scenes/SplashScreen.unity";
        public const string GameScenePath = "Assets/FloodFill/Scenes/FloodFill3DDemo.unity";
        public const string VideoPath = "Assets/SplashScreen/Video/UPLGamz-Studio-Intro.mp4";
        public const string TexturePath = "Assets/SplashScreen/Rendering/LogoVideo.renderTexture";

        [MenuItem("Tools/Flood Fill/Splash Screen/Open Splash Screen")]
        public static void Open() => EditorSceneManager.OpenScene(ScenePath);

        [MenuItem("Tools/Flood Fill/Splash Screen/Configure Splash Screen")]
        public static void Install()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Exit Play Mode before configuring the splash scene.");
            var clip = AssetDatabase.LoadAssetAtPath<VideoClip>(VideoPath);
            if (clip == null) throw new InvalidOperationException("Import the company video at " + VideoPath);
            var texture = AssetDatabase.LoadAssetAtPath<RenderTexture>(TexturePath);
            if (texture == null)
            {
                double scale = Math.Min(1, 1920d / Math.Max(clip.width, clip.height));
                texture = new RenderTexture(Math.Max(16, (int)(clip.width * scale)), Math.Max(16, (int)(clip.height * scale)), 0, RenderTextureFormat.ARGB32)
                {
                    name = "LogoVideo", antiAliasing = 1, useMipMap = false, autoGenerateMips = false,
                    filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
                };
                AssetDatabase.CreateAsset(texture, TexturePath);
            }
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cameraObject = new GameObject("Splash Camera", typeof(Camera), typeof(AudioListener));
            var camera = cameraObject.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Color.black;
            camera.cullingMask = 0; camera.orthographic = true; camera.nearClipPlane = .1f; camera.farClipPlane = 10;
            cameraObject.transform.position = new Vector3(0, 0, -1);
            var canvasObject = new GameObject("Splash Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
            var canvas = canvasObject.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 32767;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920); scaler.matchWidthOrHeight = .5f;
            var background = Child<Image>("Background", canvasObject.transform);
            Stretch(background.rectTransform); background.color = Color.black; background.raycastTarget = true;
            var videoImage = Child<RawImage>("Company Logo Video", canvasObject.transform);
            videoImage.raycastTarget = false; videoImage.texture = texture; videoImage.enabled = false;
            var fitter = videoImage.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = clip.height > 0 ? clip.width / (float)clip.height : 16f / 9;
            var controllerObject = new GameObject("UPL Gamz Splash Controller", typeof(VideoPlayer), typeof(AudioSource), typeof(SplashScreenController), typeof(SplashRevealTransition));
            var player = controllerObject.GetComponent<VideoPlayer>();
            var audio = controllerObject.GetComponent<AudioSource>();
            audio.playOnAwake = false; audio.loop = false; audio.spatialBlend = 0;
            player.source = VideoSource.VideoClip; player.clip = clip;
            player.playOnAwake = false; player.isLooping = false; player.playbackSpeed = 1; player.waitForFirstFrame = true;
            player.renderMode = VideoRenderMode.RenderTexture; player.targetTexture = texture; player.aspectRatio = VideoAspectRatio.FitInside;
            player.audioOutputMode = VideoAudioOutputMode.AudioSource;
            player.controlledAudioTrackCount = (ushort)(clip.audioTrackCount > 0 ? 1 : 0);
            if (player.controlledAudioTrackCount > 0) { player.EnableAudioTrack(0, true); player.SetTargetAudioSource(0, audio); }
            var serialized = new SerializedObject(controllerObject.GetComponent<SplashScreenController>());
            var reveal=controllerObject.GetComponent<SplashRevealTransition>();
            var revealSettings=new SerializedObject(reveal);Bind(revealSettings,"overlay",EnsureCurtain(canvas));revealSettings.ApplyModifiedPropertiesWithoutUndo();
            Bind(serialized,"revealTransition",reveal);
            Bind(serialized, "logoVideo", clip); Bind(serialized, "videoPlayer", player); Bind(serialized, "videoAudio", audio);
            Bind(serialized, "videoImage", videoImage); Bind(serialized, "aspectRatio", fitter);
            Bind(serialized, "background", background); Bind(serialized, "backgroundCamera", camera); Bind(serialized, "renderTextureTemplate", texture);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = WithSplashFirst(EditorBuildSettings.scenes);
            foreach (string guid in AssetDatabase.FindAssets("t:BuildProfile"))
            {
                var profile = AssetDatabase.LoadAssetAtPath<BuildProfile>(AssetDatabase.GUIDToAssetPath(guid));
                if (profile != null && profile.overrideGlobalScenes)
                { profile.scenes = WithSplashFirst(profile.scenes); EditorUtility.SetDirty(profile); }
            }
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            AssetDatabase.SaveAssets();
            Debug.Log($"Splash configured: {clip.width}×{clip.height}, {clip.length:F3}s, {clip.frameRate:F3}fps, {clip.audioTrackCount} audio tracks. Build order: SplashScreen, FloodFill3DDemo.");
        }
        private static EditorBuildSettingsScene[] WithSplashFirst(EditorBuildSettingsScene[] existing)
        {
            var scenes = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(ScenePath, true), new EditorBuildSettingsScene(GameScenePath, true) };
            foreach (var scene in existing)
                if (scene.path != ScenePath && scene.path != GameScenePath) scenes.Add(scene);
            return scenes.ToArray();
        }
        private static CanvasGroup EnsureCurtain(Canvas canvas)
        {
            var existing=canvas.transform.Find("Transition Curtain");
            var curtain=existing!=null?existing.GetComponent<Image>():Child<Image>("Transition Curtain",canvas.transform);
            Stretch(curtain.rectTransform);curtain.color=Color.black;curtain.raycastTarget=true;curtain.transform.SetAsLastSibling();
            var group=curtain.GetComponent<CanvasGroup>();if(group==null)group=curtain.gameObject.AddComponent<CanvasGroup>();
            group.alpha=0;group.blocksRaycasts=false;return group;
        }
        private static T Child<T>(string name, Transform parent) where T : Component
        {
            var child = new GameObject(name, typeof(RectTransform), typeof(T)); child.transform.SetParent(parent, false);
            return child.GetComponent<T>();
        }
        private static void Stretch(RectTransform rect)
        { rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero; }
        private static void Bind(SerializedObject serialized, string field, UnityEngine.Object value) => serialized.FindProperty(field).objectReferenceValue = value;
        public static void InstallBatch()
        {
            if (!Application.isBatchMode || !Application.dataPath.Contains("/tmp/")) throw new InvalidOperationException("Disposable /tmp project required.");
            Install(); Validate();
        }
        public static void UpdateTransitionCanvasBatch()
        {
            if (!Application.isBatchMode || !Application.dataPath.Contains("/tmp/")) throw new InvalidOperationException("Disposable /tmp project required.");
            var scene=EditorSceneManager.OpenScene(ScenePath);
            var canvas=UnityEngine.Object.FindAnyObjectByType<Canvas>();canvas.sortingOrder=32767;
            if(canvas.GetComponent<GraphicRaycaster>()==null)canvas.gameObject.AddComponent<GraphicRaycaster>();
            var controller=UnityEngine.Object.FindAnyObjectByType<SplashScreenController>();
            var rootGroup=canvas.GetComponent<CanvasGroup>();if(rootGroup!=null)rootGroup.alpha=1;
            var group=EnsureCurtain(canvas);
            var reveal=controller.GetComponent<SplashRevealTransition>();if(reveal==null)reveal=controller.gameObject.AddComponent<SplashRevealTransition>();
            var revealSettings=new SerializedObject(reveal);Bind(revealSettings,"overlay",group);revealSettings.ApplyModifiedPropertiesWithoutUndo();
            var binding=new SerializedObject(controller);Bind(binding,"revealTransition",reveal);binding.ApplyModifiedPropertiesWithoutUndo();
            var background=(Image)new SerializedObject(controller).FindProperty("background").objectReferenceValue;
            background.raycastTarget=true;
            var clip=(VideoClip)new SerializedObject(controller).FindProperty("logoVideo").objectReferenceValue;
            if(clip!=null)controller.GetComponent<VideoPlayer>().clip=clip;
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        }
        public static void Validate()
        {
            var scenes = EditorBuildSettings.scenes;
            if (scenes.Length < 2 || !scenes[0].enabled || scenes[0].path != ScenePath || !scenes[1].enabled || scenes[1].path != GameScenePath)
                throw new InvalidOperationException("Splash must be enabled at index 0, with the game at index 1.");
            var controller = UnityEngine.Object.FindAnyObjectByType<SplashScreenController>();
            if (controller == null) throw new InvalidOperationException("Authored splash controller is missing.");
            var serialized = new SerializedObject(controller);
            foreach (string field in new[] { "logoVideo", "videoPlayer", "videoAudio", "videoImage", "aspectRatio", "background", "backgroundCamera", "renderTextureTemplate", "revealTransition" })
                if (serialized.FindProperty(field).objectReferenceValue == null) throw new InvalidOperationException("Missing splash reference: " + field);
            if (PlayerSettings.SplashScreen.show || PlayerSettings.SplashScreen.showUnityLogo) throw new InvalidOperationException("Built-in splash was not disabled.");
            Debug.Log("PASS: Authored splash scene, video/audio/UI/texture references, build order and built-in splash settings.");
        }
    }
}

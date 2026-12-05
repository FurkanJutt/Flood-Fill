using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using FloodFill.ThreeD;
using FloodFill.ThreeD.PowerUps;
using FloodFill.ThreeD.Tutorial;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;

namespace UPLGamz.SplashScreen.Editor
{
    /// <summary>Launch/cleanup regression in a disposable player profile, never the user's saves.</summary>
    public static class SplashVerification
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static int scenario, checks, gameFrame = -1;
        private static double deadline;
        private static bool injected, sawFrame, sawPlaying, checkedSettings, checkedPrepared, preloadReady, sawFade, sawDecodedPixels, checkedVisibleVideo;
        private static long maximumVideoFrame=-1,lastReadbackFrame=-1000;
        private static double videoEndRequestedAt, gameActivatedAt;
        private static readonly List<string> transitions = new List<string>();
        private static readonly string[] Reasons = { "video finished", "already played this launch", "missing video", "video error", "preparation timed out", "playback timed out", "first video frame timed out" };
        private static void Check(bool ok, string message)
        { checks++; if (!ok) throw new Exception(message + " [splash case " + scenario + "]"); }
        public static void BeginBatch()
        {
            if (!Application.isBatchMode || !Application.dataPath.Contains("/tmp/")) throw new InvalidOperationException("Disposable /tmp project required.");
            string root = Path.Combine(ProfilePaths.TestBase, "splash-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root); ProfilePaths.SetEditorTestRoot(root);
            PowerUpInventory.ResetCacheForVerification(); LevelProgression.ClearProfileCache(); SessionPersistence.ClearNumberedDefinitionCache();
            EditorSceneManager.OpenScene(SplashSceneSetup.ScenePath);
            SplashSceneSetup.Validate(); VerifyAspectFit();
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            Application.runInBackground=true;
            Application.logMessageReceived += Log;
            SceneManager.sceneLoaded += Loaded; SceneManager.sceneUnloaded += Unloaded;
            deadline = EditorApplication.timeSinceStartup + 150;
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }
        public static void CompileMobileBatch()
        {
            if (!Application.isBatchMode || !Application.dataPath.Contains("/tmp/")) throw new InvalidOperationException("Disposable /tmp project required.");
            File.WriteAllText("/tmp/FloodSplashMobileCompilation.txt", "");
            foreach(var target in new[]{BuildTarget.Android,BuildTarget.iOS})
            {
                string output="/tmp/UPLGamzSplashPlayerScripts/"+target;Directory.CreateDirectory(output);
                var settings=new UnityEditor.Build.Player.ScriptCompilationSettings{group=BuildPipeline.GetBuildTargetGroup(target),target=target,options=UnityEditor.Build.Player.ScriptCompilationOptions.None};
                var result=UnityEditor.Build.Player.PlayerBuildInterface.CompilePlayerScripts(settings,output);
                if(result.assemblies==null||result.assemblies.Count==0)throw new Exception(target+" player scripts did not compile.");
                File.AppendAllText("/tmp/FloodSplashMobileCompilation.txt","PASS: "+target+" production scripts compiled ("+result.assemblies.Count+" assemblies).\n");
            }
        }
        private static void Log(string message, string stack, LogType type)
        { if (message.StartsWith("UPL Gamz splash: ", StringComparison.Ordinal)){transitions.Add(message);if(scenario==0)videoEndRequestedAt=Time.realtimeSinceStartupAsDouble;} }
        private static void Loaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "SplashScreen") return;
            gameFrame = -1;
            if (scenario == 2)
            {
                var controller = UnityEngine.Object.FindAnyObjectByType<SplashScreenController>();
                typeof(SplashScreenController).GetField("logoVideo", Private).SetValue(controller, null);
            }
        }
        private static void Unloaded(Scene scene)
        {if(scene.name=="SplashScreen"&&scenario==0)gameActivatedAt=Time.realtimeSinceStartupAsDouble;}
        private static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup > deadline) throw new Exception("Splash verification timeout at case " + scenario);
                if (!Application.isPlaying) return;
                var controller = UnityEngine.Object.FindAnyObjectByType<SplashScreenController>();
                if (controller != null)
                {
                    var player = controller.GetComponent<VideoPlayer>();
                    var image = (RawImage)typeof(SplashScreenController).GetField("videoImage", Private).GetValue(controller);
                    if (scenario == 0)
                    {
                        sawFrame |= image.enabled && player.frame >= 0;
                        maximumVideoFrame=Math.Max(maximumVideoFrame,player.frame);
                        var reveal=controller.GetComponent<SplashRevealTransition>();
                        var overlay=(CanvasGroup)typeof(SplashRevealTransition).GetField("overlay",Private).GetValue(reveal);
                        if(overlay.alpha>0&&overlay.alpha<1)sawFade=true;
                        if(player.isPlaying&&image.enabled&&!checkedVisibleVideo)
                        {
                            Check(overlay.alpha==1&&image.gameObject.activeInHierarchy&&image.GetComponentInParent<Canvas>().enabled,"Video stays fully visible throughout playback; transition cannot hide it");
                            checkedVisibleVideo=true;
                        }
                        long interval=Math.Max(1,(long)player.frameCount/6);
                        if(!sawDecodedPixels&&image.enabled&&player.frame>(long)player.frameCount/3&&player.frame-lastReadbackFrame>=interval)
                        {lastReadbackFrame=player.frame;sawDecodedPixels=CaptureDecodedFrame((RenderTexture)image.texture);}
                        sawPlaying |= player.isPlaying;
                        var preload=(AsyncOperation)typeof(SplashScreenController).GetField("gameSceneLoad",Private).GetValue(controller);
                        var integrated=(Scene)typeof(SplashScreenController).GetField("loadedGameScene",Private).GetValue(controller);
                        preloadReady|=integrated.IsValid()&&integrated.isLoaded;
                        if(!checkedSettings){Check(!player.isLooping && player.playbackSpeed == 1, "Video remains once at original speed");checkedSettings=true;}
                        if (player.isPrepared&&!checkedPrepared)
                        {
                            checkedPrepared=true;
                            Check(preload!=null,"Game scene loads during splash preparation");
                            Check(Time.timeScale==0,"Gameplay time remains held behind the logo");
                            var muted=(System.Collections.Generic.List<AudioSource>)typeof(SplashScreenController).GetField("mutedSources",Private).GetValue(controller);
                            if(muted.Count>0)Check(muted.TrueForAll(source=>source==null||source.mute),"Background audio is muted without pausing the video audio clock");
                            Check(player.audioOutputMode == VideoAudioOutputMode.AudioSource && player.GetTargetAudioSource(0) != null, "Video audio routed to authored 2D AudioSource");
                            Check(image.GetComponent<AspectRatioFitter>().aspectMode == AspectRatioFitter.AspectMode.FitInParent, "Logo uses full-frame aspect fit");
                        }
                    }
                    if (scenario >= 3 && !injected && (double)typeof(SplashScreenController).GetField("deadline", Private).GetValue(controller) > 0)
                    {
                        injected = true;
                        if (scenario == 3)
                        {
                            var error = typeof(SplashScreenController).GetMethod("OnError", Private);
                            error.Invoke(controller, new object[] { player, "simulated decoder failure" });
                            error.Invoke(controller, new object[] { player, "duplicate decoder failure" });
                        }
                        else
                        {
                            player.Stop();
                            typeof(SplashScreenController).GetField("prepared", Private).SetValue(controller, scenario == 5);
                            typeof(SplashScreenController).GetField("playbackStarted", Private).SetValue(controller, scenario >= 5);
                            typeof(SplashScreenController).GetField("firstFramePresented", Private).SetValue(controller, scenario == 5);
                            if(scenario==6)typeof(SplashScreenController).GetField("firstFrameDeadline", Private).SetValue(controller,Time.realtimeSinceStartupAsDouble-1);
                            typeof(SplashScreenController).GetField("deadline", Private).SetValue(controller, Time.realtimeSinceStartupAsDouble - 1);
                            Time.timeScale = 0; // Timeouts must work even when gameplay time is stopped.
                            typeof(SplashScreenController).GetMethod("Update", Private).Invoke(controller, null);
                        }
                    }
                    return;
                }
                if (SceneManager.GetActiveScene().name != "FloodFill3DDemo") return;
                Time.timeScale = 1;
                var tutorial = TutorialManager.Instance;
                if (tutorial == null || !tutorial.Active || !tutorial.game.CanInteract || Time.time < tutorial.game.BoardManager.VisualsSettledAt || !tutorial.ui.PowerUpGameplayVisible) return;
                if (gameFrame < 0) { gameFrame = Time.frameCount; return; }
                if (Time.frameCount <= gameFrame + 1) return;
                Check(transitions.Count == scenario + 1, "Exactly one transition per splash instance, including duplicate error callbacks");
                Check(transitions[scenario].Contains(Reasons[scenario]), "Expected transition reason: " + Reasons[scenario]);
                Check(tutorial.State.level == 1 && tutorial.State.step == "objective" && !TutorialStartup.Profile.completed, "Existing first-time onboarding starts/resumes after splash");
                Check(tutorial.presenter.panel.activeInHierarchy, "Onboarding guidance is visible after splash");
                Check(tutorial.game.NumberedLevel == 1 && tutorial.game.MoveCount == 0, "Splash preserves restored level and moves");
                foreach (var texture in Resources.FindObjectsOfTypeAll<RenderTexture>())
                    Check(texture.name != "UPL Gamz Logo Playback", "Runtime video texture released after scene transition");
                if (scenario == 0)
                {
                    Check(sawFrame && sawPlaying, "Actual imported MP4 prepared, played, displayed frames and reached its natural end");
                    Check(preloadReady,"Game scene finished preloading before the logo ended");
                    Check(sawDecodedPixels&&maximumVideoFrame>30,"Actual MP4 renders visible logo pixels and advances through multiple frames before transition");
                    Check(sawFade,"Game reveal renders intermediate alpha values after video completion");
                    Check(gameActivatedAt-videoEndRequestedAt>=.2&&gameActivatedAt-videoEndRequestedAt<.6,"Only the configured short fade follows the natural video end");
                    Debug.Log("Splash video-end to splash removal: "+(gameActivatedAt-videoEndRequestedAt).ToString("F3")+" seconds.");
                }
                scenario++; injected = false; gameFrame = -1;
                if (scenario == Reasons.Length) { Finish(); return; }
                // Case 1 intentionally keeps the per-launch flag. Other cases simulate a fresh launch.
                if (scenario > 1) typeof(SplashScreenController).GetMethod("ResetLaunchState", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
                SceneManager.LoadScene("SplashScreen");
            }
            catch (Exception error)
            {
                Debug.LogException(error); File.WriteAllText("/tmp/FloodSplashVerification.txt", "FAIL: " + error);
                Unbind(); EditorApplication.Exit(1);
            }
        }
        private static bool CaptureDecodedFrame(RenderTexture target)
        {
            var previous=RenderTexture.active;
            var snapshot=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
            try
            {
                RenderTexture.active=target;snapshot.ReadPixels(new Rect(0,0,target.width,target.height),0,0);snapshot.Apply();
                var pixels=snapshot.GetRawTextureData<byte>();bool visible=false;
                for(int i=0;i<pixels.Length;i+=97)if(pixels[i]>20){visible=true;break;}
                if(visible)File.WriteAllBytes("/tmp/UPLGamzSplashDecodedFrame.png",snapshot.EncodeToPNG());
                return visible;
            }
            finally{RenderTexture.active=previous;UnityEngine.Object.DestroyImmediate(snapshot);}
        }
        private static void VerifyAspectFit()
        {
            var parent = new GameObject("Splash aspect fit verification", typeof(RectTransform));
            var root = (RectTransform)parent.transform;
            var child = new GameObject("Video", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
            child.transform.SetParent(root, false);
            var rect = (RectTransform)child.transform;
            var fit = child.GetComponent<AspectRatioFitter>(); fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent; fit.aspectRatio = 16f / 9;
            try
            {
                foreach (var size in new[] { new Vector2(1080, 2400), new Vector2(1920, 1080), new Vector2(1536, 2048) })
                {
                    root.sizeDelta = size;
                    typeof(AspectRatioFitter).GetMethod("UpdateRect", Private).Invoke(fit, null);
                    Check(rect.rect.width <= size.x + .1f && rect.rect.height <= size.y + .1f, "Portrait/landscape/tablet video remains inside screen");
                    Check(Mathf.Abs(rect.rect.width / rect.rect.height - 16f / 9) < .001f, "Portrait/landscape/tablet video retains original aspect");
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(parent); }
        }
        private static void Unbind()
        { Time.timeScale = 1; Application.logMessageReceived -= Log; SceneManager.sceneLoaded -= Loaded; SceneManager.sceneUnloaded -= Unloaded; EditorApplication.update -= Tick; }
        private static void Finish()
        {
            File.WriteAllText("/tmp/FloodSplashVerification.txt", "PASS: " + checks + " checks. Native MP4 playback/audio routing, aspect fit, missing clip, decoder errors, unscaled prepare/playback timeouts, once per launch, duplicate prevention, resource cleanup and onboarding/session restoration.\n");
            Unbind(); EditorApplication.ExitPlaymode(); EditorApplication.delayCall += () => EditorApplication.Exit(0);
        }
    }
}

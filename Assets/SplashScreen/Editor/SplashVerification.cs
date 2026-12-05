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
using GameAudioSettings = FloodFill.ThreeD.Audio.AudioManager;

namespace UPLGamz.SplashScreen.Editor
{
    /// <summary>Real playback/activation checks in a disposable project and preference namespace.</summary>
    public static class SplashVerification
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly string[] Reasons={"video finished","already played this launch","missing video","video error","preparation timed out","playback timed out","first video frame timed out"};
        private static readonly List<string> transitions=new List<string>();
        private static int scenario,checks,gameFrame=-1;
        private static UnityEngine.ThreadPriority initialLoadingPriority;
        private static double deadline;
        private static bool mutedLaunch,injected,checkedPlayback,sawPixels,sawFadeOut,sawFadeIn,sceneActivatedUnderBlack;
        private static long maxFrame=-1,lastReadback=-1000;
        private static void Check(bool ok,string message){checks++;if(!ok)throw new Exception(message+" [splash case "+scenario+"]");}
        private static T Field<T>(object owner,string name)=>(T)owner.GetType().GetField(name,Private).GetValue(owner);
        public static void BeginBatch()=>Begin(false);
        public static void BeginMutedBatch()=>Begin(true);
        private static void Begin(bool muted)
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new InvalidOperationException("Disposable /tmp project required.");
            initialLoadingPriority=Application.backgroundLoadingPriority;
            mutedLaunch=muted;PlayerSettings.companyName="UPLGamzSplashAudioVerification";PlayerSettings.productName="UPLGamzSplashAudioVerification";
            PlayerPrefs.SetFloat("FloodFill3D.Audio.Master",muted?0:.4f);PlayerPrefs.SetFloat("FloodFill3D.Audio.Music",.25f);
            PlayerPrefs.SetFloat("FloodFill3D.Audio.Sfx",.8f);PlayerPrefs.SetInt("FloodFill3D.Audio.MusicEnabled",muted?0:1);PlayerPrefs.SetInt("FloodFill3D.Audio.SfxEnabled",0);PlayerPrefs.Save();
            string root=Path.Combine(ProfilePaths.TestBase,"splash-gated-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);ProfilePaths.SetEditorTestRoot(root);
            PowerUpInventory.ResetCacheForVerification();LevelProgression.ClearProfileCache();SessionPersistence.ClearNumberedDefinitionCache();
            EditorSceneManager.OpenScene(SplashSceneSetup.ScenePath);SplashSceneSetup.Validate();VerifyAspectFit();
            EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
            Application.runInBackground=true;Application.logMessageReceived+=Log;SceneManager.sceneLoaded+=Loaded;
            deadline=EditorApplication.timeSinceStartup+180;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
        }
        private static void Log(string message,string stack,LogType type)
        {if(message.StartsWith("UPL Gamz splash: ",StringComparison.Ordinal))transitions.Add(message);}
        private static void Loaded(Scene scene,LoadSceneMode mode)
        {
            if(scene.name=="SplashScreen")
            {
                if(scenario==2)typeof(SplashScreenController).GetField("logoVideo",Private).SetValue(UnityEngine.Object.FindAnyObjectByType<SplashScreenController>(),null);
                return;
            }
            if(scene.name!="FloodFill3DDemo")return;
            try
            {
                var controller=UnityEngine.Object.FindAnyObjectByType<SplashScreenController>();var curtain=controller.GetComponent<SplashRevealTransition>();
                Check(controller.Phase==SplashScreenController.SplashPhase.ActivatingGame&&curtain.IsCovered,"Scene activation and Awake finish only behind an opaque black curtain");
                Check(transitions.Count==scenario+1,"Video completion/failure occurs before destination activation");
                if(scenario==0)Check(curtain.CoveredFrame>=0&&Time.frameCount>curtain.CoveredFrame,"Opaque black was presented before expensive scene activation");
                // Prove a main-thread activation stall occurs under a stationary black frame.
                System.Threading.Thread.Sleep(150);Check(curtain.IsCovered,"Simulated slow activation cannot freeze a visible logo/fade");
                sceneActivatedUnderBlack=true;
            }
            catch(Exception error){Fail(error);}
        }
        private static void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Splash verification timeout case "+scenario);
                if(!Application.isPlaying)return;
                var controller=UnityEngine.Object.FindAnyObjectByType<SplashScreenController>();
                if(controller!=null)
                {
                    var player=controller.GetComponent<VideoPlayer>();var image=Field<RawImage>(controller,"videoImage");
                    var transition=controller.GetComponent<SplashRevealTransition>();var curtain=Field<CanvasGroup>(transition,"overlay");
                    if(controller.Phase==SplashScreenController.SplashPhase.FadingToBlack)
                    {sawFadeOut|=curtain.alpha>0&&curtain.alpha<1;}
                    if(controller.Phase==SplashScreenController.SplashPhase.RevealingGame&&!sawFadeIn&&curtain.alpha>0&&curtain.alpha<1)
                    {Check(sceneActivatedUnderBlack,"Reveal starts after destination activation");sawFadeIn=true;}
                    if(scenario==0&&controller.Phase==SplashScreenController.SplashPhase.Playing)
                    {
                        maxFrame=Math.Max(maxFrame,player.frame);
                        if(player.isPlaying&&!checkedPlayback)
                        {
                            checkedPlayback=true;var preload=Field<AsyncOperation>(controller,"gameSceneLoad");
                            Check(preload!=null&&!preload.allowSceneActivation,"Game preloads with activation held while video plays");
                            Check(!SceneManager.GetSceneByName("FloodFill3DDemo").isLoaded&&UnityEngine.Object.FindAnyObjectByType<GameManager>()==null,"Video starts without waiting for game initialization");
                            Check(GameAudioSettings.Instance==null,"Saved logo volume does not require the game's AudioManager instance");
                            Check(Time.timeScale==1,"Video playback does not pause global gameplay time");
                            Check(curtain.alpha==0&&!player.isLooping&&player.playbackSpeed==1,"Video is unobscured and plays once at original speed");VerifySavedAudio(controller);
                        }
                        long interval=Math.Max(1,(long)player.frameCount/6);
                        if(!sawPixels&&image.enabled&&player.frame>(long)player.frameCount/3&&player.frame-lastReadback>=interval)
                        {lastReadback=player.frame;sawPixels=CaptureDecodedFrame((RenderTexture)image.texture);}
                    }
                    if(scenario>=3&&!injected&&Field<double>(controller,"deadline")>0)
                    {
                        injected=true;
                        if(scenario==3)
                        {
                            var error=typeof(SplashScreenController).GetMethod("OnError",Private);
                            error.Invoke(controller,new object[]{player,"simulated decoder failure"});error.Invoke(controller,new object[]{player,"duplicate error"});
                        }
                        else
                        {
                            player.Stop();typeof(SplashScreenController).GetField("playbackStarted",Private).SetValue(controller,scenario>=5);
                            typeof(SplashScreenController).GetField("firstFramePresented",Private).SetValue(controller,scenario==5);
                            if(scenario==6)typeof(SplashScreenController).GetField("firstFrameDeadline",Private).SetValue(controller,Time.realtimeSinceStartupAsDouble-1);
                            typeof(SplashScreenController).GetField("deadline",Private).SetValue(controller,Time.realtimeSinceStartupAsDouble-1);
                            typeof(SplashScreenController).GetMethod("Update",Private).Invoke(controller,null);
                        }
                    }
                    return;
                }
                if(SceneManager.GetActiveScene().name!="FloodFill3DDemo")return;
                var tutorial=TutorialManager.Instance;
                if(tutorial==null||!tutorial.Active||!tutorial.game.CanInteract||Time.time<tutorial.game.BoardManager.VisualsSettledAt||!tutorial.ui.PowerUpGameplayVisible)return;
                if(gameFrame<0){gameFrame=Time.frameCount;return;}if(Time.frameCount<=gameFrame+1)return;
                Check(transitions.Count==scenario+1&&transitions[scenario].Contains(Reasons[scenario]),"Exactly one expected completion/fallback transition");
                Check(sceneActivatedUnderBlack&&sawFadeIn,"Game activates covered, then fades in");
                Check(Time.timeScale==1&&Application.backgroundLoadingPriority==initialLoadingPriority,"Temporary activation hold and loading priority restored");
                Check(tutorial.State.level==1&&tutorial.State.step=="objective"&&!TutorialStartup.Profile.completed&&tutorial.presenter.panel.activeInHierarchy,"Existing onboarding starts/resumes with visible guidance");
                Check(tutorial.game.MoveCount==0,"Startup and transition preserve saved moves");
                foreach(var texture in Resources.FindObjectsOfTypeAll<RenderTexture>())Check(texture.name!="UPL Gamz Logo Playback","Runtime video texture released");
                if(scenario==0)Check(checkedPlayback&&sawPixels&&maxFrame>30&&sawFadeOut,"Actual logo frames advance and end before a smooth fade to black");
                scenario++;injected=false;gameFrame=-1;sawFadeOut=false;sawFadeIn=false;sceneActivatedUnderBlack=false;
                if(scenario==Reasons.Length){Finish();return;}
                if(scenario>1)typeof(SplashScreenController).GetMethod("ResetLaunchState",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,null);
                SceneManager.LoadScene("SplashScreen");
            }
            catch(Exception error){Fail(error);}
        }
        private static void VerifySavedAudio(SplashScreenController controller)
        {
            var source=controller.GetComponent<AudioSource>();GameAudioSettings.ReadMusicPreferences(out float master,out float music,out bool enabled);
            Check(Mathf.Approximately(master,mutedLaunch?0:.4f)&&Mathf.Approximately(music,.25f),"Saved music preferences readable before scene activation");
            Check(source.outputAudioMixerGroup==null&&Mathf.Approximately(source.volume,mutedLaunch?0:.1f)&&source.mute==mutedLaunch,"Saved Master × Music gain and mute applied before first audio");
            Check(GameAudioSettings.Instance==null,"Preference reading does not instantiate game services");
        }
        private static bool CaptureDecodedFrame(RenderTexture target)
        {
            var previous=RenderTexture.active;var snapshot=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
            try
            {
                RenderTexture.active=target;snapshot.ReadPixels(new Rect(0,0,target.width,target.height),0,0);snapshot.Apply();var pixels=snapshot.GetRawTextureData<byte>();bool visible=false;
                for(int i=0;i<pixels.Length;i+=97)if(pixels[i]>20){visible=true;break;}
                if(visible)File.WriteAllBytes("/tmp/UPLGamzSplashDecodedFrame.png",snapshot.EncodeToPNG());return visible;
            }
            finally{RenderTexture.active=previous;UnityEngine.Object.DestroyImmediate(snapshot);}
        }
        private static void VerifyAspectFit()
        {
            var parent=new GameObject("Aspect fit verification",typeof(RectTransform));var root=(RectTransform)parent.transform;
            var child=new GameObject("Video",typeof(RectTransform),typeof(RawImage),typeof(AspectRatioFitter));child.transform.SetParent(root,false);
            var rect=(RectTransform)child.transform;var fit=child.GetComponent<AspectRatioFitter>();fit.aspectMode=AspectRatioFitter.AspectMode.FitInParent;fit.aspectRatio=16f/9;
            try{foreach(var size in new[]{new Vector2(1080,2400),new Vector2(1920,1080),new Vector2(1536,2048)})
            {root.sizeDelta=size;typeof(AspectRatioFitter).GetMethod("UpdateRect",Private).Invoke(fit,null);Check(rect.rect.width<=size.x+.1f&&rect.rect.height<=size.y+.1f&&Mathf.Abs(rect.rect.width/rect.rect.height-16f/9)<.001f,"Portrait/landscape/tablet aspect fit");}}
            finally{UnityEngine.Object.DestroyImmediate(parent);}
        }
        public static void CompileMobileBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new InvalidOperationException("Disposable /tmp project required.");
            File.WriteAllText("/tmp/FloodSplashMobileCompilation.txt","");
            foreach(var target in new[]{BuildTarget.Android,BuildTarget.iOS})
            {
                string output="/tmp/UPLGamzSplashPlayerScripts/"+target;Directory.CreateDirectory(output);
                var options=new UnityEditor.Build.Player.ScriptCompilationSettings{group=BuildPipeline.GetBuildTargetGroup(target),target=target,options=UnityEditor.Build.Player.ScriptCompilationOptions.None};
                var result=UnityEditor.Build.Player.PlayerBuildInterface.CompilePlayerScripts(options,output);
                if(result.assemblies==null||result.assemblies.Count==0)throw new Exception(target+" player scripts did not compile.");
                File.AppendAllText("/tmp/FloodSplashMobileCompilation.txt","PASS: "+target+" production scripts compiled ("+result.assemblies.Count+" assemblies).\n");
            }
        }
        private static void Unbind(){Application.logMessageReceived-=Log;SceneManager.sceneLoaded-=Loaded;EditorApplication.update-=Tick;}
        private static void Finish()
        {
            File.WriteAllText("/tmp/FloodSplashVerification.txt","PASS: "+checks+" checks. Independent native video and saved audio, gated preload, opaque rendered curtain before activation, simulated main-thread activation stall, fade-in after readiness, video fallback paths, aspect fit, cleanup and unchanged onboarding.\n");
            Unbind();EditorApplication.ExitPlaymode();EditorApplication.delayCall+=()=>EditorApplication.Exit(0);
        }
        private static void Fail(Exception error){Debug.LogException(error);File.WriteAllText("/tmp/FloodSplashVerification.txt","FAIL: "+error);Unbind();EditorApplication.Exit(1);}
    }
}

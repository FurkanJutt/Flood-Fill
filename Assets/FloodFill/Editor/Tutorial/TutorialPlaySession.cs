using System;
using System.IO;
using FloodFill.ThreeD;
using FloodFill.ThreeD.PowerUps;
using FloodFill.ThreeD.Tutorial;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace FloodFill.EditorTools
{
    /// <summary>A complete onboarding run in a disposable profile, independent of the real install.</summary>
    [InitializeOnLoad]
    public static class TutorialPlaySession
    {
        const string Active="FloodFill.TutorialPlay.Active",Pending="FloodFill.TutorialPlay.Pending",Previous="FloodFill.TutorialPlay.Previous",Root="FloodFill.TutorialPlay.Root";
        const string AddedScene="FloodFill.TutorialPlay.AddedScene";
        static TutorialPlaySession(){EditorApplication.playModeStateChanged+=OnPlayMode;}
        [MenuItem("Tools/Flood Fill/Tutorial/Play Tutorial",false,0)]
        public static void Play()
        {
            if(SessionState.GetBool(Pending,false))return;
            SessionState.SetBool(Pending,true);
            if(EditorApplication.isPlayingOrWillChangePlaymode)EditorApplication.ExitPlaymode();else Begin();
        }
        [MenuItem("Tools/Flood Fill/Tutorial/Play Tutorial",true)]
        static bool CanPlay()=>!EditorApplication.isCompiling&&!SessionState.GetBool(Pending,false);
        static void Begin()
        {
            try
            {
                SessionState.SetString(Previous,ProfilePaths.EditorTestRoot);
                string root=Path.Combine(ProfilePaths.TestBase,"tutorial-play-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);SessionState.SetString(Root,root);
                ProfilePaths.SetEditorTestRoot(root);PowerUpInventory.ResetCacheForVerification();LevelProgression.ClearProfileCache();SessionPersistence.ClearNumberedDefinitionCache();
                TutorialStartup.RequestFreshOnboarding();
                if(UnityEngine.Object.FindAnyObjectByType<GameManager>()==null)
                {EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity",OpenSceneMode.Additive);SessionState.SetBool(AddedScene,true);}
                SessionState.SetBool(Active,true);SessionState.SetBool(Pending,false);EditorApplication.EnterPlaymode();
            }
            catch(Exception e){SessionState.SetBool(Pending,false);Restore();Debug.LogException(e);}
        }
        static void OnPlayMode(PlayModeStateChange state)
        {
            if(state!=PlayModeStateChange.EnteredEditMode)return;
            if(SessionState.GetBool(Active,false))Restore();
            if(SessionState.GetBool(Pending,false))EditorApplication.delayCall+=Begin;
        }
        static void Restore()
        {
            string root=SessionState.GetString(Root,"");
            if(ProfilePaths.IsIsolatedRoot(root))
            {
                // Remove only preferences owned by this disposable profile.
                if(ProfilePaths.EditorTestRoot==root){PlayerPrefs.DeleteKey(ProfilePaths.Key("FloodFill3D.LevelCatalog.v1"));PlayerPrefs.DeleteKey(ProfilePaths.Key(TutorialStartup.FreshResetKey));}
            }
            ProfilePaths.SetEditorTestRoot(SessionState.GetString(Previous,""));PowerUpInventory.ResetCacheForVerification();LevelProgression.ClearProfileCache();SessionPersistence.ClearNumberedDefinitionCache();
            SessionState.SetBool(Active,false);
            if(SessionState.GetBool(AddedScene,false))
            {var scene=UnityEngine.SceneManagement.SceneManager.GetSceneByPath("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");if(scene.IsValid()&&scene.isLoaded)EditorSceneManager.CloseScene(scene,true);SessionState.SetBool(AddedScene,false);}
            if(ProfilePaths.IsIsolatedRoot(root)&&Directory.Exists(root))Directory.Delete(root,true);
        }
    }
}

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
        const string AddedScene="FloodFill.TutorialPlay.AddedScene"; // Clean up runs started by the older additive implementation.
        const string PreviousStartScene="FloodFill.TutorialPlay.PreviousStartScene",OwnsStartScene="FloodFill.TutorialPlay.OwnsStartScene";
        const string DemoPath="Assets/FloodFill/Scenes/FloodFill3DDemo.unity";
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
                var demo=AssetDatabase.LoadAssetAtPath<SceneAsset>(DemoPath);
                if(demo==null)throw new InvalidOperationException("The tutorial game scene is missing: "+DemoPath);
                SessionState.SetString(PreviousStartScene,AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
                SessionState.SetBool(OwnsStartScene,true);
                // Enter one main scene, regardless of open scenes or the user's splash start override.
                // Unity restores the untouched Editor scene setup when Play Mode stops.
                EditorSceneManager.playModeStartScene=demo;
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
            if(SessionState.GetBool(OwnsStartScene,false))
            {
                string path=SessionState.GetString(PreviousStartScene,"");
                EditorSceneManager.playModeStartScene=string.IsNullOrEmpty(path)?null:AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
                SessionState.SetBool(OwnsStartScene,false);
            }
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

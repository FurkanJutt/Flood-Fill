using System;
using System.IO;
using System.Linq;
using FloodFill.ThreeD;
using FloodFill.ThreeD.Advertisements;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace FloodFill.EditorTools
{
    public static class AdvertisementBuildVerification
    {
        static void Isolated(){if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Disposable batch project required.");}
        public static void ReferencesBatch()
        {
            Isolated();var scene=EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");
            var service=UnityEngine.Object.FindObjectsByType<AdvertisementService>(FindObjectsInactive.Include,FindObjectsSortMode.None);
            if(service.Length!=1)throw new Exception("One authored advertisement service is required.");
            var ui=UnityEngine.Object.FindAnyObjectByType<MobileUI>();var serialized=new SerializedObject(ui);
            foreach(string field in new[]{"privacyOptionsButton","mainMenuSolverAd","solverAdvertisementText","advertisementDeveloperPanel","advertisementDiagnostics"})
                if(serialized.FindProperty(field).objectReferenceValue==null)throw new Exception("Unassigned advertisement UI reference: "+field);
            if(ui.GetComponent<CanvasGroup>()==null)throw new Exception("Authored CanvasGroup is missing.");
            int missing=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).Sum(t=>GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject));
            if(missing!=0)throw new Exception("Missing scripts: "+missing);
            var config=AdvertisementConfiguration.Asset;if(config==null||config.mode!=AdvertisementMode.TestAds||config.productionReady||config.Validate().Count>0)throw new Exception("Safe test advertisement configuration is required.");
            var enabled=EditorBuildSettings.scenes.Where(s=>s.enabled).ToArray();
            if(enabled.Length<2||!enabled[0].path.EndsWith("SplashScreen.unity")||!enabled[1].path.EndsWith("FloodFill3DDemo.unity"))throw new Exception("Startup build scene order changed.");
            File.WriteAllText("/tmp/FloodAdvertisementReferences.txt","PASS: one authored service, all five UI references, Canvas input lock, zero missing scripts, Test Ads with production disabled, and unchanged SplashScreen/main-scene order.");EditorApplication.Exit(0);
        }
        public static void EditorMockPlayerCompilationBatch()
        {
            Isolated();File.WriteAllText("/tmp/FloodEditorAdsPlayerCompilation.txt","");
            foreach(var target in new[]{BuildTarget.Android,BuildTarget.iOS})
            {
                string output="/tmp/FloodEditorAdsPlayerScripts/"+target;Directory.CreateDirectory(output);
                var result=UnityEditor.Build.Player.PlayerBuildInterface.CompilePlayerScripts(
                    new UnityEditor.Build.Player.ScriptCompilationSettings{target=target,group=BuildPipeline.GetBuildTargetGroup(target),options=UnityEditor.Build.Player.ScriptCompilationOptions.None},output);
                if(result.assemblies==null||result.assemblies.Count==0)throw new Exception(target+" player compilation failed.");
                File.AppendAllText("/tmp/FloodEditorAdsPlayerCompilation.txt","PASS: "+target+" non-development player scripts compiled: "+result.assemblies.Count+" assemblies. No UNITY_EDITOR; compilation only, not a device test.\n");
            }
        }
        public static void DebugSignedAndroidBatch()
        {
            Isolated();bool custom=PlayerSettings.Android.useCustomKeystore;
            try{PlayerSettings.Android.useCustomKeystore=false;EditorUserBuildSettings.buildAppBundle=false;EditorUserBuildSettings.exportAsGoogleAndroidProject=false;AndroidBatch();}
            finally{PlayerSettings.Android.useCustomKeystore=custom;}
        }
        public static void AndroidBatch()
        {
            Isolated();
            if(AdvertisementConfiguration.Asset.mode!=AdvertisementMode.TestAds||AdvertisementConfiguration.Asset.productionReady)throw new Exception("Only safe test-ad builds may be created by this verifier.");
            // The build is deliberately ordinary/non-development. Never change scripting backend,
            // graphics APIs, Gradle templates, SDK variant, signing or SDK dependency versions here.
            EditorUserBuildSettings.development=false;
            string output=File.ReadAllText("/tmp/FloodAdvertisementBuildOutput.txt").Trim();Directory.CreateDirectory(Path.GetDirectoryName(output));
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray(),locationPathName=output,target=BuildTarget.Android,options=BuildOptions.None});
            File.WriteAllText("/tmp/FloodAdvertisementAndroidBuild.txt",report.summary.result+": "+report.summary.totalErrors+" errors, "+report.summary.totalWarnings+" warnings. Development Build disabled. Output: "+output);
            if(report.summary.result!=BuildResult.Succeeded)throw new Exception("Android build failed; see Unity build report/log.");EditorApplication.Exit(0);
        }
    }
}

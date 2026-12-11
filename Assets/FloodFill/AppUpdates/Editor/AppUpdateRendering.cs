using System;
using System.Linq;
using System.IO;
using FloodFill.ThreeD;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.AppUpdates.Editor
{
    public static class AppUpdateRendering
    {
        public static void RenderBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Isolated project required.");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var target=new RenderTexture(1080,2400,24);var camera=new GameObject("Preview Camera").AddComponent<Camera>();camera.transform.position=new Vector3(0,0,-10);camera.orthographic=true;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.001f,.003f,.012f);camera.targetTexture=target;
            var canvas=new GameObject("Preview Canvas",typeof(Canvas),typeof(CanvasScaler)).GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
            foreach(string name in new[]{"Available","Ready","Settings"})
            {
                var path=name=="Settings"?"Assets/FloodFill/Prefabs/UI/Settings.prefab":"Assets/FloodFill/AppUpdates/Prefabs/ApplicationUpdates.prefab";
                var root=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path),canvas.transform);root.SetActive(true);
                if(name=="Settings")root.GetComponent<SettingsPanel>().PreviewPage(SettingsPanel.Page.General);
                else if(name=="Available")root.GetComponent<AppUpdateUI>().PreviewAvailable();else root.GetComponent<AppUpdateUI>().PreviewReady();
                Canvas.ForceUpdateCanvases();foreach(var fit in root.GetComponentsInChildren<UIFit>(true))fit.SendMessage("LateUpdate");Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=target;
                var shot=new Texture2D(target.width,target.height,TextureFormat.RGBA32,false);shot.ReadPixels(new Rect(0,0,target.width,target.height),0,0);shot.Apply();File.WriteAllBytes("/tmp/AppUpdate-"+name+".png",shot.EncodeToPNG());UnityEngine.Object.DestroyImmediate(shot);UnityEngine.Object.DestroyImmediate(root);RenderTexture.active=null;
            }
            camera.targetTexture=null;UnityEngine.Object.DestroyImmediate(target);EditorApplication.Exit(0);
        }
    }
}

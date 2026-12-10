using System;
using System.IO;
using FloodFill.CloudSave;
using FloodFill.ThreeD;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.EditorTools
{
    // Offscreen editor screenshots only; creates no game artwork or imported UI assets.
    public static class CloudSavePreviewRendering
    {
        public static void RenderBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new InvalidOperationException("Disposable rendering project required.");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var target=new RenderTexture(1062,2100,24);var camera=new GameObject("Preview Camera").AddComponent<Camera>();camera.transform.position=new Vector3(0,0,-10);camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.001f,.003f,.012f);camera.orthographic=true;camera.targetTexture=target;
            var canvas=new GameObject("Preview Canvas",typeof(Canvas),typeof(CanvasScaler)).GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
            var root=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/FloodFill/CloudSave/Prefabs/CloudSaveUI.prefab"),canvas.transform);
            foreach(CloudPreview mode in Enum.GetValues(typeof(CloudPreview)))
            {
                root.GetComponent<CloudSaveUI>().Preview(mode);Canvas.ForceUpdateCanvases();foreach(var fit in root.GetComponentsInChildren<UIFit>(true))fit.SendMessage("LateUpdate");Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=target;
                var screenshot=new Texture2D(target.width,target.height,TextureFormat.RGBA32,false);screenshot.ReadPixels(new Rect(0,0,target.width,target.height),0,0);screenshot.Apply();File.WriteAllBytes("/tmp/CloudSavePreview-"+mode+".png",screenshot.EncodeToPNG());UnityEngine.Object.DestroyImmediate(screenshot);RenderTexture.active=null;
            }
            camera.targetTexture=null;UnityEngine.Object.DestroyImmediate(target);EditorApplication.Exit(0);
        }
    }
}

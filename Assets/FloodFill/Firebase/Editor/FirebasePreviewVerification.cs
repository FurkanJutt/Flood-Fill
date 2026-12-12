using System;
using System.IO;
using FloodFill.ThreeD;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.RemoteServices.Editor
{
    public static class FirebasePreviewVerification
    {
        public static void RenderBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new InvalidOperationException("Disposable project required.");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var go=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/FloodFill/Prefabs/UI/FloodFillCanvas.prefab"));
            var canvas=go.GetComponent<Canvas>();var ui=go.GetComponent<MobileUI>();var camera=new GameObject("Preview Camera",typeof(Camera)).GetComponent<Camera>();camera.transform.position=new Vector3(0,0,-10);camera.orthographic=true;camera.backgroundColor=new Color(.005f,.01f,.025f);camera.clearFlags=CameraClearFlags.SolidColor;
            var output=new RenderTexture(432,900,24);camera.targetTexture=output;canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
            var view=go.GetComponentInChildren<RewardInboxUI>(true);view.PreviewInbox();Capture("/tmp/FloodFirebaseInbox.png",go,camera,output);
            view.PreviewClaim();Capture("/tmp/FloodFirebaseClaim.png",go,camera,output);
            view.PreviewResult();Capture("/tmp/FloodFirebaseResult.png",go,camera,output);
            UnityEngine.Object.DestroyImmediate(go);camera.targetTexture=null;output.Release();UnityEngine.Object.DestroyImmediate(output);UnityEngine.Object.DestroyImmediate(camera.gameObject);EditorApplication.Exit(0);
        }
        static void Capture(string path,GameObject root,Camera camera,RenderTexture target)
        {
            Canvas.ForceUpdateCanvases();foreach(var fit in root.GetComponentsInChildren<UIFit>(true))fit.SendMessage("LateUpdate");
            foreach(var text in root.GetComponentsInChildren<TMP_Text>(true))text.ForceMeshUpdate(true,true);Canvas.ForceUpdateCanvases();camera.Render();
            var before=RenderTexture.active;RenderTexture.active=target;var image=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,target.width,target.height),0,0);image.Apply();File.WriteAllBytes(path,image.EncodeToPNG());RenderTexture.active=before;UnityEngine.Object.DestroyImmediate(image);
        }
    }
}

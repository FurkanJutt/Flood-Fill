using System;
using System.Linq;
using FloodFill.ThreeD;
using FloodFill.CloudSave;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
namespace FloodFill.Account.Editor
{
    public static class AccountSettingsSetup
    {
        const string UI="Assets/FloodFill/Prefabs/UI/";
        static RectTransform Place(Transform t,float y,float width,float height)
        {var r=(RectTransform)t;r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);r.anchoredPosition=new Vector2(0,y);r.sizeDelta=new Vector2(width,height);r.localScale=Vector3.one;return r;}
        static TMP_Text Text(TMP_Text source,Transform parent,string name,string value,float y,float width,float height)
        {
            var text=UnityEngine.Object.Instantiate(source,parent,false);text.name=name;text.text=value;text.fontSize=28;text.enableAutoSizing=false;text.richText=false;text.raycastTarget=false;text.alignment=TextAlignmentOptions.Center;Place(text.transform,y,width,height);return text;
        }
        static Button Button(Button source,Transform parent,string name,string value,float y,UnityAction action)
        {
            var button=UnityEngine.Object.Instantiate(source,parent,false);button.name=name;foreach(var binding in button.GetComponentsInChildren<UIActionBinding>(true))UnityEngine.Object.DestroyImmediate(binding);
            button.onClick=new Button.ButtonClickedEvent();UnityEventTools.AddPersistentListener(button.onClick,action);Place(button.transform,y,715,88);
            var label=button.GetComponentInChildren<TMP_Text>(true);label.text=value;label.fontSize=28;Place(label.transform,0,680,70);return button;
        }
        public static void RenderBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new InvalidOperationException();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var target=new RenderTexture(1080,2400,24);var camera=new GameObject("Preview Camera").AddComponent<Camera>();camera.transform.position=new Vector3(0,0,-10);camera.orthographic=true;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.001f,.003f,.012f);camera.targetTexture=target;
            var canvas=new GameObject("Preview Canvas",typeof(Canvas),typeof(CanvasScaler)).GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
            var root=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(UI+"Settings.prefab"),canvas.transform);root.SetActive(true);var view=root.GetComponent<SettingsPanel>();view.PreviewPage(SettingsPanel.Page.Account);view.heading.text="ACCOUNT";view.description.text=SettingsPanel.PageDescription(SettingsPanel.Page.Account);
            Canvas.ForceUpdateCanvases();foreach(var fit in root.GetComponentsInChildren<UIFit>(true))fit.SendMessage("LateUpdate");Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=target;
            var image=new Texture2D(target.width,target.height,TextureFormat.RGBA32,false);image.ReadPixels(new Rect(0,0,target.width,target.height),0,0);image.Apply();System.IO.File.WriteAllBytes("/tmp/AccountSettings.png",image.EncodeToPNG());UnityEngine.Object.DestroyImmediate(image);RenderTexture.active=null;camera.targetTexture=null;UnityEngine.Object.DestroyImmediate(target);EditorApplication.Exit(0);
        }
        public static void InstallBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new InvalidOperationException("Isolated authoring project required.");
            var root=PrefabUtility.LoadPrefabContents(UI+"Settings.prefab");
            try
            {
                var view=root.GetComponent<SettingsPanel>();
                var account=view.generalPage.Cast<Transform>().First(t=>t.name=="Account").GetComponent<Button>();
                var binding=account.GetComponent<UIActionBinding>();binding.action=UIAction.AccountSettings;binding.audioLabel="Account";
                view.generalRows=view.generalRows.Concat(new[]{(RectTransform)account.transform}).Distinct().OrderByDescending(t=>t.anchoredPosition.y).ToArray();
                if(view.accountPage!=null)UnityEngine.Object.DestroyImmediate(view.accountPage.gameObject);
                var page=new GameObject("AccountSettingsPage",typeof(RectTransform),typeof(CanvasGroup));page.layer=5;page.transform.SetParent(view.generalPage.parent,false);
                view.accountPage=(RectTransform)page.transform;view.accountPage.anchorMin=Vector2.zero;view.accountPage.anchorMax=Vector2.one;view.accountPage.sizeDelta=Vector2.zero;
                var model=page.AddComponent<AccountSettingsPage>();var cloud=view.cloudPage.GetComponent<CloudSettingsPage>();
                model.information=Text(cloud.status,page.transform,"AccountInformation","GOOGLE PLAY GAMES\nNot connected · local profile",350,715,235);
                var usernameRow=new GameObject("Username",typeof(RectTransform));usernameRow.layer=5;usernameRow.transform.SetParent(page.transform,false);Place(usernameRow.transform,65,715,190);
                Text(cloud.status,usernameRow.transform,"UsernameLabel","FLOOD FILL USERNAME",65,715,50);
                var frame=UnityEngine.Object.Instantiate(cloud.retry.gameObject,usernameRow.transform,false);frame.name="UsernameInput";
                foreach(var existing in frame.GetComponents<UIActionBinding>())UnityEngine.Object.DestroyImmediate(existing);
                UnityEngine.Object.DestroyImmediate(frame.GetComponent<Button>());foreach(Transform child in frame.transform.Cast<Transform>().ToArray())UnityEngine.Object.DestroyImmediate(child.gameObject);
                Place(frame.transform,-15,715,88);
                var viewport=new GameObject("TextViewport",typeof(RectTransform),typeof(RectMask2D));viewport.layer=5;viewport.transform.SetParent(frame.transform,false);var rect=(RectTransform)viewport.transform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=new Vector2(24,8);rect.offsetMax=new Vector2(-24,-8);
                var value=Text(cloud.status,viewport.transform,"Text","",0,660,72);value.alignment=TextAlignmentOptions.MidlineLeft;
                var placeholder=Text(cloud.status,viewport.transform,"Placeholder","Enter a username",0,660,72);placeholder.alignment=TextAlignmentOptions.MidlineLeft;placeholder.color=new Color(.67f,.77f,.9f,.7f);
                Text(cloud.status,usernameRow.transform,"UsernameRules","3–24 letters, numbers, spaces, . _ or -",-80,715,35).fontSize=20;
                model.username=frame.AddComponent<TMP_InputField>();model.username.textViewport=rect;model.username.textComponent=value;model.username.placeholder=placeholder;model.username.targetGraphic=frame.GetComponent<Image>();model.username.fontAsset=value.font;model.username.pointSize=28;model.username.lineType=TMP_InputField.LineType.SingleLine;model.username.characterLimit=32;model.username.richText=false;model.username.keyboardType=TouchScreenKeyboardType.Default;model.username.shouldHideMobileInput=false;
                UnityEventTools.AddPersistentListener(model.username.onValueChanged,model.Changed);
                model.save=Button(cloud.sync,page.transform,"SaveUsername","SAVE USERNAME",-100,model.SaveUsername);
                model.feedback=Text(cloud.status,page.transform,"AccountFeedback","Choose a username. It is saved with your Flood Fill profile.\n3–24 letters, numbers, spaces, . _ or -",-250,715,160);model.feedback.fontSize=25;
                model.signIn=Button(cloud.retry,page.transform,"AccountSignIn","SIGN IN TO GOOGLE PLAY",-420,model.SignIn);
                view.accountRows=new[]{model.information.rectTransform,(RectTransform)usernameRow.transform,(RectTransform)model.save.transform,model.feedback.rectTransform,(RectTransform)model.signIn.transform};
                page.SetActive(false);root.GetComponent<PromptMotion>().componentGroups=view.generalRows.Select(t=>new PromptMotion.ComponentGroup{label=t.name,elements=new[]{(Transform)t}}).ToArray();
                PrefabUtility.SaveAsPrefabAsset(root,UI+"Settings.prefab");
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
            var canvas=PrefabUtility.LoadPrefabContents(UI+"FloodFillCanvas.prefab");
            try
            {
                var view=canvas.GetComponentInChildren<SettingsPanel>(true);
                view.GetComponent<PromptMotion>().componentGroups=view.generalRows.Select(t=>new PromptMotion.ComponentGroup{label=t.name,elements=new[]{(Transform)t}}).ToArray();
                PrefabUtility.SaveAsPrefabAsset(canvas,UI+"FloodFillCanvas.prefab");
            }
            finally{PrefabUtility.UnloadPrefabContents(canvas);}
            AssetDatabase.SaveAssets();EditorApplication.Exit(0);
        }
    }
}

using System;
using System.Linq;
using FloodFill.ThreeD;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
namespace FloodFill.AppUpdates.Editor
{
    public static class AppUpdateSetup
    {
        const string Root="Assets/FloodFill/AppUpdates/";
        const string UI="Assets/FloodFill/Prefabs/UI/";
        static Button primary,secondary;static TMP_Text label;
        static RectTransform Place(Transform t,float y,float w,float h)
        {var r=(RectTransform)t;r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);r.anchoredPosition=new Vector2(0,y);r.sizeDelta=new Vector2(w,h);r.localScale=Vector3.one;return r;}
        static void Strip(Transform t){foreach(var b in t.GetComponentsInChildren<UIActionBinding>(true))UnityEngine.Object.DestroyImmediate(b);}
        static TMP_Text Text(Transform parent,string name,string value,float y,float w,float h,int font=28)
        {var t=UnityEngine.Object.Instantiate(label,parent,false);t.name=name;t.text=value;t.fontSize=font;t.enableAutoSizing=false;t.alignment=TextAlignmentOptions.Center;t.raycastTarget=false;Place(t.transform,y,w,h);return t;}
        static Button Button(Transform parent,string name,string title,float y,float w,UnityAction click,bool cyan=false)
        {
            var b=UnityEngine.Object.Instantiate(cyan?primary:secondary,parent,false);b.name=name;Strip(b.transform);b.onClick=new Button.ButtonClickedEvent();
            Place(b.transform,y,w,88);var text=b.GetComponentInChildren<TMP_Text>(true);text.text=title;text.fontSize=27;text.enableAutoSizing=false;Place(text.transform,0,w-24,70);
            UnityEventTools.AddPersistentListener(b.onClick,click);return b;
        }
        static GameObject Popup(GameObject template,Transform parent,string name,string title,string message,string action,AppUpdateUI owner,out TMP_Text body)
        {
            var root=UnityEngine.Object.Instantiate(template,parent,false);root.name=name;Strip(root.transform);
            var card=root.transform.Find("Content/Card");Place(card,0,760,660);
            foreach(var b in card.GetComponentsInChildren<Button>(true))UnityEngine.Object.DestroyImmediate(b.gameObject);
            var heading=card.GetComponentsInChildren<TMP_Text>(true).First(t=>t.name=="Title");heading.text=title;Place(heading.transform,230,680,70);heading.fontSize=36;
            body=card.GetComponentsInChildren<TMP_Text>(true).First(t=>t.name=="Message");body.text=message;Place(body.transform,60,650,190);body.fontSize=29;
            var accept=Button(card,"Accept",action,-105,650,owner.Accept,true);var later=Button(card,"Later","LATER",-215,650,owner.Later);
            var motion=root.GetComponent<PromptMotion>();motion.card=(RectTransform)card;motion.componentGroups=Array.Empty<PromptMotion.ComponentGroup>();motion.buttonElements=new[]{accept.transform,later.transform};
            root.SetActive(false);return root;
        }
        public static void InstallBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new InvalidOperationException("Use the isolated authoring project.");
            var template=AssetDatabase.LoadAssetAtPath<GameObject>(UI+"HomeConfirmation.prefab");
            primary=template.GetComponentsInChildren<Button>(true).First(b=>b.name=="CONFIRMButton");secondary=template.GetComponentsInChildren<Button>(true).First(b=>b.name=="BACKButton");label=template.GetComponentsInChildren<TMP_Text>(true).First(t=>t.name=="Message");
            var config=AssetDatabase.LoadAssetAtPath<AppUpdateConfiguration>(Root+"Resources/AppUpdateConfiguration.asset");
            if(config==null){config=ScriptableObject.CreateInstance<AppUpdateConfiguration>();AssetDatabase.CreateAsset(config,Root+"Resources/AppUpdateConfiguration.asset");}
            var manager=new GameObject("GooglePlayUpdateManager");var component=manager.AddComponent<GooglePlayUpdateManager>();var so=new SerializedObject(component);so.FindProperty("configuration").objectReferenceValue=config;so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(manager,Root+"Resources/GooglePlayUpdateManager.prefab");UnityEngine.Object.DestroyImmediate(manager);
            var root=new GameObject("ApplicationUpdates",typeof(RectTransform));root.layer=5;var r=(RectTransform)root.transform;r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.sizeDelta=Vector2.zero;
            var view=root.AddComponent<AppUpdateUI>();view.availablePopup=Popup(template,root.transform,"UpdateAvailablePopup","UPDATE AVAILABLE","A new version of Flood Fill is available on Google Play.","UPDATE NOW",view,out view.availableMessage);
            view.readyPopup=Popup(template,root.transform,"UpdateReadyPopup","UPDATE READY","Your update is downloaded and ready to install. The game will restart after installation.","INSTALL & RESTART",view,out view.readyMessage);
            PrefabUtility.SaveAsPrefabAsset(root,Root+"Prefabs/ApplicationUpdates.prefab");UnityEngine.Object.DestroyImmediate(root);
            var settings=PrefabUtility.LoadPrefabContents(UI+"Settings.prefab");
            try
            {
                var settingsView=settings.GetComponent<SettingsPanel>();var old=settings.GetComponentInChildren<AppUpdateSettings>(true);if(old!=null){settingsView.generalRows=settingsView.generalRows.Where(t=>t!=old.transform).ToArray();UnityEngine.Object.DestroyImmediate(old.gameObject);}
                var section=new GameObject("ApplicationUpdatesSection",typeof(RectTransform));section.layer=5;section.transform.SetParent(settingsView.generalPage,false);var sectionRect=Place(section.transform,-215,715,210);var screen=section.AddComponent<AppUpdateSettings>();
                screen.status=Text(section.transform,"UpdateStatus","VERSION "+Application.version+"\nGoogle Play updates unavailable.",50,715,100,25);
                screen.check=Button(section.transform,"CheckForUpdates","CHECK FOR UPDATES",-60,715,screen.Check);
                var rows=settingsView.generalRows.ToList();rows.Insert(4,sectionRect);settingsView.generalRows=rows.ToArray();float[] y={400,270,150,30,-145,-320,-445};
                for(int i=0;i<rows.Count;i++)rows[i].anchoredPosition=new Vector2(0,y[i]);
                settings.GetComponent<PromptMotion>().componentGroups=rows.Select(t=>new PromptMotion.ComponentGroup{label=t.name,elements=new[]{(Transform)t}}).ToArray();
                PrefabUtility.SaveAsPrefabAsset(settings,UI+"Settings.prefab");
            }
            finally{PrefabUtility.UnloadPrefabContents(settings);}
            var canvas=PrefabUtility.LoadPrefabContents(UI+"FloodFillCanvas.prefab");
            try
            {
                var safe=canvas.transform.Find("SafeArea");foreach(var existing in canvas.GetComponentsInChildren<AppUpdateUI>(true))UnityEngine.Object.DestroyImmediate(existing.gameObject);
                var instance=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Root+"Prefabs/ApplicationUpdates.prefab"),safe);instance.name="ApplicationUpdates";
                var settingsView=canvas.GetComponentInChildren<SettingsPanel>(true);settingsView.GetComponent<PromptMotion>().componentGroups=settingsView.generalRows.Select(t=>new PromptMotion.ComponentGroup{label=t.name,elements=new[]{(Transform)t}}).ToArray();
                var content=safe.Find("DevelopmentTools").GetComponentInChildren<ScrollRect>(true).content;
                var old=content.Find("ApplicationUpdatesSection");if(old!=null)UnityEngine.Object.DestroyImmediate(old.gameObject);
                var dev=new GameObject("ApplicationUpdatesSection",typeof(RectTransform),typeof(VerticalLayoutGroup),typeof(ContentSizeFitter),typeof(LayoutElement));dev.layer=5;dev.transform.SetParent(content,false);Place(dev.transform,0,1100,1000);
                var stack=dev.GetComponent<VerticalLayoutGroup>();stack.spacing=24;stack.childControlWidth=false;stack.childControlHeight=true;stack.childForceExpandHeight=stack.childForceExpandWidth=false;stack.childAlignment=TextAnchor.UpperCenter;
                dev.GetComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;dev.GetComponent<LayoutElement>().preferredHeight=-1;
                var debug=dev.AddComponent<AppUpdateDevelopment>();debug.diagnostics=Text(dev.transform,"UpdateDiagnostics","APPLICATION UPDATES\nSDK: Google Play In-App Updates 1.8.5",0,1050,560,25);debug.diagnostics.alignment=TextAlignmentOptions.TopLeft;
                var actions=new[]{("CheckUpdates","CHECK FOR UPDATES",(UnityAction)debug.Check),("RefreshUpdates","REFRESH UPDATE DIAGNOSTICS",(UnityAction)debug.Refresh),("PreviewAvailable","PREVIEW UPDATE AVAILABLE",(UnityAction)debug.PreviewAvailable),("PreviewReady","PREVIEW UPDATE READY",(UnityAction)debug.PreviewReady),("SimulateProgress","SIMULATE DOWNLOAD PROGRESS",(UnityAction)debug.SimulateDownload),("SimulateFailure","SIMULATE UPDATE FAILURE",(UnityAction)debug.SimulateFailure)};
                foreach(var action in actions){var b=Button(dev.transform,action.Item1,action.Item2,0,1000,action.Item3);b.gameObject.AddComponent<LayoutElement>().preferredHeight=88;}
                PrefabUtility.SaveAsPrefabAsset(canvas,UI+"FloodFillCanvas.prefab");
            }
            finally{PrefabUtility.UnloadPrefabContents(canvas);}
            AssetDatabase.SaveAssets();EditorApplication.Exit(0);
        }
    }
}

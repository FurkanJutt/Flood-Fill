using System;
using System.Linq;
using FloodFill.ThreeD;
using FloodFill.CloudSave;
using UnityEngine.Events;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.EditorTools
{
    public static class SettingsPanelSetup
    {
        const string Folder="Assets/FloodFill/Prefabs/UI/";
        static void Position(RectTransform row,float y,float width=715,float height=0)
        {
            row.anchorMin=row.anchorMax=row.pivot=new Vector2(.5f,.5f);row.anchoredPosition=new Vector2(0,y);
            if(height>0)row.sizeDelta=new Vector2(width,height);
        }
        static RectTransform Navigation(RectTransform source,RectTransform parent,string name,string title,UIAction action)
        {
            var row=UnityEngine.Object.Instantiate(source,parent,false);row.name=name;
            row.GetComponentsInChildren<TMP_Text>(true).First(t=>t.text.Contains("CAMERA")).text=title;
            Bind(row.GetComponent<Button>(),action);return row;
        }
        static Button CloudButton(Button source,Transform parent,string name,float y,UnityAction action)
        {
            var button=UnityEngine.Object.Instantiate(source,parent,false);button.name=name;Strip(button.transform);
            button.onClick=new Button.ButtonClickedEvent();UnityEventTools.AddPersistentListener(button.onClick,action);
            Position((RectTransform)button.transform,y,715,88);return button;
        }
        public static void InstallSettingsPagesBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Disposable authoring project required.");
            var root=PrefabUtility.LoadPrefabContents(Folder+"Settings.prefab");
            try
            {
                var view=root.GetComponent<SettingsPanel>();var card=(RectTransform)view.generalPage.parent;
                var current=view.generalRows[0];var master=view.generalRows.First(t=>t.name=="MASTER VOLUME");
                var camera=view.generalRows.First(t=>t.GetComponent<UIActionBinding>()?.action==UIAction.CameraOptions);
                var privacy=view.generalRows.First(t=>t.GetComponent<UIActionBinding>()?.action==UIAction.PrivacyOptions);
                var dev=view.generalRows.First(t=>t.GetComponent<UIActionBinding>()?.action==UIAction.DevelopmentTools);
                var oldCloud=view.generalRows.First(t=>t.GetComponent<UIActionBinding>()?.action==UIAction.CloudSave);
                if(view.soundPage==null)view.soundPage=Page("SoundSettingsPage",card);
                if(view.cloudPage==null)view.cloudPage=Page("CloudSettingsPage",card);
                var sound=Navigation(camera,view.generalPage,"SoundSettingsButton","SOUND SETTINGS",UIAction.SoundSettings);
                var cloud=Navigation(camera,view.generalPage,"CloudSaveEntry","CLOUD SETTINGS",UIAction.CloudSave);
                UnityEngine.Object.DestroyImmediate(oldCloud.gameObject);
                view.generalRows=new[]{current,sound,camera,cloud,privacy,dev};
                for(int i=0;i<view.generalRows.Length;i++)Position(view.generalRows[i],400-i*150);
                view.soundRows=new[]{master,view.music.row,view.sound.row};
                for(int i=0;i<view.soundRows.Length;i++){var row=view.soundRows[i];row.SetParent(view.soundPage,false);Position(row,370-i*260);}
                var source=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/FloodFill/CloudSave/Prefabs/CloudSaveUI.prefab").GetComponent<CloudSaveUI>();
                var page=view.cloudPage.gameObject.AddComponent<CloudSettingsPage>();
                page.status=UnityEngine.Object.Instantiate(source.settingsStatus,view.cloudPage,false);page.status.name="CloudStatus";page.status.text="Google Play Games: Not connected\nCloud backup status appears here.\nLast sync: Not yet\nAutomatic backup: On";Position(page.status.rectTransform,210,715,430);
                page.sync=CloudButton(source.syncButton,view.cloudPage,"SyncNow",-90,page.Synchronize);
                page.retry=CloudButton(source.retryButton,view.cloudPage,"RetryAuthentication",-220,page.RetryAuthentication);
                page.review=CloudButton(source.reopenButton,view.cloudPage,"ReviewSavedProgress",-350,page.ReviewProgress);
                view.cloudRows=new[]{page.status.rectTransform,(RectTransform)page.sync.transform,(RectTransform)page.retry.transform,(RectTransform)page.review.transform};
                view.soundPage.gameObject.SetActive(false);view.cloudPage.gameObject.SetActive(false);view.cameraPage.gameObject.SetActive(false);
                root.GetComponent<PromptMotion>().componentGroups=view.generalRows.Select(row=>new PromptMotion.ComponentGroup{label=row.name,elements=new Transform[]{row}}).ToArray();
                PrefabUtility.SaveAsPrefabAsset(root,Folder+"Settings.prefab");
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
            var canvas=PrefabUtility.LoadPrefabContents(Folder+"FloodFillCanvas.prefab");
            try
            {
                var view=canvas.GetComponentInChildren<SettingsPanel>(true);
                view.GetComponent<PromptMotion>().componentGroups=view.generalRows.Select(row=>new PromptMotion.ComponentGroup{label=row.name,elements=new Transform[]{row}}).ToArray();
                // Existing audio bindings keep the same source objects after reparenting.
                var serialized=new SerializedObject(canvas.GetComponent<MobileUI>());
                Set(serialized,"masterAudioSlider",view.soundRows[0].GetComponentInChildren<Slider>(true));Set(serialized,"masterAudioValue",Percent(view.soundRows[0]));
                Set(serialized,"musicAudioSlider",view.music.sliderGroup.GetComponentInChildren<Slider>(true));Set(serialized,"sfxAudioSlider",view.sound.sliderGroup.GetComponentInChildren<Slider>(true));
                Set(serialized,"musicAudioValue",Percent(view.music.sliderGroup));Set(serialized,"sfxAudioValue",Percent(view.sound.sliderGroup));
                Set(serialized,"musicAudioToggle",view.music.toggle);Set(serialized,"sfxAudioToggle",view.sound.toggle);serialized.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(canvas,Folder+"FloodFillCanvas.prefab");
            }
            finally{PrefabUtility.UnloadPrefabContents(canvas);}
            AssetDatabase.SaveAssets();EditorApplication.Exit(0);
        }
        public static void FinishSettingsPagesBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Disposable authoring project required.");
            var path=Folder+"Settings.prefab";var root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                var view=root.GetComponent<SettingsPanel>();view.description=view.description!=null?view.description:view.generalPage.parent.GetComponentsInChildren<TMP_Text>(true).First(t=>t.text.StartsWith("Camera orbit",StringComparison.Ordinal));view.description.text=SettingsPanel.PageDescription(SettingsPanel.Page.General);view.cloudPage.GetComponent<CloudSettingsPage>().status.text="Google Play Games: Not connected\nCloud backup status appears here.\nLast sync: Not yet\nAutomatic backup: On";
                PrefabUtility.SaveAsPrefabAsset(root,path);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
            AssetDatabase.SaveAssets();EditorApplication.Exit(0);
        }
        public static void RenderSettingsPagesBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Disposable rendering project required.");
            UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene,UnityEditor.SceneManagement.NewSceneMode.Single);
            var target=new RenderTexture(1062,2100,24);var camera=new GameObject("Preview Camera").AddComponent<Camera>();camera.transform.position=new Vector3(0,0,-10);camera.orthographic=true;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.001f,.003f,.012f);camera.targetTexture=target;
            var canvas=new GameObject("Preview Canvas",typeof(Canvas),typeof(CanvasScaler)).GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
            var root=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"Settings.prefab"),canvas.transform);root.SetActive(true);var view=root.GetComponent<SettingsPanel>();
            foreach(SettingsPanel.Page page in Enum.GetValues(typeof(SettingsPanel.Page)))
            {
                if(page!=SettingsPanel.Page.General){UnityEngine.Object.DestroyImmediate(root);root=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"Settings.prefab"),canvas.transform);root.SetActive(true);view=root.GetComponent<SettingsPanel>();}
                view.PreviewPage(page);view.heading.text=page==SettingsPanel.Page.General?"SETTINGS":page.ToString().ToUpperInvariant()+" SETTINGS";if(view.description!=null)view.description.text=SettingsPanel.PageDescription(page);
                Canvas.ForceUpdateCanvases();foreach(var fit in root.GetComponentsInChildren<UIFit>(true))fit.SendMessage("LateUpdate");Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=target;
                var shot=new Texture2D(target.width,target.height,TextureFormat.RGBA32,false);shot.ReadPixels(new Rect(0,0,target.width,target.height),0,0);shot.Apply();System.IO.File.WriteAllBytes("/tmp/SettingsPage-"+page+".png",shot.EncodeToPNG());UnityEngine.Object.DestroyImmediate(shot);RenderTexture.active=null;
            }
            camera.targetTexture=null;UnityEngine.Object.DestroyImmediate(target);EditorApplication.Exit(0);
        }
        public static void InstallPanDisclosureBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Disposable authoring project required.");
            var root=PrefabUtility.LoadPrefabContents(Folder+"Settings.prefab");
            try{ConfigurePanDisclosure(root.GetComponent<SettingsPanel>());PrefabUtility.SaveAsPrefabAsset(root,Folder+"Settings.prefab");}
            finally{PrefabUtility.UnloadPrefabContents(root);}
            AssetDatabase.SaveAssets();EditorApplication.Exit(0);
        }
        static void ConfigurePanDisclosure(SettingsPanel view)
        {
            var row=view.cameraRows[3];var wrapper=(RectTransform)row.Find("PanSensitivityContent");
            if(wrapper==null)
            {
                var children=row.Cast<Transform>().ToArray();
                var obj=new GameObject("PanSensitivityContent",typeof(RectTransform),typeof(CanvasGroup));obj.layer=row.gameObject.layer;wrapper=(RectTransform)obj.transform;wrapper.SetParent(row,false);
                wrapper.anchorMin=Vector2.zero;wrapper.anchorMax=Vector2.one;wrapper.sizeDelta=Vector2.zero;wrapper.pivot=row.pivot;
                foreach(var child in children)child.SetParent(wrapper,false);
            }
            view.cameraPan=new SettingsPanel.AudioRow{row=view.cameraRows[2],sliderGroup=wrapper,toggle=view.panEnabled,collapseHeight=0};
        }
        public static void InstallBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Disposable authoring project required.");
            var root=PrefabUtility.LoadPrefabContents(Folder+"Settings.prefab");
            try
            {
                var card=(RectTransform)root.transform.Find("Content/Card");
                var view=root.GetComponent<SettingsPanel>();if(view==null)view=root.AddComponent<SettingsPanel>();
                var music=(RectTransform)card.Find("MUSIC VOLUME");var sound=(RectTransform)card.Find("SOUND EFFECTS");var master=(RectTransform)card.Find("MASTER VOLUME");
                var current=(RectTransform)card.Find("ShowCurrentBlockOption");var camera=(RectTransform)card.Find("Camera Options");var privacy=(RectTransform)card.Find("PrivacyPolicy");var dev=(RectTransform)card.Find("DEVELOPMENT TOOLS");
                view.heading=card.Find("Title").GetComponent<TMP_Text>();
                view.generalPage=Page("GeneralOptions",card);view.cameraPage=Page("CameraOptionsPage",card);
                view.generalRows=new[]{current,master,music,sound,camera,privacy,dev};
                foreach(var row in view.generalRows)row.SetParent(view.generalPage,false);
                view.music=new SettingsPanel.AudioRow{row=music,sliderGroup=(RectTransform)music.Find("Slider"),toggle=music.GetComponentInChildren<Toggle>(true),collapseHeight=93};
                view.sound=new SettingsPanel.AudioRow{row=sound,sliderGroup=(RectTransform)sound.Find("Slider"),toggle=sound.GetComponentInChildren<Toggle>(true),collapseHeight=93};
                foreach(var row in new[]{view.music,view.sound})if(row.sliderGroup.GetComponent<CanvasGroup>()==null)row.sliderGroup.gameObject.AddComponent<CanvasGroup>();
                var rotation=CloneRow(master,view.cameraPage,"RotationSensitivity",320,"ROTATION SENSITIVITY",out view.rotation,out view.rotationValue);
                var zoom=CloneRow(master,view.cameraPage,"ZoomSensitivity",160,"ZOOM SENSITIVITY",out view.zoom,out view.zoomValue);
                var panToggle=UnityEngine.Object.Instantiate(current,view.cameraPage,false);panToggle.name="CameraPan";panToggle.anchorMin=panToggle.anchorMax=new Vector2(.5f,.5f);panToggle.anchoredPosition=new Vector2(0,0);
                foreach(var t in panToggle.GetComponentsInChildren<TMP_Text>(true))t.text="CAMERA PAN";
                view.panEnabled=panToggle.GetComponentInChildren<Toggle>(true);view.panEnabled.onValueChanged=new Toggle.ToggleEvent();Strip(panToggle);
                var pan=CloneRow(master,view.cameraPage,"PanSensitivity",-145,"PAN SENSITIVITY",out view.pan,out view.panValue);
                view.cameraRows=new[]{rotation,zoom,panToggle,pan};
                ConfigurePanDisclosure(view);
                Bind(camera.GetComponent<Button>(),UIAction.CameraOptions);Bind(dev.GetComponent<Button>(),UIAction.DevelopmentTools);
                var motion=root.GetComponent<PromptMotion>();
                motion.componentGroups=view.generalRows.Select(t=>new PromptMotion.ComponentGroup{label=t.name,elements=new Transform[]{t}}).ToArray();
                motion.buttonElements=new Transform[]{card.Find("BACKButton")};motion.buttonStagger=.035f;
                view.cameraPage.gameObject.SetActive(false);
                PrefabUtility.SaveAsPrefabAsset(root,Folder+"Settings.prefab");
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
            var canvas=PrefabUtility.LoadPrefabContents(Folder+"FloodFillCanvas.prefab");
            try
            {
                var ui=canvas.GetComponent<MobileUI>();var serialized=new SerializedObject(ui);
                var view=canvas.GetComponentInChildren<SettingsPanel>(true);
                foreach(var button in view.GetComponentsInChildren<Button>(true).ToArray())
                {
                    var text=button.GetComponentInChildren<TMP_Text>(true);
                    if(text!=null&&text.text=="DEVELOPMENT TOOLS"&&button.transform!=view.generalRows[6])UnityEngine.Object.DestroyImmediate(button.gameObject);
                }
                // Remove stale overrides left by the previous flat Settings hierarchy.
                var motion=view.GetComponent<PromptMotion>();motion.buttonElements=new Transform[]{view.transform.Find("Content/Card/BACKButton")};
                motion.componentGroups=view.generalRows.Select(t=>new PromptMotion.ComponentGroup{label=t.name,elements=new Transform[]{t}}).ToArray();
                Set(serialized,"masterAudioSlider",view.generalRows[1].GetComponentInChildren<Slider>(true));Set(serialized,"musicAudioSlider",view.music.sliderGroup.GetComponentInChildren<Slider>(true));Set(serialized,"sfxAudioSlider",view.sound.sliderGroup.GetComponentInChildren<Slider>(true));
                Set(serialized,"musicAudioToggle",view.music.toggle);Set(serialized,"sfxAudioToggle",view.sound.toggle);
                Set(serialized,"masterAudioValue",Percent(view.generalRows[1]));Set(serialized,"musicAudioValue",Percent(view.music.sliderGroup));Set(serialized,"sfxAudioValue",Percent(view.sound.sliderGroup));
                serialized.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(canvas,Folder+"FloodFillCanvas.prefab");
            }
            finally{PrefabUtility.UnloadPrefabContents(canvas);}
            AssetDatabase.SaveAssets();EditorApplication.Exit(0);
        }
        static TMP_Text Percent(Transform parent)=>parent.GetComponentsInChildren<TMP_Text>(true).Single(t=>t.text.Contains("%"));
        static void Set(SerializedObject serialized,string name,UnityEngine.Object value)=>serialized.FindProperty(name).objectReferenceValue=value;
        static RectTransform Page(string name,RectTransform parent)
        {
            var obj=new GameObject(name,typeof(RectTransform),typeof(CanvasGroup),typeof(RectMask2D));obj.layer=5;var rect=(RectTransform)obj.transform;rect.SetParent(parent,false);rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.sizeDelta=Vector2.zero;rect.pivot=parent.pivot;return rect;
        }
        static RectTransform CloneRow(RectTransform source,RectTransform parent,string name,float y,string label,out Slider slider,out TMP_Text value)
        {
            var row=UnityEngine.Object.Instantiate(source,parent,false);row.name=name;row.anchorMin=row.anchorMax=new Vector2(.5f,.5f);row.anchoredPosition=new Vector2(0,y);
            value=Percent(row);value.text="100%";foreach(var text in row.GetComponentsInChildren<TMP_Text>(true))if(text!=value)text.text=label;
            slider=row.GetComponentInChildren<Slider>(true);slider.onValueChanged=new Slider.SliderEvent();slider.minValue=.25f;slider.maxValue=3;slider.value=1;Strip(row);return row;
        }
        static void Strip(Transform root){foreach(var binding in root.GetComponentsInChildren<UIActionBinding>(true))UnityEngine.Object.DestroyImmediate(binding);}
        static void Bind(Button button,UIAction action)
        {
            button.onClick=new Button.ButtonClickedEvent();var binding=button.GetComponent<UIActionBinding>();if(binding==null)binding=button.gameObject.AddComponent<UIActionBinding>();binding.action=action;binding.audioLabel=action.ToString();UnityEventTools.AddPersistentListener(button.onClick,binding.Invoke);
        }
    }
}

using System;
using System.Linq;
using FloodFill.ThreeD;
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

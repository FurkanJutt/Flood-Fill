using System;
using System.Linq;
using FloodFill.ThreeD;
using FloodFill.ThreeD.Advertisements;
using FloodFill.ThreeD.Economy;
using FloodFill.ThreeD.PowerUps;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
namespace FloodFill.EditorTools
{
    public static class AdvertisementSetup
    {
        const string ConfigPath="Assets/FloodFill/Resources/Advertisements.asset";
        static T Ref<T>(MobileUI ui,string name) where T:UnityEngine.Object=>new SerializedObject(ui).FindProperty(name).objectReferenceValue as T;
        static void Assign(MobileUI ui,string name,UnityEngine.Object value)
        {var serialized=new SerializedObject(ui);serialized.FindProperty(name).objectReferenceValue=value;serialized.ApplyModifiedPropertiesWithoutUndo();}
        static Button CloneButton(Button template,Transform parent,string name,string text,UIAction action,int index=0)
        {
            var button=UnityEngine.Object.Instantiate(template,parent,false);button.name=name;
            if(action==UIAction.WatchSolverAdvertisement)
                foreach(var attention in button.GetComponents<AutoSolverButtonAttention>())UnityEngine.Object.DestroyImmediate(attention);
            button.onClick=new Button.ButtonClickedEvent();
            foreach(var binding in button.GetComponentsInChildren<UIActionBinding>(true))UnityEngine.Object.DestroyImmediate(binding);
            var target=button.gameObject.AddComponent<UIActionBinding>();target.action=action;target.index=index;target.audioLabel=text;
            UnityEventTools.AddPersistentListener(button.onClick,target.Invoke);
            var label=button.GetComponentInChildren<TMP_Text>(true);if(label!=null)label.text=text;
            foreach(var icon in button.GetComponentsInChildren<Image>(true))if(icon.transform.name=="Icon")icon.gameObject.SetActive(false);
            button.interactable=true;button.gameObject.SetActive(true);return button;
        }
        static void Place(Component component,float x,float y,float w,float h)
        {var rect=(RectTransform)component.transform;rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(.5f,.5f);rect.anchoredPosition=new Vector2(x,y);rect.sizeDelta=new Vector2(w,h);rect.localScale=Vector3.one;}
        public static void InstallBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Run batch authoring in the disposable project.");
            Install();EditorApplication.Exit(0);
        }
        public static void InstallSolverCooldownBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Disposable authoring project required.");
            var root=PrefabUtility.LoadPrefabContents(UIPrefabSetup.CanvasPath);
            try{EnsureSolverCooldownButton(root);PrefabUtility.SaveAsPrefabAsset(root,UIPrefabSetup.CanvasPath);}
            finally{PrefabUtility.UnloadPrefabContents(root);}
            AssetDatabase.SaveAssets();EditorApplication.Exit(0);
        }
        static void EnsureSolverCooldownButton(GameObject root)
        {
            var panel=Ref<GameObject>(root.GetComponent<MobileUI>(),"advertisementDeveloperPanel");
            if(panel==null||panel.GetComponentsInChildren<UIActionBinding>(true).Any(b=>b.action==UIAction.ResetSolverAdsCooldown))return;
            var template=panel.GetComponentsInChildren<UIActionBinding>(true).Single(b=>b.action==UIAction.TestRewardedAdvertisement&&b.index==4).GetComponent<Button>();
            var button=CloneButton(template,panel.transform,"ResetSolverAdsCooldown","RESET SOLVER ADS COOLDOWN",UIAction.ResetSolverAdsCooldown);
            var rect=(RectTransform)button.transform;rect.anchoredPosition=((RectTransform)template.transform).anchoredPosition+new Vector2(480,0);
            button.GetComponentInChildren<TMP_Text>(true).fontSize=22;
        }
        private static void RepairSlicedMergeReferences()
        {
            var sprite=AssetDatabase.LoadAllAssetsAtPath("Assets/Images/Spritesheets/icon_merge_white_2048.png").OfType<Sprite>().FirstOrDefault();
            if(sprite==null)return;
            var powers=Resources.Load<PowerUpSettings>("FloodPowerUps");
            if(powers!=null&&powers.colorMergeIcon==null){powers.colorMergeIcon=sprite;EditorUtility.SetDirty(powers);}
            const string path="Assets/FloodFill/Prefabs/UI/PowerUpBar.prefab";
            var root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                var state=root.GetComponent<PowerUpBar>().iconStates[0];bool changed=false;
                if(state.normalSprite==null){state.normalSprite=sprite;changed=true;}
                if(state.selectedSprite==null){state.selectedSprite=sprite;changed=true;}
                if(state.disabledSprite==null){state.disabledSprite=sprite;changed=true;}
                if(changed)PrefabUtility.SaveAsPrefabAsset(root,path);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
        [MenuItem("Tools/Flood Fill/UI/Install Advertisement Integration")]
        public static void Install()
        {
            if(Application.isPlaying)throw new Exception("Stop Play Mode before authoring advertisements.");
            RepairSlicedMergeReferences();
            var config=AssetDatabase.LoadAssetAtPath<AdvertisementConfiguration>(ConfigPath);
            if(config==null){config=ScriptableObject.CreateInstance<AdvertisementConfiguration>();AssetDatabase.CreateAsset(config,ConfigPath);}
            EditorUtility.SetDirty(config);
            var root=PrefabUtility.LoadPrefabContents(UIPrefabSetup.CanvasPath);
            try
            {
                if(root.GetComponent<CanvasGroup>()==null)root.AddComponent<CanvasGroup>();
                var ui=root.GetComponent<MobileUI>();var settings=Ref<GameObject>(ui,"settings");var menu=Ref<GameObject>(ui,"menu");
                if(Ref<Button>(ui,"privacyOptionsButton")==null)
                {
                    var template=settings.GetComponentsInChildren<Button>(true).First(b=>b.GetComponentInChildren<TMP_Text>(true)!=null);
                    var privacy=CloneButton(template,template.transform.parent,"PrivacyOptions","PRIVACY OPTIONS",UIAction.PrivacyOptions);
                    Place(privacy,0,-660,640,78);Assign(ui,"privacyOptionsButton",privacy);
                }
                if(Ref<Button>(ui,"mainMenuSolverAd")==null)
                {
                    var source=root.GetComponentsInChildren<UIActionBinding>(true).First(b=>b.action==UIAction.PromptAutoSolver).GetComponent<Button>();
                    var solver=CloneButton(source,menu.transform,"SolverAdvertisement","2 ADS = 1 SOLVER · 0/2",UIAction.WatchSolverAdvertisement);
                    Place(solver,365,600,250,145);
                    var rect=(RectTransform)solver.transform;rect.anchorMin=rect.anchorMax=new Vector2(.5f,.5f);
                    foreach(var image in solver.GetComponentsInChildren<Image>(true))if(image.transform.name=="AutoSolverIcon")image.gameObject.SetActive(true);
                    var label=solver.GetComponentInChildren<TMP_Text>(true);
                    if(label==null)
                    {
                        var labelTemplate=menu.GetComponentsInChildren<TMP_Text>(true).First();label=UnityEngine.Object.Instantiate(labelTemplate,solver.transform,false);label.name="AdvertisementProgress";
                    }
                    Place(label,0,-80,300,80);label.fontSize=22;label.alignment=TextAlignmentOptions.Center;label.text="2 ADS = 1 SOLVER · 0/2";
                    // Reuse the existing ad sprite; no procedural graphics.
                    var ad=new GameObject("AdvertisementIcon",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image),typeof(AdIconAttention));ad.layer=5;ad.transform.SetParent(solver.transform,false);
                    ad.GetComponent<Image>().sprite=Resources.Load<EconomyVisuals>("FloodEconomyVisuals").rewardedAd;ad.GetComponent<Image>().preserveAspect=true;ad.GetComponent<Image>().raycastTarget=false;Place(ad.transform,70,55,60,60);
                    Assign(ui,"mainMenuSolverAd",solver);Assign(ui,"solverAdvertisementText",label);
                }
                if(Ref<GameObject>(ui,"advertisementDeveloperPanel")==null)
                {
                    var development=Ref<GameObject>(ui,"developmentTools");var content=development.transform.Find("Content");
                    var template=development.GetComponentsInChildren<Button>(true).First();
                    var panel=new GameObject("AdvertisementDiagnostics",typeof(RectTransform));panel.layer=5;panel.transform.SetParent(content,false);Place(panel.transform,0,-1285,980,650);
                    var text=UnityEngine.Object.Instantiate(Ref<TMP_Text>(ui,"developmentStatus"),panel.transform,false);text.name="AdvertisementStatus";text.fontSize=20;text.text="Advertisement diagnostics";Place(text,0,300,950,230);
                    var actions=new[]{UIAction.ReloadAdvertisements,UIAction.ResetAdvertisementCounters,UIAction.ResetSolverAdvertisementProgress,UIAction.ResetInterstitialCounter,UIAction.ResetConsentForTesting,UIAction.TestInterstitialAdvertisement};
                    var labels=new[]{"RELOAD ADS","RESET DAILY ADS","RESET SOLVER AD PROGRESS","RESET INTERSTITIAL","RESET CONSENT","TEST INTERSTITIAL"};
                    for(int i=0;i<actions.Length;i++){var button=CloneButton(template,panel.transform,actions[i].ToString(),labels[i],actions[i]);Place(button,i%2==0?-240:240,130-i/2*82,460,70);button.GetComponentInChildren<TMP_Text>(true).fontSize=22;}
                    for(int i=0;i<5;i++){var button=CloneButton(template,panel.transform,"TestRewarded"+i,"TEST "+(RewardPlacement)i,UIAction.TestRewardedAdvertisement,i);Place(button,i%2==0?-240:240,-120-i/2*82,460,70);button.GetComponentInChildren<TMP_Text>(true).fontSize=22;}
                    Assign(ui,"advertisementDeveloperPanel",panel);Assign(ui,"advertisementDiagnostics",text);
                    // Fit the existing development content into a scroll viewport, preserving authored controls.
                    if(development.GetComponent<ScrollRect>()==null)
                    {
                        var viewport=new GameObject("DevelopmentViewport",typeof(RectTransform),typeof(RectMask2D));viewport.layer=5;viewport.transform.SetParent(development.transform,false);
                        var vr=(RectTransform)viewport.transform;vr.anchorMin=Vector2.zero;vr.anchorMax=Vector2.one;vr.offsetMin=new Vector2(0,65);vr.offsetMax=new Vector2(0,-65);
                        content.SetParent(viewport.transform,false);var cr=(RectTransform)content;cr.anchorMin=cr.anchorMax=new Vector2(.5f,1);cr.pivot=new Vector2(.5f,1);cr.anchoredPosition=Vector2.zero;cr.sizeDelta=new Vector2(1080,2850);
                        // Existing controls are centered around the old 1920-high content center.
                        foreach(RectTransform child in content)child.anchoredPosition+=new Vector2(0,465);
                        var scroll=development.AddComponent<ScrollRect>();scroll.content=cr;scroll.viewport=vr;scroll.horizontal=false;scroll.movementType=ScrollRect.MovementType.Clamped;
                    }
                }
                var existingDiagnostics=Ref<TMP_Text>(ui,"advertisementDiagnostics");
                if(existingDiagnostics!=null)Place(existingDiagnostics,0,300,950,230);
                var existingPanel=Ref<GameObject>(ui,"advertisementDeveloperPanel");
                if(existingPanel!=null)((RectTransform)existingPanel.transform).anchoredPosition=new Vector2(0,-820);
                var existingSolver=Ref<Button>(ui,"mainMenuSolverAd");
                if(existingSolver!=null)
                {
                    foreach(var attention in existingSolver.GetComponents<AutoSolverButtonAttention>())UnityEngine.Object.DestroyImmediate(attention);
                    foreach(var image in existingSolver.GetComponentsInChildren<Image>(true))if(image.transform.name=="AutoSolverIcon")image.gameObject.SetActive(true);
                }
                EnsureSolverCooldownButton(root);
                PrefabUtility.SaveAsPrefabAsset(root,UIPrefabSetup.CanvasPath);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
            var scene=EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");
            var service=UnityEngine.Object.FindAnyObjectByType<AdvertisementService>();
            if(service==null)service=new GameObject("AdvertisementService").AddComponent<AdvertisementService>();
            var so=new SerializedObject(service);so.FindProperty("configuration").objectReferenceValue=config;so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
        }
    }
}

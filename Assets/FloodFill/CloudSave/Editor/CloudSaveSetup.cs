using System;
using System.Linq;
using FloodFill.CloudSave;
using FloodFill.ThreeD;
using FloodFill.ThreeD.Economy;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
namespace FloodFill.EditorTools
{
    public static class CloudSaveSetup
    {
        const string Root="Assets/FloodFill/CloudSave/";
        const string UI="Assets/FloodFill/Prefabs/UI/";
        static GameObject template;static Button affirmative,secondary;static TMP_Text labelTemplate;
        static T At<T>(Transform root,string name)where T:Component=>root.GetComponentsInChildren<T>(true).First(t=>t.name==name);
        static RectTransform Rect(Transform transform,float x,float y,float width,float height)
        {var rect=(RectTransform)transform;rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(.5f,.5f);rect.anchoredPosition=new Vector2(x,y);rect.sizeDelta=new Vector2(width,height);return rect;}
        static TMP_Text Label(Transform parent,string name,string text,float y,float width,float height,int size)
        {var label=UnityEngine.Object.Instantiate(labelTemplate,parent,false);label.name=name;label.text=text;label.fontSize=size;label.enableAutoSizing=false;label.alignment=TextAlignmentOptions.Center;label.raycastTarget=false;Rect(label.transform,0,y,width,height);return label;}
        static void Currencies(Transform parent,float y,out TMP_Text coins,out TMP_Text diamonds)
        {
            var source=AssetDatabase.LoadAssetAtPath<GameObject>(UI+"Economy/CurrencyBalance.prefab");
            var row=UnityEngine.Object.Instantiate(source,parent,false);row.name="SavedCurrencyBalances";Rect(row.transform,0,y,550,60);
            var display=row.GetComponent<CurrencyDisplay>();coins=display.coins;diamonds=display.diamonds;UnityEngine.Object.DestroyImmediate(display);
            foreach(var text in new[]{coins,diamonds}){text.enableAutoSizing=true;text.fontSizeMin=16;text.fontSizeMax=30;}
            foreach(var image in row.GetComponentsInChildren<Image>(true))image.raycastTarget=false;
        }
        static void StripButton(Button button)
        {button.onClick=new Button.ButtonClickedEvent();foreach(var binding in button.GetComponentsInChildren<UIActionBinding>(true))UnityEngine.Object.DestroyImmediate(binding);}
        static Button Button(Transform parent,string name,string label,float y,float width,UnityAction action,bool primary=false)
        {
            var button=UnityEngine.Object.Instantiate(primary?affirmative:secondary,parent,false);button.name=name;StripButton(button);Rect(button.transform,0,y,width,76);
            var text=button.GetComponentInChildren<TMP_Text>(true);text.text=label;text.fontSize=28;text.enableAutoSizing=false;Rect(text.transform,0,0,width-24,64);
            if(action!=null)UnityEventTools.AddPersistentListener(button.onClick,action);return button;
        }
        static GameObject Pane(Transform parent,string name,string title,float height,out Transform card,out TMP_Text body)
        {
            var panel=UnityEngine.Object.Instantiate(template,parent,false);panel.name=name;
            foreach(var binding in panel.GetComponentsInChildren<UIActionBinding>(true))UnityEngine.Object.DestroyImmediate(binding);
            card=panel.transform.Find("Content/Card");
            foreach(var button in card.GetComponentsInChildren<Button>(true))UnityEngine.Object.DestroyImmediate(button.gameObject);
            var heading=At<TMP_Text>(card,"Title");heading.text=title;heading.fontSize=36;Rect(heading.transform,0,height/2-80,650,75);
            body=At<TMP_Text>(card,"Message");body.fontSize=27;body.enableAutoSizing=false;Rect(body.transform,0,height/2-205,640,140);
            Rect(card,0,0,710,height);var motion=panel.GetComponent<PromptMotion>();motion.card=(RectTransform)card;motion.buttonElements=Array.Empty<Transform>();motion.componentGroups=Array.Empty<PromptMotion.ComponentGroup>();
            panel.SetActive(false);return panel;
        }
        public static void InstallBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new InvalidOperationException("Disposable authoring project required.");
            var config=AssetDatabase.LoadAssetAtPath<CloudSaveConfiguration>(Root+"Resources/CloudSaveConfiguration.asset");
            if(config==null){config=ScriptableObject.CreateInstance<CloudSaveConfiguration>();AssetDatabase.CreateAsset(config,Root+"Resources/CloudSaveConfiguration.asset");}
            var manager=new GameObject("CloudSaveService");manager.AddComponent<CloudSaveService>();var serialized=new SerializedObject(manager.GetComponent<CloudSaveService>());serialized.FindProperty("configuration").objectReferenceValue=config;serialized.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(manager,Root+"Resources/CloudSaveService.prefab");UnityEngine.Object.DestroyImmediate(manager);
            template=AssetDatabase.LoadAssetAtPath<GameObject>(UI+"HomeConfirmation.prefab");affirmative=At<Button>(template.transform,"CONFIRMButton");secondary=At<Button>(template.transform,"BACKButton");labelTemplate=At<TMP_Text>(template.transform,"Message");
            var root=new GameObject("CloudSaveRoot",typeof(RectTransform));root.layer=5;var rootRect=(RectTransform)root.transform;rootRect.anchorMin=Vector2.zero;rootRect.anchorMax=Vector2.one;rootRect.sizeDelta=Vector2.zero;
            var view=root.AddComponent<CloudSaveUI>();Transform card;TMP_Text body;
            view.settingsPanel=Pane(root.transform,"CloudSavePanel","CLOUD SAVE",1460,out card,out body);view.settingsStatus=body;Rect(body.transform,0,220,640,650);
            view.syncButton=Button(card,"SyncNow","SYNC NOW",-180,620,view.Synchronize,true);
            view.retryButton=Button(card,"RetryAuthentication","RETRY SIGN-IN",-275,620,view.RetryAuthentication);
            view.reopenButton=Button(card,"PendingDecision","REVIEW SAVED PROGRESS",-370,620,view.ReopenPending);
            Button(card,"Close","BACK",-620,500,view.Close);
            view.diagnosticsText=Label(card,"CloudDiagnostics","",225,650,780,22);view.diagnosticsText.alignment=TextAlignmentOptions.TopLeft;view.diagnosticsText.gameObject.SetActive(false);
            // Diagnostics reuses the same authored panel. Its actions are gated at runtime.
            var actions=new GameObject("DevelopmentActions",typeof(RectTransform));actions.transform.SetParent(card,false);Rect(actions.transform,0,-380,650,360);view.diagnosticsActions=actions;
            var diagnostics=new[]{("ValidateLocal","VALIDATE LOCAL SAVE",(UnityAction)view.ValidateLocal),("InspectCloud","INSPECT CLOUD METADATA",(UnityAction)view.InspectMetadata),("ExportBackup","EXPORT RECOVERY BACKUP",(UnityAction)view.ExportBackup),("PreviewRestore","PREVIEW RESTORE POPUP",(UnityAction)view.PreviewRestore),("PreviewConflict","PREVIEW CONFLICT POPUP",(UnityAction)view.PreviewConflict)};
            for(int i=0;i<diagnostics.Length;i++){var b=Button(actions.transform,diagnostics[i].Item1,diagnostics[i].Item2,140-i*62,620,diagnostics[i].Item3);((RectTransform)b.transform).sizeDelta=new Vector2(620,54);b.GetComponentInChildren<TMP_Text>(true).fontSize=24;}
            actions.SetActive(false);
            view.restorePopup=Pane(root.transform,"RestoreProgressPopup","RESTORE PROGRESS",1080,out card,out body);body.text="A saved game was found for your Play Games account.\nRestore its complete progress to this device?";
            view.restoreSummary=Label(card,"CloudSummary","",45,630,280,29);
            Currencies(card,-170,out view.restoreCoins,out view.restoreDiamonds);
            view.restoreButton=Button(card,"Restore","RESTORE PROGRESS",-325,620,view.AskRestore,true);Button(card,"NotNow","NOT NOW",-425,620,view.NotNow);
            view.conflictPopup=Pane(root.transform,"SaveConflictPopup","SAVE CONFLICT",1510,out card,out body);body.text="Choose one complete save. Balances and rewards will not be combined.";Rect(body.transform,0,565,640,100);
            view.deviceButton=Button(card,"DeviceChoice","THIS DEVICE",325,650,view.SelectDevice);((RectTransform)view.deviceButton.transform).sizeDelta=new Vector2(650,330);view.deviceSummary=view.deviceButton.GetComponentInChildren<TMP_Text>(true);Rect(view.deviceSummary.transform,0,30,610,230);view.deviceSummary.fontSize=27;
            view.cloudButton=Button(card,"CloudChoice","CLOUD SAVE",-45,650,view.SelectCloud);((RectTransform)view.cloudButton.transform).sizeDelta=new Vector2(650,330);view.cloudSummary=view.cloudButton.GetComponentInChildren<TMP_Text>(true);Rect(view.cloudSummary.transform,0,30,610,230);view.cloudSummary.fontSize=27;
            Currencies(view.deviceButton.transform,-115,out view.deviceCoins,out view.deviceDiamonds);Currencies(view.cloudButton.transform,-115,out view.cloudCoins,out view.cloudDiamonds);
            var highlight=AssetDatabase.LoadAssetAtPath<GameObject>(UI+"Achievements/AchievementCard.prefab").GetComponent<UIState>();
            foreach(var b in new[]{view.deviceButton,view.cloudButton}){var state=b.GetComponent<UIState>()??b.gameObject.AddComponent<UIState>();state.normalSprite=secondary.GetComponent<Image>().sprite;state.selectedSprite=highlight!=null?highlight.selectedSprite:affirmative.GetComponent<Image>().sprite;state.normalOverrideSize=state.selectedOverrideSize=false;}
            view.cycleButton=Button(card,"NextCloudVersion","NEXT CLOUD VERSION",-275,500,view.CycleCloud);((RectTransform)view.cycleButton.transform).sizeDelta=new Vector2(500,56);
            view.selectionLabel=Label(card,"Selection","SELECTED: THIS DEVICE",-365,640,60,27);
            view.keepButton=Button(card,"KeepSelected","KEEP DEVICE SAVE",-495,620,view.AskKeep,true);Button(card,"DecideLater","DECIDE LATER",-605,620,view.NotNow);
            view.confirmationPopup=Pane(root.transform,"CloudSaveConfirmation","REPLACE SAVED PROGRESS?",720,out card,out body);view.confirmationText=body;Rect(body.transform,0,70,630,260);
            view.confirmButton=Button(card,"ConfirmSelection","CONFIRM",-170,620,view.ConfirmKeep,true);Button(card,"CancelSelection","BACK",-265,620,view.CancelConfirmation);
            foreach(var panel in new[]{view.settingsPanel,view.restorePopup,view.conflictPopup,view.confirmationPopup})panel.GetComponent<PromptMotion>().buttonElements=panel.GetComponentsInChildren<Button>(true).Select(b=>b.transform).ToArray();
            PrefabUtility.SaveAsPrefabAsset(root,Root+"Prefabs/CloudSaveUI.prefab");UnityEngine.Object.DestroyImmediate(root);
            InstallSettingsEntry();InstallCanvas();AssetDatabase.SaveAssets();EditorApplication.Exit(0);
        }
        // A viewport keeps additional technical fields readable without changing the player panels.
        public static void UpgradeDiagnosticsBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new InvalidOperationException("Disposable authoring project required.");
            var path=Root+"Prefabs/CloudSaveUI.prefab";var root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                var view=root.GetComponent<CloudSaveUI>();var text=view.diagnosticsText;
                if(text.transform.parent.name!="DiagnosticsViewport")
                {
                    var viewport=new GameObject("DiagnosticsViewport",typeof(RectTransform),typeof(RectMask2D),typeof(ScrollRect));
                    viewport.transform.SetParent(text.transform.parent,false);Rect(viewport.transform,0,245,650,730);
                    text.transform.SetParent(viewport.transform,false);
                    var rect=text.rectTransform;rect.anchorMin=new Vector2(0,1);rect.anchorMax=Vector2.one;rect.pivot=new Vector2(.5f,1);rect.anchoredPosition=Vector2.zero;rect.sizeDelta=new Vector2(0,1800);
                    text.raycastTarget=true;
                    var scroll=viewport.GetComponent<ScrollRect>();scroll.viewport=(RectTransform)viewport.transform;scroll.content=rect;scroll.horizontal=false;scroll.vertical=true;scroll.movementType=ScrollRect.MovementType.Clamped;
                }
                Rect(text.transform.parent,0,245,650,730);
                ((RectTransform)view.diagnosticsActions.transform).anchoredPosition=new Vector2(0,-390);
                PrefabUtility.SaveAsPrefabAsset(root,path);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
            AssetDatabase.SaveAssets();EditorApplication.Exit(0);
        }
        static void Bind(Button button,UIAction action)
        {StripButton(button);var binding=button.gameObject.AddComponent<UIActionBinding>();binding.action=action;binding.audioLabel="CLOUD SAVE";UnityEventTools.AddPersistentListener(button.onClick,binding.Invoke);}
        static void InstallSettingsEntry()
        {
            var root=PrefabUtility.LoadPrefabContents(UI+"Settings.prefab");
            try
            {
                var settings=root.GetComponent<SettingsPanel>();var dev=settings.generalRows.Last();
                if(settings.generalPage.Find("CloudSaveEntry")==null)
                {
                    var entry=UnityEngine.Object.Instantiate(dev,settings.generalPage,false);entry.name="CloudSaveEntry";entry.GetComponentInChildren<TMP_Text>(true).text="CLOUD SAVE";
                    var button=entry.GetComponent<Button>();Bind(button,UIAction.CloudSave);
                    dev.anchoredPosition+=new Vector2(0,-88);
                    var rows=settings.generalRows.ToList();rows.Insert(rows.Count-1,entry);settings.generalRows=rows.ToArray();
                    var card=settings.generalPage.parent as RectTransform;card.sizeDelta+=new Vector2(0,88);var back=card.Find("BACKButton") as RectTransform;if(back!=null)back.anchoredPosition+=new Vector2(0,-88);
                }
                root.GetComponent<PromptMotion>().componentGroups=settings.generalRows.Select(row=>new PromptMotion.ComponentGroup{label=row.name,elements=new Transform[]{row}}).ToArray();
                PrefabUtility.SaveAsPrefabAsset(root,UI+"Settings.prefab");
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
        static string Overrides(CloudSaveUI view)
        {
            var mods=PrefabUtility.GetPropertyModifications(view.gameObject)??Array.Empty<PropertyModification>();
            return string.Join("\n",mods.Select(m=>(m.target!=null?GlobalObjectId.GetGlobalObjectIdSlow(m.target).ToString():"null")+"|"+m.propertyPath+"|"+m.value+"|"+(m.objectReference!=null?GlobalObjectId.GetGlobalObjectIdSlow(m.objectReference).ToString():"null")).OrderBy(x=>x,StringComparer.Ordinal));
        }
        internal static CloudSaveUI EnsureCloudUI(Transform parent)
        {
            var views=parent.GetComponentsInChildren<CloudSaveUI>(true);
            if(views.Length==0)return ((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Root+"Prefabs/CloudSaveUI.prefab"),parent)).GetComponent<CloudSaveUI>();
            var retained=views[0];string overrides=Overrides(retained);
            // Preserve any distinct authored customization instead of deleting it speculatively.
            foreach(var duplicate in views.Skip(1))
                if(PrefabUtility.GetCorrespondingObjectFromSource(duplicate)!=PrefabUtility.GetCorrespondingObjectFromSource(retained)||Overrides(duplicate)!=overrides)
                    throw new InvalidOperationException("Cloud Save UI copies contain different overrides. They were preserved for review.");
            foreach(var duplicate in views.Skip(1))UnityEngine.Object.DestroyImmediate(duplicate.gameObject);
            return retained;
        }
        public static void RepairCanvasBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new InvalidOperationException("Disposable authoring project required.");
            string path=UI+"FloodFillCanvas.prefab";var root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                var safe=root.transform.Find("SafeArea");int before=safe.GetComponentsInChildren<CloudSaveUI>(true).Length;
                var retained=EnsureCloudUI(safe);
                if(EnsureCloudUI(safe)!=retained||safe.GetComponentsInChildren<CloudSaveUI>(true).Length!=1)throw new InvalidOperationException("Repeated setup duplicated the cloud UI.");
                string authoredName=retained.name;retained.name="RenamedCloudPanel";
                if(EnsureCloudUI(safe)!=retained||safe.GetComponentsInChildren<CloudSaveUI>(true).Length!=1)throw new InvalidOperationException("Renaming duplicated the cloud UI.");
                retained.name=authoredName;
                foreach(var button in retained.GetComponentsInChildren<Button>(true))
                    for(int i=0;i<button.onClick.GetPersistentEventCount();i++)
                        if(button.onClick.GetPersistentTarget(i) is CloudSaveUI target&&target!=retained)throw new InvalidOperationException("Button references a removed duplicate.");
                PrefabUtility.SaveAsPrefabAsset(root,path);
                System.IO.File.WriteAllText("/tmp/CloudSaveUICleanup.txt","PASS: "+before+" copies reduced to one; repeated setup and renamed-object setup retain the same instance; button callbacks target the retained controller.");
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
            AssetDatabase.SaveAssets();EditorApplication.Exit(0);
        }
        static void InstallCanvas()
        {
            var root=PrefabUtility.LoadPrefabContents(UI+"FloodFillCanvas.prefab");
            try
            {
                var ui=root.GetComponent<MobileUI>();var settings=root.GetComponentInChildren<SettingsPanel>(true);
                settings.GetComponent<PromptMotion>().componentGroups=settings.generalRows.Select(row=>new PromptMotion.ComponentGroup{label=row.name,elements=new Transform[]{row}}).ToArray();
                var safe=root.transform.Find("SafeArea");EnsureCloudUI(safe);
                var serialized=new SerializedObject(ui);var dev=(GameObject)serialized.FindProperty("developmentTools").objectReferenceValue;
                if(dev!=null&&dev.transform.Find("CloudDiagnosticsEntry")==null)
                {
                    var scroll=dev.GetComponentInChildren<ScrollRect>(true);var parent=scroll!=null?scroll.content:dev.transform;
                    if(!parent.Cast<Transform>().Any(t=>t.name=="CloudDiagnosticsEntry"))
                    {
                        var b=Button(parent,"CloudDiagnosticsEntry","CLOUD SAVE DIAGNOSTICS",-500,620,null);Bind(b,UIAction.CloudDiagnostics);
                        var layout=b.gameObject.GetComponent<LayoutElement>()??b.gameObject.AddComponent<LayoutElement>();layout.preferredHeight=78;layout.minHeight=78;
                    }
                }
                PrefabUtility.SaveAsPrefabAsset(root,UI+"FloodFillCanvas.prefab");
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
    }
    public sealed class CloudSaveMenu:EditorWindow
    {
        [MenuItem("Tools/Flood Fill/Cloud Save Menu")]
        static void Open()=>GetWindow<CloudSaveMenu>("Cloud Save");
        void OnGUI()
        {
            var config=CloudSaveConfiguration.Asset;if(config==null){EditorGUILayout.HelpBox("Cloud Save configuration is missing.",MessageType.Error);return;}
            EditorGUILayout.LabelField("Primary slot",config.Slot);EditorGUILayout.HelpBox("The established cloud slot is locked to prevent accidentally hiding existing progress.",MessageType.Info);
            var editor=UnityEditor.Editor.CreateEditor(config);editor.OnInspectorGUI();UnityEngine.Object.DestroyImmediate(editor);
            if(config.Validate()!=null)EditorGUILayout.HelpBox(config.Validate(),MessageType.Error);
        }
    }
}

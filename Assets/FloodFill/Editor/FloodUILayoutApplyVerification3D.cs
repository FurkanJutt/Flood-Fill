using System;
using System.IO;
using System.Linq;
using FloodFill.ThreeD;
using FloodFill.ThreeD.PowerUps;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace FloodFill.EditorTools
{
    public static class FloodUILayoutApplyVerification3D
    {
        private const string Folder="Assets/FloodUILayoutVerification";
        private static int checks,stage,ticks;
        private static double deadline;
        private static Vector2 barPosition,barSize,undoPosition,undoSize,quantityPosition;
        private static FloodFillMobileUI3D ui;
        private static FloodFillGameManager3D game;
        private static void Check(bool pass,string message){checks++;if(!pass)throw new Exception(message);}
        private static GameObject Rect(string name,Transform parent=null)
        {var go=new GameObject(name,typeof(RectTransform));go.transform.SetParent(parent,false);return go;}
        private static void Set(RectTransform rect,Vector2 value)
        {Undo.RecordObject(rect,"Move UI");rect.anchoredPosition=value;PrefabUtility.RecordPrefabInstancePropertyModifications(rect);}
        public static void BeginBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Use isolated project.");
            try
            {
                Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
                var widget=Rect("Widget");Rect("Decoration",widget.transform);
                var widgetAsset=PrefabUtility.SaveAsPrefabAsset(widget,Folder+"/Widget.prefab");UnityEngine.Object.DestroyImmediate(widget);
                var panel=Rect("GameplayHUD");Rect("Button",panel.transform);PrefabUtility.InstantiatePrefab(widgetAsset,panel.transform);
                var panelAsset=PrefabUtility.SaveAsPrefabAsset(panel,Folder+"/GameplayHUD.prefab");UnityEngine.Object.DestroyImmediate(panel);
                var canvas=Rect("Canvas");var controller=canvas.AddComponent<FloodFillMobileUI3D>();
                var nested=(GameObject)PrefabUtility.InstantiatePrefab(panelAsset,canvas.transform);
                var serialized=new SerializedObject(controller);serialized.FindProperty("hud").objectReferenceValue=nested;serialized.ApplyModifiedPropertiesWithoutUndo();
                var canvasAsset=PrefabUtility.SaveAsPrefabAsset(canvas,Folder+"/Canvas.prefab");UnityEngine.Object.DestroyImmediate(canvas);
                var instance=(GameObject)PrefabUtility.InstantiatePrefab(canvasAsset);controller=instance.GetComponent<FloodFillMobileUI3D>();
                Check(!FloodUILayoutApply3D.HasChanges(controller),"No Apply changes for untouched hierarchy");
                var button=(RectTransform)instance.transform.Find("GameplayHUD/Button");Set(button,new Vector2(120,90));
                Check(FloodUILayoutApply3D.HasChanges(controller),"Scene layout change enables Apply");
                FloodUILayoutApply3D.Apply(controller);
                Check(((RectTransform)AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"/GameplayHUD.prefab").transform.Find("Button")).anchoredPosition==new Vector2(120,90),"Scene button override applied to owning HUD prefab");
                Check(!FloodUILayoutApply3D.HasChanges(controller),"Apply disabled after changes saved");
                Set(button,new Vector2(137,111));PrefabUtility.ApplyPrefabInstance(instance,InteractionMode.AutomatedAction);
                Check(((RectTransform)AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"/GameplayHUD.prefab").transform.Find("Button")).anchoredPosition==new Vector2(120,90),"Outer Canvas apply initially leaves HUD source unchanged");
                Check(FloodUILayoutApply3D.HasChanges(controller),"Inherited Canvas-level HUD override detected");FloodUILayoutApply3D.Apply(controller);
                Check(((RectTransform)AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"/GameplayHUD.prefab").transform.Find("Button")).anchoredPosition==new Vector2(137,111),"Existing Canvas overrides pushed into HUD source");
                Check(!FloodUILayoutApply3D.HasChanges(controller),"Inherited overrides cleared after saving");
                var decoration=(RectTransform)instance.transform.Find("GameplayHUD/Widget/Decoration");Set(decoration,new Vector2(43,27));FloodUILayoutApply3D.Apply(controller);
                Check(((RectTransform)AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"/Widget.prefab").transform.Find("Decoration")).anchoredPosition==new Vector2(43,27),"Deeper nested override applied to its own Widget prefab");
                var widgetRoot=(RectTransform)instance.transform.Find("GameplayHUD/Widget");Set(widgetRoot,new Vector2(77,31));
                Check(FloodUILayoutApply3D.HasChanges(controller),"Nested root placement detected");FloodUILayoutApply3D.Apply(controller);
                Check(((RectTransform)AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"/GameplayHUD.prefab").transform.Find("Widget")).anchoredPosition==new Vector2(77,31),"Nested root placement saved into containing HUD prefab");
                Check(!FloodUILayoutApply3D.HasChanges(controller),"Nested placement clean after Apply");
                Set(button,new Vector2(180,130));PrefabUtility.ApplyPrefabInstance(instance,InteractionMode.AutomatedAction);
                Set(button,new Vector2(210,155));FloodUILayoutApply3D.Apply(controller);
                Check(((RectTransform)AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"/GameplayHUD.prefab").transform.Find("Button")).anchoredPosition==new Vector2(210,155),"New scene edit wins over older Canvas override");
                Check(!FloodUILayoutApply3D.HasChanges(controller),"Layered overrides clean after Apply");
                var hud=instance.transform.Find("GameplayHUD").gameObject;hud.SetActive(false);PrefabUtility.RecordPrefabInstancePropertyModifications(hud);
                Check(!FloodUILayoutApply3D.HasChanges(controller),"Preview visibility does not enable Apply");
                UnityEngine.Object.DestroyImmediate(instance);
                PrepareRealHud();
                string profile="FloodUILayoutVerification_"+Guid.NewGuid().ToString("N");PlayerSettings.companyName=profile;PlayerSettings.productName=profile;
                EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
                EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");PrepareSceneLayout();deadline=EditorApplication.timeSinceStartup+120;stage=0;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
            }
            catch(Exception e){Fail(e);}
        }
        public static void VerifyAllBatch()
        {
            VerifyCurrentCanvasBatch();BeginBatch();
        }
        public static void VerifyCurrentCanvasBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Use isolated project.");
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(FloodFillUIPrefabSetup.CanvasPath);
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(prefab);
            try
            {
                var controller=instance.GetComponent<FloodFillMobileUI3D>();Canvas.ForceUpdateCanvases();
                var rects=instance.GetComponentsInChildren<RectTransform>(true);
                var positions=rects.Select(r=>r.anchoredPosition).ToArray();var sizes=rects.Select(r=>r.sizeDelta).ToArray();
                int count=FloodUILayoutApply3D.Apply(controller);Canvas.ForceUpdateCanvases();
                for(int n=0;n<rects.Length;n++)
                {
                    if(rects[n].GetComponent<FloodFillUIFit3D>()!=null)continue;
                    Check((rects[n].anchoredPosition-positions[n]).sqrMagnitude<.01f,"Existing Canvas position retained: "+rects[n].name+" "+positions[n]+" -> "+rects[n].anchoredPosition);
                    Check((rects[n].sizeDelta-sizes[n]).sqrMagnitude<.01f,"Existing Canvas size retained: "+AnimationUtility.CalculateTransformPath(rects[n],instance.transform)+" "+sizes[n]+" -> "+rects[n].sizeDelta);
                }
                Check(!FloodUILayoutApply3D.HasChanges(controller),"Actual canvas changes clean after applying");
                File.WriteAllText("/tmp/FloodUILayoutCurrentCanvasVerification.txt","PASS: "+count+" existing Canvas property overrides routed to owning prefabs; "+rects.Length+" RectTransforms retained their positions/sizes; Apply disabled after saving. Isolated copy only.");
            }
            finally{UnityEngine.Object.DestroyImmediate(instance);}
        }
        private static void PrepareRealHud()
        {
            string path="Assets/FloodFill/Prefabs/UI/GameplayHUD.prefab";var root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                var bar=root.GetComponentInChildren<FloodPowerUpBar3D>(true);var rect=(RectTransform)bar.transform;
                barPosition=rect.anchoredPosition+new Vector2(21,-17);barSize=new Vector2(rect.sizeDelta.x-30,96);rect.anchoredPosition=barPosition;rect.sizeDelta=barSize;
                bar.GetComponent<HorizontalLayoutGroup>().spacing=27;bar.buttons[0].GetComponent<LayoutElement>().preferredWidth=201;
                bar.buttons[0].transform.localScale=new Vector3(.85f,.95f,1);
                var undo=root.GetComponentInChildren<FloodUndoButton3D>(true);var undoRect=(RectTransform)undo.transform;
                undoRect.localScale=new Vector3(.9f,1.1f,1);
                undoPosition=undoRect.anchoredPosition+new Vector2(-25,18);undoSize=new Vector2(100,70);undoRect.anchoredPosition=undoPosition;undoRect.sizeDelta=undoSize;
                quantityPosition=new Vector2(8,-11);undo.quantity.rectTransform.anchoredPosition=quantityPosition;
                PrefabUtility.SaveAsPrefabAsset(root,path);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
        private static void PrepareSceneLayout()
        {
            // Real scenes can already contain Canvas-level HUD overrides. Set the authored
            // instance values here as a designer would, retaining that hierarchy context.
            var canvas=UnityEngine.Object.FindAnyObjectByType<FloodFillMobileUI3D>();
            var bar=canvas.GetComponentInChildren<FloodPowerUpBar3D>(true);var rect=(RectTransform)bar.transform;
            rect.anchoredPosition=barPosition;rect.sizeDelta=barSize;PrefabUtility.RecordPrefabInstancePropertyModifications(rect);
            var layout=bar.GetComponent<HorizontalLayoutGroup>();layout.spacing=27;PrefabUtility.RecordPrefabInstancePropertyModifications(layout);
            var element=bar.buttons[0].GetComponent<LayoutElement>();element.preferredWidth=201;PrefabUtility.RecordPrefabInstancePropertyModifications(element);
            bar.buttons[0].transform.localScale=new Vector3(.85f,.95f,1);PrefabUtility.RecordPrefabInstancePropertyModifications(bar.buttons[0].transform);
            var undo=canvas.GetComponentInChildren<FloodUndoButton3D>(true);var undoRect=(RectTransform)undo.transform;
            undoRect.localScale=new Vector3(.9f,1.1f,1);
            undoRect.anchoredPosition=undoPosition;undoRect.sizeDelta=undoSize;PrefabUtility.RecordPrefabInstancePropertyModifications(undoRect);
            undo.quantity.rectTransform.anchoredPosition=quantityPosition;PrefabUtility.RecordPrefabInstancePropertyModifications(undo.quantity.rectTransform);
        }
        private static void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Layout verification timeout.");if(!Application.isPlaying)return;
                if(stage==0)
                {
                    ui=UnityEngine.Object.FindAnyObjectByType<FloodFillMobileUI3D>();game=UnityEngine.Object.FindAnyObjectByType<FloodFillGameManager3D>();if(ui==null||!ui.IsBuilt||game==null)return;
                    ui.StartSelectedLevel(0,0,1);stage=1;
                }
                else if(stage==1)
                {
                    if(game.IsLoading||!game.CanInteract)return;
                    var bar=ui.GetComponentInChildren<FloodPowerUpBar3D>(true);bar.Refresh();FloodPowerUpInventory3D.Add(FloodPowerUpKind.Undo,1);ticks=0;stage=2;
                }
                else if(stage==2)
                {
                    if(++ticks<10)return;
                    var bar=ui.GetComponentInChildren<FloodPowerUpBar3D>(true);var rect=(RectTransform)bar.transform;
                    Check(rect.anchoredPosition==barPosition&&rect.sizeDelta==barSize,"Play Mode preserves authored bar placement and size");
                    Check(bar.GetComponent<HorizontalLayoutGroup>().spacing==27&&bar.buttons[0].GetComponent<LayoutElement>().preferredWidth==201,"Inventory refresh preserves layout settings");
                    var undo=ui.GetComponentInChildren<FloodUndoButton3D>(true);var undoRect=(RectTransform)undo.transform;
                    Check(undoRect.anchoredPosition==undoPosition&&undoRect.sizeDelta==undoSize,"Undo placement preserved across runtime frames");
                    Check(undo.quantity.rectTransform.anchoredPosition==quantityPosition,"Undo quantity placement preserved");
                    FloodTouchInput3D.PressFeedback(bar.buttons[0].transform);FloodTouchInput3D.PressFeedback(undo.transform);
                    Check(bar.buttons[0].transform.localScale==new Vector3(.85f,.95f,1),"Power-up authored scale preserved through screen activation and button feedback");
                    Check(undo.transform.localScale==new Vector3(.9f,1.1f,1),"Undo authored scale preserved through button feedback");
                    Check(!FloodUILayoutApply3D.HasChanges(ui),"Apply disabled in Play Mode");
                    File.WriteAllText("/tmp/FloodUILayoutApplyVerification.txt","PASS: "+checks+" checks; scene and Canvas-inherited overrides saved into owning nested prefabs, disabled state when unchanged, preview visibility excluded, runtime bar/Undo/quantity layout preserved. Isolated fixtures/profile.");EditorApplication.update-=Tick;EditorApplication.Exit(0);
                }
            }
            catch(Exception e){Fail(e);}
        }
        private static void Fail(Exception e){Debug.LogException(e);File.WriteAllText("/tmp/FloodUILayoutApplyVerification.txt","FAIL: "+e);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
    }
}

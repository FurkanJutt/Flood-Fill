using System;
using System.Linq;
using FloodFill.ThreeD;
using FloodFill.ThreeD.Goals;
using FloodFill.ThreeD.PowerUps;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.EditorTools
{
    public static class FloodGameplayAutoSolverSetup3D
    {
        private const string Folder="Assets/FloodFill/Prefabs/UI/";
        [MenuItem("Tools/Flood Fill/UI/Install Gameplay Auto Solver")]
        public static void Install()
        {
            Edit(Folder+"GameplayHUD.prefab",AddButton);
            const string promptPath=Folder+"AutoSolverConfirmation.prefab";
            if(AssetDatabase.LoadAssetAtPath<GameObject>(promptPath)==null)
            {
                var root=PrefabUtility.LoadPrefabContents(Folder+"HomeConfirmation.prefab");
                try
                {
                    root.name="AutoSolverConfirmation";
                    foreach(var text in root.GetComponentsInChildren<TMP_Text>(true))
                    {
                        if(text.name=="Title")text.text="AUTO SOLVER";
                        if(text.name=="Message")text.text="This will use autosolver to solve the level do you wish to continue?";
                    }
                    foreach(var action in root.GetComponentsInChildren<FloodFillUIAction3D>(true))
                    {
                        if(action.action==FloodFillUIAction.ConfirmHome)action.action=FloodFillUIAction.ConfirmAutoSolver;
                        else if(action.action==FloodFillUIAction.CancelHome)
                        {action.action=FloodFillUIAction.CancelAutoSolver;action.audioLabel="CANCEL";action.GetComponentInChildren<TMP_Text>(true).text="CANCEL";}
                    }
                    root.SetActive(false);PrefabUtility.SaveAsPrefabAsset(root,promptPath);
                }
                finally{PrefabUtility.UnloadPrefabContents(root);}
            }
            Edit(Folder+"FloodFillCanvas.prefab",root=>
            {
                var ui=root.GetComponent<FloodFillMobileUI3D>();var serialized=new SerializedObject(ui);
                AddButton((GameObject)serialized.FindProperty("hud").objectReferenceValue);
                var property=serialized.FindProperty("autoSolverConfirmation");
                if(property.objectReferenceValue==null)
                {
                    var safe=(Transform)serialized.FindProperty("safeRoot").objectReferenceValue;
                    var prompt=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(promptPath),safe);
                    prompt.SetActive(false);property.objectReferenceValue=prompt;serialized.ApplyModifiedPropertiesWithoutUndo();
                }
            });
            AssetDatabase.SaveAssets();
        }
        private static void AddButton(GameObject hud)
        {
            var existing=hud.GetComponentsInChildren<FloodFillUIAction3D>(true).FirstOrDefault(a=>a.action==FloodFillUIAction.PromptAutoSolver);
            if(existing!=null){StyleLikeUndo(existing.gameObject,hud);return;}
            var goals=hud.GetComponentInChildren<FloodSecondaryGoalsUI3D>(true);if(goals==null)throw new Exception("HUD goals control is required.");
            var skin=Resources.Load<FloodUISkin>("FloodUISkin");
            var go=new GameObject("AutoSolverButton",typeof(RectTransform),typeof(Image),typeof(Button),typeof(FloodFillUIAction3D));go.layer=5;
            var rect=(RectTransform)go.transform;rect.SetParent(goals.trigger.transform.parent,false);
            var goalRect=(RectTransform)goals.trigger.transform;rect.anchorMin=goalRect.anchorMin;rect.anchorMax=goalRect.anchorMax;
            rect.pivot=goalRect.pivot;rect.anchoredPosition=new Vector2(350,goalRect.anchoredPosition.y);rect.sizeDelta=new Vector2(290,78);
            var image=go.GetComponent<Image>();image.sprite=skin.Find("Secondary");image.type=Image.Type.Sliced;
            var button=go.GetComponent<Button>();button.targetGraphic=image;
            var binding=go.GetComponent<FloodFillUIAction3D>();binding.action=FloodFillUIAction.PromptAutoSolver;binding.audioLabel="AUTO SOLVER";
            UnityEventTools.AddPersistentListener(button.onClick,binding.Invoke);
            var label=new GameObject("Label",typeof(RectTransform),typeof(TextMeshProUGUI));label.layer=5;label.transform.SetParent(rect,false);
            var lr=(RectTransform)label.transform;lr.anchorMin=Vector2.zero;lr.anchorMax=Vector2.one;lr.offsetMin=new Vector2(8,0);lr.offsetMax=new Vector2(-8,0);
            var text=label.GetComponent<TextMeshProUGUI>();text.font=goals.triggerLabel.font;text.fontSize=28;text.fontStyle=FontStyles.Bold;text.text="AUTO SOLVER";text.color=Color.white;text.alignment=TextAlignmentOptions.Center;text.raycastTarget=false;
            StyleLikeUndo(go,hud);
        }
        private static void StyleLikeUndo(GameObject target,GameObject hud)
        {
            var undo=hud.GetComponentInChildren<FloodUndoButton3D>(true);
            if(undo==null)throw new Exception("Undo button reference is required.");
            var rect=(RectTransform)target.transform;var reference=(RectTransform)undo.transform;
            float right=rect.anchoredPosition.x+rect.rect.width*(1-rect.pivot.x);
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,reference.rect.width);
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,reference.rect.height);
            rect.anchoredPosition=new Vector2(right-rect.rect.width*(1-rect.pivot.x),rect.anchoredPosition.y);
            var image=target.GetComponent<Image>();EditorUtility.CopySerialized(undo.GetComponent<Image>(),image);
            var button=target.GetComponent<Button>();button.colors=undo.GetComponent<Button>().colors;button.transition=undo.GetComponent<Button>().transition;button.targetGraphic=image;
            var state=target.GetComponent<FloodFillUIState3D>();if(state==null)state=target.AddComponent<FloodFillUIState3D>();
            var referenceState=undo.GetComponent<FloodFillUIState3D>();if(referenceState!=null)EditorUtility.CopySerialized(referenceState,state);
            var label=target.transform.Find("Label");if(label!=null)UnityEngine.Object.DestroyImmediate(label.gameObject);
            var icon=target.transform.Find("AutoSolverIcon");
            if(icon==null)
            {
                var referenceIcon=undo.GetComponentsInChildren<Image>(true).First(i=>i.transform!=undo.transform);
                icon=UnityEngine.Object.Instantiate(referenceIcon.gameObject,target.transform,false).transform;icon.name="AutoSolverIcon";
                var iconRect=(RectTransform)icon;iconRect.anchorMin=iconRect.anchorMax=iconRect.pivot=new Vector2(.5f,.5f);iconRect.anchoredPosition=Vector2.zero;
            }
            var graphic=icon.GetComponent<Image>();graphic.sprite=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Images/Icons/auto_solver_cube_play_cyan_2048.png");
            if(graphic.sprite==null)throw new Exception("The Auto Solver cube/play icon is missing.");
            graphic.preserveAspect=true;graphic.raycastTarget=false;
            if(target.GetComponent<FloodAutoSolverButtonAttention3D>()==null)target.AddComponent<FloodAutoSolverButtonAttention3D>();
        }
        private static void Edit(string path,Action<GameObject> edit)
        {var root=PrefabUtility.LoadPrefabContents(path);try{edit(root);PrefabUtility.SaveAsPrefabAsset(root,path);}finally{PrefabUtility.UnloadPrefabContents(root);}}
    }
}

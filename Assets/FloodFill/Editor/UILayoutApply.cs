using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FloodFill.ThreeD;
using FloodFill.ThreeD.Achievements;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace FloodFill.EditorTools
{
    /// <summary>Apply authored overrides to their defining nested prefab, not just the outer Canvas.</summary>
    public static class UILayoutApply
    {
        private sealed class Change
        {
            public Object target;
            public string property,path;
        }
        private static string CanvasPath(MobileUI ui)
        {
            var stage=PrefabStageUtility.GetCurrentPrefabStage();
            if(stage!=null&&ui.gameObject.scene==stage.scene)return stage.assetPath;
            if(EditorUtility.IsPersistent(ui))return AssetDatabase.GetAssetPath(ui);
            return PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(ui.gameObject);
        }
        private static List<string> ChildPrefabs(GameObject root)
        {
            var result=new List<string>();
            foreach(var transform in root.GetComponentsInChildren<Transform>(true))
            {
                if(transform==root.transform||!PrefabUtility.IsAnyPrefabInstanceRoot(transform.gameObject))continue;
                string path=PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(transform.gameObject);
                if(!string.IsNullOrEmpty(path)&&!result.Contains(path))result.Add(path);
            }
            return result;
        }
        private static List<Change> CollectRoot(GameObject root,string containingPath,bool sourceContents)
        {
            var result=new List<Change>();
            var repeated=new HashSet<string>(root.GetComponentsInChildren<Transform>(true)
                .Where(t=>t!=root.transform&&PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject))
                .GroupBy(t=>PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject))
                .Where(group=>group.Count()>1).Select(group=>group.Key));
            foreach(var component in root.GetComponentsInChildren<Component>(true))
            {
                if(component==null||!PrefabUtility.IsPartOfPrefabInstance(component))continue;
                if(!(component is RectTransform||component is UnityEngine.UI.LayoutGroup||component is UnityEngine.UI.LayoutElement||component is UnityEngine.UI.ContentSizeFitter||component is UnityEngine.UI.AspectRatioFitter||component is UnityEngine.UI.CanvasScaler||component is UIFit))continue;
                if(component==root.transform||component is RectTransform driven&&driven.drivenByObject!=null)continue;
                // Apply one nesting boundary at a time. Otherwise an intermediate HUD override
                // can hide a value applied directly into the deeper PowerUpBar prefab.
                Transform boundary=null;
                for(var t=component.transform;t!=null&&t!=root.transform;t=t.parent)
                    if(PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject))boundary=t;
                string destination=boundary!=null?PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(boundary.gameObject):containingPath;
                if(boundary!=null&&repeated.Contains(destination))
                {
                    // Per-instance layouts of repeated widgets (level tiles, for example)
                    // belong to their containing asset, not a shared template for every tile.
                    if(sourceContents)continue;
                    destination=containingPath;
                }
                if(component is RectTransform&&boundary==component.transform)
                {
                    if(sourceContents)continue; // Its placement already belongs to this containing asset.
                    destination=containingPath;
                }
                if(sourceContents&&string.Equals(destination,containingPath,StringComparison.Ordinal))continue;
                if(string.IsNullOrEmpty(destination))continue;
                var source=PrefabUtility.GetCorrespondingObjectFromSourceAtPath(component,destination);
                if(source==null)continue;
                var original=new SerializedObject(source);var serialized=new SerializedObject(component);
                var property=serialized.GetIterator();bool enter=true;
                while(property.Next(enter))
                {
                    enter=true;string name=property.propertyPath;
                    if(name=="m_Script"||name=="m_GameObject"||name=="m_Father"||name.StartsWith("m_Children",StringComparison.Ordinal)||name.StartsWith("m_Component",StringComparison.Ordinal)){enter=false;continue;}
                    if(property.propertyType==SerializedPropertyType.Generic)continue;
                    enter=false;
                    if(!property.prefabOverride||property.propertyType==SerializedPropertyType.ObjectReference)continue;
                    if(component is RectTransform rect)
                    {
                        if(name.StartsWith("m_LocalPosition",StringComparison.Ordinal))continue; // Derived from anchors/anchoredPosition.
                        if(rect.GetComponent<UIFit>()!=null&&name.StartsWith("m_LocalScale",StringComparison.Ordinal))continue;
                    }
                    var saved=original.FindProperty(name);
                    if(saved!=null&&Equals(property.boxedValue,saved.boxedValue))continue;
                    result.Add(new Change{target=component,property=name,path=destination});
                }
            }
            return result;
        }
        private static bool HasAssetChanges(string path,HashSet<string> visited)
        {
            if(!visited.Add(path))return false;
            var root=PrefabUtility.LoadPrefabContents(path);List<string> children;
            try
            {
                if(CollectRoot(root,path,true).Count>0)return true;
                children=ChildPrefabs(root);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
            foreach(string child in children)if(HasAssetChanges(child,visited))return true;
            return false;
        }
        public static bool HasChanges(MobileUI ui)
        {
            if(ui==null||Application.isPlaying)return false;
            string path=CanvasPath(ui);if(string.IsNullOrEmpty(path))return false;
            if(!EditorUtility.IsPersistent(ui)&&CollectRoot(ui.gameObject,path,false).Count>0)return true;
            return HasAssetChanges(path,new HashSet<string>());
        }
        private static int ApplyCollected(List<Change> changes)
        {
            int applied=0;AssetDatabase.StartAssetEditing();
            try
            {
                foreach(var change in changes)
                {
                    if(change.target==null)continue;
                    var property=new SerializedObject(change.target).FindProperty(change.property);
                    if(property==null||!property.prefabOverride)continue;
                    PrefabUtility.ApplyPropertyOverride(property,change.path,InteractionMode.UserAction);applied++;
                }
            }
            finally{AssetDatabase.StopAssetEditing();}
            return applied;
        }
        private static int ApplyAsset(string path,HashSet<string> visited)
        {
            if(!visited.Add(path))return 0;
            var root=PrefabUtility.LoadPrefabContents(path);int applied;List<string> children;
            try
            {
                applied=ApplyCollected(CollectRoot(root,path,true));children=ChildPrefabs(root);
                if(applied>0)
                {
                    if(root.GetComponent<MobileUI>()!=null)SaveCanvas(root,path);
                    else PrefabUtility.SaveAsPrefabAsset(root,path);
                }
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
            foreach(string child in children)applied+=ApplyAsset(child,visited);
            return applied;
        }
        private static void SaveCanvas(GameObject root,string path)
        {
            var ui=root.GetComponent<MobileUI>();var source=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var visible=new List<(GameObject target,bool active)>();
            CanvasGroup previewGroup=null,sourceGroup=null;float alpha=0;bool raycasts=false,interactable=false;
            if(ui!=null&&source!=null)
            {
                var notification=ui.GetComponentInChildren<AchievementNotifications>(true);
                var screens=new List<GameObject>(ui.EditorScreens);
                var settings=ui.GetComponentInChildren<SettingsPanel>(true);
                if(settings!=null)screens.AddRange(new[]{settings.generalPage,settings.soundPage,settings.cameraPage,settings.cloudPage,settings.accountPage}.Where(page=>page!=null).Select(page=>page.gameObject));
                var cloud=ui.GetComponentInChildren<FloodFill.CloudSave.CloudSaveUI>(true);if(cloud!=null)screens.AddRange(cloud.PreviewScreens);
                if(notification!=null&&notification.panel!=null){screens.Add(notification.panel.gameObject);previewGroup=notification.panel;}
                foreach(var screen in screens)
                {
                    string relative=AnimationUtility.CalculateTransformPath(screen.transform,root.transform);
                    var original=source.transform.Find(relative);if(original==null)continue;
                    visible.Add((screen,screen.activeSelf));screen.SetActive(original.gameObject.activeSelf);
                    if(previewGroup!=null&&screen==previewGroup.gameObject)sourceGroup=original.GetComponent<CanvasGroup>();
                }
                if(previewGroup!=null&&sourceGroup!=null)
                {
                    alpha=previewGroup.alpha;raycasts=previewGroup.blocksRaycasts;interactable=previewGroup.interactable;
                    previewGroup.alpha=sourceGroup.alpha;previewGroup.blocksRaycasts=sourceGroup.blocksRaycasts;previewGroup.interactable=sourceGroup.interactable;
                }
            }
            try{PrefabUtility.SaveAsPrefabAsset(root,path);}
            finally
            {
                foreach(var state in visible)if(state.target!=null)state.target.SetActive(state.active);
                if(previewGroup!=null&&sourceGroup!=null){previewGroup.alpha=alpha;previewGroup.blocksRaycasts=raycasts;previewGroup.interactable=interactable;}
            }
        }
        public static int Apply(MobileUI ui)
        {
            if(ui==null||Application.isPlaying)throw new InvalidOperationException("Apply UI changes outside Play Mode.");
            string path=CanvasPath(ui);if(string.IsNullOrEmpty(path))throw new InvalidOperationException("Select an instance of the authored canvas prefab.");
            var stage=PrefabStageUtility.GetCurrentPrefabStage();
            if(stage!=null&&ui.gameObject.scene==stage.scene)
            {
                int count=ApplyCollected(CollectRoot(ui.gameObject,path,true));SaveCanvas(stage.prefabContentsRoot,path);
                count+=ApplyAsset(path,new HashSet<string>());AssetDatabase.SaveAssets();return count;
            }
            // Apply existing outer overrides first, then fresh scene edits, traversing each
            // boundary so intermediate overrides cannot restore an older layout value.
            int applied=ApplyAsset(path,new HashSet<string>());
            if(!EditorUtility.IsPersistent(ui))
            {
                applied+=ApplyCollected(CollectRoot(ui.gameObject,path,false));
                applied+=ApplyAsset(path,new HashSet<string>());
                if(ui!=null&&ui.gameObject.scene.IsValid())EditorSceneManager.MarkSceneDirty(ui.gameObject.scene);
            }
            AssetDatabase.SaveAssets();return applied;
        }
    }
}

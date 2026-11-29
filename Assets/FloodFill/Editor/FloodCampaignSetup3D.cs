using System;
using System.IO;
using System.Linq;
using FloodFill.ThreeD;
using FloodFill.ThreeD.Achievements;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.EditorTools
{
    public static class FloodCampaignSetup3D
    {
        private const string UI="Assets/FloodFill/Prefabs/UI/";
        [MenuItem("Tools/Flood Fill/Campaign/Install Campaign UI")]
        public static void Install()
        {
            var rules=AssetDatabase.LoadAssetAtPath<FloodLevelRules3D>("Assets/FloodFill/Resources/FloodLevelRules.asset");
            if(rules==null)throw new Exception("Existing level rules asset is required.");
            EditorUtility.SetDirty(rules); // Serialize the additive defaults; preserve authored star settings.
            var tile=AssetDatabase.LoadAssetAtPath<GameObject>(UI+"LevelButton.prefab").GetComponent<FloodLevelButton3D>();
            var lockSprite=tile.lockIcon.sprite;
            Edit(UI+"GameSetup.prefab",root=>Setup(root,lockSprite));
            Edit(UI+"MainMenu.prefab",root=>{
                foreach(var action in root.GetComponentsInChildren<FloodFillUIAction3D>(true))if(action.action==FloodFillUIAction.Setup)LockVisual(action.gameObject,lockSprite);
            });
            Edit(UI+"LevelSelectionPanel.prefab",root=>{
                var view=root.GetComponent<FloodLevelSelection3D>();
                if(view.itemsComingSoon!=null)view.itemsComingSoon.SetActive(false);
                foreach(var go in view.itemsLevelContent??Array.Empty<GameObject>())if(go!=null)go.SetActive(true);
            });
            Edit(UI+"Achievements/AchievementNotification.prefab",ConfigureNotification);
            Edit(UI+"FloodFillCanvas.prefab",root=>{
                var ui=root.GetComponent<FloodFillMobileUI3D>();var serialized=new SerializedObject(ui);
                var setup=(GameObject)serialized.FindProperty("setup").objectReferenceValue;
                Setup(setup,lockSprite);
                var actions=setup.GetComponentsInChildren<FloodFillUIAction3D>(true).Where(a=>a.action==FloodFillUIAction.Size).OrderBy(a=>a.index).ToArray();
                var sizes=serialized.FindProperty("sizeButtons");sizes.arraySize=8;
                for(int i=0;i<8;i++)sizes.GetArrayElementAtIndex(i).objectReferenceValue=actions.Single(a=>a.index==i).GetComponent<Button>();
                serialized.ApplyModifiedPropertiesWithoutUndo();
                foreach(var notification in root.GetComponentsInChildren<FloodAchievementNotifications>(true))ConfigureNotification(notification.gameObject);
            });
            AssetDatabase.SaveAssets();
        }
        private static void ConfigureNotification(GameObject root)
        {
            var notice=root.GetComponent<FloodAchievementNotifications>();if(notice==null)return;
            root.SetActive(true);
            notice.body.textWrappingMode=TextWrappingModes.Normal;notice.body.enableAutoSizing=true;notice.body.fontSizeMin=21;notice.body.fontSizeMax=28;
            var rect=notice.body.rectTransform;rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,94);
        }
        private static void Edit(string path,Action<GameObject> change)
        {var root=PrefabUtility.LoadPrefabContents(path);try{change(root);PrefabUtility.SaveAsPrefabAsset(root,path);}finally{PrefabUtility.UnloadPrefabContents(root);}}
        private static void Setup(GameObject root,Sprite lockSprite)
        {
            var actions=root.GetComponentsInChildren<FloodFillUIAction3D>(true);
            var sizes=actions.Where(a=>a.action==FloodFillUIAction.Size).OrderBy(a=>a.index).ToList();
            float center=sizes.Average(a=>((RectTransform)a.transform).anchoredPosition.x);
            if(!sizes.Any(a=>a.index==7))
            {
                var clone=UnityEngine.Object.Instantiate(sizes[0].gameObject,sizes[0].transform.parent);
                clone.name="Size4Button";var action=clone.GetComponent<FloodFillUIAction3D>();action.index=7;action.audioLabel="4";
                clone.GetComponentInChildren<TMP_Text>(true).text="4";sizes.Add(action);
            }
            // Only the size row needs to accommodate an extra choice. Preserve other authored layouts.
            int[] order={7,0,1,2,3,4,5,6};
            for(int i=0;i<8;i++)
            {
                var action=sizes.Single(a=>a.index==order[i]);var rect=(RectTransform)action.transform;
                rect.anchoredPosition=new Vector2(center+(i-3.5f)*113,rect.anchoredPosition.y);rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,105);
                if(action.index==7)LockVisual(action.gameObject,lockSprite);
            }
            foreach(var action in root.GetComponentsInChildren<FloodFillUIAction3D>(true))
            {
                if(action.action==FloodFillUIAction.Difficulty)
                {action.GetComponentInChildren<TMP_Text>(true).text=FloodLevelRules3D.DifficultyName(action.index).ToUpperInvariant();LockVisual(action.gameObject,lockSprite);}
                if(action.action==FloodFillUIAction.Mode&&action.index!=2)LockVisual(action.gameObject,lockSprite);
            }
        }
        private static void LockVisual(GameObject button,Sprite sprite)
        {
            var state=button.GetComponent<FloodContentLockState3D>();if(state==null)state=button.AddComponent<FloodContentLockState3D>();
            state.visuals=button.GetComponent<CanvasGroup>();if(state.visuals==null)state.visuals=button.AddComponent<CanvasGroup>();
            if(state.lockIcon==null)
            {
                var icon=new GameObject("ContentLock",typeof(RectTransform),typeof(Image));icon.layer=button.layer;icon.transform.SetParent(button.transform,false);
                var rect=(RectTransform)icon.transform;rect.anchorMin=rect.anchorMax=new Vector2(1,.5f);rect.pivot=new Vector2(1,.5f);rect.anchoredPosition=new Vector2(-12,0);rect.sizeDelta=new Vector2(24,30);
                var image=icon.GetComponent<Image>();image.sprite=sprite;image.preserveAspect=true;image.raycastTarget=false;state.lockIcon=icon;
            }
            state.SetLocked(false);button.GetComponent<Button>().interactable=true;
        }
        [MenuItem("Tools/Flood Fill/Campaign/Reset Numbered Progress (With Backup)")]
        public static void Reset()
        {
            if(Application.isPlaying){EditorUtility.DisplayDialog("Stop Play Mode","Stop Play Mode before resetting the editor profile.","OK");return;}
            if(!EditorUtility.DisplayDialog("Reset numbered campaign?","Back up and clear numbered completion records, unlocks, cached board definitions and the numbered Continue session for this editor profile? Achievements and power-up inventory are preserved.","Back Up and Reset","Cancel"))return;
            string backup=Path.Combine(Application.persistentDataPath,"campaign-backup-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-ffff"));Directory.CreateDirectory(backup);
            File.WriteAllText(Path.Combine(backup,"catalog.json"),PlayerPrefs.GetString("FloodFill3D.LevelCatalog.v1",""));
            string definitions=Path.Combine(Application.persistentDataPath,"numbered-levels-v1");if(Directory.Exists(definitions))Directory.Move(definitions,Path.Combine(backup,"numbered-levels-v1"));
            if(FloodFillSessionPersistence3D.TryLoad(out var session)&&session.numberedLevel>0)
            {File.Copy(FloodFillSessionPersistence3D.SavePath,Path.Combine(backup,"session.json"));FloodFillSessionPersistence3D.Delete();}
            FloodFillSessionPersistence3D.ClearNumberedDefinitionCache();FloodLevelProgression3D.ResetForDevelopment();
            Debug.Log("Campaign reset. Backup: "+backup);
        }
    }
}

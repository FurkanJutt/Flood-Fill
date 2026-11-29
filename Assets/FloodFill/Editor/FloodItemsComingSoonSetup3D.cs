using System;
using System.IO;
using System.Linq;
using FloodFill.ThreeD;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace FloodFill.EditorTools
{
    public static class FloodItemsComingSoonSetup3D
    {
        public const string Path="Assets/FloodFill/Prefabs/UI/LevelSelectionPanel.prefab";
        [MenuItem("Tools/Flood Fill/UI/Repair Numbered Items UI")]
        public static void Install()
        {
            var root=PrefabUtility.LoadPrefabContents(Path);
            try
            {
                var view=root.GetComponent<FloodLevelSelection3D>();
                // Keep the authored placeholder ready while Items is unavailable.
                if(view.itemsComingSoon==null)
                {
                    var go=new GameObject("ItemsComingSoon",typeof(RectTransform),typeof(TextMeshProUGUI));go.layer=5;go.transform.SetParent(view.grid.parent,false);
                    var rect=(RectTransform)go.transform;rect.anchorMin=rect.anchorMax=new Vector2(.5f,.5f);rect.sizeDelta=new Vector2(760,140);rect.anchoredPosition=Vector2.zero;
                    var text=go.GetComponent<TextMeshProUGUI>();text.font=view.completed.font;text.fontSize=44;text.fontStyle=FontStyles.Bold;text.alignment=TextAlignmentOptions.Center;text.color=new Color(0,.85f,1);text.text="COMING SOON";text.raycastTarget=false;
                    view.itemsComingSoon=go;go.SetActive(false);
                }
                var divider=view.grid.parent.Find("Divider");
                view.itemsLevelContent=new[]{view.grid.gameObject,view.difficulties[0].transform.parent.gameObject,view.completed.transform.parent.gameObject,view.previous.transform.parent.gameObject,divider!=null?divider.gameObject:null}.Where(go=>go!=null).Distinct().ToArray();
                PrefabUtility.SaveAsPrefabAsset(root,Path);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
        private static double deadline;
        public static void VerifyBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Use isolated project.");
            Install();string profile="FloodItemsPreview_"+Guid.NewGuid().ToString("N");PlayerSettings.companyName=profile;PlayerSettings.productName=profile;
            EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
            EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");deadline=EditorApplication.timeSinceStartup+90;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
        }
        private static void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Items preview timeout.");if(!Application.isPlaying)return;
                var ui=UnityEngine.Object.FindAnyObjectByType<FloodFillMobileUI3D>();if(ui==null||!ui.IsBuilt)return;
                ui.ExecuteAuthoredAction(FloodFillUIAction.Levels,0);
                var view=ui.GetComponentInChildren<FloodLevelSelection3D>(true);view.Select(2,0);
                if(!view.itemsComingSoon.activeInHierarchy||view.itemsComingSoon.GetComponent<TMP_Text>().text!="COMING SOON"||view.itemsLevelContent.Any(go=>go.activeSelf))throw new Exception("Items placeholder did not replace the level content.");
                var game=UnityEngine.Object.FindAnyObjectByType<FloodFillGameManager3D>();var state=game.State;view.StartLevel(1);if(game.State!=state||game.IsLoading)throw new Exception("Unavailable Items still starts levels.");
                view.Select(0,0);if(view.itemsComingSoon.activeSelf||!view.grid.gameObject.activeInHierarchy)throw new Exception("Full Grid content did not restore.");
                view.Select(1,0);if(view.itemsComingSoon.activeSelf||!view.grid.gameObject.activeInHierarchy)throw new Exception("Random Shape content did not restore.");
                File.WriteAllText("/tmp/FloodItemsComingSoonVerification.txt","PASS: Items shows COMING SOON, hides its level content and blocks startup; Full Grid and Random Shape content restore normally.");EditorApplication.update-=Tick;EditorApplication.Exit(0);
            }
            catch(Exception e){Debug.LogException(e);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
        }
    }
}

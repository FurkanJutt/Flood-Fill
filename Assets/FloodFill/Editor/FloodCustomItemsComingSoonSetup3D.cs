using System;
using System.IO;
using System.Linq;
using FloodFill.ThreeD;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.EditorTools
{
    public static class FloodCustomItemsComingSoonSetup3D
    {
        public const string SetupPath="Assets/FloodFill/Prefabs/UI/GameSetup.prefab";
        [MenuItem("Tools/Flood Fill/UI/Install Custom Item Coming Soon")]
        public static void Install()
        {
            var setup=PrefabUtility.LoadPrefabContents(SetupPath);
            try
            {
                foreach(var text in setup.GetComponentsInChildren<TMP_Text>(true))
                {
                    if(text.text=="FRUITS"){text.text="ITEM";text.name="ITEM";}
                    if(text.text=="COMING SOON"||text.text=="COMMING SOON")
                    {text.text="COMMING SOON";text.fontSize=44;text.fontStyle=FontStyles.Bold;text.color=new Color(0,.85f,1);text.rectTransform.anchoredPosition=Vector2.zero;text.rectTransform.sizeDelta=new Vector2(800,140);}
                }
                foreach(var binding in setup.GetComponentsInChildren<FloodFillUIAction3D>(true))
                    if(binding.action==FloodFillUIAction.Mode&&binding.index==2){binding.name="ITEMButton";binding.audioLabel="ITEM";}
                PrefabUtility.SaveAsPrefabAsset(setup,SetupPath);
            }
            finally{PrefabUtility.UnloadPrefabContents(setup);}
            var canvas=PrefabUtility.LoadPrefabContents(FloodFillUIPrefabSetup.CanvasPath);
            try
            {
                var ui=canvas.GetComponent<FloodFillMobileUI3D>();var serialized=new SerializedObject(ui);
                var screen=(GameObject)serialized.FindProperty("setup").objectReferenceValue;
                serialized.FindProperty("customDifficultyLabel").objectReferenceValue=screen.GetComponentsInChildren<TMP_Text>(true).First(t=>t.text=="DIFFICULTY").gameObject;
                serialized.FindProperty("customStartButton").objectReferenceValue=screen.GetComponentsInChildren<FloodFillUIAction3D>(true).First(b=>b.action==FloodFillUIAction.StartGame).gameObject;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(canvas,FloodFillUIPrefabSetup.CanvasPath);
            }
            finally{PrefabUtility.UnloadPrefabContents(canvas);}
        }
        private static double deadline;
        public static void VerifyBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Use isolated project.");
            Install();var profile="FloodCustomItem_"+Guid.NewGuid().ToString("N");PlayerSettings.companyName=profile;PlayerSettings.productName=profile;
            EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
            EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");deadline=EditorApplication.timeSinceStartup+90;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
        }
        private static void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Custom Item verification timeout.");if(!Application.isPlaying)return;
                var ui=UnityEngine.Object.FindAnyObjectByType<FloodFillMobileUI3D>();if(ui==null||!ui.IsBuilt)return;
                ui.ExecuteAuthoredAction(FloodFillUIAction.Setup,0);ui.ExecuteAuthoredAction(FloodFillUIAction.Mode,2);
                var serialized=new SerializedObject(ui);var notice=(TMP_Text)serialized.FindProperty("fruitComingSoon").objectReferenceValue;
                var start=(GameObject)serialized.FindProperty("customStartButton").objectReferenceValue;
                var difficulty=(GameObject)serialized.FindProperty("customDifficultyLabel").objectReferenceValue;
                var item=(Button)serialized.FindProperty("modeButtons").GetArrayElementAtIndex(2).objectReferenceValue;
                if(item.GetComponentInChildren<TMP_Text>(true).text!="ITEM"||notice.text!="COMMING SOON"||!notice.gameObject.activeInHierarchy||start.activeSelf||difficulty.activeSelf)throw new Exception("Custom Item placeholder not configured correctly.");
                var game=UnityEngine.Object.FindAnyObjectByType<FloodFillGameManager3D>();var state=game.State;ui.ExecuteAuthoredAction(FloodFillUIAction.StartGame,0);if(game.State!=state||game.IsLoading)throw new Exception("Custom Item still starts games.");
                ui.ExecuteAuthoredAction(FloodFillUIAction.Mode,0);if(notice.gameObject.activeSelf||!start.activeInHierarchy||!difficulty.activeInHierarchy)throw new Exception("Random Shape setup not restored.");
                ui.ExecuteAuthoredAction(FloodFillUIAction.Mode,1);if(notice.gameObject.activeSelf||!start.activeInHierarchy)throw new Exception("Full Grid setup not restored.");
                File.WriteAllText("/tmp/FloodCustomItemsVerification.txt","PASS: FRUITS renamed ITEM; custom Item shows COMMING SOON with setup controls hidden and startup blocked; other custom modes restore normally.");EditorApplication.update-=Tick;EditorApplication.Exit(0);
            }
            catch(Exception e){Debug.LogException(e);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
        }
    }
}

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
    public static class PauseRestartConfirmationSetup
    {
        public static void InstallBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Disposable authoring project required.");
            const string folder="Assets/FloodFill/Prefabs/UI/",path=folder+"PauseRestartConfirmation.prefab";
            var levels=PrefabUtility.LoadPrefabContents(folder+"LevelSelectionPanel.prefab");
            try
            {
                var root=UnityEngine.Object.Instantiate(levels.GetComponent<LevelSelection>().restartPrompt);root.name="PauseRestartConfirmation";
                try
                {
                    foreach(var text in root.GetComponentsInChildren<TMP_Text>(true))if(text.name=="Message")text.text="This will restart the level.\nAre you sure you want to continue?";
                    foreach(var button in root.GetComponentsInChildren<Button>(true))
                    {
                        button.onClick=new Button.ButtonClickedEvent();
                        var binding=button.GetComponent<UIActionBinding>();if(binding==null)binding=button.gameObject.AddComponent<UIActionBinding>();
                        bool confirm=button.name=="Continue";
                        binding.action=confirm?UIAction.ConfirmPauseRestart:UIAction.CancelPauseRestart;binding.audioLabel=confirm?"CONTINUE":"BACK";
                        UnityEventTools.AddPersistentListener(button.onClick,binding.Invoke);
                    }
                    root.SetActive(false);PrefabUtility.SaveAsPrefabAsset(root,path);
                }
                finally{UnityEngine.Object.DestroyImmediate(root);}
            }
            finally{PrefabUtility.UnloadPrefabContents(levels);}
            var canvas=PrefabUtility.LoadPrefabContents(folder+"FloodFillCanvas.prefab");
            try
            {
                var serialized=new SerializedObject(canvas.GetComponent<MobileUI>());
                var field=serialized.FindProperty("pauseRestartConfirmation");
                if(field.objectReferenceValue==null)
                {
                    var safe=(Transform)serialized.FindProperty("safeRoot").objectReferenceValue;
                    var popup=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path),safe);popup.SetActive(false);
                    field.objectReferenceValue=popup;serialized.ApplyModifiedPropertiesWithoutUndo();
                }
                PrefabUtility.SaveAsPrefabAsset(canvas,folder+"FloodFillCanvas.prefab");
            }
            finally{PrefabUtility.UnloadPrefabContents(canvas);}
            AssetDatabase.SaveAssets();EditorApplication.Exit(0);
        }
    }
}

using System;
using FloodFill.ThreeD;
using UnityEditor;
using UnityEngine;
namespace FloodFill.EditorTools
{
    public static class RestartPromptMotionSetup
    {
        public static void InstallBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Disposable project required.");
            const string path="Assets/FloodFill/Prefabs/UI/LevelSelectionPanel.prefab";
            var root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                var levels=root.GetComponent<LevelSelection>();var motion=levels.restartPrompt.GetComponent<PromptMotion>();
                if(motion==null)motion=levels.restartPrompt.AddComponent<PromptMotion>();motion.card=levels.restartCard;
                PrefabUtility.SaveAsPrefabAsset(root,path);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
            AssetDatabase.SaveAssets();EditorApplication.Exit(0);
        }
    }
}

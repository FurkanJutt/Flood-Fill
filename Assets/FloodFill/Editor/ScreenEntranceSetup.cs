using System;
using FloodFill.ThreeD;
using UnityEditor;
using UnityEngine;
namespace FloodFill.EditorTools
{
    public static class ScreenEntranceSetup
    {
        public static void InstallLevelRowsBatch()=>Install(new[]{"LevelSelectionPanel"});
        public static void InstallSettingsBatch()=>Install(new[]{"Settings"});
        public static void InstallBatch()=>Install(new[]{"GameSetup","LevelSelectionPanel","Achievements/AchievementScreen","Settings"});
        static void Install(string[] names)
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Disposable project required.");
            foreach(var name in names)
            {
                string path="Assets/FloodFill/Prefabs/UI/"+name+".prefab";var root=PrefabUtility.LoadPrefabContents(path);
                try
                {
                    if(name=="Settings")
                    {
                        var staggered=root.GetComponent<ScreenEntrance>();if(staggered!=null)UnityEngine.Object.DestroyImmediate(staggered);
                        var motion=root.GetComponent<PromptMotion>();if(motion==null)motion=root.AddComponent<PromptMotion>();
                        // Animate the screen root so fitted content and nested prefab overrides
                        // (including Development Tools) all move together without layout edits.
                        motion.card=(RectTransform)root.transform;
                    }
                    else
                    {
                        var entrance=root.GetComponent<ScreenEntrance>();if(entrance==null)entrance=root.AddComponent<ScreenEntrance>();
                        entrance.collectOnOpen=true;entrance.topToBottom=true;entrance.popDuration=.24f;entrance.stagger=.035f;
                        if(name=="LevelSelectionPanel")entrance.rowGroup=root.GetComponent<LevelSelection>().grid;
                    }
                    PrefabUtility.SaveAsPrefabAsset(root,path);
                }
                finally{PrefabUtility.UnloadPrefabContents(root);}
            }
            AssetDatabase.SaveAssets();EditorApplication.Exit(0);
        }
    }
}

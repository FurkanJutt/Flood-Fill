using System;
using FloodFill.ThreeD;
using UnityEditor;
using UnityEngine;
namespace FloodFill.EditorTools
{
    public static class ScreenEntranceSetup
    {
        public static void InstallBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Disposable project required.");
            foreach(var name in new[]{"GameSetup","LevelSelectionPanel","Achievements/AchievementScreen"})
            {
                string path="Assets/FloodFill/Prefabs/UI/"+name+".prefab";var root=PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var entrance=root.GetComponent<ScreenEntrance>();if(entrance==null)entrance=root.AddComponent<ScreenEntrance>();
                    entrance.collectOnOpen=true;entrance.topToBottom=true;entrance.popDuration=.24f;entrance.stagger=.035f;
                    PrefabUtility.SaveAsPrefabAsset(root,path);
                }
                finally{PrefabUtility.UnloadPrefabContents(root);}
            }
            AssetDatabase.SaveAssets();EditorApplication.Exit(0);
        }
    }
}

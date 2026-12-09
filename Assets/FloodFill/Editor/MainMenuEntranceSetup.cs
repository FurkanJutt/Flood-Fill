using System;
using System.Collections.Generic;
using FloodFill.ThreeD;
using FloodFill.ThreeD.Economy;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.EditorTools
{
    public static class MainMenuEntranceSetup
    {
        public static void InstallBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Disposable authoring project required.");
            const string path="Assets/FloodFill/Prefabs/UI/MainMenu.prefab";
            var root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                var motion=root.GetComponent<MainMenuEntrance>();if(motion==null)motion=root.AddComponent<MainMenuEntrance>();
                var elements=new List<Transform>();foreach(Transform child in root.transform)Collect(child,elements);
                motion.elements=elements.ToArray();PrefabUtility.SaveAsPrefabAsset(root,path);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
            AssetDatabase.SaveAssets();EditorApplication.Exit(0);
        }
        static void Collect(Transform target,List<Transform> elements)
        {
            bool container=target.GetComponent<UIFit>()!=null||target.GetComponent<LayoutGroup>()!=null||target.GetComponent<CurrencyDisplay>()!=null;
            if(!container&&(target.GetComponent<Selectable>()!=null||target.GetComponent<Graphic>()!=null)){elements.Add(target);return;}
            foreach(Transform child in target)Collect(child,elements);
        }
    }
}

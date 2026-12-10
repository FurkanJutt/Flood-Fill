using System;
using FloodFill.PlatformServices;
using UnityEditor;
using UnityEngine;

namespace FloodFill.EditorTools
{
    public static class GooglePlayGamesSetup
    {
        public static void AuthorPrefabBatch()
        {
            if (!Application.isBatchMode || !Application.dataPath.Contains("/tmp/")) throw new InvalidOperationException("Disposable authoring project required.");
            const string path = "Assets/FloodFill/GooglePlayGames/Resources/GooglePlayGamesManager.prefab";
            var root = new GameObject("GooglePlayGamesManager");
            try { root.AddComponent<GooglePlayGamesManager>(); PrefabUtility.SaveAsPrefabAsset(root, path); }
            finally { UnityEngine.Object.DestroyImmediate(root); }
            AssetDatabase.SaveAssets();
            Debug.Log("[PlayGamesAuth] Authored persistent manager prefab. Startup bootstrap covers SplashScreen and direct game scene starts without changing either scene or build order.");
            EditorApplication.Exit(0);
        }
    }
}

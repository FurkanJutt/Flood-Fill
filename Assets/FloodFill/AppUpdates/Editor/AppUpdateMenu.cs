using UnityEditor;
using UnityEngine;
namespace FloodFill.AppUpdates.Editor
{
    public sealed class AppUpdateMenu:EditorWindow
    {
        UnityEditor.Editor inspector;
        [MenuItem("Tools/Flood Fill/App Update Menu")]
        static void Open()=>GetWindow<AppUpdateMenu>("Application Updates");
        void OnGUI()
        {
            var asset=AppUpdateConfiguration.Asset;if(asset==null){EditorGUILayout.HelpBox("Application Update configuration is missing.",MessageType.Error);return;}
            if(inspector==null)inspector=UnityEditor.Editor.CreateEditor(asset);inspector.OnInspectorGUI();
            EditorGUILayout.HelpBox("Availability comes from Google Play. Editor previews never call Google Play or change player data. Startup checking runs alongside the splash; it never holds scene activation.",MessageType.Info);
        }
        void OnDisable(){if(inspector!=null)DestroyImmediate(inspector);}
    }
}

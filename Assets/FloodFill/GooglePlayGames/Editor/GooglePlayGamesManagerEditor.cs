using FloodFill.PlatformServices;
using UnityEditor;
using UnityEngine;

namespace FloodFill.EditorTools
{
    [CustomEditor(typeof(GooglePlayGamesManager))]
    public sealed class GooglePlayGamesManagerEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var manager = (GooglePlayGamesManager)target;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Authentication", manager.State.ToString());
            EditorGUILayout.LabelField("Native request pending", manager.IsAuthenticationInProgress.ToString());
            EditorGUILayout.HelpBox(manager.LastDiagnostic, MessageType.Info);
            using (new EditorGUI.DisabledScope(!Application.isPlaying || !manager.CanManuallyAuthenticate))
                if (GUILayout.Button("Retry Authentication")) manager.ManuallyAuthenticate();
            EditorGUILayout.HelpBox("The Unity Editor never authenticates or fakes a Google player. Test real authentication on a signed Android APK. No Development Build is required.", MessageType.None);
            if (Application.isPlaying) Repaint();
        }
    }
}

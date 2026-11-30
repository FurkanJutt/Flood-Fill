using FloodFill.ThreeD;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace FloodFill.EditorTools
{
    [CustomEditor(typeof(FloodFillUIState3D)), CanEditMultipleObjects]
    public sealed class FloodFillUIState3DEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            using (new EditorGUI.DisabledScope(true))
                EditorGUILayout.PropertyField(serializedObject.FindProperty("m_Script"));
            DrawState("normalSprite", "normalOverrideSize", "normalSize", "normalOverridePixelsPerUnit", "normalPixelsPerUnitMultiplier");
            EditorGUILayout.Space();
            DrawState("selectedSprite", "selectedOverrideSize", "selectedSize", "selectedOverridePixelsPerUnit", "selectedPixelsPerUnitMultiplier");
            EditorGUILayout.Space();
            EditorGUILayout.PropertyField(serializedObject.FindProperty("normalColor"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("selectedColor"));
            EditorGUILayout.Space();
            EditorGUILayout.PropertyField(serializedObject.FindProperty("disabledSprite"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("disabledColor"));
            serializedObject.ApplyModifiedProperties();
            EditorGUILayout.Space();
            if (GUILayout.Button("Swap Sprite"))
            {
                foreach (var item in targets)
                {
                    var state = (FloodFillUIState3D)item;
                    var image = state.GetComponent<Image>();
                    var rect = image.rectTransform;
                    Undo.RecordObjects(new Object[] {state, image, rect}, "Swap UI Sprite");
                    state.SwapSprite();
                    image.SetAllDirty();
                    EditorUtility.SetDirty(image);
                    EditorUtility.SetDirty(rect);
                    if (PrefabUtility.IsPartOfPrefabInstance(image))
                    {
                        PrefabUtility.RecordPrefabInstancePropertyModifications(image);
                        PrefabUtility.RecordPrefabInstancePropertyModifications(rect);
                    }
                }
                Canvas.ForceUpdateCanvases();
                EditorApplication.QueuePlayerLoopUpdate();
                SceneView.RepaintAll();
                UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
            }
        }

        private void DrawState(string spriteName, string overrideName, string sizeName, string pixelsOverrideName, string pixelsName)
        {
            EditorGUILayout.PropertyField(serializedObject.FindProperty(spriteName));
            using (new EditorGUI.IndentLevelScope())
            {
                SerializedProperty enabled = serializedObject.FindProperty(overrideName);
                EditorGUILayout.PropertyField(enabled, new GUIContent("Override Size"));
                if (enabled.boolValue || enabled.hasMultipleDifferentValues)
                {
                    using (new EditorGUI.IndentLevelScope())
                    {
                        SerializedProperty size = serializedObject.FindProperty(sizeName);
                        EditorGUILayout.PropertyField(size.FindPropertyRelative("x"), new GUIContent("Width"));
                        EditorGUILayout.PropertyField(size.FindPropertyRelative("y"), new GUIContent("Height"));
                    }
                }
                SerializedProperty pixelsEnabled = serializedObject.FindProperty(pixelsOverrideName);
                EditorGUILayout.PropertyField(pixelsEnabled, new GUIContent("Override Pixels Per Unit"));
                if (pixelsEnabled.boolValue || pixelsEnabled.hasMultipleDifferentValues)
                {
                    using (new EditorGUI.IndentLevelScope())
                        EditorGUILayout.PropertyField(serializedObject.FindProperty(pixelsName), new GUIContent("Pixels Per Unit Multiplier"));
                    var sprite = serializedObject.FindProperty(spriteName);
                    if (!sprite.hasMultipleDifferentValues && sprite.objectReferenceValue is Sprite selectedSprite && selectedSprite.border.sqrMagnitude == 0)
                        EditorGUILayout.HelpBox("This sprite has no borders. Pixels Per Unit changes sliced borders or tiled images; it does not resize a Simple image.", MessageType.Info);
                }
            }
        }
    }
}

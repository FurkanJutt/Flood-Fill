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
            var type = serializedObject.FindProperty("uiType");
            EditorGUILayout.PropertyField(type, new GUIContent("UI Type"));
            bool button = !type.hasMultipleDifferentValues && type.enumValueIndex == (int)FloodFillUIState3D.UIType.Button;
            bool slider = !type.hasMultipleDifferentValues && type.enumValueIndex == (int)FloodFillUIState3D.UIType.Slider;
            if (slider)
            {
                var enabled = serializedObject.FindProperty("sliderOverridePixelsPerUnit");
                EditorGUILayout.PropertyField(enabled, new GUIContent("Override Pixels Per Unit"));
                if (enabled.boolValue || enabled.hasMultipleDifferentValues)
                {
                    using (new EditorGUI.IndentLevelScope())
                        EditorGUILayout.PropertyField(serializedObject.FindProperty("sliderPixelsPerUnitMultiplier"), new GUIContent("Pixels Per Unit Multiplier"));
                }
                if (enabled.boolValue && !enabled.hasMultipleDifferentValues)
                    EditorGUILayout.HelpBox("Bordered horizontal/vertical fills use sliced end caps. Increase Pixels Per Unit to shorten the caps; Preview Changes applies it immediately.", MessageType.Info);
            }
            else if (button)
            {
                DrawState("normalSprite", "normalOverrideSize", "normalSize", "normalOverridePixelsPerUnit", "normalPixelsPerUnitMultiplier");
                EditorGUILayout.Space();
                DrawState("selectedSprite", "selectedOverrideSize", "selectedSize", "selectedOverridePixelsPerUnit", "selectedPixelsPerUnitMultiplier");
                EditorGUILayout.Space();
                EditorGUILayout.PropertyField(serializedObject.FindProperty("normalColor"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("selectedColor"));
                EditorGUILayout.Space();
                EditorGUILayout.PropertyField(serializedObject.FindProperty("disabledSprite"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("disabledColor"));
            }
            if (serializedObject.ApplyModifiedProperties()) ApplyPreview(false);
            if (slider)
            {
                EditorGUILayout.Space();
                if (GUILayout.Button("Preview Changes")) ApplyPreview(false);
            }
            if (button)
            {
                EditorGUILayout.Space();
                if (GUILayout.Button("Swap Sprite")) ApplyPreview(true);
            }
        }

        private void ApplyPreview(bool swap)
        {
            foreach (var item in targets)
            {
                var state = (FloodFillUIState3D)item;
                if (!swap && state.uiType != FloodFillUIState3D.UIType.Slider) continue;
                var image = state.GetComponent<Image>();
                var rect = image.rectTransform;
                Undo.RecordObjects(new Object[] {state, image, rect}, swap ? "Swap UI Sprite" : "Apply Slider Pixels Per Unit");
                if (swap) state.SwapSprite(); else state.Apply(false);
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

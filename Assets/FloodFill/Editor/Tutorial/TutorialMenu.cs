using System;
using System.IO;
using FloodFill.ThreeD;
using FloodFill.ThreeD.Tutorial;
using FloodFill.ThreeD.PowerUps;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace FloodFill.EditorTools
{
    public sealed class TutorialMenu:EditorWindow
    {
        int lesson=1, textLesson=1, textStep;Vector2 scroll;bool advanced;string editingKey,draft;
        [MenuItem("Tools/Flood Fill/Tutorial/Tutorial Menu")]
        public static void Open()=>GetWindow<TutorialMenu>("Tutorial Menu");
        void DrawStepText(TutorialConfiguration config)
        {
            EditorGUILayout.LabelField("Tutorial step text",EditorStyles.boldLabel);
            textLesson=EditorGUILayout.Popup("Tutorial level",textLesson-1,new[]{"1 · Basics","2 · Color Blast","3 · Smart Hint","4 · Color Merge","5 · Undo","6 · Auto Solver"})+1;
            var ids=TutorialConfiguration.StepIds(textLesson);
            textStep=Mathf.Clamp(textStep,0,ids.Length-1);
            var labels=Array.ConvertAll(ids,id=>ObjectNames.NicifyVariableName(id.Replace('-', ' ')));
            textStep=EditorGUILayout.Popup("Step",textStep,labels);
            string id=ids[textStep],key=textLesson+":"+id;
            string fallback=config.DefaultInstruction(textLesson,id);
            string current=config.Instruction(textLesson,id,fallback);
            if(editingKey!=key){editingKey=key;draft=current;}
            draft=EditorGUILayout.TextArea(draft,EditorStyles.textArea,GUILayout.MinHeight(100));
            using(new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(draft)||draft==current))
                if(GUILayout.Button("Save Text"))
                {
                    Undo.RecordObject(config,"Edit tutorial step text");
                    var rules=new System.Collections.Generic.List<TutorialStepRule>(config.steps??Array.Empty<TutorialStepRule>());
                    var rule=rules.Find(r=>r.lesson==textLesson&&r.id==id);
                    if(rule==null){rule=new TutorialStepRule{lesson=textLesson,id=id};rules.Insert(0,rule);}
                    else {rules.Remove(rule);rules.Insert(0,rule);}
                    rule.instruction=draft;config.steps=rules.ToArray();EditorUtility.SetDirty(config);AssetDatabase.SaveAssetIfDirty(config);
                }
            EditorGUILayout.HelpBox("Select a level and step, edit its text, then Save Text. Preview it with Tools → Flood Fill → Tutorial → Play Tutorial. Step order and gameplay stay unchanged.",MessageType.Info);
            EditorGUILayout.Space();
        }
        void OnGUI()
        {
            scroll=EditorGUILayout.BeginScrollView(scroll);
            var config=Resources.Load<TutorialConfiguration>("FloodTutorial");
            EditorGUILayout.HelpBox("Configuration uses the real numbered Full Grid/Easy identities. Development launch and reset commands below only operate on an explicitly isolated profile.",MessageType.Info);
            if(config!=null)
            {
                DrawStepText(config);
                advanced=EditorGUILayout.Foldout(advanced,"Advanced configuration",true);
                if(advanced)
                {
                var serialized=new SerializedObject(config);serialized.Update();EditorGUILayout.PropertyField(serialized.FindProperty("definitionVersion"));
                foreach(string key in new[]{"reminderSeconds","independentHintSeconds","guidanceCooldown","solverSuggestionSeconds","solverGuidanceSeconds","handDuration","transitionDuration","lessons","steps"})EditorGUILayout.PropertyField(serialized.FindProperty(key),true);
                serialized.ApplyModifiedProperties();
                if(GUILayout.Button("Validate Authored Definitions"))
                {
                    try{for(int i=1;i<=6;i++)config.Definition(i,new Color[]{Color.green,Color.magenta,Color.yellow,new Color(1,.5f,0),Color.blue,Color.cyan});Debug.Log("Six teaching definitions, witnesses and goals validated.");}
                    catch(Exception e){Debug.LogException(e);}
                }
                }
            }
            if(TutorialPlaySession.IsPreviewActive)
            {
                EditorGUILayout.HelpBox("Tutorial Preview uses a temporary profile. Leaving for the menu or Levels returns to your previous profile. Your progress is backed up before each preview.",MessageType.Info);
                if(GUILayout.Button("End Preview and Return to Game"))TutorialPlaySession.ReturnToGame();
            }
            EditorGUILayout.LabelField("Introduction levels", "Blast 2 · Hint 3 · Merge 4 · Undo 5 · Solver 6");
            EditorGUILayout.LabelField("Demo allowance", "One successful free demonstration per new lesson/attempt");
            EditorGUILayout.Space();EditorGUILayout.LabelField("Isolated development testing",EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Selected profile",string.IsNullOrEmpty(ProfilePaths.EditorTestRoot)?"Real profile (test actions unavailable)":ProfilePaths.EditorTestRoot);
            lesson=EditorGUILayout.IntSlider("Lesson",lesson,1,6);
            using(new EditorGUI.DisabledScope(Application.isPlaying))
            {
                if(GUILayout.Button("Create Fresh Disposable Profile"))
                {string root=Path.Combine(ProfilePaths.TestBase,"tutorial-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);ProfilePaths.SetEditorTestRoot(root);PowerUpInventory.ResetCacheForVerification();LevelProgression.ClearProfileCache();EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");}
                if(GUILayout.Button("Return to Real Profile")){ProfilePaths.SetEditorTestRoot(null);PowerUpInventory.ResetCacheForVerification();LevelProgression.ClearProfileCache();}
            }
            bool isolated=ProfilePaths.IsIsolatedRoot(ProfilePaths.EditorTestRoot);
            using(new EditorGUI.DisabledScope(!isolated))
            {
                if(GUILayout.Button("Inspect Saved Tutorial State"))
                {string path=Path.Combine(ProfilePaths.EditorTestRoot,"flood-fill-3d-session-v1.json");Debug.Log(File.Exists(path)?JsonUtility.ToJson(JsonUtility.FromJson<SessionSaveData>(File.ReadAllText(path)).tutorial,true):"No checkpoint; a durable launch intent may be pending in the inventory profile.");}
                if(GUILayout.Button("Simulate Zero Permanent Inventory"))
                {var data=PowerUpInventory.ReadIsolatedTestProfile(ProfilePaths.EditorTestRoot);PowerUpInventory.SaveIsolatedTestProfile(ProfilePaths.EditorTestRoot,data.economy,new int[5],out var error);if(error!=null)Debug.LogWarning(error);}
                using(new EditorGUI.DisabledScope(!Application.isPlaying))
                {
                    if(GUILayout.Button("Start Selected Lesson (Isolated Practice)")){var t=TutorialManager.Instance;if(t!=null){t.LaunchForTesting(lesson);}}
                    if(GUILayout.Button("Force Current Step Reminder / Idle Hint"))TutorialManager.Instance?.ForceReminder();
                    if(GUILayout.Button("Checkpoint and Resume Committed Tutorial")){var t=TutorialManager.Instance;t.game.CheckpointTutorial();t.game.ContinueSavedGame();t.ui.EnterTutorialHUD();}
                }
                using(new EditorGUI.DisabledScope(Application.isPlaying))
                {
                    if(GUILayout.Button("Reset This Tutorial Test Profile Only")&&EditorUtility.DisplayDialog("Reset disposable tutorial profile?",ProfilePaths.EditorTestRoot,"Reset","Back"))
                    {string root=ProfilePaths.EditorTestRoot;if(Directory.Exists(root))Directory.Delete(root,true);Directory.CreateDirectory(root);PlayerPrefs.DeleteKey(ProfilePaths.Key("FloodFill3D.LevelCatalog.v1"));PowerUpInventory.ResetCacheForVerification();SessionPersistence.ClearNumberedDefinitionCache();LevelProgression.ClearProfileCache();}
                }
            }
            var owner=TutorialManager.Instance;if(owner!=null&&owner.Active){EditorGUILayout.Space();EditorGUILayout.LabelField("Live semantic step (read-only)",owner.State.step);EditorGUILayout.TextArea(JsonUtility.ToJson(owner.State,true));}
            EditorGUILayout.EndScrollView();
        }
    }
}

using System;
using System.Linq;
using FloodFill.ThreeD;
using UnityEditor;
using UnityEngine;
namespace FloodFill.EditorTools
{
    public static class ScreenEntranceSetup
    {
        public static void InstallGameplayHudBatch()=>Install(new[]{"GameplayHUD"});
        public static void InstallPanelButtonsBatch()=>Install(new[]{"HowToPlay","PauseMenu"});
        public static void RepairBackdropBatch()=>Install(new[]{"Settings","PauseMenu","HowToPlay"});
        public static void InstallAutoSolverPromptBatch()=>Install(new[]{"AutoSolverConfirmation"});
        public static void InstallPauseBatch()=>Install(new[]{"PauseMenu"});
        public static void InstallHelpAndQuitBatch()=>Install(new[]{"HowToPlay","HomeConfirmation"});
        public static void InstallLevelRowsBatch()=>Install(new[]{"LevelSelectionPanel"});
        public static void InstallSettingsBatch()=>Install(new[]{"Settings"});
        public static void InstallBatch()=>Install(new[]{"GameSetup","LevelSelectionPanel","Achievements/AchievementScreen","Settings","HowToPlay","HomeConfirmation","PauseMenu","AutoSolverConfirmation"});
        static void Install(string[] names)
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Disposable project required.");
            foreach(var name in names)
            {
                string path="Assets/FloodFill/Prefabs/UI/"+name+".prefab";var root=PrefabUtility.LoadPrefabContents(path);
                try
                {
                    if(name=="Settings"||name=="HowToPlay"||name=="HomeConfirmation"||name=="PauseMenu"||name=="AutoSolverConfirmation")
                    {
                        var staggered=root.GetComponent<ScreenEntrance>();if(staggered!=null)UnityEngine.Object.DestroyImmediate(staggered);
                        var motion=root.GetComponent<PromptMotion>();if(motion==null)motion=root.AddComponent<PromptMotion>();
                        // Keep the full-screen backdrop stationary. Content contains every
                        // panel control, including nested Canvas prefab overrides.
                        motion.card=(name=="HomeConfirmation"||name=="AutoSolverConfirmation")?root.GetComponentsInChildren<RectTransform>(true).Single(t=>t.name=="Card"):(RectTransform)root.transform.Find("Content");
                        if(name=="HowToPlay"||name=="PauseMenu"||name=="Settings")
                        {
                            motion.buttonElements=root.GetComponentsInChildren<UnityEngine.UI.Button>(true)
                                .OrderByDescending(b=>b.transform.position.y).ThenBy(b=>b.transform.position.x).Select(b=>b.transform).ToArray();
                            motion.buttonPopDuration=.16f;motion.buttonStagger=.035f;
                            if(name=="Settings")ConfigureSettingsGroups(motion);
                        }
                    }
                    else
                    {
                        var entrance=root.GetComponent<ScreenEntrance>();if(entrance==null)entrance=root.AddComponent<ScreenEntrance>();
                        entrance.collectOnOpen=name!="GameplayHUD";entrance.topToBottom=true;entrance.popDuration=.24f;entrance.stagger=.035f;
                        // Animate complete HUD controls, preserving their internal layouts
                        // and allowing child icon attention animations to keep running.
                        if(name=="GameplayHUD")entrance.elements=root.transform.Find("Content").Cast<Transform>().ToArray();
                        if(name=="LevelSelectionPanel")entrance.rowGroup=root.GetComponent<LevelSelection>().grid;
                    }
                    PrefabUtility.SaveAsPrefabAsset(root,path);
                }
                finally{PrefabUtility.UnloadPrefabContents(root);}
            }
            if(names.Contains("Settings"))
            {
                // Settings also has a Development Tools button added by the Canvas
                // prefab. Include that instance override in the same sequence.
                const string path="Assets/FloodFill/Prefabs/UI/FloodFillCanvas.prefab";
                var canvas=PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var settings=canvas.GetComponentsInChildren<PromptMotion>(true).Single(m=>m.name=="Settings");
                    if(settings.GetComponent<SettingsPanel>()!=null)ConfigureSettingsGroups(settings);
                    else settings.buttonElements=settings.GetComponentsInChildren<UnityEngine.UI.Button>(true)
                        .OrderByDescending(b=>b.transform.position.y).ThenBy(b=>b.transform.position.x).Select(b=>b.transform).ToArray();
                    PrefabUtility.SaveAsPrefabAsset(canvas,path);
                }
                finally{PrefabUtility.UnloadPrefabContents(canvas);}
            }
            AssetDatabase.SaveAssets();EditorApplication.Exit(0);
        }
        static void ConfigureSettingsGroups(PromptMotion motion)
        {
            var panel=motion.GetComponent<SettingsPanel>();
            if(panel!=null)
            {
                motion.componentGroups=panel.generalRows.Select(t=>new PromptMotion.ComponentGroup{label=t.name,elements=new Transform[]{t}}).ToArray();
                motion.buttonElements=motion.GetComponentsInChildren<UIActionBinding>(true).Where(b=>b.action==UIAction.SettingsBack).Select(b=>b.transform).ToArray();return;
            }
            var content=motion.card;
            var groups=new System.Collections.Generic.List<PromptMotion.ComponentGroup>();
            foreach(var name in new[]{"ShowCurrentBlockOption","MASTER VOLUME","MUSIC VOLUME","SOUND EFFECTS","MUSIC ENABLED","SOUND EFFECTS ENABLED"})
            {
                var title=content.Find(name);
                if(title==null)throw new Exception("Missing settings component: "+name);
                var slider=content.Find(name+" Slider");
                var elements=slider==null?new[]{title}:content.Cast<Transform>().Where(t=>t==slider||Mathf.Abs(((RectTransform)t).anchoredPosition.y-((RectTransform)title).anchoredPosition.y)<.01f).ToArray();
                groups.Add(new PromptMotion.ComponentGroup{label=name,elements=elements});
            }
            motion.componentGroups=groups.ToArray();
        }
    }
}

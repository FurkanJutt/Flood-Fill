using System;
using System.IO;
using System.Linq;
using FloodFill.ThreeD;
using FloodFill.ThreeD.PowerUps;
using FloodFill.ThreeD.Economy;
using FloodFill.ThreeD.Achievements;
using FloodFill.ThreeD.Tutorial;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.EditorTools
{
    public static class ColorMergeSetup
    {
        const string UI="Assets/FloodFill/Prefabs/UI/";
        public static void ApplyBatch(){Apply();EditorApplication.Exit(0);}
        [MenuItem("Tools/Flood Fill/Power-Ups/Update Color Merge Assets")]
        public static void Apply()
        {
            var icon=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Images/Spritesheets/icon_merge_white_2048.png");
            var achievement=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Images/Spritesheets/achievement_merge_1024.png");
            if(icon==null||achievement==null)throw new Exception("The supplied Color Merge sprites must be imported as sprites.");
            var settings=Resources.Load<PowerUpSettings>("FloodPowerUps");if(settings.colorMergeIcon!=null)icon=settings.colorMergeIcon;settings.colorMergeIcon=icon;settings.colorMerge.moveCost=0;settings.colorMerge.startingQuantity=3;EditorUtility.SetDirty(settings);
            var economy=Resources.Load<EconomyConfig>("FloodEconomy");economy.values.coinPrices[0]=200;economy.values.diamondPrices[0]=10;economy.values.startingStock[0]=3;
            economy.values.futureAds.mergeReward=1;economy.values.futureAds.individualDailyLimits[0]=3;EditorUtility.SetDirty(economy);
            var visuals=Resources.Load<EconomyVisuals>("FloodEconomyVisuals");visuals.powerUps[0]=icon;EditorUtility.SetDirty(visuals);
            Edit("PowerUpBar.prefab",root=>
            {
                var bar=root.GetComponent<PowerUpBar>();
                bar.buttons[2].transform.SetSiblingIndex(0);bar.buttons[1].transform.SetSiblingIndex(1);bar.buttons[0].transform.SetSiblingIndex(2);
                bar.buttons[0].name="COLOR MERGE";bar.names[0].text="COLOR MERGE";
                bar.iconStates[0].normalSprite=bar.iconStates[0].selectedSprite=bar.iconStates[0].disabledSprite=icon;bar.iconStates[0].Apply(false);
            });
            var database=AssetDatabase.LoadAssetAtPath<AchievementDatabase>("Assets/FloodFill/Achievements/FloodAchievementDatabase.asset");
            foreach(var asset in database.definitions)
            {
                if(asset==null)continue;
                var d=asset.definition;
                if(d.tiers.Any(t=>d.Filters(t).powerKind==0))
                {
                    asset.icon=achievement;
                    if(!d.enabled&&d.disabledReason?.StartsWith("Supply unavailable")==true){d.enabled=true;d.disabledReason="";}
                    EditorUtility.SetDirty(asset);
                }
            }
            Edit("Economy/PowerUpReplenishment.prefab",root=>
            {
                var picture=root.GetComponentsInChildren<Image>(true).Single(i=>i.name=="PowerIcon");picture.sprite=icon;
                var buttons=root.GetComponentsInChildren<Button>(true);
                buttons.Single(b=>b.name=="BuyCoins").GetComponentInChildren<TMP_Text>(true).text="200";
                buttons.Single(b=>b.name=="BuyDiamonds").GetComponentInChildren<TMP_Text>(true).text="10";
            });
            AuthorTutorial();
            Edit("HowToPlay.prefab",root=>
            {
                var links=root.GetComponentInChildren<TutorialLessonLinks>(true);if(links==null)return;
                for(int i=0;i<links.buttons.Length;i++)links.buttons[i].GetComponentInChildren<TMP_Text>().text=(i+1)+" · "+Resources.Load<TutorialConfiguration>("FloodTutorial").lessons[i].title.ToUpperInvariant();
            });
            if(AssetDatabase.LoadAssetAtPath<GameObject>(UI+"ColorMergeConfirmation.prefab")==null)
            {
                var prompt=PrefabUtility.LoadPrefabContents(UI+"HomeConfirmation.prefab");
                try
                {
                    prompt.name="ColorMergeConfirmation";
                    foreach(var label in prompt.GetComponentsInChildren<TMP_Text>(true))
                    {if(label.text.Contains("QUIT TO HOME"))label.text="COLOR MERGE";else if(label.text.StartsWith("Are you sure")){label.name="Message";label.text="Merge all source blocks into the destination color?";}else if(label.text=="BACK")label.text="CANCEL";}
                    foreach(var action in prompt.GetComponentsInChildren<UIActionBinding>(true))
                    {if(action.action==UIAction.ConfirmHome)action.action=UIAction.ConfirmColorMerge;else if(action.action==UIAction.CancelHome)action.action=UIAction.CancelColorMerge;}
                    foreach(var gate in prompt.GetComponentsInChildren<TutorialNavigationGate>(true))UnityEngine.Object.DestroyImmediate(gate);
                    prompt.SetActive(false);PrefabUtility.SaveAsPrefabAsset(prompt,UI+"ColorMergeConfirmation.prefab");
                }
                finally{PrefabUtility.UnloadPrefabContents(prompt);}
            }
            Edit("FloodFillCanvas.prefab",root=>
            {
                var mobile=root.GetComponent<MobileUI>();var so=new SerializedObject(mobile);
                var hud=(GameObject)so.FindProperty("hud").objectReferenceValue;
                var prompt=hud.transform.Find("ColorMergeConfirmation");
                if(prompt==null)prompt=((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(UI+"ColorMergeConfirmation.prefab"),hud.transform)).transform;
                prompt.gameObject.SetActive(false);
                so.FindProperty("colorMergeConfirmation").objectReferenceValue=prompt.gameObject;
                so.FindProperty("colorMergeQuestion").objectReferenceValue=prompt.GetComponentsInChildren<TMP_Text>(true).Single(t=>t.name=="Message");so.ApplyModifiedPropertiesWithoutUndo();
            });
            AssetDatabase.SaveAssets();Debug.Log("Color Merge assets updated; all existing object GUIDs and numeric power slots retained.");
        }
        static void AuthorTutorial()
        {
            var config=Resources.Load<TutorialConfiguration>("FloodTutorial");
            if(config.definitionVersion>=3)return;
            const string previous="Assets/FloodFill/Resources/FloodTutorialV2.asset";
            if(!File.Exists(previous))AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(config),previous);
            var oldMerge=JsonUtility.FromJson<TutorialLesson>(JsonUtility.ToJson(config.lessons[1]));
            var blast=JsonUtility.FromJson<TutorialLesson>(JsonUtility.ToJson(config.lessons[3]));
            blast.level=2;blast.title="Color Blast";
            foreach(var goal in blast.goals)goal.id=goal.id.Replace(".4.",".2.");
            oldMerge.level=4;oldMerge.title="Color Merge";oldMerge.color=oldMerge.colors[60];oldMerge.mergeColor=oldMerge.colors.First(c=>c>=0&&c!=oldMerge.color);
            oldMerge.introduction="Color Merge changes every block of one color across the entire puzzle, including disconnected groups and hidden sides. Select a source, select another existing destination color, then confirm. It uses no normal move, and can be used once per attempt.";
            foreach(var goal in oldMerge.goals)goal.id=goal.id.Replace(".2.",".4.");
            config.lessons[1]=blast;config.lessons[3]=oldMerge;
            // Text overrides belonging to the removed lesson flow must not mask the new teaching.
            config.steps=config.steps.Where(s=>s.lesson!=2&&s.lesson!=4).ToArray();config.definitionVersion=3;
            EditorUtility.SetDirty(config);
            foreach(var resource in new[]{"FloodTutorialLegacy","FloodTutorialV2"})
            {
                var legacy=Resources.Load<TutorialConfiguration>(resource);if(legacy==null)continue;
                legacy.lessons[1]=JsonUtility.FromJson<TutorialLesson>(JsonUtility.ToJson(blast));legacy.lessons[3]=JsonUtility.FromJson<TutorialLesson>(JsonUtility.ToJson(oldMerge));
                legacy.steps=legacy.steps.Where(s=>s.lesson!=2&&s.lesson!=4).ToArray();EditorUtility.SetDirty(legacy);
            }
            for(int level=1;level<=6;level++)config.Definition(level,new[]{Color.green,Color.magenta,Color.yellow,new Color(1,.5f,0),Color.blue,Color.cyan});
        }
        static void Edit(string file,Action<GameObject> edit)
        {
            var root=PrefabUtility.LoadPrefabContents(UI+file);
            try{edit(root);PrefabUtility.SaveAsPrefabAsset(root,UI+file);}finally{PrefabUtility.UnloadPrefabContents(root);}
        }
    }
}

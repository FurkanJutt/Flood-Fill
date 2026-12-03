using System;
using System.Linq;
using FloodFill.ThreeD;
using FloodFill.ThreeD.Tutorial;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.EditorTools
{
    public static class TutorialPresentationSetup
    {
        public static void ApplyBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Disposable project required.");
            const string path="Assets/FloodFill/Resources/FloodTutorial.asset";
            var config=AssetDatabase.LoadAssetAtPath<TutorialConfiguration>(path);
            if(config.definitionVersion==1)
            {
                const string legacy="Assets/FloodFill/Resources/FloodTutorialLegacy.asset";
                if(AssetDatabase.LoadAssetAtPath<TutorialConfiguration>(legacy)==null)AssetDatabase.CopyAsset(path,legacy);
                int[][] maps={new[]{0,1,2,3,4,5},new[]{4,5,0,2,1,3},new[]{2,3,4,5,0,1},new[]{1,2,5,4,3,0},new[]{3,4,0,2,5,1},new[]{5,0,1,4,2,3}};
                for(int i=0;i<6;i++)
                {
                    var lesson=config.lessons[i];var map=maps[i];
                    for(int j=0;j<lesson.colors.Length;j++)if(lesson.colors[j]>=0)lesson.colors[j]=map[lesson.colors[j]];
                    for(int j=0;j<lesson.witnessColors.Length;j++)lesson.witnessColors[j]=map[lesson.witnessColors[j]];
                    foreach(var goal in lesson.goals)if(goal.color>=0)goal.color=map[goal.color];
                    lesson.color=map[lesson.color];lesson.mergeColor=map[2];
                }
                config.lessons[1].introduction="Color Swap changes a single cube. Use one FREE tutorial demonstration to connect the two blue groups.";
                config.lessons[4].color=5; // Cyan is intentionally absent from this lesson's initial board.
                config.definitionVersion=2;EditorUtility.SetDirty(config);AssetDatabase.SaveAssets();
            }
            for(int i=1;i<=6;i++)config.Definition(i,new[]{Color.green,Color.magenta,Color.yellow,new Color(1,.5f,0),Color.blue,Color.cyan});
            const string hudPath="Assets/FloodFill/Prefabs/UI/GameplayHUD.prefab";
            var hud=PrefabUtility.LoadPrefabContents(hudPath);
            try
            {
                foreach(string name in new[]{"MOVESCard","ProgressTrack"})
                {
                    var target=hud.GetComponentsInChildren<Transform>(true).First(t=>t.name==name);
                    var outline=target.GetComponent<Outline>();if(outline==null)outline=target.gameObject.AddComponent<Outline>();
                    outline.effectColor=Color.white;outline.effectDistance=new Vector2(4,-4);outline.enabled=false;
                }
                PrefabUtility.SaveAsPrefabAsset(hud,hudPath);
            }
            finally{PrefabUtility.UnloadPrefabContents(hud);}
            AssetDatabase.SaveAssets();EditorApplication.Exit(0);
        }
    }
}

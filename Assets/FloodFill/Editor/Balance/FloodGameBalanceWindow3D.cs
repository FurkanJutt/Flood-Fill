using System;
using FloodFill.ThreeD;
using FloodFill.ThreeD.Solver;
using UnityEditor;
using UnityEngine;
namespace FloodFill.EditorTools
{
    public sealed class FloodGameBalanceWindow3D:EditorWindow
    {
        private Vector2 scroll;
        private FloodGameBalance3D asset;
        private int solution=20,regions=60,difficulty=1,moves=21,accumulated=1200,before=50,after=45,lowest=50;
        private bool won=true,assisted;
        private static readonly string[] Names={"Easy","Medium","Hard","Expert"};
        [MenuItem("Tools/Flood Fill/Game Balance")]
        public static void Open()=>GetWindow<FloodGameBalanceWindow3D>("Game Balance");
        public static void Install()
        {
            const string path="Assets/FloodFill/Resources/FloodGameBalance.asset";
            if(AssetDatabase.LoadAssetAtPath<FloodGameBalance3D>(path)==null)AssetDatabase.CreateAsset(CreateInstance<FloodGameBalance3D>(),path);
            AssetDatabase.SaveAssets();
        }
        private void OnEnable(){minSize=new Vector2(960,650);}
        private void OnGUI()
        {
            asset=asset!=null?asset:AssetDatabase.LoadAssetAtPath<FloodGameBalance3D>("Assets/FloodFill/Resources/FloodGameBalance.asset");
            using(new EditorGUI.DisabledScope(true))EditorGUILayout.ObjectField("Authoritative configuration",asset,typeof(FloodGameBalance3D),false);
            if(asset==null){EditorGUILayout.HelpBox("Missing balance configuration reference.",MessageType.Error);if(GUILayout.Button("Create Configuration"))Install();return;}
            var serialized=new SerializedObject(asset);serialized.Update();var values=serialized.FindProperty("values");
            scroll=EditorGUILayout.BeginScrollView(scroll);
            Title("1. Move Allowance");
            var ds=values.FindPropertyRelative("difficulties");
            for(int i=0;i<ds.arraySize;i++)
            {
                var d=ds.GetArrayElementAtIndex(i);EditorGUILayout.LabelField(i<4?Names[i]:"Invalid difficulty",EditorStyles.boldLabel);
                EditorGUILayout.PropertyField(d.FindPropertyRelative("extraPercentage"));EditorGUILayout.PropertyField(d.FindPropertyRelative("minimumExtra"));
            }
            Field(values,"adjacentDifference");
            Title("2. Complexity Multipliers");Field(values,"complexity");
            Title("3. Gold-Star Rating");Field(values,"threeStarExtraFraction");Field(values,"twoStarExtraFraction");
            Title("4. Region-Based Scoring");foreach(string f in new[]{"pointsPerRegion","additionalMergeBonus","victoryBonus","preventScoreFarming","directPowerUpScoring","separateAssistedRecords"})Field(values,f);
            Title("5. Difficulty Score Multipliers");for(int i=0;i<ds.arraySize;i++)EditorGUILayout.PropertyField(ds.GetArrayElementAtIndex(i).FindPropertyRelative("scoreMultiplier"),new GUIContent(i<4?Names[i]:"Invalid"));
            Title("6. Move Efficiency");foreach(string f in new[]{"efficiencyBase","efficiencyScale","efficiencyMinimum","efficiencyMaximum"})Field(values,f);
            serialized.ApplyModifiedProperties();
            var balance=asset.values;var errors=balance?.Validate();
            Title("7. Balance Calculator");
            solution=Mathf.Max(1,EditorGUILayout.IntField("Best-known validated solution",solution));regions=Mathf.Max(1,EditorGUILayout.IntField("Initial connected regions",regions));
            if(balance!=null&&errors.Count==0)
            {
                var allowances=FloodGameBalanceMath3D.Allowances(solution,regions,balance);
                EditorGUILayout.LabelField("Complexity multiplier",FloodGameBalanceMath3D.Complexity(regions,balance).ToString("0.###"));
                EditorGUILayout.LabelField("Difficulty | Base extra | Scaled extra | Final allowance | 3 stars ≤ | 2 stars ≤ | 1-star range",EditorStyles.boldLabel);
                for(int d=0;d<4;d++)
                {
                    int three=FloodGameBalanceMath3D.StarThreshold(solution,allowances[d],balance.threeStarExtraFraction),two=FloodGameBalanceMath3D.StarThreshold(solution,allowances[d],balance.twoStarExtraFraction);
                    EditorGUILayout.LabelField($"{Names[d]} | {FloodGameBalanceMath3D.BaseExtra(solution,d,balance)} | {FloodGameBalanceMath3D.AdjustedExtra(solution,regions,d,balance)} | {allowances[d]} | {three} | {two} | {two+1}–{allowances[d]}");
                }
                EditorGUILayout.Space();difficulty=EditorGUILayout.Popup("Score difficulty",difficulty,Names);moves=Mathf.Max(0,EditorGUILayout.IntField("Normal moves used",moves));accumulated=Mathf.Max(0,EditorGUILayout.IntField("Accumulated move score",accumulated));won=EditorGUILayout.Toggle("Victory",won);assisted=EditorGUILayout.Toggle("Assisted",assisted);
                int budget=allowances[difficulty];double efficiency=FloodGameBalanceMath3D.Efficiency(moves,solution,budget,balance);
                EditorGUILayout.LabelField("Allowance / extra / remaining",$"{budget} / {budget-solution} / {Math.Max(0,budget-moves)}");
                EditorGUILayout.LabelField("Stars",FloodGameBalanceMath3D.Stars(won,moves,solution,budget,balance).ToString());
                EditorGUILayout.LabelField("Victory bonus / difficulty / efficiency",$"{(won?balance.victoryBonus:0)} / {(won?balance.difficulties[difficulty].scoreMultiplier:1):0.###} / {(won?efficiency:1):0.######}");
                EditorGUILayout.LabelField("Final score",FloodGameBalanceMath3D.FinalScore(accumulated,won,difficulty,moves,solution,budget,balance).ToString());
                EditorGUILayout.LabelField("Record classification",assisted?"Assisted":"Unassisted");
                EditorGUILayout.Space();before=Mathf.Max(1,EditorGUILayout.IntField("Regions before",before));after=Mathf.Max(1,EditorGUILayout.IntField("Regions after",after));lowest=Mathf.Max(1,EditorGUILayout.IntField("Previous lowest region count",lowest));
                int qualifying=FloodGameBalanceMath3D.Qualifying(before,after,lowest,balance.preventScoreFarming);
                EditorGUILayout.LabelField("Actual / qualifying reduction",$"{Math.Max(0,before-after)} / {qualifying}");
                EditorGUILayout.LabelField("Base / merge bonus / move score",$"{(long)qualifying*balance.pointsPerRegion} / {(long)Math.Max(0,qualifying-1)*balance.additionalMergeBonus} / {FloodGameBalanceMath3D.MovePoints(qualifying,balance)}");
                EditorGUILayout.LabelField("Updated lowest region count",Math.Min(lowest,after).ToString());
            }
            Title("8. Validation");
            if(balance==null)EditorGUILayout.HelpBox("Missing balancing values.",MessageType.Error);
            else if(errors.Count==0)EditorGUILayout.HelpBox("Configuration is valid. Calculators do not change player data.",MessageType.Info);
            else foreach(string error in errors)EditorGUILayout.HelpBox(error,MessageType.Error);
            if(GUILayout.Button("Validate Configuration"))Repaint();
            Title("9. Configuration Management");
            foreach(string f in new[]{"configurationVersion","scoringVersion","developmentLogging"})Field(values,f);
            serialized.ApplyModifiedProperties();
            using(new EditorGUI.DisabledScope(balance==null||balance.Validate().Count>0))if(GUILayout.Button("Save Configuration")){EditorUtility.SetDirty(asset);AssetDatabase.SaveAssets();}
            if(GUILayout.Button("Refresh Preview"))Repaint();
            if(GUILayout.Button("Restore Recommended Defaults")&&EditorUtility.DisplayDialog("Restore game balance?","Replace balancing parameters with recommended defaults? Player progression and save data will not be reset.","Restore Defaults","Cancel"))
            {Undo.RecordObject(asset,"Restore Game Balance");asset.values=new FloodGameBalanceValues3D();EditorUtility.SetDirty(asset);AssetDatabase.SaveAssets();Repaint();}
            EditorGUILayout.EndScrollView();
        }
        private static void Title(string title){EditorGUILayout.Space(14);EditorGUILayout.LabelField(title,EditorStyles.boldLabel);}
        private static void Field(SerializedProperty values,string field)=>EditorGUILayout.PropertyField(values.FindPropertyRelative(field),true);
    }
}

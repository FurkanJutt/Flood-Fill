using System;
using UnityEngine;
namespace FloodFill.ThreeD
{
    [CreateAssetMenu(menuName = "Flood Fill/Level Selection Rules")]
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodLevelRules3D")]
    public sealed class LevelRules : ScriptableObject
    {
        [Serializable] public sealed class DifficultyRule
        {
            public int minimumSize, maximumSize;
            public int[] orderedSizes;
            [Min(0), Tooltip("Zero uses the general interval.")] public int levelsPerIncrement;
            [Range(0,3)] public int prerequisiteDifficulty;
            [Min(0)] public int requiredCompletions=25;
            public bool allowCustomSizeFour;
            public DifficultyRule(int min,int max,int[] sizes,int prerequisite,bool four=false)
            {minimumSize=min;maximumSize=max;orderedSizes=sizes;prerequisiteDifficulty=prerequisite;allowCustomSizeFour=four;}
        }
        public int configurationVersion=2;
        [Tooltip("Campaign save identities reserve up to 100 levels per category. Keep 100 for the 1,200-level campaign."), Range(1,100)] public int levelsPerDifficulty=100;
        [Min(1)] public int levelsBeforeSizeIncrease=15;
        [Range(0, 2)] public int defaultMode;
        [Range(0, 3)] public int defaultDifficulty;
        [Range(0,3)] public int defaultUnlockedDifficulty;
        public bool restrictDifficulties=true, restrictCustomGames=true;
        public DifficultyRule[] difficulties={
            new DifficultyRule(4,12,new[]{4,6,8,10,12},0,true),
            new DifficultyRule(6,15,new[]{6,8,10,12,15},0),
            new DifficultyRule(8,18,new[]{8,10,12,15,18},1),
            new DifficultyRule(8,20,new[]{8,10,12,15,18,20},2)};
        [Header("Custom Games")]
        [Range(0,3)] public int customRequiredDifficulty=1;
        [Min(0)] public int customRequiredCompletions=15;
        public bool independentCustomModes=true, customDifficultyFollowsNumbered=true;
        public bool[] eligibleCustomModes={true,true,false};
        public static readonly int[] SupportedSizes={4,6,8,10,12,15,18,20};
        [Header("Legacy Attempt Star Ratings (Version 1 Only)")]
        [Range(.01f, 1)] public float threeStarBudgetRatio = .7f;
        [Range(.01f, 1)] public float twoStarBudgetRatio = .9f;
        public Color progressColor = new Color(0, .85f, 1);
        public int BoardSize(int difficulty,int level)
        {
            var r=difficulties[Mathf.Clamp(difficulty,0,3)];
            var sizes=Array.FindAll(r.orderedSizes??SupportedSizes,s=>Array.IndexOf(SupportedSizes,s)>=0&&s>=r.minimumSize&&s<=r.maximumSize);
            if(sizes.Length==0)return SupportedSizes[Mathf.Clamp(Array.IndexOf(SupportedSizes,r.minimumSize),0,7)];
            return sizes[Mathf.Min(sizes.Length-1,(Mathf.Clamp(level,1,100)-1)/Mathf.Max(1,r.levelsPerIncrement>0?r.levelsPerIncrement:levelsBeforeSizeIncrease))];
        }
        public bool CustomSizeAllowed(int difficulty,int size)=>Array.IndexOf(SupportedSizes,size)>=0&&(size!=4||difficulties[difficulty].allowCustomSizeFour);
        public static string DifficultyName(int difficulty)=>new[]{"Easy","Medium","Hard","Expert"}[Mathf.Clamp(difficulty,0,3)];
        public static string ModeName(int mode)=>new[]{"Full Grid","Random Shape","Items"}[Mathf.Clamp(mode,0,2)];
    }
}

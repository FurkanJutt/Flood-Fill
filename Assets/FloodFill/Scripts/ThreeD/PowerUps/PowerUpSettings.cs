using System;
using DG.Tweening;
using UnityEngine;
using TMPro;
namespace FloodFill.ThreeD.PowerUps
{
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD.PowerUps", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodPowerUpKind")]
    public enum PowerUpKind { ColorMerge=0, SmartHint=1, ColorBlast=2, Undo=3 }
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD.PowerUps", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodPowerUpState")]
    public enum PowerUpState { Idle, MergeSource, BlastTargeting, Calculating, FocusingHint, HintDisplayed, Executing, MergeDestination, MergeConfirmation }
    [Serializable] [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD.PowerUps", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodPowerUpDefinition3D")]
public sealed class PowerUpDefinition
    {
        public bool enabled=true;
        [Min(0)] public int startingQuantity=3;
        [Min(1)] public int maximumQuantity=99;
        [Min(0)] public int moveCost;
        [Min(.05f)] public float animationDuration=.22f;
        public Ease animationEasing=Ease.OutCubic;
        public bool enableScalePop=true;
        [Range(0,.15f)] public float scalePopIntensity=.06f;
        public Color highlightColor=new Color(.2f,.9f,1,1);
        [Range(0,2)] public float highlightIntensity=1;
        public AudioClip activationSound;
    }
    [CreateAssetMenu(menuName="Flood Fill/Power-Up Settings")]
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD.PowerUps", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodPowerUpSettings3D")]
    public sealed class PowerUpSettings : ScriptableObject
    {
        public const int KindCount=4;
        [Header("General")]
        public bool enablePowerUpSystem=true;
        [UnityEngine.Serialization.FormerlySerializedAs("colorSwap")] public PowerUpDefinition colorMerge=new PowerUpDefinition {animationDuration=.35f};
        public PowerUpDefinition smartHint=new PowerUpDefinition();
        public PowerUpDefinition colorBlast=new PowerUpDefinition {animationDuration=.32f};
        public PowerUpDefinition undo=new PowerUpDefinition {animationDuration=.35f};
        [Tooltip("Only honored in Editor and development builds.")] public bool unlimitedPowerUpsDevelopmentMode;
        public bool saveInventory=true,allowPowerUpsInCustomGames=true,trackPowerUpUsage=true,debugLogging;
        [Header("Color Merge")]
        [Tooltip("Delay between consecutive blocks starting their color transition.")]
        [Min(0)] public float mergeBlockDelay=.025f;
        [Tooltip("Limits the stagger span on large boards, in addition to each block's transition duration.")]
        [Min(0)] public float mergeMaximumStaggerDuration=1.5f;
        [Header("Color Blast")]
        public Color neighborHighlightColor=new Color(.4f,.7f,1,.6f);
        [Min(.05f)] public float centerCubeTransitionDuration=.2f;
        [Min(0)] public float neighborWaveDelay=.07f;
        [Header("Smart Hint Search")]
        [Range(50,1000)] public int calculationTimeBudgetMs=250;
        [Range(100,3000)] public int maximumSearchBudgetMs=1000;
        public bool enableExtendedSearch;
        [Range(100,100000)] public int maximumSearchStates=30000;
        [Range(4,64)] public int searchMemoryMegabytes=16;
        [Header("Smart Hint Camera")]
        public bool enableAutomaticHintRotation=true;
        [Min(.1f)] public float rotationDuration=.6f;
        public Ease rotationEasing=Ease.InOutSine;
        [Min(30)] public float maximumRotationSpeed=240;
        [Min(0)] public float minimumRotationThreshold=4;
        [Range(.01f,1)] public float visibilityThreshold=.15f;
        public bool allowCameraPanAdjustment=true,allowCameraZoomAdjustment=true;
        public Vector2 targetScreenPosition=new Vector2(.5f,.5f);
        [Header("Smart Hint Presentation")]
        public Color regionHighlightColor=Color.white;
        [Range(.1f,2)] public float regionHighlightIntensity=1;
        [Min(.1f)] public float highlightPulseSpeed=2;
        public bool highlightRecommendedPaletteColor=true,previewConnectedNeighboringRegions=true;
        public bool autoExecuteRecommendedMove;
        [Min(.25f)] public float automaticExecutionPreviewDuration=.75f;
        public AudioClip hintRevealedSound;
        [Header("Gameplay Integration")]
        public bool awardScoreForPowerUpCaptures;
        [Tooltip("Opt-in for Big Capture / Combo Capture, whose ordinary wording requires moves.")] public bool allowCompatibleGoalProgressFromPowerUps;
        [Header("UI")]
        public Sprite colorMergeIcon;
        public bool showQuantityIndicators=true,showPowerUpNames=true;
        public Color quantityTextColor=Color.white;
        public TMP_FontAsset quantityFont;
        [Min(10)] public float quantityFontSize=25;
        public FontStyles quantityFontStyle=FontStyles.Bold;
        [Min(0)] public float buttonSpacing=16;
        public Vector2 buttonSize=new Vector2(250,110);
        [Min(.05f)] public float selectionAnimationDuration=.15f;
        [Header("Optional Sound Effects")]
        public AudioClip selectionSound,cancellationSound,hintActivationSound,invalidActionSound,unavailableSound;
        public Material outlineMaterial;
        public PowerUpDefinition Definition(PowerUpKind kind)=>kind==PowerUpKind.ColorMerge?colorMerge:kind==PowerUpKind.SmartHint?smartHint:kind==PowerUpKind.ColorBlast?colorBlast:kind==PowerUpKind.Undo?(undo??(undo=new PowerUpDefinition())):throw new ArgumentOutOfRangeException(nameof(kind));
        public bool Unlimited
        {
            get {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                return unlimitedPowerUpsDevelopmentMode;
#else
                return false;
#endif
            }
        }
    }
    [Serializable] [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD.PowerUps", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodPowerUpAttempt3D")]
public sealed class PowerUpAttempt
    {
        public int[] used=new int[PowerUpSettings.KindCount];
        public bool scoreGuardActive, mergeUsed;
        public int[] rewardedCubeIndices=Array.Empty<int>();
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;
namespace FloodFill.ThreeD.Advertisements
{
    public enum AdvertisementMode { Disabled, TestAds, ProductionAds }
    // Reward identities match existing inventory routing; Solver is still its own inventory.
    public enum RewardPlacement { ColorMerge, SmartHint, ColorBlast, Undo, AutoSolver, MoreMoves }
    [Serializable] public sealed class AdvertisementPlatform
    {
        public string testRewarded,testInterstitial,productionInterstitial;
        public string[] productionRewarded=new string[6];
    }
    [CreateAssetMenu(menuName="Flood Fill/Advertisement Configuration")]
    public sealed class AdvertisementConfiguration:ScriptableObject
    {
        public AdvertisementMode mode=AdvertisementMode.TestAds;
        public bool productionReady;
        public bool rewardedEnabled=true,interstitialEnabled=true,includeCustomLevels=true;
        public bool excludeTutorialGameplay=true;
        public int[] regularRewardQuantity={1,1,1,1};
        public int[] regularDailyLimits={3,3,3,5};
        [Header("Independent Auto Solver")]
        [Min(1)] public int solverAdsPerStock=2;
        [Min(0)] public int solverDailyLimit=2,combinedDailyLimit=15;
        [Min(0)] public int moreMovesDailyLimit=5;
        [Header("Session-only interstitial opportunities")]
        [Min(1)] public int attemptsPerInterstitial=2;
        [Min(5)] public float minimumFullScreenSpacingSeconds=30;
        [Header("Load lifecycle (unscaled seconds)")]
        [Range(1,2)] public int maximumConcurrentLoads=2;
        [Min(1)] public float initialRetrySeconds=5,maximumRetrySeconds=120,loadTimeoutSeconds=45;
        [Range(60,3500)] public float expirationSeconds=3000;
        public bool verboseLogging;
        public AdvertisementPlatform android=new AdvertisementPlatform {
            testRewarded="ca-app-pub-3940256099942544/5224354917",testInterstitial="ca-app-pub-3940256099942544/1033173712",
            productionRewarded=new[]{"ca-app-pub-5975876824733810/5012045606","ca-app-pub-5975876824733810/3344187827","ca-app-pub-5975876824733810/9222753359","ca-app-pub-5975876824733810/7386715478","ca-app-pub-5975876824733810/6073633809","ca-app-pub-5975876824733810/7502439582"},
            productionInterstitial="ca-app-pub-5975876824733810/9316346028"};
        public AdvertisementPlatform ios=new AdvertisementPlatform {
            testRewarded="ca-app-pub-3940256099942544/1712485313",testInterstitial="ca-app-pub-3940256099942544/4411468910"};
        [Header("Consent testing — never applied in production mode")]
        public bool enableConsentDebug;
        public ConsentTestGeography debugGeography;
        public List<string> consentTestDeviceHashes=new List<string>();
        public enum ConsentTestGeography { Disabled, EEA, NotEEA, RegulatedUSState, Other }
        public static AdvertisementConfiguration Asset=>Resources.Load<AdvertisementConfiguration>("Advertisements");
        public List<string> Validate()
        {
            var errors=new List<string>();
            if(regularRewardQuantity==null||regularRewardQuantity.Length!=4||Array.Exists(regularRewardQuantity,n=>n<1))errors.Add("Four positive regular reward quantities are required.");
            if(regularDailyLimits==null||regularDailyLimits.Length!=4||Array.Exists(regularDailyLimits,n=>n<0)||solverDailyLimit<0||moreMovesDailyLimit<0||combinedDailyLimit<0||solverAdsPerStock<1)errors.Add("Invalid daily limits or Solver ad requirement.");
            if(!excludeTutorialGameplay)errors.Add("Tutorial exclusion is mandatory.");
            if(minimumFullScreenSpacingSeconds<5||attemptsPerInterstitial<1||maximumConcurrentLoads<1||maximumConcurrentLoads>2||initialRetrySeconds<1||maximumRetrySeconds<initialRetrySeconds||loadTimeoutSeconds<1||expirationSeconds<60||expirationSeconds>=3600)errors.Add("Invalid frequency or load/retry settings.");
            return errors;
        }
        internal static bool IsEditorPlatform(RuntimePlatform platform)=>platform==RuntimePlatform.OSXEditor||platform==RuntimePlatform.WindowsEditor||platform==RuntimePlatform.LinuxEditor;
        internal static bool OfficialTestUnit(string unit,bool interstitial)=>interstitial
            ?unit=="ca-app-pub-3940256099942544/1033173712"||unit=="ca-app-pub-3940256099942544/4411468910"
            :unit=="ca-app-pub-3940256099942544/5224354917"||unit=="ca-app-pub-3940256099942544/1712485313";
        public int DailyLimit(int placement)=>placement==5?moreMovesDailyLimit:placement==4?solverDailyLimit:regularDailyLimits[placement];
        public string Unit(RuntimePlatform platform,bool interstitial,int placement=0)
        {
            if(mode==AdvertisementMode.Disabled||Validate().Count>0)return null;
            if(IsEditorPlatform(platform))
            {
                if(mode!=AdvertisementMode.TestAds)return null;
                platform=RuntimePlatform.Android; // Unit selection only; SDK still uses its Unity Editor clients.
            }
            var ids=platform==RuntimePlatform.Android?android:platform==RuntimePlatform.IPhonePlayer?ios:null;
            if(ids==null)return null;
            if(mode==AdvertisementMode.TestAds)
            {
                // Even edited test fields cannot accidentally become live ad units.
                string expected=platform==RuntimePlatform.Android?(interstitial?"ca-app-pub-3940256099942544/1033173712":"ca-app-pub-3940256099942544/5224354917"):(interstitial?"ca-app-pub-3940256099942544/4411468910":"ca-app-pub-3940256099942544/1712485313");
                return (interstitial?ids.testInterstitial:ids.testRewarded)==expected?expected:null;
            }
            if(!productionReady)return null;
            string id=interstitial?ids.productionInterstitial:ids.productionRewarded!=null&&placement>=0&&placement<ids.productionRewarded.Length?ids.productionRewarded[placement]:null;
            return !string.IsNullOrWhiteSpace(id)&&id.StartsWith("ca-app-pub-")&&id.Contains("/")&&!id.Contains("3940256099942544")?id:null;
        }
    }
}

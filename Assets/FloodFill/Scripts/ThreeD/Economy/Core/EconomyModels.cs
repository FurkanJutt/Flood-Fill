using System;
using System.Collections.Generic;
namespace FloodFill.ThreeD.Economy
{
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD.Economy", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodCurrency3D")]
    public enum Currency { Coins, Diamonds }
    [Serializable] [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD.Economy", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodRewardContents3D")]
public sealed class RewardContents
    {
        public long coins,diamonds;
        public int[] powerUps=new int[5];
        public int randomRegular;
        public RewardContents(){}
        public RewardContents(long c,long d,int random=0){coins=c;diamonds=d;randomRegular=random;}
        public bool Valid=>coins>=0&&diamonds>=0&&randomRegular>=0&&randomRegular<=1000&&powerUps!=null&&powerUps.Length==5&&Array.TrueForAll(powerUps,n=>n>=0);
        public RewardContents Copy()=>new RewardContents(coins,diamonds,randomRegular){powerUps=(int[])powerUps.Clone()};
    }
    [Serializable] [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD.Economy", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodFutureAds3D")]
public sealed class FutureAds
    {
        [UnityEngine.Serialization.FormerlySerializedAs("swapReward")] public int mergeReward=1;
        public int hintReward=1,blastReward=1,undoFirst=3,undoSecond=2,undoSubsequent=1,adsPerAutoSolver=2;
        public int[] individualDailyLimits={3,5,3,5,4};
        public int sharedDailyLimit=15,resetUtcHour;
        public bool autoSolverCarryAcrossDays=true,autoSolverCarryAcrossRestarts=true;
        // Configuration only. There are deliberately no ad callbacks, counters or reset jobs.
    }
    [Serializable] [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD.Economy", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodEconomyValues3D")]
public sealed class EconomyValues
    {
        public int version=1;
        public bool autoSolverCompletionAchievements=true;
        public long startingCoins=200,startingDiamonds=5,maximumCoins=9000000000000000,maximumDiamonds=9000000000000000;
        public int[] startingStock={3,3,3,3,0},maximumStock={99,99,99,99,int.MaxValue};
        public int[] coinPrices={200,80,120,-1,-1},diamondPrices={10,4,7,2,-1};
        public int[] firstCompletionCoins={20,30,40,60};
        public int coinsPerStar=5,diamondsPerGoal=1;
        public RewardContents[] threeTier={new RewardContents(15,0),new RewardContents(30,2),new RewardContents(0,2,1)};
        public RewardContents[] twoTier={new RewardContents(15,0),new RewardContents(0,2,1)};
        public RewardContents[] singleTier={new RewardContents(0,2,1)};
        public int[] randomWeights={25,25,25,25};
        public FutureAds futureAds=new FutureAds();
        public List<string> Validate()
        {
            var errors=new List<string>();
            if(version<1||startingCoins<0||startingDiamonds<0||maximumCoins<startingCoins||maximumDiamonds<startingDiamonds)errors.Add("Invalid starting balances or currency limits.");
            if(startingStock==null||startingStock.Length!=5||maximumStock==null||maximumStock.Length!=5)errors.Add("Exactly five stock entries are required.");
            else for(int i=0;i<5;i++)if(startingStock[i]<0||maximumStock[i]<1||startingStock[i]>maximumStock[i]||i==4&&startingStock[i]!=0)errors.Add("Invalid inventory limits; Auto Solver must start at zero.");
            if(coinPrices==null||coinPrices.Length!=5||diamondPrices==null||diamondPrices.Length!=5)errors.Add("Exactly five price entries are required.");
            else {for(int i=0;i<5;i++)if(coinPrices[i]<-1||coinPrices[i]==0||diamondPrices[i]<-1||diamondPrices[i]==0)errors.Add("Prices must be positive, or -1 for unavailable.");if(coinPrices[3]!=-1||coinPrices[4]!=-1||diamondPrices[4]!=-1)errors.Add("Undo cannot cost coins; Auto Solver cannot be purchased.");}
            if(firstCompletionCoins==null||firstCompletionCoins.Length!=4||Array.Exists(firstCompletionCoins,n=>n<0)||coinsPerStar<0||diamondsPerGoal<0)errors.Add("Invalid numbered reward configuration.");
            CheckTemplate(threeTier,3,errors);CheckTemplate(twoTier,2,errors);CheckTemplate(singleTier,1,errors);
            if(randomWeights==null||randomWeights.Length!=4||Array.Exists(randomWeights,n=>n<0)||Array.TrueForAll(randomWeights,n=>n==0))errors.Add("The regular random pool needs four nonnegative weights and a positive total. Auto Solver is excluded.");
            if(futureAds==null||futureAds.individualDailyLimits==null||futureAds.individualDailyLimits.Length!=5||Array.Exists(futureAds.individualDailyLimits,n=>n<0)||futureAds.sharedDailyLimit<0||futureAds.adsPerAutoSolver<1||futureAds.resetUtcHour<0||futureAds.resetUtcHour>23||futureAds.mergeReward<1||futureAds.hintReward<1||futureAds.blastReward<1||futureAds.undoFirst<1||futureAds.undoSecond<1||futureAds.undoSubsequent<1)errors.Add("Invalid future advertisement configuration.");
            return errors;
        }
        private static void CheckTemplate(RewardContents[] t,int count,List<string> errors)
        {if(t==null||t.Length!=count){errors.Add("Invalid tier template count.");return;}foreach(var r in t)if(r==null||!r.Valid||r.powerUps[4]>0)errors.Add("Default templates may contain only valid regular rewards; Auto Solver is hidden-override only.");}
        public RewardContents Template(int count,int index)=>(count==1?singleTier:count==2?twoTier:threeTier)[Math.Min(count-1,index)].Copy();
    }
    [Serializable] [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD.Economy", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodLevelRewardRecord3D")]
public sealed class LevelRewardRecord
    {
        public string id;
        public bool first;
        public int stars;
        public List<string> goals=new List<string>();
    }
    [Serializable] [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD.Economy", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodPendingReward3D")]
public sealed class PendingReward
    {
        public string id,achievementId,tierId,name,description,iconKey,createdUtc;
        public int tierNumber,tierCount;
        public bool hidden,eligible=true,claimed,legacyClaimAmbiguous;
        public RewardContents contents=new RewardContents();
    }
    [Serializable] [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD.Economy", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodEconomyAudit3D")]
public sealed class EconomyAudit
    {
        public string id,reason,utc;
        public long coins,diamonds,revision;
    }
    [Serializable] [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD.Economy", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodSolverActivation3D")]
public sealed class SolverActivation
    {
        public string id,attemptId;public bool active,refunded,developmentSource;
        public int startMoveCount;
        public int[] logicalTargets,colorSequence;
    }
    [Serializable] [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD.Economy", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodEconomyData3D")]
public sealed class EconomyData
    {
        public int schemaVersion=1;
        public string profileId;
        public bool initialized;
        public long coins,diamonds,revision,owedCoins,owedDiamonds;
        public List<LevelRewardRecord> levels=new List<LevelRewardRecord>();
        public List<PendingReward> rewards=new List<PendingReward>();
        public List<EconomyAudit> history=new List<EconomyAudit>();
        public SolverActivation solver=new SolverActivation();
        public string futureAdvertisementState;
    }
    [Serializable] [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD.Economy", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodEconomyAttempt3D")]
public sealed class EconomyAttempt
    {
        public string id,solverActivationId;
        public bool autoSolverUsed,development,achievementTesting;
        public bool Eligible=>!autoSolverUsed&&!development;
        // The in-game solver restriction is sticky for the entire attempt, regardless of debug flags or stock source.
        public bool NormalCompletionEligible=>!autoSolverUsed;
    }
}

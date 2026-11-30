using System;
using System.Collections.Generic;
namespace FloodFill.ThreeD.Solver
{
    [Serializable] public sealed class FloodDifficultyBalance3D
    {
        public double extraPercentage,scoreMultiplier;
        public int minimumExtra;
        public FloodDifficultyBalance3D(){}
        public FloodDifficultyBalance3D(double percentage,int minimum,double score){extraPercentage=percentage;minimumExtra=minimum;scoreMultiplier=score;}
    }
    [Serializable] public sealed class FloodComplexityBalance3D
    {
        public int regions;public double multiplier;
        public FloodComplexityBalance3D(){}
        public FloodComplexityBalance3D(int count,double value){regions=count;multiplier=value;}
    }
    [Serializable] public sealed class FloodGameBalanceValues3D
    {
        public int configurationVersion=2,scoringVersion=2,adjacentDifference=1;
        public FloodDifficultyBalance3D[] difficulties={new FloodDifficultyBalance3D(.50,6,1),new FloodDifficultyBalance3D(.30,4,1.25),new FloodDifficultyBalance3D(.15,4,1.5),new FloodDifficultyBalance3D(.05,3,2)};
        public FloodComplexityBalance3D[] complexity={new FloodComplexityBalance3D(0,1),new FloodComplexityBalance3D(80,1.1),new FloodComplexityBalance3D(150,1.25),new FloodComplexityBalance3D(250,1.4),new FloodComplexityBalance3D(400,1.6)};
        public double threeStarExtraFraction=.25,twoStarExtraFraction=.65;
        public int pointsPerRegion=10,additionalMergeBonus=5,victoryBonus=500;
        public double efficiencyBase=1,efficiencyScale=.5,efficiencyMinimum=1,efficiencyMaximum=1.75;
        public bool preventScoreFarming=true,directPowerUpScoring=false,separateAssistedRecords=true,developmentLogging=false;
        public FloodGameBalanceValues3D Clone()
        {
            var c=(FloodGameBalanceValues3D)MemberwiseClone();
            c.difficulties=new FloodDifficultyBalance3D[difficulties.Length];for(int i=0;i<difficulties.Length;i++)c.difficulties[i]=new FloodDifficultyBalance3D(difficulties[i].extraPercentage,difficulties[i].minimumExtra,difficulties[i].scoreMultiplier);
            c.complexity=new FloodComplexityBalance3D[complexity.Length];for(int i=0;i<complexity.Length;i++)c.complexity[i]=new FloodComplexityBalance3D(complexity[i].regions,complexity[i].multiplier);
            return c;
        }
        private static bool Finite(double n)=>!double.IsNaN(n)&&!double.IsInfinity(n);
        public List<string> Validate()
        {
            var errors=new List<string>();
            if(configurationVersion<1||scoringVersion!=2)errors.Add("Configuration version must be positive; this configuration implements scoring version 2.");
            if(adjacentDifference<1||adjacentDifference>int.MaxValue/4)errors.Add("Adjacent difficulty difference must be between one and Int32.MaxValue / 4.");
            if(difficulties==null||difficulties.Length!=4)errors.Add("Exactly four difficulty entries are required.");
            else foreach(var d in difficulties)if(d==null||!Finite(d.extraPercentage)||d.extraPercentage<0||d.minimumExtra<0||!Finite(d.scoreMultiplier)||d.scoreMultiplier<=0)errors.Add("Difficulty percentages/minimum extras must be nonnegative, and score multipliers finite and positive.");
            if(complexity==null||complexity.Length==0)errors.Add("Complexity entries are required.");
            else for(int i=0;i<complexity.Length;i++)if(complexity[i]==null||complexity[i].regions<0||i==0&&complexity[i].regions!=0||i>0&&complexity[i-1]!=null&&complexity[i].regions<=complexity[i-1].regions||!Finite(complexity[i].multiplier)||complexity[i].multiplier<1)errors.Add("Complexity thresholds must start at zero and increase strictly; multipliers must be finite and at least one.");
            if(!Finite(threeStarExtraFraction)||!Finite(twoStarExtraFraction)||threeStarExtraFraction<0||twoStarExtraFraction>1||threeStarExtraFraction>twoStarExtraFraction)errors.Add("Star fractions must satisfy 0 <= three-star <= two-star <= 1.");
            if(pointsPerRegion<0||additionalMergeBonus<0||victoryBonus<0)errors.Add("Score values and victory bonus cannot be negative.");
            if(!Finite(efficiencyBase)||!Finite(efficiencyScale)||!Finite(efficiencyMinimum)||!Finite(efficiencyMaximum)||efficiencyBase<=0||efficiencyScale<0||efficiencyMinimum<=0||efficiencyMinimum>efficiencyMaximum)errors.Add("Efficiency values must be finite, positive (scale may be zero), with minimum <= maximum.");
            return errors;
        }
    }
    public static class FloodGameBalanceMath3D
    {
        public static readonly FloodGameBalanceValues3D Recommended=new FloodGameBalanceValues3D();
        public static int RoundInt(double n)=>double.IsNaN(n)||n<=0?0:n>=int.MaxValue?int.MaxValue:(int)Math.Round(n,MidpointRounding.AwayFromZero);
        public static long Add(long a,long b)=>b>0&&a>long.MaxValue-b?long.MaxValue:Math.Max(0,a+b);
        public static double Complexity(int regions,FloodGameBalanceValues3D b)
        {double value=1;foreach(var c in b.complexity)if(regions>=c.regions)value=c.multiplier;return value;}
        public static int BaseExtra(int solution,int difficulty,FloodGameBalanceValues3D b)=>Math.Max(b.difficulties[difficulty].minimumExtra,RoundInt(Math.Max(1,solution)*b.difficulties[difficulty].extraPercentage));
        public static int AdjustedExtra(int solution,int regions,int difficulty,FloodGameBalanceValues3D b)=>RoundInt(BaseExtra(solution,difficulty,b)*Complexity(regions,b));
        public static int[] Allowances(int solution,int regions,FloodGameBalanceValues3D b)
        {
            int s=Math.Max(1,solution);if(s>int.MaxValue-4L*b.adjacentDifference)throw new ArgumentOutOfRangeException(nameof(solution),"The validated reference leaves insufficient numeric range for four ordered allowances.");var result=new int[4];
            for(int d=3;d>=0;d--){long raw=(long)s+AdjustedExtra(s,regions,d,b);if(d<3)raw=Math.Max(raw,(long)result[d+1]+b.adjacentDifference);result[d]=(int)Math.Min(int.MaxValue-(long)d*b.adjacentDifference,raw);}
            return result;
        }
        public static int StarThreshold(int solution,int budget,double fraction)=>(int)Math.Min(int.MaxValue,(long)Math.Max(1,solution)+(long)Math.Floor(Math.Max(0L,(long)budget-solution)*fraction));
        public static int Stars(bool won,int moves,int solution,int budget,FloodGameBalanceValues3D b)=>!won?0:moves<=StarThreshold(solution,budget,b.threeStarExtraFraction)?3:moves<=StarThreshold(solution,budget,b.twoStarExtraFraction)?2:1;
        public static int Qualifying(int before,int after,int lowest,bool preventFarming)=>Math.Min(Math.Max(0,before-after),preventFarming?Math.Max(0,lowest-after):int.MaxValue);
        public static long MovePoints(int regions,FloodGameBalanceValues3D b)=>regions<=0?0:Add((long)regions*b.pointsPerRegion,(long)Math.Max(0,regions-1)*b.additionalMergeBonus);
        public static double Efficiency(int moves,int solution,int budget,FloodGameBalanceValues3D b)
        {
            long extra=(long)budget-solution;double result;
            if(extra<=0)result=moves<solution?b.efficiencyMaximum:moves==solution?b.efficiencyBase+b.efficiencyScale:b.efficiencyBase;
            else result=b.efficiencyBase+b.efficiencyScale*Math.Max(0L,(long)budget-moves)/extra;
            return Math.Max(b.efficiencyMinimum,Math.Min(b.efficiencyMaximum,result));
        }
        public static int FinalScore(long accumulated,bool won,int difficulty,int moves,int solution,int budget,FloodGameBalanceValues3D b)=>won?RoundInt(Add(accumulated,b.victoryBonus)*b.difficulties[difficulty].scoreMultiplier*Efficiency(moves,solution,budget,b)):RoundInt(accumulated);
    }
    [Serializable] public sealed class FloodScoreAttempt3D
    {
        public int scoringVersion=1,configurationVersion=1,initialRegionCount,lowestRegionCount,referenceSolution,moveAllowance,difficulty;
        public string id,puzzleKey;
        public long accumulated;
        public int finalScore,lastActualReduction,lastQualifyingReduction,peakActualReduction,peakQualifyingReduction;
        public bool finalized,assisted;
        public double legacyThree=.7,legacyTwo=.9;
        public FloodGameBalanceValues3D balance;
        public int Apply(int before,int after,bool direct)
        {
            lastActualReduction=Math.Max(0,before-after);
            int qualifying=FloodGameBalanceMath3D.Qualifying(before,after,lowestRegionCount,balance.preventScoreFarming);
            lastQualifyingReduction=qualifying;
            if(!direct){peakActualReduction=Math.Max(peakActualReduction,lastActualReduction);peakQualifyingReduction=Math.Max(peakQualifyingReduction,qualifying);}
            if(!direct||balance.directPowerUpScoring)accumulated=FloodGameBalanceMath3D.Add(accumulated,FloodGameBalanceMath3D.MovePoints(qualifying,balance));
            lowestRegionCount=Math.Min(lowestRegionCount,after);if(direct)assisted=true;
            return FloodGameBalanceMath3D.RoundInt(accumulated);
        }
    }
}

using System;

namespace FloodFill.ThreeD.Solver
{
    public static class MoveBudgetCalculator3D
    {
        public static MoveBudgetProfile Calculate(
            int bestSolutionMoves,
            int regionCount,
            bool provenOptimal,
            MoveSolverSettings settings)
        {
            if(settings?.legacyAllowance==true)return Legacy(bestSolutionMoves,regionCount,provenOptimal,settings);
            int solution=Math.Max(1,bestSolutionMoves);
            var balance=settings?.balance??FloodGameBalanceMath3D.Recommended;
            var moves=FloodGameBalanceMath3D.Allowances(solution,regionCount,balance);
            return new MoveBudgetProfile{balanceSnapshot=balance.Clone(),bestSolutionMoves=solution,perfectMoves=moves[3],hardMoves=moves[2],normalMoves=moves[1],easyMoves=moves[0],isProvenOptimal=provenOptimal,complexityMultiplier=(float)FloodGameBalanceMath3D.Complexity(regionCount,balance)};
        }

        private static MoveBudgetProfile Legacy(int moves,int regions,bool proven,MoveSolverSettings settings)
        {
            int s=Math.Max(1,moves);double k=regions>=settings.complexityThreshold4?settings.complexityMultiplier4:regions>=settings.complexityThreshold3?settings.complexityMultiplier3:regions>=settings.complexityThreshold2?settings.complexityMultiplier2:regions>=settings.complexityThreshold1?settings.complexityMultiplier1:1;
            int hard=s+Math.Max(1,FloodGameBalanceMath3D.RoundInt(Math.Max(1,FloodGameBalanceMath3D.RoundInt(s*.08))*k));
            int normal=Math.Max(hard+1,s+Math.Max(1,FloodGameBalanceMath3D.RoundInt(Math.Max(3,FloodGameBalanceMath3D.RoundInt(s*.23))*k)));
            int easy=Math.Max(normal+1,s+Math.Max(1,FloodGameBalanceMath3D.RoundInt(Math.Max(5,FloodGameBalanceMath3D.RoundInt(s*.38))*k)));
            int maximum=Math.Max(Math.Max(4,settings.maximumMoveBudget),s+3);
            hard=Math.Min(maximum-2,hard);normal=Math.Min(maximum-1,normal);easy=Math.Min(maximum,easy);
            return new MoveBudgetProfile{bestSolutionMoves=s,perfectMoves=s,hardMoves=hard,normalMoves=normal,easyMoves=easy,isProvenOptimal=proven,complexityMultiplier=(float)k};
        }
        public static float GetComplexityMultiplier(int regionCount, MoveSolverSettings settings)
        {
            return (float)FloodGameBalanceMath3D.Complexity(regionCount,settings?.balance??FloodGameBalanceMath3D.Recommended);
        }
    }
}

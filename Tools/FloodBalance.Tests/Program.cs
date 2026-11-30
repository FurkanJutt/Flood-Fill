using System;
using System.Linq;
using System.Text.Json;
using System.Collections.Generic;
using FloodFill.ThreeD.Solver;
using FloodFill.ThreeD.Achievements;
static class Program
{
 static int checks;
 static void Check(bool c,string label){checks++;if(!c)throw new Exception(label);}
 static void Main()
 {
  var b=new FloodGameBalanceValues3D();Check(b.Validate().Count==0,"recommended valid");
  Check(FloodGameBalanceMath3D.Allowances(20,79,b).SequenceEqual(new[]{30,26,24,23}),"low complexity example");
  Check(FloodGameBalanceMath3D.Allowances(20,400,b).SequenceEqual(new[]{36,30,26,25}),"high complexity example");
  foreach(int s in new[]{1,2,3,7,10,20,21,35,100,1000})foreach(int r in new[]{1,79,80,149,150,249,250,399,400,5000})
  {
   var moves=FloodGameBalanceMath3D.Allowances(s,r,b);
   Check(moves[0]>moves[1]&&moves[1]>moves[2]&&moves[2]>moves[3]&&moves[3]>s,"strict ordered allowance");
   for(int d=0;d<4;d++)
   {
    int three=FloodGameBalanceMath3D.StarThreshold(s,moves[d],b.threeStarExtraFraction),two=FloodGameBalanceMath3D.StarThreshold(s,moves[d],b.twoStarExtraFraction);
    Check(FloodGameBalanceMath3D.Stars(true,s,s,moves[d],b)==3&&FloodGameBalanceMath3D.Stars(true,Math.Max(0,s-1),s,moves[d],b)==3,"reference always three stars");
    Check(FloodGameBalanceMath3D.Stars(true,three,s,moves[d],b)==3&&FloodGameBalanceMath3D.Stars(true,three+1,s,moves[d],b)==(three+1<=two?2:1),"three threshold boundary");
    Check(FloodGameBalanceMath3D.Stars(true,two+1,s,moves[d],b)==1&&FloodGameBalanceMath3D.Stars(true,moves[d],s,moves[d],b)==1,"two threshold/final move");
    Check(FloodGameBalanceMath3D.Stars(false,s,s,moves[d],b)==0,"loss has no stars");
    Check(Math.Abs(FloodGameBalanceMath3D.Efficiency(s,s,moves[d],b)-1.5)<1e-9,"reference efficiency");
   }
  }
  Check(new[]{79,80,149,150,249,250,399,400}.Select(r=>FloodGameBalanceMath3D.Complexity(r,b)).SequenceEqual(new[]{1,1.1,1.1,1.25,1.25,1.4,1.4,1.6}),"complexity boundaries");
  Check(FloodGameBalanceMath3D.RoundInt(2.5)==3&&FloodGameBalanceMath3D.RoundInt(4.5)==5,"away-from-zero rounding");
  var thresholds=new[]{30,26,24,23}.Select(n=>(FloodGameBalanceMath3D.StarThreshold(20,n,.25),FloodGameBalanceMath3D.StarThreshold(20,n,.65))).ToArray();
  Check(thresholds.SequenceEqual(new[]{(22,26),(21,23),(21,22),(20,21)}),"star examples");
  int[] counts={0,1,2,3,4,5,10,20,50};long[] points={0,10,25,40,55,70,145,295,745};
  for(int i=0;i<counts.Length;i++)Check(FloodGameBalanceMath3D.MovePoints(counts[i],b)==points[i],"region score examples");
  Check(FloodGameBalanceMath3D.FinalScore(1200,true,1,21,20,26,b)==3010,"provided final score");
  Check(FloodGameBalanceMath3D.FinalScore(1200,false,3,30,20,26,b)==1200,"failure has no multipliers or bonus");
  Check(FloodGameBalanceMath3D.Efficiency(20,20,20,b)==1.5&&FloodGameBalanceMath3D.Efficiency(19,20,20,b)==1.75,"zero extra efficiency");
  Check(FloodGameBalanceMath3D.Stars(true,20,20,20,b)==3,"zero extra stars");
  Check(FloodGameBalanceMath3D.Efficiency(0,20,26,b)==1.75,"efficiency cap");
  var state=new FloodScoreAttempt3D{balance=b,initialRegionCount=50,lowestRegionCount=50};
  Check(state.Apply(50,45,false)==70&&state.Apply(45,42,false)==110,"normal region progress");
  state.Apply(42,47,true);Check(state.assisted&&state.accumulated==110&&state.lowestRegionCount==42,"split no score/no reset");
  Check(state.Apply(47,42,false)==110&&state.Apply(42,40,false)==135,"no reconnect farming");
  state.Apply(40,35,true);Check(state.accumulated==135&&state.lowestRegionCount==35&&state.Apply(40,35,false)==135,"direct reductions consumed without points");
  var bad=b.Clone();bad.threeStarExtraFraction=.8;bad.twoStarExtraFraction=.2;Check(bad.Validate().Count>0,"invalid stars rejected");
  bad=b.Clone();bad.complexity[1].regions=0;Check(bad.Validate().Count>0,"unordered thresholds rejected");
  bad=b.Clone();bad.efficiencyMinimum=3;Check(bad.Validate().Count>0,"inverted efficiency rejected");
  bad=b.Clone();bad.difficulties[0].scoreMultiplier=double.NaN;Check(bad.Validate().Count>0,"NaN rejected");
  Check(FloodGameBalanceMath3D.Add(long.MaxValue-2,10)==long.MaxValue,"score addition saturates safely");
  Check(FloodGameBalanceMath3D.FinalScore(long.MaxValue,true,3,0,20,26,b)==int.MaxValue,"HUD score saturates safely");
  for(int d=0;d<4;d++)Check(FloodGameBalanceMath3D.FinalScore(1000,true,d,26,20,26,b)==new[]{1500,1875,2250,3000}[d],"difficulty final score multipliers");
  var frozen=b.Clone();b.victoryBonus=999;Check(frozen.victoryBonus==500,"configuration snapshot is independent");b.victoryBonus=500;
  var legacy=MoveBudgetCalculator3D.Calculate(20,79,false,new MoveSolverSettings{legacyAllowance=true});Check(legacy.easyMoves==28&&legacy.normalMoves==25&&legacy.hardMoves==22&&legacy.perfectMoves==20,"legacy allowance retained");
  var capped=MoveBudgetCalculator3D.Calculate(20,400,false,new MoveSolverSettings{legacyAllowance=true,maximumMoveBudget=24});Check(capped.easyMoves==24&&capped.normalMoves==23&&capped.hardMoves==22&&capped.perfectMoves==20,"legacy allowance cap retained");
  TestAchievements();Console.WriteLine("PASS: "+checks+" balance/scoring/achievement assertions.");
 }
 static void TestAchievements()
 {
  var def=new AchievementDefinition{id="score.total",name="Score",description="Total score",category="Score",iconKey="score",metric=AchievementMetric.ScoreTotal,tiers=new List<AchievementTier>{new AchievementTier{id="total.t1",target=100000}}};
  var peak=new AchievementDefinition{id="score.peak",name="Peak",description="Peak score",category="Score",iconKey="score",metric=AchievementMetric.ScorePeak,tiers=new List<AchievementTier>{new AchievementTier{id="peak.t1",target=100000}}};
  var region=new AchievementDefinition{id="region.peak",name="Region peak",description="Qualifying regions",category="Score",iconKey="score",metric=AchievementMetric.QualifyingRegionPeak,tiers=new List<AchievementTier>{new AchievementTier{id="region.t1",target=2}}};
  var catalog=new AchievementCatalogData{achievements=new List<AchievementDefinition>{def,peak,region}};var engine=new AchievementEngine(catalog,new AchievementSaveData());
  var a=new AchievementAttempt{id="v2-attempt",key="0:0:1",scoreVersion=2,mode=0,difficulty=0,level=1,size=4,budget=10,moves=1,score=55,lastAction=new AchievementAction{sequence=1,kind=-1,scoreDelta=55,scoreAfter=55,regionsEliminated=4,qualifyingRegions=4}};
  engine.Commit(a,false,false);a.score=0;a.lastAction=new AchievementAction{sequence=2,kind=3,scoreAfter=0};engine.Commit(a,false,false);a.score=55;a.lastAction=new AchievementAction{sequence=3,kind=-1,scoreAfter=55,scoreDelta=55};engine.Commit(a,false,false);
  Check(engine.Statistics().peakRegionReduction==4&&engine.Statistics().peakQualifyingRegions==4&&engine.Progress(region,region.tiers[0]).completed,"separate actual/qualifying region statistics and editor metric");
  Check(engine.Statistics().score==0,"v2 score credit waits for outcome, Undo cannot farm lifetime");
  a.score=833;a.stars=3;engine.Commit(a,true,false);engine.Commit(a,true,false);
  Check(engine.Statistics().score==833&&engine.Progress(def,def.tiers[0]).value==833,"final score credited once, not move score plus final score");
  var retained=engine.Progress(region,region.tiers[0]);retained.claimedRewardIds.Add("historical-reward");engine.Reload(catalog);Check(retained.completed&&retained.claimedRewardIds.Contains("historical-reward"),"completed/claimed history survives reload");
  var record=engine.Level(a.key);Check(!record.hasScore&&record.scoreRecords.Single().score==833&&record.scoreRecords.Single().version==2,"new score does not overwrite legacy best field");
  var legacy=new AchievementAttempt{id="legacy",key=a.key,score=5000,scoreVersion=1,level=1,size=4,budget=10,moves=3};engine.Commit(legacy,true,false);
  var improved=new AchievementAttempt{id="v2-improved",key=a.key,score=900,scoreVersion=2,level=1,size=4,budget=10,moves=2};engine.Commit(improved,true,false);Check(improved.improvedScore,"v2 improvement compares v2, not larger v1 score");
  var assisted=new AchievementAttempt{id="v2-assisted",key=a.key,score=2000,scoreVersion=2,assisted=true,level=1,size=4,budget=10,moves=2};engine.Commit(assisted,true,false);Check(!assisted.improvedScore&&record.scoreRecords.Count==3,"assisted and unassisted best records separated");
 }
}

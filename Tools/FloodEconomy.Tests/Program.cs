using System;
using System.Linq;
using System.IO;
using System.Text.Json;
using FloodFill.ThreeD.Achievements;
using FloodFill.ThreeD.Economy;
class Program
{
 static int checks;
 static void Check(bool c,string label){checks++;if(!c)throw new Exception(label);}
 static FloodEconomyData3D Wallet()=>new FloodEconomyData3D{initialized=true,profileId="test",coins=200,diamonds=5};
 static void Main()
 {
  var c=new FloodEconomyValues3D();Check(c.Validate().Count==0,"default config");
  for(int d=0;d<4;d++)for(int mode=0;mode<3;mode++)
  {
   var w=Wallet();string id=mode+"_"+d+"_1";
   Check(!FloodEconomyRules3D.Level(w,c,id,d,3,new[]{"g1"},false,true,out _),"Solver not eligible");
   Check(!FloodEconomyRules3D.Level(w,c,id,d,3,new[]{"g1"},true,false,out _),"Failure not eligible");
   Check(w.levels.Count==0&&w.coins==200&&w.diamonds==5,"Restricted attempt retains future manual eligibility");
   Check(FloodEconomyRules3D.Level(w,c,id,d,1,new[]{"g1"},true,true,out _),"First manual win");Check(w.coins==200+c.firstCompletionCoins[d]+5&&w.diamonds==6,"First reward");
   Check(FloodEconomyRules3D.Level(w,c,id,d,3,new[]{"g1","g2"},true,true,out _),"Improved win");Check(w.coins==200+c.firstCompletionCoins[d]+15&&w.diamonds==7,"One to three star delta");
   Check(!FloodEconomyRules3D.Level(w,c,id,d,3,new[]{"g1","g2"},true,true,out _),"Repeated wins no farm");Check(!FloodEconomyRules3D.Level(w,c,id,d,1,new[]{"g1"},true,true,out _),"Lower star no award/deduction");
  }
  for(int kind=0;kind<5;kind++)foreach(FloodCurrency3D currency in Enum.GetValues<FloodCurrency3D>())
  {
   var w=Wallet();w.coins=1000;w.diamonds=100;var stock=new[]{0,0,0,0,0};var goals=new FloodLevelRewardRecord3D{id="previous",goals={"cyan.goal"}};w.levels.Add(goals);
   bool supported=kind<3||kind==3&&currency==FloodCurrency3D.Diamonds;
   Check(FloodEconomyRules3D.Purchase(w,stock,c,kind,currency,0,"purchase",out _)==supported,"Allowed currency combinations");
   Check(goals.goals.Count==1,"Spending currency never affects cyan goals");
   if(supported){int price=(currency==FloodCurrency3D.Coins?c.coinPrices:c.diamondPrices)[kind];Check(stock[kind]==1&&(currency==FloodCurrency3D.Coins?w.coins==1000-price:w.diamonds==100-price),"Purchase exactly one");Check(!FloodEconomyRules3D.Purchase(w,stock,c,kind,currency,0,"purchase",out _),"Rapid duplicate purchase rejected");Check(!FloodEconomyRules3D.Purchase(w,stock,c,kind,currency,0,"old-offer",out _),"Stale quote rejected");}
  }
  var full=Wallet();var cap=new[]{99,0,0,0,0};Check(!FloodEconomyRules3D.Purchase(full,cap,c,0,FloodCurrency3D.Coins,0,"capacity",out _)&&full.coins==200,"Capacity failure preserves balance");
  full.coins=0;cap[0]=0;Check(!FloodEconomyRules3D.Purchase(full,cap,c,0,FloodCurrency3D.Coins,0,"empty",out _),"Insufficient coins");
  for(int count=1;count<=3;count++)for(int tier=0;tier<count;tier++)
  {
   var r=c.Template(count,tier);Check(r.Valid,"Reward templates valid");
   if(tier==count-1)Check(r.coins==0&&r.diamonds==2&&r.randomRegular==1,"Final-tier template");
   var resolved=FloodEconomyRules3D.Resolve(r,c.randomWeights,"profile","tier."+tier);Check(resolved.randomRegular==0&&resolved.powerUps[4]==0,"No random Auto Solver");Check(resolved.powerUps.Sum()==r.randomRegular,"Random grants exactly configured quantity");
   Check(resolved.powerUps.SequenceEqual(FloodEconomyRules3D.Resolve(r,c.randomWeights,"profile","tier."+tier).powerUps),"Crash-safe reward selection stable");
  }
  var wallet=Wallet();var stock5=new[]{0,0,0,99,0};var reward=new FloodPendingReward3D{id="tier.claim",contents=new FloodRewardContents3D(15,2){powerUps=new[]{0,0,0,1,0}}};wallet.rewards.Add(reward);
  Check(!FloodEconomyRules3D.Claim(wallet,stock5,c,reward.id,out _)&&!reward.claimed&&wallet.coins==200,"Whole claim stays pending on capacity failure");stock5[3]=98;
  Check(FloodEconomyRules3D.Claim(wallet,stock5,c,reward.id,out _)&&reward.claimed&&wallet.coins==215&&wallet.diamonds==7&&stock5[3]==99,"Atomic full claim");Check(!FloodEconomyRules3D.Claim(wallet,stock5,c,reward.id,out _),"No duplicate claims");
  var hidden=new FloodPendingReward3D{id="hidden",hidden=true,contents=new FloodRewardContents3D(0,2){powerUps=new[]{0,0,0,0,1}}};wallet.rewards.Add(hidden);Check(FloodEconomyRules3D.Claim(wallet,stock5,c,hidden.id,out _)&&stock5[4]==1,"Hidden guaranteed solver");
  wallet.rewards.Add(new FloodPendingReward3D{id="regular",contents=new FloodRewardContents3D{powerUps=new[]{0,0,0,0,1}}});Check(!FloodEconomyRules3D.Claim(wallet,stock5,c,"regular",out _),"Regular solver rejected");
  var max=Wallet();c.maximumCoins=200;FloodEconomyRules3D.Level(max,c,"cap",0,3,null,true,true,out _);Check(max.coins==200&&max.owedCoins==35,"Capacity retains level rewards durably");max.coins-=60;FloodEconomyRules3D.Drain(max,c);Check(max.coins==175&&max.owedCoins==0,"Pending level currency released when space exists");
  var invalid=new FloodEconomyValues3D();invalid.coinPrices[3]=1;Check(invalid.Validate().Count>0,"Undo coin acquisition invalid");invalid=new FloodEconomyValues3D();invalid.randomWeights=new[]{0,0,0,0};Check(invalid.Validate().Count>0,"Empty random pool invalid");
  for(int i=0;i<1000;i++)FloodEconomyRules3D.Audit(wallet,"audit."+i,"test");Check(wallet.history.Count==128,"Audit bounded; permanent reward receipts retained separately");
  var recovered=Wallet();var recoveredStock=new[]{0,0,0,0,0};recovered.rewards.Add(new FloodPendingReward3D{id="restored",contents=new FloodRewardContents3D(20,2){powerUps=new[]{1,0,0,0,0}}});
  Check(FloodEconomyRules3D.RestorePaidClaim(recovered,recoveredStock,"restored")&&recovered.coins==220&&recoveredStock[0]==1,"Durable claim proof restores exact snapshot");
  Check(!FloodEconomyRules3D.RestorePaidClaim(recovered,recoveredStock,"restored")&&recovered.coins==220,"Restored claim cannot pay twice");
  var catalog=JsonSerializer.Deserialize<AchievementCatalogData>(File.ReadAllText("Documentation/Achievements/Catalog.v1.json"),new JsonSerializerOptions{IncludeFields=true});
  var engine=new AchievementEngine(catalog,new AchievementSaveData());var a=new AchievementAttempt{id="solver1",key="0:0:1",eligible=false,level=1,mode=0,difficulty=0,size=4,score=9000,moves=1,stars=3,seconds=1};
  int unlocks=0;engine.Unlocked+=_=>unlocks++;engine.CompleteRestrictedAttempt(a,true,true);
  var first=catalog.achievements.Single(d=>d.id=="ff3d.001");Check(engine.Progress(first,first.tiers[0]).completed&&unlocks>0,"First Steps credited live from solver completion");
  var level=engine.Level(a.key);Check(level.completed&&level.solverCompleted&&level.stars==0&&!level.hasTime&&!level.hasScore&&level.bestMoves==0,"Restricted completion never writes skill records");
  Check(engine.Data.statistics.All(x=>x.wins==0&&x.score==0&&x.capturedCubes==0),"Restricted completion does not increment skill statistics");
  int unlocksBefore=unlocks;engine.CompleteRestrictedAttempt(a,true,true);Check(unlocks==unlocksBefore,"Restricted terminal receipt deduplicates");
  var dev=new AchievementAttempt{id="dev",key="0:0:2",eligible=false,level=2};engine.CompleteRestrictedAttempt(dev,true,false);Check(!engine.Level(dev.key).completed,"Development solver cannot credit completion");
  a=new AchievementAttempt{id="manual",key="0:0:1",eligible=true,level=1,size=4,moves=8,budget=12,score=10,seconds=25,stars=3};engine.Commit(a,true,false);level=engine.Level(a.key);Check(!level.solverCompleted&&level.bestMoves==8&&level.stars==3&&level.hasTime,"Later manual win establishes legitimate records");
  a=new AchievementAttempt{id="solver2",key="0:0:1",eligible=false,level=1,size=4};engine.CompleteRestrictedAttempt(a,true,true);Check(!level.solverCompleted&&level.bestMoves==8&&level.stars==3,"Later solver preserves earlier manual records");
  var customSolver=new AchievementAttempt{id="customSolver",key="custom:solver",eligible=false,custom=true,level=0,difficulty=0,size=4,assisted=true};engine.CompleteRestrictedAttempt(customSolver,true,true);
  var customFirst=catalog.achievements.Single(d=>d.id=="ff3d.097");Check(engine.Progress(customFirst,customFirst.tiers[0]).completed,"Completion-only custom milestone allowed for solver");
  var pureSkill=catalog.achievements.Single(d=>d.id=="ff3d.056");Check(!engine.Progress(pureSkill,pureSkill.tiers[0]).completed,"Solver cannot credit unassisted skill milestone");
  var restoredTier=engine.RestoreDurableTierCompletion("removed.achievement","removed.tier","2026-11-30T00:00:00Z");Check(restoredTier.completed&&engine.Data.tiers.Contains(restoredTier),"Removed catalog tier recovered from durable pending witness");
  Console.WriteLine("PASS: "+checks+" economy core assertions.");
 }
}

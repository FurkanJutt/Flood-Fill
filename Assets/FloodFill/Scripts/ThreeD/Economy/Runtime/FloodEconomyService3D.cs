using System;
using System.Collections.Generic;
using System.Linq;
using FloodFill.ThreeD.Achievements;
using FloodFill.ThreeD.PowerUps;
using UnityEngine;
namespace FloodFill.ThreeD.Economy
{
    /// <summary>Currency authority using the existing inventory's atomic write-ahead store.</summary>
    public static class FloodEconomyService3D
    {
        private static bool initializing,reconciling;
        public static event Action Changed;
        public static string LastError {get;private set;}
        public static FloodEconomyValues3D Config=>FloodEconomyConfig3D.Values;
        internal static FloodEconomyData3D Data=>FloodPowerUpInventory3D.EconomyStore.economy;
        public static long Coins=>Ensure()?Data.coins:0;
        public static long Diamonds=>Ensure()?Data.diamonds:0;
        public static long Revision=>Ensure()?Data.revision:-1;
        public static IReadOnlyList<FloodPendingReward3D> Rewards=>Ensure()?Data.rewards:empty;
        private static readonly List<FloodPendingReward3D> empty=new List<FloodPendingReward3D>();
        internal static void NotifyChanged()=>Changed?.Invoke();
        public static bool Ensure()
        {
            if(initializing)return false;
            var errors=Config.Validate();if(errors.Count>0){LastError=string.Join("; ",errors);return false;}
            var saved=Data;
            if(saved!=null&&saved.initialized)
            {
                if(saved.schemaVersion!=1||string.IsNullOrEmpty(saved.profileId)||saved.coins<0||saved.diamonds<0||saved.owedCoins<0||saved.owedDiamonds<0||saved.revision<0||saved.levels==null||saved.rewards==null||saved.history==null){LastError="Economy data is unsupported or damaged. Original data preserved.";return false;}
                return true;
            }
            initializing=true;
            try
            {
                if(!FloodPowerUpInventory3D.EnsureAutoSolver()){LastError=FloodPowerUpInventory3D.LastError;return false;}
                var baseline=new List<FloodLevelRewardRecord3D>();
                for(int m=0;m<3;m++)for(int d=0;d<4;d++)for(int l=1;l<=100;l++)
                {
                    var p=FloodLevelProgression3D.Get(m,d,l);
                    if((p.hasEconomyProgress||!p.autoSolverOnly&&!p.developmentOnly)&&(FloodLevelProgression3D.EconomyCompleted(p)||FloodLevelProgression3D.EconomyStars(p)>0||FloodLevelProgression3D.EconomyGoals(p).Length>0))baseline.Add(new FloodLevelRewardRecord3D{id=FloodFillSessionPersistence3D.LevelId(m,d,l),first=FloodLevelProgression3D.EconomyCompleted(p),stars=Math.Max(0,Math.Min(3,FloodLevelProgression3D.EconomyStars(p))),goals=new List<string>(FloodLevelProgression3D.EconomyGoals(p))});
                }
                bool ok=FloodPowerUpInventory3D.TransactEconomy(s=>
                {
                    s.economy=new FloodEconomyData3D{initialized=true,profileId=Guid.NewGuid().ToString("N"),coins=Config.startingCoins,diamonds=Config.startingDiamonds,levels=baseline};
                    FloodEconomyRules3D.Audit(s.economy,"wallet.initialized","starting wallet");return true;
                },out var error);LastError=error;return ok;
            }
            finally{initializing=false;}
        }
        private static int[] Stock(FloodPowerUpInventory3D.Store s)=>new[]{s.quantities[0],s.quantities[1],s.quantities[2],s.quantities[3],s.autoSolvers};
        private static void SetStock(FloodPowerUpInventory3D.Store s,int[] stock){Array.Copy(stock,s.quantities,4);s.autoSolvers=stock[4];}
        private sealed class Offer
        {public string token,attempt;public int kind;public long revision;public FloodFillGameManager3D game;}
        private static Offer offer;
        public static bool CreatePurchaseOffer(FloodFillGameManager3D game,int kind,out string token,out long revision,out string error)
        {
            token=null;revision=-1;error=null;
            if(!Ensure()){error=LastError;return false;}
            if(game==null||!game.CanChooseColor||game.State!=FloodFillGameManager3D.GameState.Playing||kind<0||kind>4){error="Purchases are unavailable right now.";return false;}
            if(kind<4&&(game.PowerUps==null||!game.PowerUps.settings.enablePowerUpSystem||!game.PowerUps.settings.Definition((FloodPowerUpKind)kind).enabled)){error="This power-up is unavailable.";return false;}
            token="purchase:"+Guid.NewGuid().ToString("N");revision=Data.revision;
            offer=new Offer{token=token,revision=revision,kind=kind,attempt=game.EconomyAttempt?.id,game=game};return true;
        }
        public static void CancelPurchaseOffer(string token){if(offer?.token==token)offer=null;}
        public static bool Purchase(int kind,FloodCurrency3D currency,long revision,string token,out string error)
        {
            error=null;if(!Ensure()){error=LastError;return false;}
            if(offer==null||offer.token!=token||offer.kind!=kind||offer.revision!=revision||offer.game==null||offer.game.State!=FloodFillGameManager3D.GameState.Playing||offer.game.IsLoading||offer.game.EconomyAttempt?.id!=offer.attempt){error="This purchase offer is no longer active.";return false;}
            string reason=null;
            bool ok=FloodPowerUpInventory3D.TransactEconomy(s=>
            {
                var stock=Stock(s);if(!FloodEconomyRules3D.Purchase(s.economy,stock,Config,kind,currency,revision,token,out reason))return false;
                SetStock(s,stock);FloodEconomyRules3D.Drain(s.economy,Config);return true;
            },out var diskError);error=diskError??reason;LastError=error;if(ok)offer=null;return ok;
        }
        public static bool Claim(string id,out string error)
        {
            error=null;if(!Ensure()){error=LastError;return false;}
            string reason=null;
            bool ok=FloodPowerUpInventory3D.TransactEconomy(s=>
            {var stock=Stock(s);if(!FloodEconomyRules3D.Claim(s.economy,stock,Config,id,out reason))return false;SetStock(s,stock);return true;},out var diskError);
            error=diskError??reason;LastError=error;if(ok)ReconcileAchievements(FloodAchievementService.Instance);return ok;
        }
        public static FloodPendingReward3D[] ClaimableRewards()=>Rewards.Where(r=>r.eligible&&!r.claimed&&!r.legacyClaimAmbiguous).ToArray();
        public static long[] PendingRewardTotals(out string[] ids)
        {
            var pending=ClaimableRewards();ids=pending.Select(r=>r.id).ToArray();var totals=new long[7];
            foreach(var reward in pending)
            {
                var r=reward.contents;
                if(r==null||!r.Valid||r.randomRegular!=0)throw new InvalidOperationException("Invalid saved reward; it has been preserved.");
                checked{totals[0]+=r.coins;totals[1]+=r.diamonds;for(int i=0;i<5;i++)totals[i+2]+=r.powerUps[i];}
            }
            return totals;
        }
        public static bool ClaimAll(string[] ids,out string error)
        {
            error=null;if(!Ensure()){error=LastError;return false;}
            if(ids==null||ids.Length==0||ids.Any(string.IsNullOrEmpty)||ids.Distinct().Count()!=ids.Length){error="No claimable rewards selected.";return false;}
            string reason=null;
            // The store clones before mutation: a capacity or save failure rolls back the entire batch.
            bool ok=FloodPowerUpInventory3D.TransactEconomy(s=>
            {
                var stock=Stock(s);
                foreach(var id in ids)if(!FloodEconomyRules3D.Claim(s.economy,stock,Config,id,out reason))return false;
                SetStock(s,stock);return true;
            },out var diskError);
            error=diskError??reason;LastError=error;if(ok)ReconcileAchievements(FloodAchievementService.Instance);return ok;
        }
        public static FloodPendingReward3D Reward(string tierId)=>Rewards.FirstOrDefault(r=>r.tierId==tierId);
        public static FloodRewardContents3D AuthoredReward(AchievementDefinition d,AchievementTier t)
        {
            if(!t.useDefaultEconomyRewards)return new FloodRewardContents3D(t.rewardCoins,t.rewardDiamonds,t.guaranteedPowerUps?.Length==5&&t.guaranteedPowerUps[4]>0&&!t.combineAutoSolverAndRandom?0:t.randomRegularRewards){powerUps=t.guaranteedPowerUps==null?new int[5]:(int[])t.guaranteedPowerUps.Clone()};
            var old=t.rewards?.Where(r=>r!=null&&r.Valid).ToArray();
            if(old!=null&&old.Length>0)
            {
                var r=new FloodRewardContents3D();
                foreach(var item in old)
                {
                    string key=item.identifier.ToLowerInvariant().Replace(" ","");
                    if(key=="coin"||key=="coins")r.coins=checked(r.coins+item.quantity);
                    else if(key=="diamond"||key=="diamonds")r.diamonds=checked(r.diamonds+item.quantity);
                    else {int kind=Array.IndexOf(new[]{"colorswap","smarthint","colorblast","undo","autosolver"},key);if(kind<0)throw new InvalidOperationException("Legacy reward type needs an explicit migration: "+item.identifier);r.powerUps[kind]=checked(r.powerUps[kind]+(int)item.quantity);}
                }
                return r;
            }
            return Config.Template(d.tiers.Count,d.tiers.IndexOf(t));
        }
        public static void TierCompleted(FloodAchievementService service,AchievementDefinition d,AchievementTier t)
        {ReconcileAchievements(service);}
        public static void ReconcileAchievements(FloodAchievementService service)
        {
            if(reconciling||service==null||!service.Ready||!Ensure())return;
            reconciling=true;
            try
            {
                var candidates=new List<FloodPendingReward3D>();
                foreach(var d in service.Engine.Catalog.achievements)foreach(var t in d.tiers)
                {
                    var p=service.Engine.Progress(d,t);if(!p.completed||Data.rewards.Any(r=>r.tierId==t.id))continue;
                    var snapshot=new FloodPendingReward3D{id=d.id+"/"+t.id,achievementId=d.id,tierId=t.id,name=d.name,description=t.description,iconKey=d.iconKey,tierNumber=d.tiers.IndexOf(t)+1,tierCount=d.tiers.Count,hidden=d.hidden,createdUtc=p.completedUtc??DateTime.UtcNow.ToString("O")};
                    // Any legacy grant marker makes an ambiguous old tier conservative, never newly payable.
                    snapshot.legacyClaimAmbiguous=p.claimedRewardIds.Count>0;snapshot.claimed=snapshot.legacyClaimAmbiguous;
                    try
                    {
                        var authored=AuthoredReward(d,t);
                        if(!authored.Valid||!d.hidden&&authored.powerUps[4]>0)throw new InvalidOperationException("Invalid reward or Auto Solver assigned to a regular achievement.");
                        snapshot.contents=FloodEconomyRules3D.Resolve(authored,Config.randomWeights,Data.profileId,snapshot.id);
                    }
                    catch(Exception e){snapshot.eligible=false;LastError=e.Message;Debug.LogWarning("Achievement reward preserved for review: "+d.id+": "+e.Message);}
                    candidates.Add(snapshot);
                }
                if(candidates.Count>0)FloodPowerUpInventory3D.TransactEconomy(s=>{s.economy.rewards.AddRange(candidates);FloodEconomyRules3D.Audit(s.economy,"pending:"+Guid.NewGuid().ToString("N"),"achievement reward snapshots");return true;},out _);
                var proven=Data.rewards.Where(r=>!r.claimed&&r.eligible&&!r.legacyClaimAmbiguous&&service.Engine.Data.tiers.Any(t=>t.tierId==r.tierId&&t.claimedRewardIds.Contains("economy:"+r.id))).Select(r=>r.id).ToArray();
                if(proven.Length>0)FloodPowerUpInventory3D.TransactEconomy(s=>
                {
                    var stock=Stock(s);bool restored=false;
                    foreach(string id in proven)restored|=FloodEconomyRules3D.RestorePaidClaim(s.economy,stock,id);
                    SetStock(s,stock);return restored;
                },out _);
                bool changed=false;
                foreach(var reward in Data.rewards)
                {
                    var p=service.Engine.Data.tiers.Find(t=>t.tierId==reward.tierId);
                    if(!reward.eligible)continue;
                    if(p==null){p=service.Engine.RestoreDurableTierCompletion(reward.achievementId,reward.tierId,reward.createdUtc);changed=true;}
                    if(!p.completed){p.completed=true;p.completedUtc=reward.createdUtc;changed=true;}
                    string marker="economy:"+reward.id;
                    if(reward.claimed&&!p.claimedRewardIds.Contains(marker)){p.claimedRewardIds.Add(marker);changed=true;}
                }
                if(changed)service.EconomyRewardsChanged();
            }
            finally{reconciling=false;}
        }
        public static void ReconcileProgressionRewards()
        {
            if(!Ensure())return;
            var existing=Data.levels.ToDictionary(l=>l.id,l=>l);
            var outcomes=new List<(string id,int difficulty,int stars,string[] goals)>();
            for(int m=0;m<3;m++)for(int d=0;d<4;d++)for(int l=1;l<=100;l++)
            {
                var progress=FloodLevelProgression3D.Get(m,d,l);if(!FloodLevelProgression3D.EconomyCompleted(progress))continue;
                string id=FloodFillSessionPersistence3D.LevelId(m,d,l);var goals=FloodLevelProgression3D.EconomyGoals(progress);int stars=FloodLevelProgression3D.EconomyStars(progress);
                if(!existing.TryGetValue(id,out var paid)||!paid.first||stars>paid.stars||goals.Any(g=>!paid.goals.Contains(g)))outcomes.Add((id,d,stars,goals));
            }
            if(outcomes.Count==0)return;
            FloodPowerUpInventory3D.TransactEconomy(s=>
            {
                bool updated=false;foreach(var o in outcomes)updated|=FloodEconomyRules3D.Level(s.economy,Config,o.id,o.difficulty,o.stars,o.goals,true,true,out _);return updated;
            },out _);
        }
        public static void RecoverCheckpoint(FloodFillSessionSaveData3D saved)
        {
            if(!Application.isPlaying||saved==null||!Ensure())return;
            var attempt=saved.economyAttempt;
            if(saved.gameState==(int)FloodFillGameManager3D.GameState.Won&&saved.numberedLevel>0&&(attempt==null||attempt.Eligible))
            {
                var goals=FloodLevelProgression3D.Get(saved.numberedMode,saved.difficulty,saved.numberedLevel).earnedGoalIds??Array.Empty<string>();
                FloodPowerUpInventory3D.TransactEconomy(s=>FloodEconomyRules3D.Level(s.economy,Config,FloodFillSessionPersistence3D.LevelId(saved.numberedMode,saved.difficulty,saved.numberedLevel),saved.difficulty,FloodLevelProgression3D.Stars(saved),goals,true,true,out _),out _);
            }
            if(attempt!=null&&Data.solver!=null&&Data.solver.active&&Data.solver.id==attempt.solverActivationId&&saved.gameState!=(int)FloodFillGameManager3D.GameState.Playing)
                EndSolver(attempt.solverActivationId,false);
        }
        public static bool HasPendingSolver(FloodEconomyAttempt3D attempt)=>attempt!=null&&attempt.autoSolverUsed&&Ensure()&&Data.solver!=null&&Data.solver.active&&!Data.solver.refunded&&Data.solver.id==attempt.solverActivationId&&Data.solver.attemptId==attempt.id;
        public static bool TryGetPendingSolverPlan(FloodEconomyAttempt3D attempt,int moveCount,out int[] targets,out int[] colors)
        {
            targets=colors=null;if(!HasPendingSolver(attempt))return false;
            var solver=Data.solver;int offset=moveCount-solver.startMoveCount;
            if(solver.logicalTargets==null||solver.colorSequence==null||solver.logicalTargets.Length!=solver.colorSequence.Length||offset<0||offset>=solver.logicalTargets.Length)return false;
            int count=solver.logicalTargets.Length-offset;targets=new int[count];colors=new int[count];Array.Copy(solver.logicalTargets,offset,targets,0,count);Array.Copy(solver.colorSequence,offset,colors,0,count);return true;
        }
        public static bool BeginSolver(FloodFillSessionSaveData3D saved,bool development,out string error,int[] targets=null,int[] colors=null)
        {
            error=null;if(saved==null||!Ensure()){error=LastError??"No active attempt.";return false;}
            if(saved.gameState!=(int)FloodFillGameManager3D.GameState.Playing||saved.currentMoveBudget<=saved.moveCount||Data.solver?.active==true){error="Solver activation is not available.";return false;}
            string activation=Guid.NewGuid().ToString("N");
            if(saved.economyAttempt==null||string.IsNullOrEmpty(saved.economyAttempt.id))saved.economyAttempt=new FloodEconomyAttempt3D{id=saved.scoring?.id??saved.achievementAttempt?.id};
            saved.economyAttempt.autoSolverUsed|=!development;saved.economyAttempt.development|=development;saved.economyAttempt.achievementTesting=development&&!saved.economyAttempt.autoSolverUsed;saved.economyAttempt.solverActivationId=activation;
            if(saved.scoring!=null&&!development)saved.scoring.assisted=true;
            if(saved.achievementAttempt!=null){saved.achievementAttempt.eligible=development&&saved.economyAttempt.NormalCompletionEligible;if(!development)saved.achievementAttempt.assisted=true;saved.achievementAttempt.ineligibleReason=saved.achievementAttempt.eligible?null:"Player Auto Solver";}
            bool ok=FloodPowerUpInventory3D.TransactEconomy(s=>
            {
                if(!development&&s.autoSolvers<=0)return false;
                bool developmentSource=development||s.developmentAutoSolvers>=s.autoSolvers;
                if(!development){s.autoSolvers--;if(developmentSource)s.developmentAutoSolvers=Math.Max(0,s.developmentAutoSolvers-1);}
                saved.economyAttempt.development|=developmentSource;
                s.economy.solver=new FloodSolverActivation3D{id=activation,attemptId=saved.economyAttempt.id,active=!development,developmentSource=developmentSource,startMoveCount=saved.moveCount,logicalTargets=targets==null?null:(int[])targets.Clone(),colorSequence=colors==null?null:(int[])colors.Clone()};
                FloodEconomyRules3D.Audit(s.economy,activation,development?"development solver":"player solver consumed");
                s.pendingSession=saved;s.hasPendingSession=true;saved.powerUpRevision=checked(s.revision+1);return true;
            },out error);
            if(ok)FloodFillSessionPersistence3D.Save(saved);return ok;
        }
        public static bool EndSolver(string activation,bool technicalFailure)
        {
            if(!Ensure()||Data.solver==null||!Data.solver.active||Data.solver.id!=activation)return false;
            return FloodPowerUpInventory3D.TransactEconomy(s=>
            {
                if(technicalFailure){if(s.autoSolvers==int.MaxValue)return false;s.autoSolvers++;if(s.economy.solver.developmentSource)s.developmentAutoSolvers++;s.economy.solver.refunded=true;}
                s.economy.solver.active=false;FloodEconomyRules3D.Audit(s.economy,"end:"+activation,technicalFailure?"technical solver refund":"solver finished or abandoned");return true;
            },out _);
        }
        public static void AbandonPendingSolver()
        {if(Ensure()&&Data.solver?.active==true)EndSolver(Data.solver.id,false);}
        public static void RecoverInterruptedSolver(FloodFillSessionSaveData3D saved)
        {
            if(!Ensure()||Data.solver==null||!Data.solver.active)return;
            // Quitting is not a technical playback failure. Keep the paid activation so
            // Continue can resume its saved plan, without refunding or charging again.
            if(saved?.gameState==(int)FloodFillGameManager3D.GameState.Playing&&HasPendingSolver(saved.economyAttempt))return;
            EndSolver(Data.solver.id,false);
        }
    }
}

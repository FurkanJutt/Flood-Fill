using System;
using System.Collections.Generic;
using System.Linq;
using FloodFill.ThreeD.PowerUps;
using FloodFill.ThreeD.Economy;
namespace FloodFill.ThreeD.Advertisements
{
    [Serializable] public sealed class AdvertisementRewardTicket
    {
        public string id,day,attemptId;
        public int placement,quantity,solverRequirement;
        public bool earned,delivered,closed;
    }
    [Serializable] public sealed class AdvertisementData
    {
        public int version=1;
        public string day;
        public long latestUtcTicks;
        public int[] completed=new int[6];
        public int total,solverProgress;
        public List<AdvertisementRewardTicket> transactions=new List<AdvertisementRewardTicket>();
    }
    // All mutations run inside the existing inventory's atomic file transaction.
    internal static class AdvertisementLedger
    {
        internal static AdvertisementData Data=>PowerUpInventory.EconomyStore.advertisements;
        static AdvertisementData validatedData;
        static bool supportedData=true;
        internal static bool Day(AdvertisementData data,DateTime utc)
        {
            long ticks=Math.Max(data.latestUtcTicks,utc.ToUniversalTime().Ticks);
            string day=new DateTime(ticks,DateTimeKind.Utc).ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);
            bool changed=day!=data.day;
            if(changed){Array.Clear(data.completed,0,data.completed.Length);data.total=0;data.day=day;}
            data.latestUtcTicks=ticks;return changed;
        }
        internal static bool Ensure(DateTime now,bool freshLaunch=false)
        {
            var current=Data;
            if(!ReferenceEquals(current,validatedData))
            {
                validatedData=current;
                supportedData=current==null||current.version==1&&current.latestUtcTicks>=0&&current.latestUtcTicks<=DateTime.MaxValue.Ticks&&current.completed!=null&&(current.completed.Length==5||current.completed.Length==6)&&current.transactions!=null&&current.solverProgress>=0&&current.total>=0&&current.completed.All(n=>n>=0)&&current.completed.Sum(n=>(long)n)==current.total&&current.transactions.All(t=>t!=null&&!string.IsNullOrEmpty(t.id)&&t.placement>=0&&t.placement<6&&t.quantity>0&&t.solverRequirement>0);
            }
            if(!supportedData)return false;
            bool reset=current==null||new DateTime(Math.Max(current.latestUtcTicks,now.ToUniversalTime().Ticks),DateTimeKind.Utc).ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture)!=current.day;
            if(!reset&&!freshLaunch&&current.completed.Length==6)return true;
            return PowerUpInventory.TransactEconomy(s=>{
                if(s.advertisements==null)s.advertisements=new AdvertisementData();
                if(s.advertisements.completed.Length==5)Array.Resize(ref s.advertisements.completed,6);
                Day(s.advertisements,now);
                // Interrupted requests never become fabricated earned rewards. Keep earned receipts.
                if(freshLaunch)s.advertisements.transactions.RemoveAll(t=>!t.earned||t.closed&&t.delivered&&DateTime.TryParse(t.day,out var receiptDay)&&receiptDay.Date<new DateTime(s.advertisements.latestUtcTicks,DateTimeKind.Utc).Date.AddDays(-31));
                return true;
            },out _);
        }
        internal static int Stock(PowerUpInventory.Store store,int kind)=>kind==4?store.autoSolvers:store.quantities[kind];
        internal static int Reserved(PowerUpInventory.Store store,int kind)
        {
            var data=store.advertisements;
            if(data==null||data.version!=1)return 0;
            return (int)Math.Min(int.MaxValue,data.transactions?.Where(t=>t!=null&&t.placement==kind&&t.quantity>0&&!t.delivered&&(!t.closed||t.earned)).Sum(t=>(long)t.quantity)??0);
        }
        internal static bool Capacity(PowerUpInventory.Store store,int kind,int quantity)=>Stock(store,kind)+(long)Reserved(store,kind)+quantity<=EconomyConfig.Values.maximumStock[kind];
        internal static bool ProtectCapacity(PowerUpInventory.Store before,PowerUpInventory.Store after)
        {
            for(int i=0;i<5;i++)if(Reserved(after,i)>0&&Stock(after,i)>Stock(before,i)&&Stock(after,i)+(long)Reserved(after,i)>EconomyConfig.Values.maximumStock[i])return false;
            return true;
        }
        internal static bool Eligible(AdvertisementConfiguration config,int kind,DateTime now,out string reason)
        {
            reason=null;if(kind<0||kind>5||config==null||!config.rewardedEnabled||config.Validate().Count>0){reason="Ad Unavailable";return false;}
            if(!Ensure(now)){reason="Ad save unavailable";return false;}
            var data=Data;
            if(data.total>=config.combinedDailyLimit||data.completed[kind]>=config.DailyLimit(kind)){reason="Daily Limit Reached";return false;}
            int quantity=kind==5?5:kind==4?1:config.regularRewardQuantity[kind];
            if(kind!=5&&!Capacity(PowerUpInventory.EconomyStore,kind,quantity)){reason="Inventory Full";return false;}
            return true;
        }
        internal static AdvertisementRewardTicket Begin(AdvertisementConfiguration config,int kind,DateTime now,string attemptId=null)
        {
            if(kind==5&&(string.IsNullOrEmpty(attemptId)||!SessionPersistence.TryLoad(out var failed)||failed.economyAttempt?.id!=attemptId||failed.gameState!=(int)GameManager.GameState.Lost||failed.rewardedResumeCount>0))return null;
            if(!Eligible(config,kind,now,out _))return null;
            var ticket=new AdvertisementRewardTicket{id=Guid.NewGuid().ToString("N"),day=Data.day,placement=kind,quantity=kind==5?5:kind==4?1:config.regularRewardQuantity[kind],attemptId=attemptId,solverRequirement=config.solverAdsPerStock};
            return PowerUpInventory.TransactEconomy(s=>{s.advertisements.transactions.Add(ticket);return true;},out _)?ticket:null;
        }
        internal static bool Earn(AdvertisementRewardTicket promised,DateTime now,out bool duplicate)
        {
            duplicate=false;if(promised==null||!Ensure(now))return false;
            var existing=Data.transactions.Find(t=>t.id==promised.id);
            if(existing==null)return false;
            if(existing.earned){duplicate=true;return true;}
            SessionSaveData resume=null;
            if(promised.placement==5)
            {
                PowerUpInventory.RecoverPendingSession();
                if(!SessionPersistence.TryLoad(out resume)||resume.economyAttempt?.id!=promised.attemptId||resume.gameState!=(int)GameManager.GameState.Lost||resume.rewardedResumeCount>0)return false;
                resume.rewardedResumeCount++;
                resume.currentMoveBudget=checked(resume.currentMoveBudget+5);resume.gameState=(int)GameManager.GameState.Playing;
                if(resume.scoring!=null){resume.scoring.moveAllowance=resume.currentMoveBudget;resume.scoring.finalized=false;resume.scoring.finalScore=0;resume.score=(int)resume.scoring.accumulated;}
                if(resume.goalsBeforeLoss!=null)resume.secondaryGoalAttempt=resume.goalsBeforeLoss;
            }
            return PowerUpInventory.TransactEconomy(s=>{
                var data=s.advertisements;Day(data,now);var ticket=data.transactions.Find(t=>t.id==promised.id);
                if(ticket==null||ticket.earned||ticket.placement!=promised.placement||ticket.quantity!=promised.quantity)return false;
                ticket.earned=true;data.completed[ticket.placement]++;data.total++;
                if(ticket.placement==5)
                {
                    if(s.revision==long.MaxValue)return false;
                    s.revision++;resume.powerUpRevision=s.revision;s.pendingSession=resume;s.hasPendingSession=true;ticket.delivered=true;
                }
                else if(ticket.placement==4)
                {
                    data.solverProgress++;
                    if(data.solverProgress>=ticket.solverRequirement){data.solverProgress-=ticket.solverRequirement;Deliver(s,ticket);}
                    else ticket.delivered=true; // Successful first ad: progress is the promised reward.
                }
                else Deliver(s,ticket);
                return true;
            },out _);
        }
        static void Deliver(PowerUpInventory.Store store,AdvertisementRewardTicket ticket)
        {
            int current=Stock(store,ticket.placement);
            if(current+(long)ticket.quantity>EconomyConfig.Values.maximumStock[ticket.placement])return; // Durable owed reward; never discard a late earned callback.
            if(ticket.placement==4)store.autoSolvers+=ticket.quantity;else store.quantities[ticket.placement]+=ticket.quantity;
            ticket.delivered=true;
        }
        internal static void Close(string id)
        {if(Data?.transactions?.Any(t=>t.id==id&&!t.closed)==true)PowerUpInventory.TransactEconomy(s=>{s.advertisements.transactions.Find(t=>t.id==id).closed=true;return true;},out _);}
        internal static void DeliverOwed()
        {
            if(!Ensure(DateTime.UtcNow))return;
            if(Data?.transactions?.Any(t=>t.placement<5&&t.earned&&!t.delivered&&Stock(PowerUpInventory.EconomyStore,t.placement)+(long)t.quantity<=EconomyConfig.Values.maximumStock[t.placement])!=true)return;
            PowerUpInventory.TransactEconomy(s=>{foreach(var ticket in s.advertisements.transactions.Where(t=>t.earned&&!t.delivered))Deliver(s,ticket);return true;},out _);
        }
    }
}

using System;
using System.Linq;
using System.IO;
using FloodFill.ThreeD;
using FloodFill.ThreeD.PowerUps;
using FloodFill.ThreeD.Economy;
namespace FloodFill.RemoteServices
{
    public static class RemoteRewardLedger
    {
        public static RemoteClaim[] Claims=>PowerUpInventory.EconomyStore.remoteRewards?.claims?.ToArray()??Array.Empty<RemoteClaim>();
        public static string ProfileId=>EconomyService.Ensure()?PowerUpInventory.EconomyStore.economy.profileId:null;
        public static RemoteClaim Find(string uid,string id)=>PowerUpInventory.EconomyStore.remoteRewards?.claims?.FirstOrDefault(c=>c.uid==uid&&c.rewardId==id&&c.profileId==ProfileId);
        public static bool Prepare(string uid,string playId,string installation,RemoteGrant grant,out RemoteClaim claim,out string error)
        {
            claim=null;error=null;
            if(!EconomyService.Ensure()||!PowerUpInventory.EnsureAutoSolver()){error="The local economy is unavailable.";return false;}
            if(string.IsNullOrEmpty(uid)||string.IsNullOrEmpty(playId)||!Guid.TryParseExact(installation,"N",out _)||grant==null||!grant.Valid){error="Invalid reward or account.";return false;}
            var existing=Find(uid,grant.id);
            if(existing!=null){if(!existing.Applied&&existing.installationId!=installation){error="An unfinished claim belongs to another installation. Resume it on the original device or contact support; it cannot be taken over here.";return false;}if(existing.fingerprint!=grant.Fingerprint){error="This reward changed after a claim began. Contact support; the original claim has been preserved.";return false;}claim=existing;return true;}
            if(Claims.Length>=10000){error="Reward receipt storage requires support before accepting further rewards.";return false;}
            if(!grant.enabled||grant.Expired){error="This reward is disabled or expired.";return false;}
            var limits=EconomyConfig.Values;
            if(grant.amounts[0]>limits.maximumCoins||grant.amounts[1]>limits.maximumDiamonds||Enumerable.Range(0,5).Any(i=>grant.amounts[i+2]>limits.maximumStock[i]))
            {error="This grant exceeds the per-item capacity. It has not been reserved; contact support to correct the grant.";return false;}
            string profile=ProfileId;var prepared=new RemoteClaim{uid=uid,playId=playId,profileId=profile,rewardId=grant.id,operationId=Guid.NewGuid().ToString("N"),installationId=installation,fingerprint=grant.Fingerprint,state="intent",createdSeconds=DateTimeOffset.UtcNow.ToUnixTimeSeconds(),grant=UnityEngine.JsonUtility.FromJson<RemoteGrant>(UnityEngine.JsonUtility.ToJson(grant))};
            bool ok=PowerUpInventory.TransactEconomy(s=>{if(s.economy.profileId!=profile)return false;if(s.remoteRewards==null)s.remoteRewards=new RemoteRewardLedgerData();s.remoteRewards.claims.Add(prepared);return true;},out error);
            if(ok)claim=Find(uid,grant.id);return ok;
        }
        public static bool Apply(RemoteClaim intent,ClaimReservation reservation,out string error)
        {
            error=null;
            if(intent==null||reservation==null||reservation.operationId!=intent.operationId||reservation.installationId!=intent.installationId||reservation.fingerprint!=intent.fingerprint||reservation.amounts==null||!reservation.amounts.SequenceEqual(intent.grant.amounts))
            {error="This reward belongs to another claim operation or installation. Resume the original device or restore its matching Saved Games profile; contact support if unavailable.";return false;}
            var current=Find(intent.uid,intent.rewardId);
            if(current==null||current.operationId!=intent.operationId){error="The local claim intent is missing. Restore the matching cloud profile or contact support.";return false;}
            if(current.Applied)return true;
            if(reservation.state!="reserved"){error="This reward was already delivered on another profile or a rolled-back save. Synchronize Saved Games or contact support.";return false;}
            string failure=null;
            bool ok=PowerUpInventory.TransactEconomy(s=>
            {
                var c=s.remoteRewards?.claims?.FirstOrDefault(x=>x.uid==intent.uid&&x.rewardId==intent.rewardId&&x.operationId==intent.operationId);
                if(c==null||s.economy.profileId!=intent.profileId){failure="The local player profile changed.";return false;}
                if(c.Applied)return true;
                var a=c.grant.amounts;var rules=EconomyConfig.Values;
                if(!RemoteGrant.ValidAmounts(a)){failure="Invalid reward quantities.";return false;}
                if(s.economy.coins>rules.maximumCoins-a[0]||s.economy.diamonds>rules.maximumDiamonds-a[1]){failure="Currency capacity reached. The reward remains pending.";return false;}
                for(int i=0;i<5;i++)if((long)(i==4?s.autoSolvers:s.quantities[i])+a[i+2]>rules.maximumStock[i]){failure="Inventory capacity reached. Free space and retry; the reward remains pending.";return false;}
                s.economy.coins=checked(s.economy.coins+a[0]);s.economy.diamonds=checked(s.economy.diamonds+a[1]);
                for(int i=0;i<4;i++)s.quantities[i]=checked(s.quantities[i]+(int)a[i+2]);s.autoSolvers=checked(s.autoSolvers+(int)a[6]);
                c.state="applied";c.appliedSeconds=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                EconomyRules.Audit(s.economy,"firebase:"+c.uid+":"+c.rewardId,"personal remote reward",a[0],a[1]);return true;
            },out var diskError);error=diskError??failure;return ok;
        }
        public static bool Acknowledged(RemoteClaim claim,out string error)=>PowerUpInventory.TransactEconomy(s=>
        {var c=s.remoteRewards?.claims?.FirstOrDefault(x=>x.uid==claim.uid&&x.rewardId==claim.rewardId&&x.operationId==claim.operationId);if(c==null||!c.Applied)return false;c.state="acknowledged";return true;},out error);
        public static void Validate(RemoteRewardLedgerData ledger,string profileId,string playId=null)
        {
            if(ledger==null)return;
            if(ledger.version!=1||ledger.claims==null||ledger.claims.Count>10000)throw new InvalidDataException("Unsupported remote reward ledger.");
            var ids=new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
            foreach(var c in ledger.claims)
                if(c==null||string.IsNullOrEmpty(c.uid)||c.uid.Length>128||string.IsNullOrEmpty(c.playId)||playId!=null&&c.playId!=playId||c.profileId!=profileId||!ids.Add(c.uid+"/"+c.rewardId)||!Guid.TryParseExact(c.operationId,"N",out _)||!Guid.TryParseExact(c.installationId,"N",out _)||c.grant==null||!c.grant.Valid||c.grant.id!=c.rewardId||c.fingerprint!=c.grant.Fingerprint||(c.state!="intent"&&c.state!="applied"&&c.state!="acknowledged")||c.createdSeconds<=0||c.createdSeconds>253402300799L||c.Applied&&(c.appliedSeconds<=0||c.appliedSeconds>253402300799L))throw new InvalidDataException("Invalid remote reward claim receipt.");
        }
    }
}

using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
namespace FloodFill.ThreeD.Economy
{
    /// <summary>Pure calculations applied to a staged copy by the durable inventory journal.</summary>
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD.Economy", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodEconomyRules3D")]
    public static class EconomyRules
    {
        public static bool Fits(long current,long add,long maximum)=>add>=0&&(add==0||current<=maximum-add)&&current>=0;
        public static void Audit(EconomyData data,string id,string reason,long coins=0,long diamonds=0)
        {
            data.revision=checked(data.revision+1);
            data.history.Add(new EconomyAudit{id=id,reason=reason,coins=coins,diamonds=diamonds,revision=data.revision,utc=DateTime.UtcNow.ToString("O")});
            if(data.history.Count>128)data.history.RemoveRange(0,data.history.Count-128);
        }
        public static bool Purchase(EconomyData data,int[] stock,EconomyValues config,int kind,Currency currency,long expectedRevision,string token,out string error)
        {
            error=null;
            if(!data.initialized||string.IsNullOrEmpty(token)||kind<0||kind>=5){error="Purchase unavailable.";return false;}
            if(data.history.Exists(h=>h.id==token)){error="This purchase was already processed.";return false;}
            if(data.revision!=expectedRevision){error="Balances changed. Reopen this offer.";return false;}
            if(currency!=Currency.Coins&&currency!=Currency.Diamonds){error="Invalid currency.";return false;}
            int price=(currency==Currency.Coins?config.coinPrices:config.diamondPrices)[kind];
            if(kind==4||kind==3&&currency==Currency.Coins||price<=0){error="This purchase method is unavailable.";return false;}
            if(stock[kind]>=config.maximumStock[kind]){error="Inventory is full.";return false;}
            long balance=currency==Currency.Coins?data.coins:data.diamonds;
            if(balance<price){error=currency==Currency.Coins?"Not enough coins.":"Not enough diamonds.";return false;}
            if(currency==Currency.Coins)data.coins-=price;else data.diamonds-=price;
            stock[kind]++;Audit(data,token,"purchase:"+kind,currency==Currency.Coins?-price:0,currency==Currency.Diamonds?-price:0);return true;
        }
        public static bool Level(EconomyData data,EconomyValues config,string id,int difficulty,int stars,string[] goals,bool eligible,bool won,out string error)
        {
            error=null;if(!eligible||!won||string.IsNullOrEmpty(id)||difficulty<0||difficulty>3)return false;
            var record=data.levels.Find(l=>l.id==id)??new LevelRewardRecord{id=id};
            int best=Math.Max(0,Math.Min(3,stars));var fresh=(goals??Array.Empty<string>()).Where(g=>!string.IsNullOrEmpty(g)&&!record.goals.Contains(g)).Distinct().ToArray();
            long coins=(record.first?0:config.firstCompletionCoins[difficulty])+(long)Math.Max(0,best-record.stars)*config.coinsPerStar,diamonds=(long)fresh.Length*config.diamondsPerGoal;
            if(record.first&&best<=record.stars&&fresh.Length==0)return false;
            data.owedCoins=checked(data.owedCoins+coins);data.owedDiamonds=checked(data.owedDiamonds+diamonds);Drain(data,config);
            record.first=true;record.stars=Math.Max(record.stars,best);record.goals.AddRange(fresh);
            if(!data.levels.Contains(record))data.levels.Add(record);Audit(data,"level:"+id+":"+record.stars+":"+record.goals.Count,"numbered reward",coins,diamonds);return true;
        }
        public static void Drain(EconomyData data,EconomyValues config)
        {
            long coins=Math.Min(data.owedCoins,Math.Max(0,config.maximumCoins-data.coins));
            long diamonds=Math.Min(data.owedDiamonds,Math.Max(0,config.maximumDiamonds-data.diamonds));
            data.coins+=coins;data.diamonds+=diamonds;data.owedCoins-=coins;data.owedDiamonds-=diamonds;
        }
        public static RewardContents Resolve(RewardContents authored,int[] weights,string profile,string tier)
        {
            if(authored==null||!authored.Valid||weights==null||weights.Length!=4||weights.Any(w=>w<0)||weights.All(w=>w==0))throw new ArgumentException("Invalid reward or random pool.");
            var result=authored.Copy();long total=weights.Sum(w=>(long)w);
            using(var sha=SHA256.Create())for(int i=0;i<result.randomRegular;i++)
            {
                byte[] hash=sha.ComputeHash(Encoding.UTF8.GetBytes(profile+"/"+tier+"/"+i));ulong roll=BitConverter.ToUInt64(hash,0)%(ulong)total;
                for(int k=0;k<4;k++){if(roll<(ulong)weights[k]){result.powerUps[k]=checked(result.powerUps[k]+1);break;}roll-=(ulong)weights[k];}
            }
            result.randomRegular=0;return result;
        }
        public static bool RestorePaidClaim(EconomyData data,int[] stock,string id)
        {
            var reward=data.rewards.Find(r=>r.id==id);
            if(reward==null||reward.claimed||!reward.eligible||reward.legacyClaimAmbiguous||reward.contents==null||!reward.contents.Valid||reward.contents.randomRegular!=0||!reward.hidden&&reward.contents.powerUps[4]>0)return false;
            // A durable claim marker in the achievement save proves these exact frozen items
            // were already paid before an older inventory backup was recovered. Restore the
            // prior committed grant, even if authoring limits have since been reduced.
            var r=reward.contents;data.coins=checked(data.coins+r.coins);data.diamonds=checked(data.diamonds+r.diamonds);
            for(int i=0;i<5;i++)stock[i]=checked(stock[i]+r.powerUps[i]);reward.claimed=true;
            Audit(data,"restore:"+id,"recovered committed achievement claim",r.coins,r.diamonds);return true;
        }
        public static bool Claim(EconomyData data,int[] stock,EconomyValues config,string id,out string error)
        {
            error=null;var reward=data.rewards.Find(r=>r.id==id);
            if(reward==null||!reward.eligible||reward.claimed||reward.legacyClaimAmbiguous){error="Reward is not claimable.";return false;}
            var r=reward.contents;
            if(r==null||!r.Valid||r.randomRegular!=0||!reward.hidden&&r.powerUps[4]>0){error="Invalid saved reward; it has been preserved.";return false;}
            if(!Fits(data.coins,r.coins,config.maximumCoins)||!Fits(data.diamonds,r.diamonds,config.maximumDiamonds)){error="Currency capacity reached. Rewards remain pending.";return false;}
            for(int i=0;i<5;i++)if(!Fits(stock[i],r.powerUps[i],config.maximumStock[i])){error="Inventory capacity reached. Rewards remain pending.";return false;}
            data.coins+=r.coins;data.diamonds+=r.diamonds;for(int i=0;i<5;i++)stock[i]+=r.powerUps[i];reward.claimed=true;
            Audit(data,"claim:"+id,"achievement claim",r.coins,r.diamonds);return true;
        }
    }
}

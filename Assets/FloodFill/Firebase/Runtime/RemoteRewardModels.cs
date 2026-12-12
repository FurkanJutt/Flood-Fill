using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
namespace FloodFill.RemoteServices
{
    [Serializable] public sealed class RemoteGrant
    {
        public string id,title,message;
        public bool enabled;
        public long createdSeconds,expiresSeconds;
        // Stable existing economy order: coins, diamonds, Color Merge, Smart Hint, Color Blast, Undo, Auto Solver.
        public long[] amounts=new long[7];
        public static readonly string[] Keys={"coins","diamonds","colorMerge","smartHint","colorBlast","undo","autoSolver"};
        public bool Expired=>expiresSeconds>0&&DateTimeOffset.UtcNow.ToUnixTimeSeconds()>=expiresSeconds;
        public static bool Identifier(string value)=>value!=null&&Regex.IsMatch(value,@"\A[A-Za-z0-9_-]{1,96}\z");
        public bool Valid=>Identifier(id)&&title!=null&&title.Length>=1&&title.Length<=120&&message!=null&&message.Length<=1200&&createdSeconds>0&&createdSeconds<=253402300799L&&(expiresSeconds==0||expiresSeconds>=createdSeconds&&expiresSeconds<=253402300799L)&&ValidAmounts(amounts);
        public static bool ValidAmounts(long[] a)=>a!=null&&a.Length==7&&a.Any(n=>n>0)&&a.Select((n,i)=>n>=0&&n<=(i<2?1000000000:100000)).All(b=>b);
        public string Fingerprint
        {
            get{using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(id+"|"+string.Join(",",amounts.Select(n=>n.ToString(CultureInfo.InvariantCulture)))))).Replace("-","").ToLowerInvariant();}
        }
    }
    [Serializable] public sealed class RemoteClaim
    {
        public string uid,playId,profileId,rewardId,operationId,installationId,fingerprint,state;
        public long createdSeconds,appliedSeconds;
        public RemoteGrant grant;
        public bool Applied=>state=="applied"||state=="acknowledged";
    }
    [Serializable] public sealed class RemoteRewardLedgerData {public int version=1;public List<RemoteClaim> claims=new List<RemoteClaim>();}
    public sealed class FirebaseIdentity {public string uid,playId,firebasePlayGamesProviderId,displayName,photoUrl;public long authCreatedMilliseconds;}
    public sealed class RewardPage
    {
        public List<RemoteGrant> grants=new List<RemoteGrant>();
        public Dictionary<string,string> receiptStates=new Dictionary<string,string>();
        public string nextCursor;
    }
    public sealed class ClaimReservation {public string state,operationId,installationId,fingerprint;public long[] amounts;}
    public interface IFirebaseGateway
    {
        bool Supported{get;}
        System.Threading.Tasks.Task Initialize();
        System.Threading.Tasks.Task<FirebaseIdentity> Authenticate(string playId);
        bool IdentityMatches(string uid,string playId,string providerId);
        void SignOut();
        System.Threading.Tasks.Task<string> Role(string uid);
        System.Threading.Tasks.Task Synchronize(FirebaseIdentity identity,Dictionary<string,object> values);
        System.Threading.Tasks.Task<RewardPage> Rewards(string uid,string after);
        System.Threading.Tasks.Task<ClaimReservation> Reserve(RemoteClaim claim);
        System.Threading.Tasks.Task Acknowledge(RemoteClaim claim);
    }
}

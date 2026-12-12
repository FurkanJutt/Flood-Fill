using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Firebase;
using Firebase.Auth;
using Firebase.Firestore;
namespace FloodFill.RemoteServices
{
    /// <summary>The installed SDK adapter. Editor previews/tests never request real Firebase data.</summary>
    public sealed class FirebaseGateway:IFirebaseGateway
    {
        FirebaseAuth auth;FirebaseFirestore database;Task initialization;Task<FirebaseIdentity> authentication;
        string verifiedUid,verifiedPlayId,verifiedProviderId;int identityGeneration;
        public bool Supported
        {
            get{
#if UNITY_ANDROID && !UNITY_EDITOR
                return true;
#else
                return false;
#endif
            }
        }
        public Task Initialize(){if(initialization==null||initialization.IsFaulted||initialization.IsCanceled)initialization=InitializeOnce();return initialization;}
        async Task InitializeOnce()
        {
            try
            {
                if(!Supported)throw new InvalidOperationException("Firebase Play Games authentication requires an Android device.");
                if(await FirebaseApp.CheckAndFixDependenciesAsync()!=DependencyStatus.Available)throw new InvalidOperationException("Firebase dependencies are unavailable.");
                auth=FirebaseAuth.DefaultInstance;database=FirebaseFirestore.DefaultInstance;
            }
            catch{initialization=null;throw;}
        }
        public Task<FirebaseIdentity> Authenticate(string playId)
        {if(authentication!=null&&!authentication.IsCompleted)throw new InvalidOperationException("A Firebase sign-in request is still pending.");authentication=AuthenticateOnce(playId);return authentication;}
        async Task<FirebaseIdentity> AuthenticateOnce(string playId)
        {
            await Initialize();int ticket=++identityGeneration;verifiedUid=verifiedPlayId=verifiedProviderId=null;auth.SignOut();
            string nativeBefore=FirebaseAuthenticationDiagnostics.NativePlayer();
            if(!NativeSession(playId)||nativeBefore!=playId)throw new InvalidOperationException("The active Play Games session is not verified.");
            var codeSource=new TaskCompletionSource<string>();
#if UNITY_ANDROID && !UNITY_EDITOR
            GooglePlayGames.PlayGamesPlatform.Instance.RequestServerSideAccess(true,code=>codeSource.TrySetResult(code));
#else
            codeSource.TrySetException(new InvalidOperationException("Play Games server access is unavailable on this platform."));
#endif
            string code=await codeSource.Task;
            if(ticket!=identityGeneration||!NativeSession(playId)||string.IsNullOrEmpty(code))throw new InvalidOperationException("Fresh Play Games authorization was not available.");
            FirebaseUser user;
            using(var credential=PlayGamesAuthProvider.GetCredential(code))user=await auth.SignInWithCredentialAsync(credential);
            code=null;
            // Never link or create a Google-provider or anonymous identity.
            var provider=user?.ProviderData.FirstOrDefault(p=>p.ProviderId==PlayGamesAuthProvider.ProviderId);
            string basic=FirebaseIdentityValidation.Basic(user!=null,user?.IsAnonymous==true,user?.UserId,provider?.UserId);
            if(basic!=null)
            {
                await FirebaseAuthenticationDiagnostics.Exchange(user,playId,nativeBefore,ticket,identityGeneration,basic);
                auth.SignOut();throw new InvalidOperationException("Firebase Play Games identity verification failed: "+basic);
            }
            var token=await user.GetIdTokenResultAsync(false);
            string rejection=FirebaseIdentityValidation.Validate(token.SignInProvider,FirebaseIdentityValidation.PlayGamesIdentities(token.Claims),provider.UserId,
                playId,nativeBefore,FirebaseAuthenticationDiagnostics.NativePlayer(),ticket==identityGeneration,auth.CurrentUser?.UserId==user.UserId&&NativeSession(playId));
            await FirebaseAuthenticationDiagnostics.Exchange(user,playId,nativeBefore,ticket,identityGeneration,rejection);
            if(ticket!=identityGeneration||!NativeSession(playId)||auth.CurrentUser?.UserId!=user.UserId)
                rejection="Account changed while verifying Firebase identity";
            if(rejection!=null){auth.SignOut();throw new InvalidOperationException("Firebase Play Games identity verification failed: "+rejection);}
            verifiedUid=user.UserId;verifiedPlayId=playId;verifiedProviderId=provider.UserId;
            FirebaseAuthenticationDiagnostics.Log("bindingVerified=true native="+FirebaseAuthenticationDiagnostics.Id(playId)+" firebaseUid="+FirebaseAuthenticationDiagnostics.Id(user.UserId)+" firebaseProvider="+FirebaseAuthenticationDiagnostics.Id(provider.UserId)+" providerTokenMatch=true");
            string photo=user.PhotoUrl?.AbsoluteUri;
#if UNITY_ANDROID && !UNITY_EDITOR
            if(string.IsNullOrEmpty(photo)&&GooglePlayGames.PlayGamesPlatform.Instance.GetUserId()==playId)photo=GooglePlayGames.PlayGamesPlatform.Instance.GetUserImageUrl();
#endif
            return new FirebaseIdentity{uid=user.UserId,playId=playId,firebasePlayGamesProviderId=provider.UserId,displayName=user.DisplayName,photoUrl=photo,authCreatedMilliseconds=CreationMilliseconds(user)};
        }
        static long CreationMilliseconds(FirebaseUser user)
        {
            var date=user.Metadata?.CreationTimestamp??DateTime.MinValue;if(date.Year<1970)return 0;
            var utc=date.Kind==DateTimeKind.Unspecified?DateTime.SpecifyKind(date,DateTimeKind.Utc):date.ToUniversalTime();
            return new DateTimeOffset(utc).ToUnixTimeMilliseconds();
        }
        public static bool AuthenticationExpired(Exception error)=>error is FirestoreException firestore&&firestore.ErrorCode==FirestoreError.Unauthenticated||error is FirebaseException firebase&&(firebase.ErrorCode==(int)AuthError.InvalidUserToken||firebase.ErrorCode==(int)AuthError.UserTokenExpired);
        static bool NativeSession(string playId)
        {
            var manager=FloodFill.PlatformServices.GooglePlayGamesManager.Instance;
            return manager?.IsAuthenticated==true&&manager.PlayerId==playId&&FirebaseAuthenticationDiagnostics.NativePlayer()==playId;
        }
        public bool IdentityMatches(string uid,string playId,string providerId)=>!string.IsNullOrEmpty(providerId)&&auth?.CurrentUser!=null&&auth.CurrentUser.UserId==uid&&uid==verifiedUid&&playId==verifiedPlayId&&providerId==verifiedProviderId&&!auth.CurrentUser.IsAnonymous&&auth.CurrentUser.ProviderData.Any(p=>p.ProviderId==PlayGamesAuthProvider.ProviderId&&p.UserId==verifiedProviderId)&&NativeSession(playId);
        public void SignOut(){identityGeneration++;verifiedUid=verifiedPlayId=verifiedProviderId=null;auth?.SignOut();}
        void Require(string uid){if(!IdentityMatches(uid,verifiedPlayId,verifiedProviderId))throw new InvalidOperationException("Firebase account continuity is not confirmed.");}
        internal FirebaseFirestore VerifiedDatabase(FirebaseIdentity identity)
        {if(identity==null||!IdentityMatches(identity.uid,identity.playId,identity.firebasePlayGamesProviderId))throw new InvalidOperationException("Firebase account continuity is not confirmed.");return database;}
        public async Task<string> Role(string uid)
        {Require(uid);var d=await database.Collection("player_roles").Document(uid).GetSnapshotAsync(Source.Server);return d.Exists&&d.TryGetValue<string>("role",out var role)&&role=="Tester"?"Tester":"Player";}
        public async Task Synchronize(FirebaseIdentity identity,Dictionary<string,object> values)
        {
            Require(identity.uid);var reference=database.Collection("players").Document(identity.uid);
            await database.RunTransactionAsync(async transaction=>
            {
                var existing=await transaction.GetSnapshotAsync(reference);
                if(existing.Exists&&!existing.ContainsField("firebasePlayGamesProviderId"))throw new InvalidOperationException("Existing Firebase player document requires administrator provider-identity migration; no fields were changed.");
                if(existing.Exists&&(existing.GetValue<string>("firebasePlayGamesProviderId")!=identity.firebasePlayGamesProviderId||existing.GetValue<string>("playGamesPlayerId")!=identity.playId||existing.GetValue<string>("uid")!=identity.uid))throw new InvalidOperationException("Registered player identity mismatch.");
                var write=new Dictionary<string,object>(values){{"lastActiveAt",FieldValue.ServerTimestamp}};
                if(!existing.Exists){write["createdAt"]=FieldValue.ServerTimestamp;write["uid"]=identity.uid;write["playGamesPlayerId"]=identity.playId;write["firebasePlayGamesProviderId"]=identity.firebasePlayGamesProviderId;write["provider"]="playgames.google.com";write["firebaseAccountCreatedAt"]=identity.authCreatedMilliseconds>0?(object)Timestamp.FromDateTime(DateTimeOffset.FromUnixTimeMilliseconds(identity.authCreatedMilliseconds).UtcDateTime):null;}
                transaction.Set(reference,write,SetOptions.MergeAll);return true;
            });
        }
        public async Task<RewardPage> Rewards(string uid,string after)
        {
            Require(uid);Query query=database.Collection("personal_rewards").Document(uid).Collection("grants").OrderBy(FieldPath.DocumentId).Limit(20);
            if(!string.IsNullOrEmpty(after))query=query.StartAfter(database.Collection("personal_rewards").Document(uid).Collection("grants").Document(after));
            var snapshots=await query.GetSnapshotAsync(Source.Server);var page=new RewardPage();
            foreach(var d in snapshots.Documents)page.grants.Add(ParseGrant(d));
            var receiptCollection=database.Collection("reward_receipts").Document(uid).Collection("claims");
            var ids=snapshots.Documents.Select(d=>(object)receiptCollection.Document(d.Id)).ToArray();
            if(ids.Length>0)
            {
                var receipts=await receiptCollection.WhereIn(FieldPath.DocumentId,ids).GetSnapshotAsync(Source.Server);
                foreach(var d in receipts.Documents)page.receiptStates[d.Id]=d.GetValue<string>("state");
            }
            page.nextCursor=snapshots.Count==20?snapshots.Documents.Last().Id:null;return page;
        }
        public static RemoteGrant ParseGrant(DocumentSnapshot d)
        {
            var data=d.ToDictionary();
            var required=new[]{"version","title","message","enabled","createdAt","rewards"};
            if(required.Any(k=>!data.ContainsKey(k))||data.Keys.Except(required.Concat(new[]{"expiresAt"})).Any()||Number(data["version"])!=1||!(data["title"] is string)||!(data["message"] is string)||!(data["enabled"] is bool))throw new InvalidOperationException("Malformed remote reward: "+d.Id);
            var grant=new RemoteGrant{id=d.Id,title=(string)data["title"],message=(string)data["message"],enabled=(bool)data["enabled"],createdSeconds=Seconds(data["createdAt"]),expiresSeconds=data.TryGetValue("expiresAt",out var expiry)&&expiry!=null?Seconds(expiry):0,amounts=Amounts(data["rewards"])};
            if(!grant.Valid)throw new InvalidOperationException("Invalid remote reward: "+d.Id);return grant;
        }
        static long Seconds(object value){if(!(value is Timestamp timestamp))throw new InvalidOperationException("A server timestamp is required.");return new DateTimeOffset(timestamp.ToDateTime()).ToUnixTimeSeconds();}
        static long Number(object value){if(value is long l)return l;if(value is int i)return i;throw new InvalidOperationException("Reward values must be Firestore integers.");}
        public static long[] Amounts(object value)
        {
            if(!(value is IDictionary<string,object> map)||map.Count!=7||RemoteGrant.Keys.Any(k=>!map.ContainsKey(k)))throw new InvalidOperationException("Unsupported reward types.");
            var a=RemoteGrant.Keys.Select(k=>Number(map[k])).ToArray();if(!RemoteGrant.ValidAmounts(a))throw new InvalidOperationException("Invalid reward amounts.");return a;
        }
        static Dictionary<string,object> Payload(long[] a)=>RemoteGrant.Keys.Select((k,i)=>new{k,value=a[i]}).ToDictionary(x=>x.k,x=>(object)x.value);
        static ClaimReservation Reservation(DocumentSnapshot d)=>new ClaimReservation{state=d.GetValue<string>("state"),operationId=d.GetValue<string>("operationId"),installationId=d.GetValue<string>("installationId"),fingerprint=d.GetValue<string>("fingerprint"),amounts=Amounts(d.GetValue<Dictionary<string,object>>("rewards"))};
        public async Task<ClaimReservation> Reserve(RemoteClaim claim)
        {
            Require(claim.uid);var reference=database.Collection("reward_receipts").Document(claim.uid).Collection("claims").Document(claim.rewardId);
            var grantRef=database.Collection("personal_rewards").Document(claim.uid).Collection("grants").Document(claim.rewardId);
            return await database.RunTransactionAsync(async transaction=>
            {
                var receipt=await transaction.GetSnapshotAsync(reference);
                var grant=await transaction.GetSnapshotAsync(grantRef);
                if(receipt.Exists)return Reservation(receipt); // Existing ownership is never replaced or taken over.
                if(!grant.Exists)throw new InvalidOperationException("Reward no longer exists.");
                var current=ParseGrant(grant);
                if(!current.enabled||current.Expired||current.Fingerprint!=claim.fingerprint)throw new InvalidOperationException("Reward changed, expired or was disabled. Refresh the inbox.");
                transaction.Set(reference,new Dictionary<string,object>{{"version",1},{"uid",claim.uid},{"rewardId",claim.rewardId},{"operationId",claim.operationId},{"installationId",claim.installationId},{"fingerprint",claim.fingerprint},{"rewards",Payload(current.amounts)},{"state","reserved"},{"reservedAt",FieldValue.ServerTimestamp},{"appliedAt",null}});
                return new ClaimReservation{state="reserved",operationId=claim.operationId,installationId=claim.installationId,fingerprint=claim.fingerprint,amounts=current.amounts};
            });
        }
        public async Task Acknowledge(RemoteClaim claim)
        {
            Require(claim.uid);var reference=database.Collection("reward_receipts").Document(claim.uid).Collection("claims").Document(claim.rewardId);
            await database.RunTransactionAsync(async transaction=>
            {
                var d=await transaction.GetSnapshotAsync(reference);if(!d.Exists)throw new InvalidOperationException("Reservation is missing.");
                var reserved=Reservation(d);
                if(reserved.operationId!=claim.operationId||reserved.installationId!=claim.installationId||reserved.fingerprint!=claim.fingerprint||!reserved.amounts.SequenceEqual(claim.grant.amounts))throw new InvalidOperationException("Receipt ownership mismatch. Restore the matching save or contact support.");
                if(reserved.state=="applied")return true;
                if(reserved.state!="reserved")throw new InvalidOperationException("Unknown receipt state.");
                transaction.Update(reference,new Dictionary<string,object>{{"state","applied"},{"appliedAt",FieldValue.ServerTimestamp}});return true;
            });
        }
    }
}

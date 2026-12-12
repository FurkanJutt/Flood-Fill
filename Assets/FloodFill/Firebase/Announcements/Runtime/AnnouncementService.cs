using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FloodFill.ThreeD;
using UnityEngine;

namespace FloodFill.RemoteServices.Announcements
{
    public sealed class AnnouncementService:MonoBehaviour
    {
        public static AnnouncementService Instance{get;private set;}
        public FirebaseConfiguration configuration;
        public event Action Changed;
        public string Status{get;private set;}="Waiting for verified Firebase account";
        public string LastError{get;private set;}="";
        public string LastRefresh{get;private set;}="Never";
        public bool Busy{get;private set;}
        public bool Tester{get;private set;}
        public int Invalid{get;private set;}
        public bool Truncated{get;private set;}
        static bool automaticPresented;
        public bool AutomaticPresented=>automaticPresented;
        public string Account=>uid;
        public int Epoch=>epoch;
        public AnnouncementHistory History{get;private set;}
        public readonly List<Announcement> Items=new List<Announcement>();
        readonly List<Announcement> fetched=new List<Announcement>();
        string uid,context;int epoch,failures;double next,check;bool stopping,wasEnabled;Task pending;
        IAnnouncementProvider provider;FirebasePlayerService subscribed;
        public static string Session{get;private set;}=Guid.NewGuid().ToString("N");
        public bool Enabled=>configuration!=null&&configuration.integrationEnabled&&configuration.announcementsEnabled;
        #if UNITY_EDITOR
        internal string verificationAccount;
        internal bool verificationReady,verificationOnline=true;
        internal void VerifyWith(IAnnouncementProvider fake,string account){provider=fake;verificationAccount=account;verificationReady=true;configuration=FirebaseConfiguration.Asset;AccountChanged();}
#endif
        bool Online=>
#if UNITY_EDITOR
            verificationAccount!=null?verificationOnline:
#endif
            Application.internetReachability!=NetworkReachability.NotReachable;
        bool Ready=>Enabled&&History!=null&&(
#if UNITY_EDITOR
            verificationAccount!=null?verificationReady:
#endif
            FirebasePlayerService.Instance?.ProfileBound==true);
        static double Now=>Time.realtimeSinceStartupAsDouble;
        static long Utc=>DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]static void Reset(){Instance=null;automaticPresented=false;Session=Guid.NewGuid().ToString("N");}
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]static void StartService(){var prefab=Resources.Load<GameObject>("AnnouncementService");if(Instance==null&&prefab!=null)Instantiate(prefab).name="AnnouncementService";}
        void Awake(){if(Instance!=null&&Instance!=this){Destroy(gameObject);return;}Instance=this;DontDestroyOnLoad(gameObject);configuration=configuration!=null?configuration:FirebaseConfiguration.Asset;provider=new AnnouncementProvider();}
        void Update()
        {
            var s=FirebasePlayerService.Instance;if(s!=subscribed){if(subscribed!=null)subscribed.Changed-=AccountChanged;subscribed=s;if(s!=null)s.Changed+=AccountChanged;}
            AccountChanged();if(Now<check)return;check=Now+1;
            if(!Enabled){if(wasEnabled){wasEnabled=false;epoch++;Items.Clear();fetched.Clear();Tester=false;Changed?.Invoke();}Status="Disabled";return;}
            if(!wasEnabled){wasEnabled=true;next=0;}
            if(!Online&&!Busy&&Status!="Offline — public cache only"){Status="Offline — public cache only";Changed?.Invoke();}
            Filter();if(Ready&&Online&&!Busy&&(pending==null||pending.IsCompleted)&&Now>=next)Refresh();
        }
        void AccountChanged()
        {
            var s=FirebasePlayerService.Instance;string id=s?.Identity?.uid;
            string key=string.IsNullOrEmpty(id)?null:id+"|"+s.AnnouncementAccountGeneration+"|"+ProfilePaths.PersistentPath;
#if UNITY_EDITOR
            if(verificationAccount!=null){id=verificationAccount;key=id+"|verification";}
#endif
            if(key==context)return;context=key;uid=id;epoch++;Items.Clear();fetched.Clear();Tester=false;History=null;next=0;failures=0;Status="Waiting for verified Firebase account";LastRefresh="Never";LastError="";
            if(id!=null)try{History=new AnnouncementHistory(id);if(configuration!=null&&configuration.announcementCacheEnabled)fetched.AddRange(History.Cached());}catch(Exception e){LastError=e.Message;Status="Local history unavailable; file preserved";}
            Changed?.Invoke();
        }
        public bool Current(string account,int ticket)=>!stopping&&Enabled&&uid==account&&epoch==ticket&&Ready;
        bool ScopeEnabled(Announcement a)=>a.scope=="global"?configuration.globalAnnouncementsEnabled:a.scope=="tester"?configuration.testerAnnouncementsEnabled:configuration.personalAnnouncementsEnabled;
        public void Filter()
        {
            var rows=Ready?Announcement.Ordered(fetched.Where(a=>ScopeEnabled(a)&&a.Eligible(Utc,AnnouncementPlatform.Name,AnnouncementPlatform.Build,Tester)&&(!a.Private||Online))).ToList():new List<Announcement>();
            if(!Items.SequenceEqual(rows)){Items.Clear();Items.AddRange(rows);Changed?.Invoke();}
        }
        public int Unread=>History==null?0:Items.Count(a=>!History.State(a).read);
        public IEnumerable<Announcement> Automatic()=>History==null?Enumerable.Empty<Announcement>():Items.Where(a=>History.AutoEligible(a,Session)).OrderBy(a=>History.State(a).read).ThenByDescending(a=>a.priority).ThenByDescending(a=>a.createdAt).ThenBy(a=>a.Key,StringComparer.Ordinal);
        async Task<T> Bound<T>(Task<T> task)
        {
            pending=task;
            if(await Task.WhenAny(task,Task.Delay(TimeSpan.FromSeconds(Math.Max(5,configuration.networkTimeout))))!=task)
            {_=task.ContinueWith(t=>{var observed=t.Exception;},TaskContinuationOptions.OnlyOnFaulted);throw new TimeoutException("Announcement request timed out.");}
            return await task;
        }
        public async void Refresh()
        {
            AccountChanged();if(!Online){Status="Offline — public cache only";Changed?.Invoke();return;}if(!Ready||Busy||(pending!=null&&!pending.IsCompleted))return;
            Busy=true;string account=uid;int ticket=epoch;LastRefresh=DateTime.UtcNow.ToString("u");Status="Loading announcements";Changed?.Invoke();
            try
            {
                bool tester=await Bound(provider.Tester(account));if(!Current(account,ticket))return;
                if(Tester&&!tester){Tester=false;fetched.RemoveAll(a=>a.scope=="tester");Filter();}Tester=tester;
                var rows=new List<Announcement>();int invalid=0;bool overflow=false;
                foreach(var scope in new[]{"global","tester","personal"})
                {
                    bool enabled=scope=="global"?configuration.globalAnnouncementsEnabled:scope=="tester"?configuration.testerAnnouncementsEnabled&&tester:configuration.personalAnnouncementsEnabled;
                    if(!enabled)continue;
                    try{var page=await Bound(provider.Fetch(scope,account,Mathf.Clamp(configuration.maximumAnnouncementDocumentsPerAudience,1,100)));if(!Current(account,ticket))return;rows.AddRange(page.items);invalid+=page.invalid;overflow|=page.truncated;}
                    catch(Firebase.Firestore.FirestoreException) when(scope=="tester"){Tester=false;rows.RemoveAll(a=>a.scope=="tester");}
                }
                if(tester){bool still=await Bound(provider.Tester(account));if(!Current(account,ticket))return;Tester=still;if(!still)rows.RemoveAll(a=>a.scope=="tester");}
                fetched.Clear();fetched.AddRange(rows);Invalid=invalid;Truncated=overflow;LastRefresh=DateTime.UtcNow.ToString("u");LastError="";Status=overflow?"Refreshed — audience query limit reached":"Refreshed";failures=0;
                if(configuration.announcementCacheEnabled)History.Cache(rows);else History.Cache(Array.Empty<Announcement>());
                next=Now+Math.Max(30,configuration.announcementRefreshInterval);Filter();
            }
            catch(Exception e){if(Current(account,ticket)){LastError=e.GetType().Name+": "+e.Message;Status="Offline/error — retry available";fetched.RemoveAll(a=>a.Private);Tester=false;next=Now+Math.Min(900,Math.Pow(2,Math.Min(++failures,8))*5);Filter();}}
            finally{Busy=false;if(!stopping)Changed?.Invoke();}
        }
        public async Task<Announcement> ValidateForPresentation(Announcement a)
        {
            Filter();if(!Ready||Busy||!Items.Contains(a))return null;if(!a.Private)return a;
            if(!Online||pending!=null&&!pending.IsCompleted)return null;
            Busy=true;string account=uid;int ticket=epoch;
            try
            {
                if(a.scope=="tester"&&!await Bound(provider.Tester(account))){if(Current(account,ticket)){Tester=false;fetched.RemoveAll(x=>x.scope=="tester");Filter();}return null;}
                if(!Current(account,ticket))return null;
                var fresh=await Bound(provider.Get(a.scope,account,a.id));if(!Current(account,ticket))return null;
                fetched.RemoveAll(x=>x.Key==a.Key);if(fresh!=null)fetched.Add(fresh);Filter();return fresh!=null&&Items.Contains(fresh)?fresh:null;
            }
            catch(Exception e){if(Current(account,ticket)){LastError="Private announcement access could not be verified ("+e.GetType().Name+")";fetched.RemoveAll(x=>x.scope==a.scope);Filter();}return null;}
            finally{Busy=false;if(!stopping)Changed?.Invoke();}
        }
        public void ReserveAutomatic()=>automaticPresented=true;
        public void Presented(Announcement a,bool automatic){if(!Ready)return;History.Presented(a,Session,automatic);if(automatic)automaticPresented=true;Changed?.Invoke();}
        public void Acknowledge(Announcement a,bool permanent){if(!Ready)return;History.Acknowledge(a,permanent);Changed?.Invoke();}
        public void MarkAll(){if(Ready){History.MarkAll(Items);Changed?.Invoke();}}
        public void ResetHistory(){if(FirebasePlayerService.DevelopmentAllowed&&Ready){History.Reset();Changed?.Invoke();}}
        public string Diagnostics(){if(!FirebasePlayerService.DevelopmentAllowed)return "";return "ANNOUNCEMENTS\n"+Status+"\nLast refresh: "+LastRefresh+"\nGlobal / Tester / Personal: "+string.Join(" / ",new[]{"global","tester","personal"}.Select(s=>Items.Count(a=>a.scope==s)))+"\nEligible / Unread / Pending automatic: "+Items.Count+" / "+Unread+" / "+(AutomaticPresented?0:Automatic().Count())+"\nInvalid: "+Invalid+" · Truncated: "+Truncated+"\nError: "+LastError;}
        void OnApplicationFocus(bool focused){if(focused&&Now>=next)check=0;}
        void OnDestroy(){stopping=true;epoch++;if(subscribed!=null)subscribed.Changed-=AccountChanged;if(Instance==this)Instance=null;}
    }
    internal static class AnnouncementPlatform
    {
        public static string Name=>Application.platform==RuntimePlatform.Android?"Android":Application.platform==RuntimePlatform.IPhonePlayer?"iOS":"Editor";
        static int? build;
        public static int Build
        {
            get
            {
                if(build.HasValue)return build.Value;build=-1;
#if UNITY_ANDROID && !UNITY_EDITOR
                try{using(var player=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))using(var activity=player.GetStatic<AndroidJavaObject>("currentActivity"))using(var pm=activity.Call<AndroidJavaObject>("getPackageManager"))using(var info=pm.Call<AndroidJavaObject>("getPackageInfo",activity.Call<string>("getPackageName"),0))build=info.Get<int>("versionCode");}catch(Exception){}
#elif UNITY_IOS && !UNITY_EDITOR
                build=AnnouncementBuildVersion();
#endif
                return build.Value;
            }
        }
#if UNITY_IOS && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")]static extern int AnnouncementBuildVersion();
#endif
    }
}

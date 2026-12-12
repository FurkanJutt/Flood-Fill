using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FloodFill.CloudSave;
using FloodFill.ThreeD;
using UnityEngine;

namespace FloodFill.RemoteServices.Messaging
{
    public sealed class MessagingService:MonoBehaviour
    {
        public static MessagingService Instance{get;private set;}
        public FirebaseConfiguration configuration;
        public string InitializationStatus{get;private set;}="Waiting for Firebase";
        public string RegistrationStatus{get;private set;}="Not registered";
        public string LastTitle{get;private set;}="None";
        public string LastBody{get;private set;}="None";
        public string LastReceivedUtc{get;private set;}="Never";
        public NotificationPermissionState PermissionStatus{get;private set;}=NotificationPermissionState.Unknown;
        public bool PermissionRequestPending{get;private set;}
        public bool Busy=>busy;
        public int PendingCount=>inbox.pending.Count;
        public string MaskedIdentifier=>string.IsNullOrEmpty(token)?"Unavailable":FirebaseAuthenticationDiagnostics.Id(token);
        public string MaskedInstallation=>string.IsNullOrEmpty(installation)?"Unavailable":FirebaseAuthenticationDiagnostics.Id(installation);
        public bool HasToken=>!string.IsNullOrEmpty(token);
        public bool HasRegistration=>HasToken||!string.IsNullOrEmpty(installation);
        public bool CanRetryRegistration=>FirebasePlayerService.DevelopmentAllowed&&Enabled&&platform?.Supported==true&&!busy&&(operation==null||operation.IsCompleted);
        public event Action Changed;
        IMessagingPlatform platform;INotificationPermission permission;
        Func<Task> dependencies;Func<bool> online;
        Action<string> onToken,onInstallation;Action<PushNotice> onMessage;
        bool attached,started,busy,stopping;volatile bool foreground;int generation,retries,mailCount;
        double nextAttempt,nextPermission,permissionDeadline;
        Task operation;string token,installation,askedKey;MobileUI menuUI;double nextMenuLookup;
        readonly ConcurrentQueue<Action> mailbox=new ConcurrentQueue<Action>();
        [Serializable] sealed class Inbox {public List<PushNotice> pending=new List<PushNotice>();public List<string> recent=new List<string>();}
        Inbox inbox=new Inbox();
        static double Now=>Time.realtimeSinceStartupAsDouble;
        string StorePath=>Path.Combine(ProfilePaths.DevicePath,"firebase-messaging-inbox-v1.json");
        string AskedKey=>askedKey??(askedKey="FloodFill.Messaging.PermissionRequested.v1."+CloudProfileStorage.Hash(ProfilePaths.DevicePath));
        bool Requested=>PlayerPrefs.GetInt(AskedKey,0)!=0;
        bool Enabled=>configuration!=null&&configuration.integrationEnabled&&configuration.messagingEnabled;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]static void ResetStatics()=>Instance=null;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]static void Bootstrap()
        {if(Instance!=null)return;var prefab=Resources.Load<GameObject>("FirebaseMessagingService");if(prefab!=null)Instantiate(prefab).name="FirebaseMessagingService";}
        void Awake()
        {
            if(Instance!=null&&Instance!=this){Destroy(gameObject);return;}Instance=this;DontDestroyOnLoad(gameObject);
            configuration=configuration!=null?configuration:FirebaseConfiguration.Asset;
            platform=new FirebaseMessagingPlatform();permission=new AndroidNotificationPermission();
            dependencies=()=>FirebasePlayerService.Instance!=null?FirebasePlayerService.Instance.EnsureDependenciesAsync():Task.FromException(new InvalidOperationException("Firebase startup is not ready."));
            online=()=>Application.internetReachability!=NetworkReachability.NotReachable;foreground=Application.isFocused;Load();
        }
        void Update()
        {
            while(mailbox.TryDequeue(out var action)){Interlocked.Decrement(ref mailCount);action();}
            if(!Enabled){if(attached)Detach();InitializationStatus="Disabled";return;}
            if(Now>=nextPermission){nextPermission=Now+1;RefreshPermission();}
            if(PermissionRequestPending&&Now>permissionDeadline){PermissionRequestPending=false;RefreshPermission();}
            if(foreground&&configuration.notificationPermissionRequestEnabled&&!Requested&&!PermissionRequestPending&&PermissionStatus==NotificationPermissionState.NotRequested)
            {
                if(menuUI==null&&Now>=nextMenuLookup){nextMenuLookup=Now+.5;menuUI=FindAnyObjectByType<MobileUI>();}
                if(menuUI?.MessagingMainMenuSafePoint==true)RequestPermission();
            }
            if(!platform.Supported){InitializationStatus="Editor/unsupported platform — previews only";return;}
            if(!online()){if(!busy)RegistrationStatus="Offline — registration will retry when connected";return;}
            if(!busy&&Now>=nextAttempt&&retries<=configuration.automaticRetries&&!HasRegistration&&(operation==null||operation.IsCompleted))Register();
        }
        async void Register()
        {
            if(busy||stopping||!Enabled)return;busy=true;retries++;int ticket=generation;
            try
            {
                InitializationStatus="Initializing asynchronously";operation=dependencies();await Bounded(operation);
                if(!Current(ticket))return;
                if(!started)
                {
                    permission.ConfigureChannel();Attach(ticket);operation=platform.StartAsync();await Bounded(operation);
                    if(!Current(ticket))return;started=true;
                }
                InitializationStatus="Ready";RegistrationStatus="Registering device";Changed?.Invoke();
                operation=platform.RegisterAsync();await Bounded(operation);
                if(!Current(ticket))return;
                RegistrationStatus=HasRegistration?"Registered (identifier available)":"Registration completed; waiting for identifier callback";
                nextAttempt=Now+Math.Max(30,configuration.retryDelay);
            }
            catch(Exception error)
            {
                if(Current(ticket)){InitializationStatus=started?"Ready":"Unavailable; gameplay unaffected";RegistrationStatus="Registration failed ("+error.GetType().Name+")";nextAttempt=Now+Math.Min(configuration.maximumRetryDelay,configuration.retryDelay*Math.Pow(2,Math.Min(retries,10)));Log("Registration attempt failed: "+error.GetType().Name);}
            }
            finally{busy=false;Changed?.Invoke();}
        }
        async Task Bounded(Task task)
        {
            if(await Task.WhenAny(task,Task.Delay(TimeSpan.FromSeconds(Math.Max(5,configuration.networkTimeout))))!=task)
            {_=task.ContinueWith(t=>{var observed=t.Exception;},TaskContinuationOptions.OnlyOnFaulted);throw new TimeoutException();}
            await task;
        }
        bool Current(int ticket)=>this!=null&&!stopping&&isActiveAndEnabled&&Enabled&&ticket==generation;
        void Post(int ticket,Action action)
        {
            if(Interlocked.Increment(ref mailCount)>64){Interlocked.Decrement(ref mailCount);return;}
            mailbox.Enqueue(()=>{if(Current(ticket))action();});
        }
        void Attach(int ticket)
        {
            if(attached)return;attached=true;
            onToken=value=>Post(ticket,()=>{if(!string.IsNullOrEmpty(value)){token=value;retries=0;RegistrationStatus="Registered (FCM token available)";Changed?.Invoke();}});
            onInstallation=value=>Post(ticket,()=>{if(!string.IsNullOrEmpty(value)){installation=value;retries=0;RegistrationStatus="Registered (Firebase Installation ID available)";Changed?.Invoke();}});
            onMessage=value=>{bool wasForeground=foreground;Post(ticket,()=>Receive(value,wasForeground));};
            platform.Token+=onToken;platform.Installation+=onInstallation;platform.Received+=onMessage;
        }
        void Detach()
        {
            generation++;if(attached){platform.Token-=onToken;platform.Installation-=onInstallation;platform.Received-=onMessage;platform.Stop();}
            attached=started=false;token=installation=null;
        }
        static string Text(string value,int maximum)=>string.IsNullOrWhiteSpace(value)?"":value.Substring(0,Math.Min(value.Length,maximum));
        void Receive(PushNotice notice,bool foregroundMessage=true)
        {
            if(notice==null)return;
            var copy=new PushNotice{title=Text(notice.title,160),body=Text(notice.body,1200),opened=notice.opened,preview=notice.preview,receivedUtc=DateTime.UtcNow.ToString("O")};
            if(copy.title.Length==0&&copy.body.Length==0)return;
            copy.id=CloudProfileStorage.Hash(string.IsNullOrEmpty(notice.id)?copy.title+"|"+copy.body:notice.id);
            LastTitle=copy.title;LastBody=copy.body;LastReceivedUtc=copy.receivedUtc;
            if(inbox.recent.Contains(copy.id)){Changed?.Invoke();return;}
            inbox.recent.Add(copy.id);if(inbox.recent.Count>128)inbox.recent.RemoveAt(0);
            // An OS-tray tap resumes normally; do not repeat its notification as a banner.
            if(!copy.opened&&foregroundMessage&&configuration.foregroundNotificationDisplayEnabled){if(inbox.pending.Count>=32)inbox.pending.RemoveAt(0);inbox.pending.Add(copy);}
            Save();Changed?.Invoke();
        }
        void Load()
        {
            try{if(File.Exists(StorePath))inbox=JsonUtility.FromJson<Inbox>(File.ReadAllText(StorePath))??new Inbox();}
            catch{inbox=new Inbox();}
            inbox.pending=(inbox.pending??new List<PushNotice>()).Where(n=>n!=null&&n.title!=null&&n.body!=null&&(!n.preview||FirebasePlayerService.DevelopmentAllowed)).Take(32).ToList();inbox.recent=(inbox.recent??new List<string>()).Take(128).ToList();
        }
        void Save(){try{CloudProfileStorage.AtomicText(StorePath,JsonUtility.ToJson(inbox));}catch(Exception e){Log("Notification queue persistence unavailable: "+e.GetType().Name);}}
        public PushNotice Peek()=>Enabled&&configuration.foregroundNotificationDisplayEnabled?inbox.pending.FirstOrDefault():null;
        public void Complete(string id){if(inbox.pending.Count>0&&inbox.pending[0].id==id){inbox.pending.RemoveAt(0);Save();}}
        public void RefreshPermission(){PermissionStatus=permission.Read(Requested);Changed?.Invoke();}
        public void RequestPermission()
        {
            if(!Enabled||!foreground||PermissionRequestPending||!configuration.notificationPermissionRequestEnabled)return;
            if(ThreeD.Tutorial.TutorialStartup.Profile?.completed!=true||ThreeD.Tutorial.TutorialPolicy.Active)return;
            RefreshPermission();if(Requested||PermissionStatus!=NotificationPermissionState.NotRequested){ManagePermission();return;}
            // Persist BEFORE opening the system dialog: denial, dismissal or restart never loops.
            PlayerPrefs.SetInt(AskedKey,1);PlayerPrefs.Save();PermissionRequestPending=true;permissionDeadline=Now+60;
            int ticket=generation;
            try{permission.Request(()=>Post(ticket,()=>{PermissionRequestPending=false;RefreshPermission();}));}
            catch(Exception error){PermissionRequestPending=false;Log("Permission request unavailable: "+error.GetType().Name);RefreshPermission();}
        }
        public void ManagePermission(){if(!platform.Supported)return;try{permission.Manage();}catch(Exception error){Log("Android notification settings unavailable: "+error.GetType().Name);}}
        void OnApplicationFocus(bool focused){foreground=focused;if(focused){PermissionRequestPending=false;nextPermission=0;}}
        void OnApplicationPause(bool paused){foreground=!paused&&Application.isFocused;if(!paused)nextPermission=0;}
        [System.Diagnostics.Conditional("UNITY_EDITOR"),System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
        void Log(string message){if(configuration?.developmentLogging==true)Debug.Log("[FirebaseMessaging] "+message);}
        public void RetryRegistration(){if(!FirebasePlayerService.DevelopmentAllowed)return;retries=0;nextAttempt=0;if(CanRetryRegistration&&online())Register();}
        public void CopyRegistrationIdentifier(){if(FirebasePlayerService.DevelopmentAllowed&&Enabled&&HasRegistration)GUIUtility.systemCopyBuffer=!string.IsNullOrEmpty(installation)?installation:token;}
        public void PreviewNotification(){if(FirebasePlayerService.DevelopmentAllowed)Receive(new PushNotice{id="preview-"+Guid.NewGuid().ToString("N"),preview=true,title="FLOOD FILL",body="This is a notification preview. No game data or rewards are changed."});}
        public string Diagnostics()=>!FirebasePlayerService.DevelopmentAllowed?"Messaging diagnostics are unavailable.":"MESSAGING\nInitialization: "+InitializationStatus+"\nPermission: "+PermissionStatus+"\nDevice: "+RegistrationStatus+"\nFCM token: "+MaskedIdentifier+"\nInstallation ID: "+MaskedInstallation+"\nLast title: "+LastTitle+"\nLast message: "+LastBody+"\nReceived UTC: "+LastReceivedUtc+"\nQueued: "+PendingCount;
        void OnDisable(){if(Instance==this)Detach();}
        void OnApplicationQuit(){stopping=true;generation++;}
        void OnDestroy(){if(Instance!=this)return;Detach();Changed=null;Instance=null;}
#if UNITY_EDITOR
        public void ConfigureVerification(IMessagingPlatform value,INotificationPermission permissions,Func<Task> initialize,Func<bool> connectivity)
        {if(!Application.isBatchMode||!ProfilePaths.IsIsolatedRoot(ProfilePaths.EditorTestRoot))throw new InvalidOperationException("Isolated verification required");Detach();platform=value;permission=permissions;dependencies=initialize;online=connectivity;operation=null;busy=false;foreground=true;retries=0;nextAttempt=nextPermission=0;}
        public void ReceiveVerification(PushNotice notice)=>Receive(notice);
        public void TickVerification()=>Update();
#endif
    }
}

using System;
namespace FloodFill.AppUpdates
{
    public enum UpdateChoice {None,Flexible,Immediate}
    public enum UpdateState {Idle,Unsupported,Checking,Current,Available,NativeFlow,Downloading,Ready,Preparing,Installing,Postponed,Canceled,Failed}
    public sealed class UpdateInfo
    {
        public int availability,version,priority,status;public int? staleness;
        public bool flexible,immediate;public ulong downloaded,total;
    }
    public interface IUpdateCheck {bool Done{get;} string Error{get;} UpdateInfo Info{get;}}
    public interface IUpdateFlow {bool Done{get;} string Error{get;} int Status{get;} ulong Downloaded{get;} ulong Total{get;}}
    public interface IUpdateInstall {bool Done{get;} string Error{get;}}
    public interface IUpdateProvider
    {
        bool Supported{get;} IUpdateCheck Check();IUpdateFlow Start(UpdateChoice choice);IUpdateInstall Install();
    }
    // SDK-independent policy. A timed-out native task retains its lock until it returns.
    public sealed class AppUpdateSession
    {
        readonly IUpdateProvider provider;readonly AppUpdateConfiguration config;readonly Func<double> now;
        IUpdateCheck check;IUpdateFlow flow;IUpdateInstall install;double deadline,flowDeadline;bool suspended,flowWarned,providerFault,resumeUsed,timedOut,startupAttempted,manual,prompted,readyDeferred,recoverPending;
        public UpdateState State{get;private set;}=UpdateState.Idle;
        public UpdateInfo Info{get;private set;}
        public UpdateChoice Choice{get;private set;}
        public string Result{get;private set;}="Not checked";
        public string Error{get;private set;}="";
        public string SdkError{get;private set;}="None";
        public string Exception{get;private set;}="";
        public string LastCheckUtc{get;private set;}="Not checked";
        public ulong Downloaded{get;private set;}public ulong Total{get;private set;}
        public bool Busy=>check!=null||flow!=null||install!=null||State==UpdateState.Preparing;
        public bool PromptPending{get;private set;}
        public bool ResumeImmediate{get;private set;}
        public event Action Changed;
        public AppUpdateSession(IUpdateProvider provider,AppUpdateConfiguration config,Func<double> clock){this.provider=provider;this.config=config;now=clock;}
        public static UpdateChoice Select(UpdateInfo i,AppUpdateConfiguration c)
        {
            if(i==null||i.availability!=2&&i.availability!=3)return UpdateChoice.None;
            if(c.immediateUpdates&&i.immediate&&(i.availability==3||i.priority>=c.immediatePriorityThreshold))return UpdateChoice.Immediate;
            return c.flexibleUpdates&&i.flexible?UpdateChoice.Flexible:UpdateChoice.None;
        }
        public void Startup(){if(startupAttempted)return;startupAttempted=true;if(config.enabledUpdates&&config.automaticStartupCheck)Check(false);}
        public void Check(bool user)
        {
            if(!config.enabledUpdates){Set(UpdateState.Unsupported,"Application updates disabled.");return;}
            if(Busy)return;
            if(user&&State==UpdateState.Ready){readyDeferred=false;PromptPending=true;Changed?.Invoke();return;}
            if(user&&State==UpdateState.Available){PromptPending=true;Changed?.Invoke();return;}
            if(!provider.Supported){Set(UpdateState.Unsupported,"Google Play updates unavailable.");return;}
            manual=user;timedOut=false;Error=Exception="";LastCheckUtc=DateTime.UtcNow.ToString("O");
            try{check=provider.Check();deadline=now()+Math.Max(1,config.checkTimeout);Set(UpdateState.Checking,"Checking for updates...");}
            catch(System.Exception e){FailException(e);}
        }
        public void SetSuspended(bool value)
        {suspended=value;if(!value&&flow!=null)flowDeadline=now()+config.nativeConfirmationTimeout;}
        public void Foreground(){if(Busy){recoverPending=true;return;}Check(false);}
        public void Tick()
        {
            if(providerFault)return;
            try
            {
                if(check!=null)
                {
                    if(check.Done)
                    {
                        var completed=check;check=null;if(!string.IsNullOrEmpty(completed.Error)){SdkError=completed.Error;Fail(completed.Error);return;}
                        Info=completed.Info;if(Info==null){Fail("Missing update information");return;}
                        Choice=Select(Info,config);Downloaded=Info.downloaded;Total=Info.total;
                        if(Info.status==3){PromptPending=manual||!readyDeferred;Set(UpdateState.Ready,"Update ready to install.");}
                        else if(Info.availability==3&&Choice==UpdateChoice.Immediate&&!resumeUsed){ResumeImmediate=true;Set(UpdateState.Available,"Interrupted immediate update ready to resume.");}
                        else if(Info.status==1||Info.status==2){Set(UpdateState.Downloading,"Downloading update...");}
                        else if(Info.availability==1){PromptPending=false;Set(UpdateState.Current,"Your game is up to date.");}
                        else if(Choice!=UpdateChoice.None){PromptPending=manual||!prompted;Set(UpdateState.Available,"Update available.");}
                        else{PromptPending=false;Set(UpdateState.Unsupported,Info.availability==2?"No supported update type is available.":"Update availability is unknown.");}
                    }
                    else if(!timedOut&&now()>=deadline){timedOut=true;Fail("Update check timed out; gameplay continues. Waiting for the existing SDK request.");}
                }
                if(flow!=null)
                {
                    var status=flow.Status;var bytes=flow.Downloaded;var total=flow.Total;
                    bool progress=bytes!=Downloaded||total!=Total;Downloaded=bytes;Total=total;
                    if(progress){flowDeadline=now()+config.downloadStallTimeout;flowWarned=false;}
                    if(!flow.Done&&!suspended&&!flowWarned&&now()>=flowDeadline)
                    {flowWarned=true;prompted=true;Fail("Update request stalled; waiting for Google Play. Gameplay remains available.");}
                    if(flow.Done)
                    {
                        string error=flow.Error;flow=null;recoverPending=false;
                        if(!string.IsNullOrEmpty(error)){SdkError=error;prompted=true;PromptPending=false;if(error=="ErrorUserCanceled")Set(UpdateState.Canceled,"Update canceled.");else Fail(error);}
                        else{PromptPending=!readyDeferred;Set(UpdateState.Ready,"Download completed. Update ready to install.");}
                    }
                    else if(status==2&&!flowWarned){if(State!=UpdateState.Downloading)Set(UpdateState.Downloading,"Update accepted; downloading update...");else if(progress)Changed?.Invoke();}
                }
                if(install!=null)
                {
                    if(install.Done){var error=install.Error;install=null;if(!string.IsNullOrEmpty(error)){SdkError=error;Fail(error);}else Set(UpdateState.Installing,"Installation requested; Google Play will restart the game.");}
                    else if(!timedOut&&now()>=deadline){timedOut=true;Error="Installation confirmation timed out; waiting for Google Play.";Changed?.Invoke();}
                }
                if(recoverPending&&!Busy){recoverPending=false;Check(false);}
            }
            catch(System.Exception e){providerFault=true;FailException(e);}
        }
        public bool CanPresent(bool safe)=>safe&&!Busy&&(PromptPending||ResumeImmediate)&&(State==UpdateState.Available||State==UpdateState.Ready);
        public void Postpone(){prompted=true;ResumeImmediate=false;PromptPending=false;if(State==UpdateState.Ready)readyDeferred=true;Result=State==UpdateState.Ready?"Update ready to install (postponed).":"Update postponed for this launch.";Changed?.Invoke();}
        public void Proceed(Action<Action<bool>> save)
        {
            if(Busy||State!=UpdateState.Available&&State!=UpdateState.Ready)return;
            bool installing=State==UpdateState.Ready;if(installing)readyDeferred=true;if(ResumeImmediate)resumeUsed=true;PromptPending=false;ResumeImmediate=false;prompted=true;
            if(!installing&&Choice==UpdateChoice.Flexible){StartFlow();return;}
            Set(UpdateState.Preparing,"Saving local progress before installation...");
            try{save(success=>{if(State!=UpdateState.Preparing)return;if(!success){Fail("Local progress could not be saved. Installation was not requested.");return;}if(installing)Install();else StartFlow();});}
            catch(System.Exception e){FailException(e);}
        }
        void StartFlow(){try{if(Choice==UpdateChoice.Immediate)resumeUsed=true;flow=provider.Start(Choice);flowWarned=false;flowDeadline=now()+config.nativeConfirmationTimeout;Set(UpdateState.NativeFlow,"Native "+Choice+" update flow started.");}catch(System.Exception e){FailException(e);}}
        void Install(){try{timedOut=false;install=provider.Install();deadline=now()+Math.Max(1,config.checkTimeout);Set(UpdateState.Installing,"Local progress saved; installation requested.");}catch(System.Exception e){FailException(e);}}
        void Fail(string error){Error=error;PromptPending=false;ResumeImmediate=false;Set(UpdateState.Failed,"Unable to update: "+error);}
        void FailException(System.Exception e){Exception=e.GetType().Name+": "+e.Message;Fail(Exception);}
        void Set(UpdateState state,string result){State=state;Result=result;Changed?.Invoke();}
        public string Status=>State==UpdateState.Downloading?(Total>0?"Downloading update... "+Math.Min(100,Downloaded*100d/Total).ToString("0")+"%":"Downloading update..."):Result;
    }
}

namespace FloodFill.AppUpdates
{
    // No Java calls, Google Play requests, or mock production traffic outside Android.
    public sealed class GooglePlayUpdateProvider:IUpdateProvider
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        Google.Play.AppUpdate.AppUpdateManager manager;
        Google.Play.AppUpdate.AppUpdateInfo current;
        Google.Play.AppUpdate.AppUpdateManager Manager=>manager??(manager=new Google.Play.AppUpdate.AppUpdateManager());
        public bool Supported=>true;
        sealed class CheckRequest:IUpdateCheck
        {
            readonly Google.Play.Common.PlayAsyncOperation<Google.Play.AppUpdate.AppUpdateInfo,Google.Play.AppUpdate.AppUpdateErrorCode> request;
            readonly GooglePlayUpdateProvider owner;
            public CheckRequest(GooglePlayUpdateProvider owner){this.owner=owner;request=owner.Manager.GetAppUpdateInfo();}
            public bool Done=>request.IsDone;
            public string Error=>request.IsSuccessful?null:request.Error.ToString();
            public UpdateInfo Info
            {
                get
                {
                    var i=request.GetResult();owner.current=i;
                    return new UpdateInfo{availability=(int)i.UpdateAvailability,status=(int)i.AppUpdateStatus,version=i.AvailableVersionCode,priority=i.UpdatePriority,staleness=i.ClientVersionStalenessDays,downloaded=i.BytesDownloaded,total=i.TotalBytesToDownload,
                        flexible=i.IsUpdateTypeAllowed(Google.Play.AppUpdate.AppUpdateOptions.FlexibleAppUpdateOptions()),immediate=i.IsUpdateTypeAllowed(Google.Play.AppUpdate.AppUpdateOptions.ImmediateAppUpdateOptions())};
                }
            }
        }
        sealed class Flow:IUpdateFlow
        {
            readonly Google.Play.AppUpdate.AppUpdateRequest request;
            public Flow(Google.Play.AppUpdate.AppUpdateRequest request){this.request=request;}
            public bool Done=>request.IsDone;public string Error=>request.Error==Google.Play.AppUpdate.AppUpdateErrorCode.NoError?null:request.Error.ToString();
            public int Status=>(int)request.Status;public ulong Downloaded=>request.BytesDownloaded;public ulong Total=>request.TotalBytesToDownload;
        }
        sealed class Installation:IUpdateInstall
        {
            readonly Google.Play.Common.PlayAsyncOperation<Google.Play.Common.VoidResult,Google.Play.AppUpdate.AppUpdateErrorCode> request;
            public Installation(Google.Play.AppUpdate.AppUpdateManager manager){request=manager.CompleteUpdate();}
            public bool Done=>request.IsDone;public string Error=>request.IsSuccessful?null:request.Error.ToString();
        }
        public IUpdateCheck Check()=>new CheckRequest(this);
        public IUpdateFlow Start(UpdateChoice choice)
        {
            var info=current;current=null;
            if(info==null)throw new System.InvalidOperationException("Check update availability before starting a flow.");
            return new Flow(Manager.StartUpdate(info,choice==UpdateChoice.Immediate?Google.Play.AppUpdate.AppUpdateOptions.ImmediateAppUpdateOptions():Google.Play.AppUpdate.AppUpdateOptions.FlexibleAppUpdateOptions()));
        }
        public IUpdateInstall Install()=>new Installation(Manager);
#else
        public bool Supported=>false;
        public IUpdateCheck Check()=>throw new System.PlatformNotSupportedException();
        public IUpdateFlow Start(UpdateChoice choice)=>throw new System.PlatformNotSupportedException();
        public IUpdateInstall Install()=>throw new System.PlatformNotSupportedException();
#endif
    }
}

#if UNITY_EDITOR
using System;
namespace FloodFill.ThreeD.Advertisements
{
    // Session-only Editor state. This type, its consent simulation and fault injection do
    // not exist in Android/iOS players; their real GoogleConsentGateway is unchanged.
    internal static class EditorAdvertisementSimulation
    {
        internal enum Failure { None, Load, Display }
        internal static bool ConsentAllowed=true;
        internal static bool Quitting;
        internal static Failure NextFailure;
        internal static bool EndingPlayMode=>Quitting||!UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode;
        internal static bool Consume(Failure value)
        {if(NextFailure!=value)return false;NextFailure=Failure.None;return true;}
    }
    internal sealed class EditorConsentGateway:IConsentGateway
    {
        AdvertisementConfiguration configuration;
        public bool CanRequest=>configuration!=null&&configuration.mode==AdvertisementMode.TestAds&&EditorAdvertisementSimulation.ConsentAllowed;
        public bool PrivacyRequired=>false;
        public string Status=>"EDITOR SIMULATION · "+(CanRequest?"allowed (Test Ads only)":"blocked");
        public void Update(AdvertisementConfiguration config,bool debugAllowed,Action<string> completed){configuration=config;completed(null);}
        public void Form(bool privacyOptions,Action<string> completed)=>completed(null);
        public void Reset(){EditorAdvertisementSimulation.ConsentAllowed=true;}
    }
    // Decorates actual Google SDK Unity clients rather than replacing their prefabs or reward callback.
    internal sealed class EditorSdkAdvertisementHandle:IAdvertisementHandle
    {
        IAdvertisementHandle inner;
        EditorAdvertisementPresentation presentation;
        readonly bool interstitial;
        bool ended,disposed,shown;float previousTimeScale;
        Action<string> completed;
        internal EditorSdkAdvertisementHandle(IAdvertisementHandle value,bool isInterstitial){inner=value;interstitial=isInterstitial;}
        public bool Ready=>!disposed&&inner!=null&&inner.Ready;
        public void Show(Action earned,Action<string> finished)
        {
            shown=true;completed=finished;previousTimeScale=UnityEngine.Time.timeScale;
            if(EditorAdvertisementSimulation.Consume(EditorAdvertisementSimulation.Failure.Display)){Finish("Simulated Editor advertisement display failure.");return;}
            var before=EditorAdvertisementPresentation.Snapshot();
            try
            {
                inner.Show(()=>{if(presentation!=null)presentation.MarkEarned();earned?.Invoke();},Finish);
                // The SDK Editor helper changes timeScale. Game pause ownership remains with our service.
                UnityEngine.Time.timeScale=previousTimeScale;
                presentation=EditorAdvertisementPresentation.Attach(before,interstitial,previousTimeScale,
                    ()=>Finish("SDK Editor advertisement was removed before closure."),SimulateFailure);
            }
            catch{UnityEngine.Time.timeScale=previousTimeScale;throw;}
        }
        void SimulateFailure()
        {
            Finish("Simulated Editor advertisement display failure.");
            if(presentation!=null)presentation.CloseSdk();
        }
        void Finish(string error){if(ended)return;ended=true;completed?.Invoke(error);}
        public void Dispose()
        {
            if(disposed)return;disposed=true;
            if(presentation!=null){presentation.Detach();presentation=null;}
            // SDK cached-interstitial destruction can lazily create AdBehaviour. Avoid spawning
            // SDK objects during scene teardown; Unity destroys Editor prefab objects on exit.
            if(!EditorAdvertisementSimulation.EndingPlayMode)inner?.Dispose();
            inner=null;
            if(shown&&!EditorAdvertisementSimulation.EndingPlayMode)UnityEngine.Time.timeScale=previousTimeScale;
        }
    }
}
#endif

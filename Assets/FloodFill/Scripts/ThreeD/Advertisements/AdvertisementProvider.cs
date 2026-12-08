using System;
using GoogleMobileAds.Api;
using GoogleMobileAds.Ump.Api;
namespace FloodFill.ThreeD.Advertisements
{
    internal interface IAdvertisementHandle:IDisposable
    {
        bool Ready {get;}
        void Show(Action earned,Action<string> ended);
    }
    internal interface IAdvertisementProvider
    {
        void Initialize(Action complete);
        void Load(string unit,bool interstitial,Action<IAdvertisementHandle,string> complete);
    }
    internal sealed class GoogleAdvertisementProvider:IAdvertisementProvider
    {
        public void Initialize(Action complete)=>MobileAds.Initialize(_=>complete());
        public void Load(string unit,bool interstitial,Action<IAdvertisementHandle,string> complete)
        {
#if UNITY_EDITOR
            if(!AdvertisementConfiguration.OfficialTestUnit(unit,interstitial)){complete(null,"Production ad units are prohibited in the Unity Editor.");return;}
            if(EditorAdvertisementSimulation.Consume(EditorAdvertisementSimulation.Failure.Load)){complete(null,"Simulated Editor advertisement load failure.");return;}
#endif
            if(interstitial)InterstitialAd.Load(unit,new AdRequest(),(ad,error)=>complete(ad==null?null:Wrap(new InterstitialHandle(ad),true),error?.ToString()));
            else RewardedAd.Load(unit,new AdRequest(),(ad,error)=>complete(ad==null?null:Wrap(new RewardedHandle(ad),false),error?.ToString()));
        }
        static IAdvertisementHandle Wrap(IAdvertisementHandle handle,bool interstitial)
        {
#if UNITY_EDITOR
            return new EditorSdkAdvertisementHandle(handle,interstitial);
#else
            return handle;
#endif
        }
        sealed class RewardedHandle:IAdvertisementHandle
        {
            RewardedAd ad;Action closed;Action<AdError> failed;
            public RewardedHandle(RewardedAd value){ad=value;}
            public bool Ready=>ad!=null&&ad.CanShowAd();
            public void Show(Action earned,Action<string> ended)
            {
                closed=()=>ended(null);failed=error=>ended(error?.ToString());
                ad.OnAdFullScreenContentClosed+=closed;ad.OnAdFullScreenContentFailed+=failed;
                // Earned is intentionally independent of close/fail. Never reward from those events.
                ad.Show(_=>earned());
            }
            public void Dispose(){if(ad==null)return;ad.OnAdFullScreenContentClosed-=closed;ad.OnAdFullScreenContentFailed-=failed;ad.Destroy();ad=null;}
        }
        sealed class InterstitialHandle:IAdvertisementHandle
        {
            InterstitialAd ad;Action closed;Action<AdError> failed;
            public InterstitialHandle(InterstitialAd value){ad=value;}
            public bool Ready=>ad!=null&&ad.CanShowAd();
            public void Show(Action earned,Action<string> ended)
            {closed=()=>ended(null);failed=error=>ended(error?.ToString());ad.OnAdFullScreenContentClosed+=closed;ad.OnAdFullScreenContentFailed+=failed;ad.Show();}
            public void Dispose(){if(ad==null)return;ad.OnAdFullScreenContentClosed-=closed;ad.OnAdFullScreenContentFailed-=failed;ad.Destroy();ad=null;}
        }
    }
    internal interface IConsentGateway
    {
        bool CanRequest {get;}
        bool PrivacyRequired {get;}
        string Status {get;}
        void Update(AdvertisementConfiguration config,bool debugAllowed,Action<string> completed);
        void Form(bool privacyOptions,Action<string> completed);
        void Reset();
    }
    internal sealed class GoogleConsentGateway:IConsentGateway
    {
        public bool CanRequest=>ConsentInformation.CanRequestAds();
        public bool PrivacyRequired=>ConsentInformation.PrivacyOptionsRequirementStatus==PrivacyOptionsRequirementStatus.Required;
        public string Status=>ConsentInformation.ConsentStatus.ToString();
        public void Update(AdvertisementConfiguration config,bool debugAllowed,Action<string> completed)
        {
            var parameters=new ConsentRequestParameters();
            if(debugAllowed&&config.enableConsentDebug)
            {
                // Resolve named values against this installed SDK; unsupported geography stays Disabled.
                var debug=new ConsentDebugSettings{TestDeviceHashedIds=config.consentTestDeviceHashes};
                string name=config.debugGeography.ToString();
                if(Enum.TryParse<DebugGeography>(name,out var geography))debug.DebugGeography=geography;
                parameters.ConsentDebugSettings=debug;
            }
            ConsentInformation.Update(parameters,error=>completed(error?.Message));
        }
        public void Form(bool privacyOptions,Action<string> completed)
        {
            if(privacyOptions)ConsentForm.ShowPrivacyOptionsForm(error=>completed(error?.Message));
            else ConsentForm.LoadAndShowConsentFormIfRequired(error=>completed(error?.Message));
        }
        public void Reset()=>ConsentInformation.Reset();
    }
}

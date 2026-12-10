using System;
using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using GooglePlayGames;
using GooglePlayGames.BasicApi;
#endif

namespace FloodFill.PlatformServices
{
    internal enum GooglePlayGamesAuthenticationResult { Success, Canceled, InternalError }
    internal interface IGooglePlayGamesAuthentication
    {
        bool IsSupported { get; }
        bool NetworkAvailable { get; }
        bool ServicesAvailable(out string diagnostic);
        void Initialize();
        void Authenticate(bool manual, Action<GooglePlayGamesAuthenticationResult> completed);
        bool IsAuthenticated { get; }
        string PlayerId { get; }
        string DisplayName { get; }
    }
    internal static class GooglePlayGamesAuthentication
    {
        internal static IGooglePlayGamesAuthentication Create()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            return new AndroidAuthentication();
#else
            return new UnsupportedAuthentication();
#endif
        }
#if UNITY_ANDROID && !UNITY_EDITOR
        sealed class AndroidAuthentication : IGooglePlayGamesAuthentication
        {
            PlayGamesPlatform platform;
            public bool IsSupported => Application.platform == RuntimePlatform.Android;
            public bool NetworkAvailable => Application.internetReachability != NetworkReachability.NotReachable;
            public bool ServicesAvailable(out string diagnostic)
            {
                using (var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = unity.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var api = new AndroidJavaClass("com.google.android.gms.common.GoogleApiAvailability"))
                using (var availability = api.CallStatic<AndroidJavaObject>("getInstance"))
                {
                    int code = availability.Call<int>("isGooglePlayServicesAvailable", activity);
                    diagnostic = code == 0 ? "Google Play services available." : "Google Play services unavailable (availability code " + code + "). No resolution prompt was opened.";
                    return code == 0;
                }
            }
            public void Initialize() { platform = PlayGamesPlatform.Instance; }
            public bool IsAuthenticated => platform != null && platform.IsAuthenticated();
            public string PlayerId => platform.GetUserId();
            public string DisplayName => platform.GetUserDisplayName();
            public void Authenticate(bool manual, Action<GooglePlayGamesAuthenticationResult> completed)
            {
                Action<SignInStatus> callback = status => completed(status == SignInStatus.Success ? GooglePlayGamesAuthenticationResult.Success : status == SignInStatus.Canceled ? GooglePlayGamesAuthenticationResult.Canceled : GooglePlayGamesAuthenticationResult.InternalError);
                if (manual) platform.ManuallyAuthenticate(callback);
                else platform.Authenticate(callback);
            }
        }
#else
        sealed class UnsupportedAuthentication : IGooglePlayGamesAuthentication
        {
            public bool IsSupported => false;
            public bool NetworkAvailable => false;
            public bool IsAuthenticated => false;
            public string PlayerId => string.Empty;
            public string DisplayName => string.Empty;
            public bool ServicesAvailable(out string diagnostic) { diagnostic = "Android device required."; return false; }
            public void Initialize() { }
            public void Authenticate(bool manual, Action<GooglePlayGamesAuthenticationResult> completed) { completed(GooglePlayGamesAuthenticationResult.InternalError); }
        }
#endif
    }
}

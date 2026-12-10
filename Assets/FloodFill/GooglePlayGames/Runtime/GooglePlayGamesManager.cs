using System;
using UnityEngine;

namespace FloodFill.PlatformServices
{
    public enum GooglePlayGamesAuthenticationState
    {
        NotStarted, Authenticating, Authenticated, Offline, Unavailable, Canceled, Failed, TimedOut, Unsupported
    }

    /// <summary>Optional Android identity only. Never reads or writes the game profile.</summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-2100)]
    public sealed class GooglePlayGamesManager : MonoBehaviour
    {
        public static GooglePlayGamesManager Instance { get; private set; }
        [SerializeField, Min(5)] float authenticationTimeoutSeconds = 30;
        [SerializeField] bool diagnosticLogging = true;

        public GooglePlayGamesAuthenticationState State { get; private set; }
        public bool IsAuthenticated => State == GooglePlayGamesAuthenticationState.Authenticated;
        // A timeout never pretends a native request was canceled. Until its callback
        // returns, manual retry is unavailable so two native prompts cannot overlap.
        public bool IsAuthenticationInProgress => nativeRequestPending;
        public bool IsSupported => platform != null && platform.IsSupported;
        public bool CanManuallyAuthenticate => IsSupported && !nativeRequestPending && !IsAuthenticated;
        public string PlayerId { get; private set; } = string.Empty;
        public string DisplayName { get; private set; } = string.Empty;
        public string LastDiagnostic { get; private set; } = "Not started";
        public event Action<GooglePlayGamesAuthenticationState> AuthenticationStateChanged;
        public event Action<bool> AuthenticationCompleted;
        public event Action PlayerIdentityChanged;

        IGooglePlayGamesAuthentication platform;
        bool initialized, startupAttempted, nativeRequestPending, timedOut, stopping;
        int request;
        double requestStartedAt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Bootstrap()
        {
            if (Instance != null) return;
            // Authored prefab, loaded without making either scene depend on sign-in.
            var prefab = Resources.Load<GameObject>("GooglePlayGamesManager");
            if (prefab == null)
            {
                Debug.LogWarning("[PlayGamesAuth] Manager prefab is missing; gameplay remains available offline.");
                return;
            }
            Instantiate(prefab).name = "GooglePlayGamesManager";
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            platform = GooglePlayGamesAuthentication.Create();
        }

        void Start() { if (Instance == this) AuthenticateOnStartup(); }

        /// <summary>Checks platform auto-authentication at most once per launch.</summary>
        public void AuthenticateOnStartup()
        {
            if (startupAttempted || stopping || Instance != this) return;
            startupAttempted = true;
            Authenticate(false);
        }

        /// <summary>Explicit user-initiated retry. Never called automatically on focus/network changes.</summary>
        [ContextMenu("Retry Google Play Games Authentication")]
        public void ManuallyAuthenticate()
        {
            if (!Application.isPlaying || stopping || Instance != this) return;
            startupAttempted = true; // A user request before Start also counts as launch initialization.
            Authenticate(true);
        }

        void Authenticate(bool manual)
        {
            if (nativeRequestPending) { Log("A native sign-in request is already pending; duplicate ignored."); return; }
            if (IsAuthenticated) { Log("Already authenticated; no sign-in request made."); return; }
            if (!platform.IsSupported) { FinishWithoutRequest(GooglePlayGamesAuthenticationState.Unsupported, "Authentication is Android-device only; continuing without Play Games."); return; }
            try
            {
                if (!platform.ServicesAvailable(out var availability))
                { FinishWithoutRequest(GooglePlayGamesAuthenticationState.Unavailable, availability); return; }
                if (!initialized) { platform.Initialize(); initialized = true; }
                if (!platform.NetworkAvailable)
                { FinishWithoutRequest(GooglePlayGamesAuthenticationState.Offline, "No network detected. Offline gameplay is available; retry explicitly when connected."); return; }
                nativeRequestPending = true; timedOut = false;
                int current = ++request;
                requestStartedAt = Time.realtimeSinceStartupAsDouble;
                Publish(GooglePlayGamesAuthenticationState.Authenticating, manual ? "Manual sign-in requested." : "Checking automatic platform authentication.");
                platform.Authenticate(manual, result => Receive(current, result));
            }
            catch (Exception exception)
            {
                nativeRequestPending = false;
                // Do not log raw SDK exceptions: they can contain account/credential data.
                FinishWithoutRequest(GooglePlayGamesAuthenticationState.Unavailable, "Authentication service unavailable (" + exception.GetType().Name + "). Gameplay is unaffected.");
            }
        }

        void Receive(int current, GooglePlayGamesAuthenticationResult result)
        {
            if (this == null || stopping || Instance != this || current != request || !nativeRequestPending) return;
            nativeRequestPending = false; timedOut = false;
            if (result == GooglePlayGamesAuthenticationResult.Success)
            {
                try
                {
                    if (!platform.IsAuthenticated) { FinishWithoutRequest(GooglePlayGamesAuthenticationState.Failed, "SDK success did not include an authenticated player."); return; }
                    string id = platform.PlayerId, displayName = platform.DisplayName;
                    if (string.IsNullOrEmpty(id)) { FinishWithoutRequest(GooglePlayGamesAuthenticationState.Failed, "SDK returned no player identity."); return; }
                    PlayerId = id; DisplayName = displayName ?? string.Empty;
                    Publish(GooglePlayGamesAuthenticationState.Authenticated, "Authentication succeeded. Player identity is available in memory.");
                    NotifyCompleted(true);
                }
                catch (Exception exception) { FinishWithoutRequest(GooglePlayGamesAuthenticationState.Failed, "Unable to read authenticated player (" + exception.GetType().Name + ")."); }
            }
            else FinishWithoutRequest(result == GooglePlayGamesAuthenticationResult.Canceled ? GooglePlayGamesAuthenticationState.Canceled : GooglePlayGamesAuthenticationState.Failed,
                result == GooglePlayGamesAuthenticationResult.Canceled ? "Automatic sign-in was unsuccessful or sign-in was canceled. Manual retry is available; no automatic prompts will follow." : "SDK sign-in failed (InternalError). Check Play Games configuration, service availability and connectivity; manual retry is available.");
        }

        void Update()
        {
            if (!nativeRequestPending || timedOut || Time.realtimeSinceStartupAsDouble - requestStartedAt < authenticationTimeoutSeconds) return;
            timedOut = true;
            Publish(GooglePlayGamesAuthenticationState.TimedOut, "Authentication timed out. Gameplay continues; waiting for the native callback before another request is allowed.");
            NotifyCompleted(false);
        }

        void OnApplicationFocus(bool focused){if(focused)RefreshAuthenticatedIdentity();}
        public void RefreshAfterConnectivityReturns()
        {
            if(stopping||nativeRequestPending)return;
            if(IsAuthenticated){RefreshAuthenticatedIdentity();return;}
            // Only a connectivity/unavailable preflight may retry automatically. A
            // cancellation or an SDK sign-in failure still requires an explicit retry.
            if(State==GooglePlayGamesAuthenticationState.Offline||State==GooglePlayGamesAuthenticationState.Unavailable)Authenticate(false);
        }
        public void RefreshAuthenticatedIdentity()
        {
            if(!initialized||nativeRequestPending||!IsAuthenticated||stopping)return;
            try
            {
                if(!platform.IsAuthenticated){FinishWithoutRequest(GooglePlayGamesAuthenticationState.Failed,"Platform authentication is no longer available; manual retry is available.");return;}
                string id=platform.PlayerId;
                if(string.IsNullOrEmpty(id)){FinishWithoutRequest(GooglePlayGamesAuthenticationState.Failed,"Platform player identity is unavailable.");return;}
                if(id!=PlayerId){PlayerId=id;DisplayName=platform.DisplayName??string.Empty;Log("Authenticated account changed.");PlayerIdentityChanged?.Invoke();}
            }
            catch(Exception){FinishWithoutRequest(GooglePlayGamesAuthenticationState.Unavailable,"Unable to check current platform authentication; gameplay continues.");}
        }

        void FinishWithoutRequest(GooglePlayGamesAuthenticationState state, string diagnostic)
        {
            PlayerId = DisplayName = string.Empty;
            Publish(state, diagnostic); NotifyCompleted(false);
        }
        void Publish(GooglePlayGamesAuthenticationState state, string diagnostic)
        {
            bool changed = State != state;
            State = state; LastDiagnostic = diagnostic; Log(state + ": " + diagnostic);
            if (changed && AuthenticationStateChanged != null)
                foreach (Action<GooglePlayGamesAuthenticationState> callback in AuthenticationStateChanged.GetInvocationList())
                    try { callback(state); } catch (Exception exception) { Log("State listener failed (" + exception.GetType().Name + ")."); }
        }
        void NotifyCompleted(bool success)
        {
            if (AuthenticationCompleted == null) return;
            foreach (Action<bool> callback in AuthenticationCompleted.GetInvocationList())
                try { callback(success); } catch (Exception exception) { Log("Completion listener failed (" + exception.GetType().Name + ")."); }
        }
        void Log(string message) { if (diagnosticLogging) Debug.Log("[PlayGamesAuth] " + message); }
        void OnApplicationQuit() { stopping = true; }
        void OnDestroy()
        {
            if (Instance != this) return;
            stopping = true; request++; AuthenticationStateChanged = null; AuthenticationCompleted = null; PlayerIdentityChanged=null; Instance = null;
        }

#if UNITY_EDITOR
        internal void ConfigureVerification(IGooglePlayGamesAuthentication fake)
        {
            if (!Application.isBatchMode || !Application.dataPath.Contains("/tmp/")) throw new InvalidOperationException("Disposable batch project required.");
            request++; nativeRequestPending = startupAttempted = initialized = timedOut = stopping = false;
            platform = fake; State = GooglePlayGamesAuthenticationState.NotStarted; PlayerId = DisplayName = string.Empty;
        }
        internal void TimeoutForVerification() { requestStartedAt = double.NegativeInfinity; Update(); }
#endif
    }
}

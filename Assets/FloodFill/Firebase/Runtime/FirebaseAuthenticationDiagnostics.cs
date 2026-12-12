using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Firebase.Auth;
using FloodFill.PlatformServices;
using UnityEngine;

namespace FloodFill.RemoteServices
{
    // Observations only: decoded token claims never authorize a client identity.
    internal static class FirebaseAuthenticationDiagnostics
    {
        internal static bool Enabled
        {
            get
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                return FirebasePlayerService.Instance?.configuration?.developmentLogging == true;
#else
                return false;
#endif
            }
        }

        internal static string Id(string value)
        {
            if (string.IsNullOrEmpty(value)) return "missing";
            using (var hash = SHA256.Create())
                return "sha256:" + BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(value))).Replace("-", "").Substring(0, 16).ToLowerInvariant();
        }

        static string Name(string value) => string.IsNullOrEmpty(value) ? "missing" : new string(value.Take(80).Select(c => char.IsLetterOrDigit(c) || c == '.' || c == '_' || c == '-' ? c : '?').ToArray());
        [System.Diagnostics.Conditional("UNITY_EDITOR"), System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
        internal static void Log(string observation) { if (Enabled) Debug.Log("[FirebaseAuthIdentity] " + observation); }

        internal static string NativePlayer()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try { return GooglePlayGames.PlayGamesPlatform.Instance.GetUserId(); }
            catch { return null; } // Diagnostics must not interfere with authentication.
#else
            return null;
#endif
        }

        internal static async Task Exchange(FirebaseUser user, string requested, string before, int ticket, int generation, string rejection)
        {
            if (!Enabled) return;
            try
            {
                string after = NativePlayer();
                string providers = user == null ? "none" : string.Join(",", user.ProviderData.Select(p => Name(p.ProviderId) + "=" + Id(p.UserId)));
                Log("exchangeCompleted=true userPresent=" + (user != null) + " uid=" + Id(user?.UserId) + " anonymous=" + (user?.IsAnonymous.ToString() ?? "unavailable")
                    + " requested=" + Id(requested) + " nativeBefore=" + Id(before) + " nativeAfter=" + Id(after)
                    + " managerNow=" + Id(GooglePlayGamesManager.Instance?.PlayerId) + " nativeChanged=" + (before != after)
                    + " gatewayTicket=" + ticket + " gatewayGeneration=" + generation + " generationChanged=" + (ticket != generation)
                    + " expectedProvider=" + Name(PlayGamesAuthProvider.ProviderId) + " providers=[" + providers + "] failedComparison=" + (rejection ?? "none"));
                if (user == null) return;
                // This SDK API exposes decoded claims; never access or print IdTokenResult.Token.
                var task = user.GetIdTokenResultAsync(false);
                if (await Task.WhenAny(task, Task.Delay(2000)) != task)
                {
                    _ = task.ContinueWith(t => { var observed = t.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
                    Log("tokenClaims=unavailable diagnosticTimeout=true");
                    return;
                }
                var result = await task;
                Log("tokenSignInProvider=" + Name(result.SignInProvider) + " " + Claims(result.Claims, user.ProviderData.FirstOrDefault(p=>p.ProviderId==PlayGamesAuthProvider.ProviderId)?.UserId));
            }
            catch (Exception error) { Log("diagnosticObservationUnavailable=" + error.GetType().Name); }
        }

        internal static string Claims(IDictionary<string, object> claims, string requested)
        {
            // Allowlist only the identity field used by firestore.rules. Do not dump claims.
            object firebase = null, identities = null, play = null;
            claims?.TryGetValue("firebase", out firebase);
            MapValue(firebase, "identities", out identities);
            MapValue(identities, "playgames.google.com", out play);
            if (!(play is IEnumerable values) || play is string) return "tokenPlayGamesIdentities=unavailable providerRuleIdentityMatch=unknown";
            var ids = values.Cast<object>().OfType<string>().ToArray();
            return "tokenPlayGamesIdentities=[" + string.Join(",", ids.Select(Id)) + "] providerRuleIdentityMatch=" + ids.Contains(requested);
        }

        static void MapValue(object map, string key, out object value)
        {
            value = null;
            if (map is IDictionary<string, object> typed) typed.TryGetValue(key, out value);
            else if (map is IDictionary untyped && untyped.Contains(key)) value = untyped[key];
        }
    }
}

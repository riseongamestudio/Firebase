using System;
using Cysharp.Threading.Tasks;
using RiseOn.Bootstrap;
using RiseOn.Consent;
using UnityEngine;

namespace RiseOn.Firebase.Crashlytics {
    /// <summary>Consent-controlled Crashlytics startup. Use Google's Crashlytics class for logs, keys and exceptions.</summary>
    public static class FirebaseCrashlyticsSdk {
        internal static readonly CrashlyticsBootStep boot = new();
        private static CrashlyticsSession session = new();
        internal static bool unsupportedLogged;
        public static BootStep Boot => boot;
        internal static event Action Started;

        internal static void Start(ICrashlyticsClient client, bool fatal) {
            ConsentSdk.StateChanged -= ApplyConsent;
            ConsentSdk.StateChanged += ApplyConsent;
            try {
                session.Start(client, fatal, ConsentSdk.State);
                if (!ConsentSdk.State.HasValue) ObserveFirstConsent(session).Forget();
                Started?.Invoke();
            }
            catch {
                ConsentSdk.StateChanged -= ApplyConsent;
                throw;
            }
        }

        private static async UniTaskVoid ObserveFirstConsent(CrashlyticsSession started) {
            // Consent publishes its first result without StateChanged; later choices raise the event.
            await UniTask.WaitUntil(() => session != started || ConsentSdk.State.HasValue);
            if (session == started && ConsentSdk.State is { } state) ApplyConsent(state);
        }

        private static void ApplyConsent(ConsentState state) {
            try { session.ApplyConsent(state); }
            catch (Exception error) { Debug.LogError("Crashlytics could not apply changed collection consent. " + error); }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Reset() {
            ConsentSdk.StateChanged -= ApplyConsent;
            session = new CrashlyticsSession();
            unsupportedLogged = false;
            Started = null;
        }
    }
}
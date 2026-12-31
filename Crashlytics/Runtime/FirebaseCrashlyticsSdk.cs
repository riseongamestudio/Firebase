using System;
using RiseOn.Bootstrap;
using RiseOn.Consent;
using UnityEngine;

namespace RiseOn.Firebase.Crashlytics {
    /// <summary>Crash reports and context. Calls are ordered; Unity's thread only. Never put personal data in logs or keys.</summary>
    public static class FirebaseCrashlyticsSdk {
        internal static readonly CrashlyticsBootStep boot = new();
        private static CrashlyticsSession session = new();
        internal static bool unsupportedLogged;
        public static BootStep Boot => boot;

        public static void Log(string message) { session.Send(sdk => sdk.Log(message ?? "")); }
        public static void ReportException(Exception exception) {
            if (exception == null) throw new ArgumentNullException(nameof(exception));
            session.Send(sdk => sdk.ReportException(exception));
        }
        public static void SetKey(string key, string value) {
            if (string.IsNullOrWhiteSpace(key)) throw new ArgumentException("A crash key needs a name.", nameof(key));
            session.Send(sdk => sdk.SetKey(key, value ?? ""));
        }
        public static void SetUserId(string id) { session.Send(sdk => sdk.SetUserId(id ?? "")); }

        internal static void Start(ICrashlyticsClient client, bool fatal) {
            ConsentSdk.StateChanged -= ApplyConsent;
            ConsentSdk.StateChanged += ApplyConsent;
            try { session.Start(client, fatal, ConsentSdk.State); }
            catch {
                ConsentSdk.StateChanged -= ApplyConsent;
                throw;
            }
        }

        internal static void DisableUnsupported() { session.Disable(); }

        private static void ApplyConsent(ConsentState state) {
            try { session.ApplyConsent(state); }
            catch (Exception error) { Debug.LogError("Crashlytics could not apply changed consent; managed reporting remains off. " + error); }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Reset() {
            ConsentSdk.StateChanged -= ApplyConsent;
            session = new CrashlyticsSession();
            unsupportedLogged = false;
        }
    }
}
using System;
using RiseOn.Debug;
using RiseOn.Bootstrap;
using UnityEngine;

namespace RiseOn.Firebase.Crashlytics.Debug {
    internal static partial class CrashlyticsCommands {
        [DebugAction("Throw a test exception", Confirmation = "Report an uncaught test exception to this build's Firebase project?")]
        private static void ThrowException() {
            RequirePlayerReady();
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            global::Firebase.Crashlytics.Crashlytics.Log("Debug: throw an uncaught test exception");
#endif
            var host = new GameObject("Crashlytics exception test");
            host.AddComponent<CrashlyticsExceptionTest>();
        }
        [DebugAction("Crash the app", Confirmation = "Crash this process now? Restart it to send the native test report.")]
        private static void CrashNative() {
            RequirePlayerReady();
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            global::Firebase.Crashlytics.Crashlytics.Log("Debug: native test crash");
#endif
            UnityEngine.Diagnostics.Utils.ForceCrash(UnityEngine.Diagnostics.ForcedCrashCategory.AccessViolation);
        }
        private static void RequirePlayerReady() {
            if (Application.isEditor || Application.platform is not RuntimePlatform.Android and not RuntimePlatform.IPhonePlayer)
                throw new InvalidOperationException("Crash tests run in Android or iOS players only.");
            if (FirebaseCrashlyticsSdk.Boot.Result?.Outcome is not BootOutcome.Succeeded)
                throw new InvalidOperationException("Wait for the Crashlytics boot step to succeed before testing.");
        }
    }
    internal sealed class CrashlyticsExceptionTest : MonoBehaviour {
        private void Update() {
            Destroy(gameObject);
            throw new InvalidOperationException("RiseOn Crashlytics uncaught test exception.");
        }
    }
}
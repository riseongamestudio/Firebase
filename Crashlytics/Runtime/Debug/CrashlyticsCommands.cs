using System;
using RiseOn.Debug;
using UnityEngine;

namespace RiseOn.Firebase.Crashlytics.Debug {
    internal static partial class CrashlyticsCommands {
        [DebugAction("Throw a test exception", Confirmation = "Report an uncaught test exception to this build's Firebase project?")]
        private static void ThrowException() {
            var host = new GameObject("Crashlytics exception test");
            host.AddComponent<CrashlyticsExceptionTest>();
        }
        [DebugAction("Crash the app", Confirmation = "Crash this process now? Restart it to send the native test report.")]
        private static void CrashNative() {
            if (Application.isEditor) throw new InvalidOperationException("Native test crashes run in Android or iOS players only.");
            if (Application.platform is not RuntimePlatform.Android and not RuntimePlatform.IPhonePlayer) throw new PlatformNotSupportedException();
            UnityEngine.Diagnostics.Utils.ForceCrash(UnityEngine.Diagnostics.ForcedCrashCategory.AccessViolation);
        }
    }
    internal sealed class CrashlyticsExceptionTest : MonoBehaviour {
        private void Update() {
            Destroy(gameObject);
            throw new InvalidOperationException("RiseOn Crashlytics uncaught test exception.");
        }
    }
}
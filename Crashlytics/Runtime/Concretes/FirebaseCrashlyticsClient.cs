#if UNITY_EDITOR || UNITY_ANDROID || UNITY_IOS || UNITY_STANDALONE
using Native = Firebase.Crashlytics.Crashlytics;
#endif

namespace RiseOn.Firebase.Crashlytics {
    internal sealed class FirebaseCrashlyticsClient : ICrashlyticsClient {
        public void SetCollection(bool enabled) {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            Native.IsCrashlyticsCollectionEnabled = enabled;
#endif
        }
        public void SetFatal(bool fatal) {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            Native.ReportUncaughtExceptionsAsFatal = fatal;
#endif
        }
    }
}
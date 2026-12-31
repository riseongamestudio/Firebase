using System;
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
        public void Log(string message) {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            Native.Log(message);
#endif
        }
        public void ReportException(Exception exception) {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            Native.LogException(exception);
#endif
        }
        public void SetKey(string key, string value) {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            Native.SetCustomKey(key, value);
#endif
        }
        public void SetUserId(string id) {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            Native.SetUserId(id);
#endif
        }
    }
}
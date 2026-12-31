using UnityEngine;

namespace RiseOn.Firebase.Crashlytics {
    internal sealed class CrashlyticsSettings : ScriptableObject {
        internal const string ResourceName = "RiseOnCrashlyticsSettings";
        private static CrashlyticsSettings current;
        internal static CrashlyticsSettings Current {
            get {
                var asset = Resources.Load<CrashlyticsSettings>(ResourceName);
                return asset ? asset : current ? current : current = CreateInstance<CrashlyticsSettings>();
            }
        }
        [SerializeField, Tooltip("Count uncaught C# exceptions as fatal, including exceptions that do not terminate Unity. Caught exceptions stay nonfatal.")]
        internal bool uncaughtExceptionsFatal = true;
        [SerializeField, Tooltip("Upload release native symbols. Android uses Google's buildtools without login; Xcode uploads iOS dSYMs.")]
        internal bool uploadSymbols = true;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache() { current = null; }
    }
}
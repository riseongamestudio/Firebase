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
        [SerializeField, Tooltip("Google recommends counting uncaught C# exceptions as crashes. Turn off for a game with many harmless exceptions.")]
        internal bool uncaughtExceptionsFatal = true;
        [SerializeField, Tooltip("Turn off when the build machine is offline or your pipeline uploads Android symbols.")]
        internal bool uploadAndroidSymbols = true;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache() { current = null; }
    }
}
using Sirenix.OdinInspector;
using UnityEngine;
using RiseOn.Bootstrapper;

namespace RiseOn.Firebase {
    internal enum EditorStartup { Success, Failure, Native }
    // Firebase's own LogLevel, which a WebGL player lacks: the asset keeps one layout on every platform. FirebaseInit maps it by name.
    internal enum FirebaseLogLevel {
        Verbose
      , Debug
      , Info
      , Warning
      , Error
      , Assert
    }

    internal enum AppCheckIOSProvider {
        AppAttest
      , DeviceCheck
    }

    /// <summary>
    /// The project's Firebase settings, edited in Project Settings > RiseOn > Firebase and kept in a Resources asset; <see cref="FirebaseInit"/> applies them before anything else touches Firebase.
    /// </summary>
    internal sealed class FirebaseSettings : ScriptableObject {

        private static FirebaseSettings current;
        internal static FirebaseSettings Current => current ? current : current = Load();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache() { current = null; }

        [SerializeField, HideInInspector]
        internal BootStepSettings boot = CreateBoot();
        private static BootStepSettings CreateBoot() {
            var result = new BootStepSettings { FailureTitle = "Connection unavailable", FailureMessage = "We could not connect to the game services. Please check your connection and try again." };
            result.Stages.Add(new("Initialize", "Connecting services"));

            return result;
        }

        [SerializeField, LabelText("Editor simulation")]
        [Tooltip("Success uses the pack simulation without contacting Firebase. Failure tests Boot recovery. Native uses the installed Firebase SDK and project config.")]
        internal EditorStartup editorStartup = EditorStartup.Success;

        public const string ResourceName = "RiseOnFirebaseSettings";

        [SerializeField]
        [Tooltip("How much the Firebase SDK logs. Info is the SDK's own default.")]
        internal FirebaseLogLevel logLevel = FirebaseLogLevel.Info;

        [SerializeField]
        [Tooltip("Attest the app with App Check (needs the com.google.firebase.app-check package). Enforce it in the Firebase console only once the builds that send tokens are out.")]
        internal bool appCheck;

        [SerializeField, LabelText("iOS Provider")]
        [Tooltip("App Attest needs iOS 14 and the App Attest capability; DeviceCheck works on every iOS version the SDK supports.")]
        internal AppCheckIOSProvider appCheckIOSProvider = AppCheckIOSProvider.AppAttest;

        [SerializeField, LabelText("Debug in Dev Builds")]
        [Tooltip("Development builds use the debug provider: each device logs a debug token to register in the Firebase console. The Editor always uses it.")]
        internal bool appCheckDebugInDevelopmentBuilds = true;

        public FirebaseLogLevel LogLevel => logLevel;
        public bool AppCheck => appCheck;
        public AppCheckIOSProvider AppCheckIOSProvider => appCheckIOSProvider;
        public bool AppCheckDebugInDevelopmentBuilds => appCheckDebugInDevelopmentBuilds;

        /// <summary>The project's asset, or the defaults when the project never saved one.</summary>
        public static FirebaseSettings Load() {
            var asset = Resources.Load<FirebaseSettings>(ResourceName);
            return asset ? asset : CreateInstance<FirebaseSettings>();
        }
    }
}
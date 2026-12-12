using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;

namespace RiseOn.Firebase.Editor {
    /// <summary>Verified Firebase project configuration and FCM access for Editor FCM clients.</summary>
    public static class FirebaseMessagingEditor {
        public enum Fix { Select, Open, Console, PlayerSettings }

        private const string MessagingScope = "https://www.googleapis.com/auth/firebase.messaging";

        public static IEnumerable<(string Message, Fix Fix, IReadOnlyList<string> Paths)> Problems(BuildTarget target) {
            foreach (var (message, fix, paths) in FirebaseProjectFiles.Problems(target))
                yield return (message, (Fix)fix, paths);
        }

        /// <summary>The project verified by all present mobile app configs, or null if none exist or verification failed.</summary>
        public static string VerifiedProjectId => FirebaseProjectFiles.VerifiedProjectId;

        /// <summary>The verified project's ID for a mobile build or a platform-specific Console action.</summary>
        public static string GetVerifiedProjectId(BuildTarget target) => !Problems(target).Any()
            ? (target is BuildTarget.iOS ? FirebaseProjectFiles.IOS.ProjectId : FirebaseProjectFiles.Android.ProjectId) : null;

        public static string AndroidAppId => PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android);
        public static string IosAppId => PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.iOS);

        public static string DescribeAccess(out bool supportsMessaging, out string problem) {
            supportsMessaging = FirebaseAccess.Mode is FirebaseAccessMode.ServiceAccount or FirebaseAccessMode.GoogleCloudCli;
            if (FirebaseAccess.Mode is not FirebaseAccessMode.ServiceAccount) return FirebaseAccess.Describe(out problem);
            try {
                var key = FirebaseAccess.LoadServiceAccountCached();
                problem = null;
                return key.ClientEmail;
            } catch (Exception) {
                problem = "Select a readable service account key in Firebase settings.";
                return null;
            }
        }

        /// <summary>Authorizes an FCM request if the project and sending account still match the preview.</summary>
        public static async Task<(string Bearer, string QuotaProject)> GetAccessAsync(string expectedProject, string expectedAccount) {
            if (string.IsNullOrEmpty(expectedProject) || VerifiedProjectId != expectedProject)
                throw new InvalidOperationException("The verified Firebase project changed.");
            var mode = FirebaseAccess.Mode;
            if (mode is FirebaseAccessMode.GoogleCloudCli) {
                var access = await FirebaseAccess.Adc.GetTokenAsync(expectedProject);
                if (FirebaseAccess.Mode != mode || VerifiedProjectId != expectedProject || access.Account != expectedAccount || string.IsNullOrWhiteSpace(expectedAccount))
                    throw new InvalidOperationException("The Firebase project or sending account changed. Create a new preview.");
                return (access.Bearer, expectedProject);
            }
            if (mode is not FirebaseAccessMode.ServiceAccount)
                throw new InvalidOperationException("Select Google Cloud CLI or Service Account in Firebase settings for FCM HTTP v1.");
            ServiceAccountKey key;
            try { key = FirebaseAccess.LoadServiceAccount(); }
            catch (Exception) { throw new InvalidOperationException("Select a readable service account key in Firebase settings."); }
            if (key.ClientEmail != expectedAccount || string.IsNullOrWhiteSpace(expectedAccount))
                throw new InvalidOperationException("The sending account changed.");
            try {
                var bearer = await key.GetAccessTokenAsync(MessagingScope);
                if (FirebaseAccess.Mode != mode || VerifiedProjectId != expectedProject || FirebaseAccess.LoadServiceAccount().ClientEmail != expectedAccount)
                    throw new InvalidOperationException();
                return (bearer, null);
            }
            catch (Exception) { throw new InvalidOperationException("Google OAuth could not authorize the sending account."); }
        }

    }
}
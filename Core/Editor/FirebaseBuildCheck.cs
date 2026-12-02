using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace RiseOn.Firebase.Editor {
    /// <summary>
    /// Stops a build that would ship without a working Firebase: a config file that is missing or made for another app, settings the game cannot load, or App Check on without its package.<br/>
    /// Builds for platforms other than Android and iOS stop; the Editor preview stays available.<br/>
    /// The settings page shows the same problems.
    /// </summary>
    internal sealed class FirebaseBuildCheck : IPreprocessBuildWithReport {
        public int callbackOrder => int.MinValue;

        public void OnPreprocessBuild(BuildReport report) {
            var target = report.summary.platform;
            CheckTarget(target);

            if (FirebaseSettingsProvider.OutsideResources() is { } outside) throw new BuildFailedException($"Firebase: {outside} Move it in Project Settings > RiseOn > Firebase.");

            var problems = FirebaseProjectFiles.Problems(target).Select(problem => problem.Message).ToList();
            if (problems.Count > 0) throw new BuildFailedException("Firebase: fix the config file before building (Project Settings > RiseOn > Firebase):\n- " + string.Join("\n- ", problems));
#if !FIREBASE_SUPPORT_APPCHECK
            if (FirebaseSettingsProvider.Find().AppCheck) {
                throw new BuildFailedException($"Firebase: App Check is on but {FirebaseSettingsProvider.AppCheckPackage} is not installed; install it in Project Settings > RiseOn > Firebase, or turn App Check off.");
            }
#endif

            static void CheckTarget(BuildTarget target) {
                // Firebase's desktop SDK is a beta for development workflows, not for shipping; WebGL has no SDK at all.
                if (target is not BuildTarget.Android and not BuildTarget.iOS) {
                    throw new BuildFailedException($"Firebase: {target} is unsupported. Build for Android or iOS, or remove Firebase from this project.");
                }
            }
        }
    }
}
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace RiseOn.Firebase.Editor {
    /// <summary>
    /// Stops a build that would ship without a working Firebase: a config file that is missing or made for another app, settings the game cannot load, or App Check on without its package.<br/>
    /// Other player platforms skip mobile configuration checks; Firebase reports unsupported when it initializes.<br/>
    /// The settings page shows the same problems.
    /// </summary>
    internal sealed class FirebaseBuildCheck : IPreprocessBuildWithReport {
        public int callbackOrder => int.MinValue;

        public void OnPreprocessBuild(BuildReport report) {
            var target = report.summary.platform;
            if (target is not BuildTarget.Android and not BuildTarget.iOS) return;

            if (FirebaseSettingsProvider.OutsideResources() is { } outside) throw new BuildFailedException($"Firebase: {outside} Move it in Project Settings > RiseOn > Firebase.");

            var problems = FirebaseProjectFiles.Problems(target).Select(problem => problem.Message).ToList();
            if (problems.Count > 0) throw new BuildFailedException("Firebase: fix the config file before building (Project Settings > RiseOn > Firebase):\n- " + string.Join("\n- ", problems));
#if !FIREBASE_SUPPORT_APPCHECK
            if (FirebaseSettingsProvider.Find().AppCheck) {
                throw new BuildFailedException($"Firebase: App Check is on but {FirebaseSettingsProvider.AppCheckPackage} is not installed; install it in Project Settings > RiseOn > Firebase, or turn App Check off.");
            }
#endif
        }
    }
}
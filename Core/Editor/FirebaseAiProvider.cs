using System;
using System.Collections.Generic;
using System.Linq;
using RiseOn.Core.Editor;
using UnityEditor;

namespace RiseOn.Firebase.Editor {
    [InitializeOnLoad]
    internal static class FirebaseIssueProviderRegistration {
        static FirebaseIssueProviderRegistration() { ProviderRegistry.Register(new FirebaseIssueProvider()); }
    }

    /// <summary>Read-only projection of existing mobile build validation. No console/profile inspection.</summary>
    internal sealed class FirebaseIssueProvider : IIssueProvider {
        public string Id => "firebase";
        public string DisplayName => "RiseOn Firebase";
        internal static BuildTarget[] Targets(BuildTarget target) => target == BuildTarget.NoTarget
            ? new[] { BuildTarget.Android, BuildTarget.iOS }
            : target is BuildTarget.Android or BuildTarget.iOS ? new[] { target } : Array.Empty<BuildTarget>();

        public IEnumerable<IssueDescriptor> Collect(IssueCollectContext context) {
            try {
                var targets = Targets(context.Target);
                if (targets.Length == 0) return Array.Empty<IssueDescriptor>();
                var issues = new List<SettingsIssue>();
                var outside = FirebaseSettingsProvider.OutsideResources() != null;
#if !FIREBASE_SUPPORT_APPCHECK
                // Missing settings use defaults (App Check off); never instantiate or create an asset.
                var settings = SettingsAssetUtility.Find<FirebaseSettings>(FirebaseSettings.ResourceName);
                var appCheck = settings && settings.AppCheck;
#endif
                foreach (var target in targets) {
                    if (outside) issues.Add(new SettingsIssue(target, true, "Firebase settings are outside Resources.")
                        .WithIdentity("settings-location", "settings", "Move Firebase settings into a Resources folder using Project Settings > RiseOn > Firebase."));
                    // Enumerate the original validator once; its branches opt in to safe identities.
                    foreach (var unused in FirebaseProjectFiles.Problems(target, issues)) { }
#if !FIREBASE_SUPPORT_APPCHECK
                    if (appCheck) issues.Add(new SettingsIssue(target, true, "App Check requires its SDK package.")
                        .WithIdentity("appcheck-package", "settings", "App Check is enabled but its Firebase SDK package is missing. Review Project Settings > RiseOn > Firebase."));
#endif
                }
                return SettingsIssueProjection.Merge(issues.Select(issue => SettingsIssueProjection.Describe(Id, issue)));
            } catch (Exception) {
                // IssueService exports provider errors. Never forward file/parse/profile exception text.
                throw new InvalidOperationException("Firebase setup diagnostics could not be collected.");
            }
        }
    }
}
namespace RiseOn.Firebase.Editor {
    [InitializeOnLoad]
    internal static class FirebaseAiRegistration {
        static FirebaseAiRegistration() {
            Revision.RegisterContext("firebase.authoring", FirebaseSetupBackend.AuthoringState);
            ProviderRegistry.Register<EmptyActionInput>(new FirebaseSetupAction(FirebaseSetupAction.Create));
            ProviderRegistry.Register<EmptyActionInput>(new FirebaseSetupAction(FirebaseSetupAction.Validate));
        }
    }
}
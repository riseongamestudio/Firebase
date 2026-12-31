using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using RiseOn.Core.Editor;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace RiseOn.Firebase.Crashlytics.Editor {
    [InitializeOnLoad]
    internal static class CrashlyticsEditor {
        internal const string Page = "Project/RiseOn/Firebase/Crashlytics";
        internal static Func<IssueDescriptor> SymbolIssue;
        static CrashlyticsEditor() {
            Revision.RegisterContext("crashlytics.settings", () => JsonUtility.ToJson(SettingsAssetUtility.Find<CrashlyticsSettings>(CrashlyticsSettings.ResourceName)));
            ProviderRegistry.Register(new CrashlyticsIssues());
            ProviderRegistry.Register<EmptyActionInput>(new ActionDescriptor { id = "crashlytics.status", kind = ActionKind.Edit, description = "Read Firebase config status, Crashlytics switches, console URL and the last local symbol upload result" }, _ => null, _ => Status());
            ProviderRegistry.Register<CrashlyticsSettingsInput>(new ActionDescriptor { id = "crashlytics.settings.set", kind = ActionKind.Mutation, undo = true, requiresRequestId = true, description = "Set fatal exception classification and automatic release symbol uploads", sideEffects = "Creates or updates the Crashlytics Resources settings asset" },
                _ => EditorApplication.isPlayingOrWillChangePlaymode ? "Edit Crashlytics settings outside Play mode." : null,
                input => {
                    IssueService.RequireMutation();
                    var settings = SettingsAssetUtility.LoadOrCreate<CrashlyticsSettings>(CrashlyticsSettings.ResourceName);
                    Undo.RecordObject(settings, "Set Crashlytics settings");
                    settings.uncaughtExceptionsFatal = input.uncaughtExceptionsFatal;
                    settings.uploadSymbols = input.uploadSymbols;
                    EditorUtility.SetDirty(settings);
                    AssetDatabase.SaveAssetIfDirty(settings);
                    return new ActionResult { status = "applied", changed = true, undo = true };
                });
            ProviderRegistry.Register<EmptyActionInput>(new ActionDescriptor { id = "crashlytics.console.open", kind = ActionKind.Navigation, headless = false, description = "Open this Firebase project's Crashlytics dashboard in the browser" },
                _ => Application.isBatchMode ? "Use crashlytics.status to read the dashboard URL in batch mode." : null,
                _ => { Application.OpenURL(ConsoleUrl); return new ActionResult { status = "opened" }; });
            ProviderRegistry.Register<EmptyActionInput>(new ActionDescriptor { id = "crashlytics.settings.move", kind = ActionKind.Mutation, requiresRequestId = true, description = "Move Crashlytics settings to Resources", sideEffects = "Moves the settings asset and its metadata" }, _ => null,
                _ => { IssueService.RequireMutation(); SettingsAssetUtility.MoveToResources<CrashlyticsSettings>(CrashlyticsSettings.ResourceName); return new ActionResult { status = "applied", changed = true }; });
        }
        internal static string ConsoleUrl => string.IsNullOrEmpty(Firebase.Editor.FirebaseProjectFiles.VerifiedProjectId)
            ? "https://console.firebase.google.com/" : "https://console.firebase.google.com/project/" + Uri.EscapeDataString(Firebase.Editor.FirebaseProjectFiles.VerifiedProjectId) + "/crashlytics";
        internal static ActionResult Status() {
            var settings = SettingsAssetUtility.Find<CrashlyticsSettings>(CrashlyticsSettings.ResourceName);
            return new ActionResult { status = "read", message = JsonConvert.SerializeObject(new {
                uncaughtExceptionsFatal = !settings || settings.uncaughtExceptionsFatal,
                uploadSymbols = !settings || settings.uploadSymbols,
                androidConfigValid = !Firebase.Editor.FirebaseProjectFiles.Problems(BuildTarget.Android).Any(),
                iosConfigValid = !Firebase.Editor.FirebaseProjectFiles.Problems(BuildTarget.iOS).Any(),
                lastUpload = CrashlyticsUploadState.instance.Result,
                consoleUrl = ConsoleUrl
            }) };
        }
        [MenuItem("RiseOn/Firebase/Crashlytics", priority = 1001)]
        private static void Open() { SettingsService.OpenProjectSettings(Page); }
        [SettingsProvider]
        private static SettingsProvider Create() {
            return new SettingsProvider(Page, SettingsScope.Project) {
                guiHandler = _ => Draw(),
                keywords = new[] { "Crashlytics", "crash", "exception", "fatal", "symbol", "consent", "ANR" }
            };
        }
        internal static void Draw() {
            using var page = SettingsPage.Begin();
            IssueDescriptor.Draw(new CrashlyticsIssues().Collect(new IssueCollectContext(EditorUserBuildSettings.activeBuildTarget)));
            Bootstrap.Editor.BootSettingsNavigation.DrawLink(FirebaseCrashlyticsSdk.Boot);
            using (new Section("Firebase", "Uses the Firebase configuration already in this project.")) {
                EditorGUILayout.LabelField("Android", Firebase.Editor.FirebaseProjectFiles.Problems(BuildTarget.Android).Any() ? "Needs configuration" : "Configured");
                EditorGUILayout.LabelField("iOS", Firebase.Editor.FirebaseProjectFiles.Problems(BuildTarget.iOS).Any() ? "Needs configuration" : "Configured");
                if (GUILayout.Button("Open Firebase settings")) SettingsService.OpenProjectSettings("Project/RiseOn/Firebase");
                if (GUILayout.Button("Open Crashlytics console")) Application.OpenURL(ConsoleUrl);
            }
            var settings = SettingsAssetUtility.Find<CrashlyticsSettings>(CrashlyticsSettings.ResourceName);
            using (new Section("Crash reports", "Native collection defaults off. Consent enables reporting; withdrawing it disables managed calls immediately and native automatic collection on the next launch.")) {
                EditorGUI.BeginChangeCheck();
                var fatal = EditorGUILayout.Toggle(new GUIContent("Uncaught exceptions are fatal", "Native crashes are always fatal; caught exceptions are always nonfatal."), !settings || settings.uncaughtExceptionsFatal);
                var upload = EditorGUILayout.Toggle(new GUIContent("Upload release symbols", "Android buildtools and Xcode upload symbols without an account login. Failed uploads warn and can be retried."), !settings || settings.uploadSymbols);
                if (EditorGUI.EndChangeCheck()) {
                    settings = SettingsAssetUtility.LoadOrCreate<CrashlyticsSettings>(CrashlyticsSettings.ResourceName);
                    Undo.RecordObject(settings, "Set Crashlytics settings");
                    settings.uncaughtExceptionsFatal = fatal;
                    settings.uploadSymbols = upload;
                    EditorUtility.SetDirty(settings);
                }
            }
            using (new Section("Symbols", "The result is local to this developer and project. Xcode runs after Unity's iOS export.")) {
                EditorGUILayout.SelectableLabel(CrashlyticsUploadState.instance.Result, EditorStyles.wordWrappedLabel, GUILayout.MinHeight(54));
            }
            using (new Section("Ad context", "When Ads is installed, impression callbacks add format, network, placement and mediation SDK keys automatically.")) {
                var ads = UnityEditor.PackageManager.PackageInfo.FindForPackageName("com.riseon.ads");
                var row = new PackageRow("Ads", ads?.version, "13.2.2", ads == null ? () => { _ = IssueService.RunFromEditorAsync("core.pack.change", "{\"add\":[\"com.riseon.ads@13.2.2\"]}"); } : null, null,
                    tooltip: "Optional integration; supports com.riseon.ads 13.x. Install is also available through core.pack.change.");
                var rect = EditorGUILayout.GetControlRect();
                EditorGUI.LabelField(rect, "Ads integration");
                rect.xMin += EditorGUIUtility.labelWidth;
                PackageRow.Draw(rect, row);
            }
            if (settings) DeferredSave.Request(settings);
        }
    }
    [Serializable]
    internal sealed class CrashlyticsSettingsInput {
        public bool uncaughtExceptionsFatal = true;
        public bool uploadSymbols = true;
    }
    [CustomEditor(typeof(CrashlyticsSettings))]
    internal sealed class CrashlyticsSettingsInspector : SettingsAssetInspector {
        protected override string PagePath => CrashlyticsEditor.Page;
    }
    internal sealed class CrashlyticsIssues : IIssueProvider {
        public string Id => "crashlytics";
        public string DisplayName => "RiseOn Firebase Crashlytics";
        public IEnumerable<IssueDescriptor> Collect(IssueCollectContext context) {
            if (context.Target is not BuildTarget.Android and not BuildTarget.iOS and not BuildTarget.NoTarget) yield break;
            if (SettingsAssetUtility.OutsideResources<CrashlyticsSettings>(CrashlyticsSettings.ResourceName) != null)
                yield return new IssueDescriptor("crashlytics/settings-location", "settings-location", IssueSeverity.Error, true, "all", "Crashlytics settings must be in Resources.", fixes: new[] { new IssueFix("crashlytics.settings.move", IssueFixKind.Mutation, "{}") });
            var targets = context.Target is BuildTarget.NoTarget ? new[] { BuildTarget.Android, BuildTarget.iOS } : new[] { context.Target };
            foreach (var target in targets) {
                if (Firebase.Editor.FirebaseProjectFiles.Problems(target).Any())
                    yield return new IssueDescriptor("crashlytics/firebase/" + target, "firebase-config", IssueSeverity.Error, true, target.ToString(), "Firebase configuration needs attention. Open Project Settings > RiseOn > Firebase.", new IssueEditLocator("config", "", "Project/RiseOn/Firebase"));
            }
            if (context.Target is BuildTarget.Android or BuildTarget.NoTarget && CrashlyticsEditor.SymbolIssue?.Invoke() is { } symbols) yield return symbols;
            var ads = UnityEditor.PackageManager.PackageInfo.FindForPackageName("com.riseon.ads");
            if (ads != null && !ads.version.StartsWith("13.", StringComparison.Ordinal))
                yield return new IssueDescriptor("crashlytics/ads-version", "ads-version", IssueSeverity.Warning, false, "all", "Crashlytics ad context supports Ads 13.x. The installed major disables this optional integration.");
        }
    }
    internal sealed class CrashlyticsBuildCheck : IPreprocessBuildWithReport {
        internal static bool ReleaseBuild { get; private set; }
        public int callbackOrder => int.MinValue + 1;
        public void OnPreprocessBuild(BuildReport report) {
            ReleaseBuild = (report.summary.options & BuildOptions.Development) == 0;
            if (report.summary.platform is not BuildTarget.Android and not BuildTarget.iOS) return;
            if (SettingsAssetUtility.OutsideResources<CrashlyticsSettings>(CrashlyticsSettings.ResourceName) != null)
                throw new BuildFailedException("Crashlytics settings are outside Resources. Move them in Project Settings > RiseOn > Firebase > Crashlytics, or run crashlytics.settings.move.");
        }
    }
}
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
        static CrashlyticsEditor() {
            Revision.RegisterContext("crashlytics.settings", () => JsonUtility.ToJson(SettingsAssetUtility.Find<CrashlyticsSettings>(CrashlyticsSettings.ResourceName)));
            ProviderRegistry.Register(new CrashlyticsIssues());
            ProviderRegistry.Register<EmptyActionInput>(new ActionDescriptor {
                id = "crashlytics.symbols.retry", kind = ActionKind.Mutation, requiresRequestId = true,
                description = "Retry the failed upload using the existing build; batch mode waits for completion",
                sideEffects = "Starts a hidden uploader process, contacts Google and updates the local upload log and status"
            }, _ => CrashlyticsUploadState.instance.Status.CanRetry ? null : CrashlyticsUploadState.instance.Status.RetryMessage,
                _ => {
                    IssueService.RequireMutation();
                    CrashlyticsUploadState.instance.Retry(Application.isBatchMode);
                    var status = CrashlyticsUploadState.instance.Status;
                    return new ActionResult { status = status.Running ? "started" : status.Failed ? "failed" : "uploaded", message = JsonConvert.SerializeObject(status) };
                });
            ProviderRegistry.Register<EmptyActionInput>(new ActionDescriptor {
                id = "crashlytics.symbols.log.open", kind = ActionKind.Navigation, headless = false,
                description = "Open the complete symbol upload command and output log"
            }, _ => Application.isBatchMode ? "Use crashlytics.status to read the log path in batch mode."
                : !System.IO.File.Exists(CrashlyticsUploadState.instance.Status.LogPath) ? "No upload log yet." : null,
                _ => { OpenUploadLog(); return new ActionResult { status = "opened" }; });
            ProviderRegistry.Register<EmptyActionInput>(new ActionDescriptor { id = "crashlytics.status", kind = ActionKind.Edit, description = "Read Firebase config status, Crashlytics switches, console URL and the last local symbol upload result" }, _ => null, _ => Status());
            ProviderRegistry.Register<CrashlyticsSettingsInput>(new ActionDescriptor { id = "crashlytics.settings.set", kind = ActionKind.Mutation, undo = true, requiresRequestId = true, description = "Set fatal exception classification and automatic release symbol uploads", sideEffects = "Creates or updates the Crashlytics Resources settings asset" },
                _ => EditorApplication.isPlayingOrWillChangePlaymode ? "Edit Crashlytics settings outside Play mode." : null,
                input => {
                    IssueService.RequireMutation();
                    var settings = SettingsAssetUtility.LoadOrCreate<CrashlyticsSettings>(CrashlyticsSettings.ResourceName);
                    Undo.RecordObject(settings, "Set Crashlytics settings");
                    settings.uncaughtExceptionsFatal = input.uncaughtExceptionsFatal;
                    settings.uploadAndroidSymbols = input.uploadAndroidSymbols;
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
                uploadAndroidSymbols = !settings || settings.uploadAndroidSymbols,
                androidConfigValid = !Firebase.Editor.FirebaseProjectFiles.Problems(BuildTarget.Android).Any(),
                iosConfigValid = !Firebase.Editor.FirebaseProjectFiles.Problems(BuildTarget.iOS).Any(),
                lastUpload = CrashlyticsUploadState.instance.Status,
                collection = "Follows Consent; first-launch collection is off until the player answers. Later launches keep the remembered choice.",
                iosSymbols = "Uploaded by Google in Xcode",
                adInformationAttached = AdsSupported,
                consoleUrl = ConsoleUrl
            }) };
        }
        private static bool AdsSupported {
            get {
#if FIREBASE_CRASHLYTICS_SUPPORT_ADS
                return true;
#endif
#pragma warning disable CS0162
                return false;
#pragma warning restore CS0162
            }
        }
        private static void OpenUploadLog() {
            UnityEditorInternal.InternalEditorUtility.OpenFileAtLineExternal(CrashlyticsUploadState.instance.Status.LogPath, 1);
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
                if (GUILayout.Button("Open Firebase settings")) SettingsService.OpenProjectSettings("Project/RiseOn/Firebase/Core");
                if (GUILayout.Button("Open Crashlytics console")) Application.OpenURL(ConsoleUrl);
            }
            var settings = SettingsAssetUtility.Find<CrashlyticsSettings>(CrashlyticsSettings.ResourceName);
            EditorGUI.BeginChangeCheck();
            bool fatal;
            bool upload;
            using (new Section("Crash reports", "Crash handlers start after Firebase, without waiting for the consent form.")) {
                fatal = Toggle("Count uncaught C# exceptions as crashes", "Google recommends it. Turn off for a game with many harmless exceptions. Changes crash-free users and velocity alerts; caught exceptions remain nonfatal.", !settings || settings.uncaughtExceptionsFatal);
                EditorGUILayout.LabelField("Collection follows Consent. Off until the first answer; later launches keep the remembered choice.", EditorStyles.wordWrappedLabel);
                if (AdsSupported) EditorGUILayout.LabelField("Loaded ad information is attached.", EditorStyles.wordWrappedLabel);
            }
            using (new Section("Symbols", "Google's plugin uploads iOS symbols in Xcode.")) {
                upload = Toggle("Upload Android symbols", "Turn off when the build machine is offline or your pipeline uploads them.", !settings || settings.uploadAndroidSymbols);
                EditorGUILayout.LabelField("iOS symbols: uploaded by Google in Xcode.", EditorStyles.wordWrappedLabel);
                var status = CrashlyticsUploadState.instance.Status;
                EditorGUILayout.LabelField(new GUIContent(status.Title, status.Title), Section.CutLabel);
                if (status.Failed) EditorGUILayout.LabelField(new GUIContent(status.Reason, status.Reason), Section.CutLabel);
                if (status.Running) {
                    var progress = EditorGUILayout.GetControlRect(false, EditorGUIUtility.singleLineHeight);
                    EditorGUI.ProgressBar(progress, Mathf.PingPong((float)EditorApplication.timeSinceStartup * .2f, 1), "Uploading symbols");
                }
                using (new EditorGUILayout.HorizontalScope()) {
                    if (status.Failed || status.Running) {
                        using (new EditorGUI.DisabledScope(!status.CanRetry)) {
                            if (GUILayout.Button("Retry upload")) CrashlyticsUploadState.instance.Retry(false);
                        }
                    }
                    GUILayout.FlexibleSpace();
                    using (new EditorGUI.DisabledScope(!System.IO.File.Exists(status.LogPath))) {
                        if (GUILayout.Button("Open log", GUILayout.Width(72))) OpenUploadLog();
                    }
                }
                if (status.Failed && !status.CanRetry && !status.Running)
                    EditorGUILayout.LabelField(status.RetryMessage, Section.CutLabel);
            }
            if (EditorGUI.EndChangeCheck()) {
                settings = SettingsAssetUtility.LoadOrCreate<CrashlyticsSettings>(CrashlyticsSettings.ResourceName);
                Undo.RecordObject(settings, "Set Crashlytics settings");
                settings.uncaughtExceptionsFatal = fatal;
                settings.uploadAndroidSymbols = upload;
                EditorUtility.SetDirty(settings);
            }
            if (settings) DeferredSave.Request(settings);

            static bool Toggle(string label, string tooltip, bool value) {
                var content = new GUIContent(label, tooltip);
                var width = Mathf.Max(100, EditorGUIUtility.currentViewWidth - 70);
                var height = Mathf.Max(EditorGUIUtility.singleLineHeight, EditorStyles.wordWrappedLabel.CalcHeight(content, width));
                var rect = EditorGUILayout.GetControlRect(false, height);
                GUI.Label(new Rect(rect.x, rect.y, rect.width - 26, rect.height), content, EditorStyles.wordWrappedLabel);
                return EditorGUI.Toggle(new Rect(rect.xMax - 18, rect.y, 18, EditorGUIUtility.singleLineHeight), value);
            }
        }
    }
    [Serializable]
    internal sealed class CrashlyticsSettingsInput {
        public bool uncaughtExceptionsFatal = true;
        public bool uploadAndroidSymbols = true;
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
                    yield return new IssueDescriptor("crashlytics/firebase/" + target, "firebase-config", IssueSeverity.Error, true, target.ToString(), "Firebase configuration needs attention. Open Project Settings > RiseOn > Firebase > Core.", new IssueEditLocator("config", "", "Project/RiseOn/Firebase/Core"));
            }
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
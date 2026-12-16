using System;
using System.IO;
using Cysharp.Threading.Tasks;
using RiseOn.Core.Editor;
using Sirenix.OdinInspector;
using Sirenix.OdinInspector.Editor;
using Sirenix.Utilities;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;

namespace RiseOn.Firebase.Editor {
    /// <summary>
    /// Project Settings > RiseOn > Firebase: the config files the game ships, the settings the startup applies, and how this machine's Editor tools reach the project.
    /// </summary>
    internal static class FirebaseSettingsProvider {
        public const   string PagePath        = "Project/RiseOn/Firebase";
        internal const string AppCheckPackage = "com.google.firebase.app-check";

        private static readonly SettingsTree tree = new();
#if FIREBASE_SUPPORT_APPCHECK
        private static bool focusEditorToken;
        private const string EditorTokenControl = "RiseOn.Firebase.EditorToken";
#endif

#if !FIREBASE_SUPPORT_APPCHECK
        private static string appCheckAdding;
#endif

        [MenuItem("RiseOn/Firebase", priority = 1000)]
        internal static void Open() {
            SettingsService.OpenProjectSettings(PagePath);
        }

        [SettingsProvider]
        private static SettingsProvider Create() {
            return new(PagePath, SettingsScope.Project) {
                guiHandler = _ => {
                    using var page = SettingsPage.Begin();
                    var settings = SettingsAssetUtility.Find<FirebaseSettings>(FirebaseSettings.ResourceName);
                    if (!settings) {
                        if (HelpBoxUtility.Draw("Create Firebase settings to configure startup.", MessageType.Info, new GUIContent("Create settings"))) LoadOrCreate();
                        return;
                    }
                    Draw(settings);
                }
              , deactivateHandler = tree.Dispose
              , keywords = new[] { "firebase", "google-services", "GoogleService-Info", "App Check", "log", "console", "service account", "firebase-tools", "gcloud", "ADC" }
            };
        }

        /// <summary>The whole page for one settings asset.</summary>
        internal static void Draw(FirebaseSettings settings) {

            // The same problems stop the build, for that platform where they name one.
            if (OutsideResources() is { } outside && HelpBoxUtility.Draw(outside, MessageType.Error, new GUIContent("Move it"))) {
                MoveSettings();
            }

            DrawFileProblems("Android", BuildTarget.Android);
            DrawFileProblems("iOS", BuildTarget.iOS);
#if !FIREBASE_SUPPORT_APPCHECK
            // The same box as the other pages' issues with a fix, an error as it stops the build; the button spins while it installs.
            if (settings.AppCheck) {
                var button = appCheckAdding == null ? new GUIContent("Install") : SpinnerUtility.Content(appCheckAdding);
                if (HelpBoxUtility.Draw($"App Check is on and needs {AppCheckPackage}, from the same registry as Firebase.", MessageType.Error, button, appCheckAdding == null)) AddAppCheckAsync().Forget();
            }
#endif

            DrawAccessProblems(FirebaseProjectFiles.ProjectId, out var account);
#if FIREBASE_SUPPORT_APPCHECK
            if (settings.AppCheck && string.IsNullOrEmpty(EditorUserSettings.GetConfigValue(FirebaseSdk.AppCheckEditorTokenKey))
                && HelpBoxUtility.Draw("Play mode needs an App Check debug token when Firebase enforces App Check.", MessageType.Warning, new GUIContent("Edit"))) focusEditorToken = true;
#endif

            using (var section = Section.Foldout("RiseOn.Firebase.Boot", "Bootstrap", "Configure startup order, progress and recovery in Bootstrap.", open: false)) {
                if (section.Open) {
                    EditorGUILayout.HelpBox("Firebase starts through Bootstrap and blocks gameplay by default. Configure its order, progress and recovery there.", MessageType.Info);
                    if (GUILayout.Button("Open Bootstrap")) { SettingsService.OpenProjectSettings("Project/RiseOn/Bootstrap"); GUIUtility.ExitGUI(); }
                }
            }
            using (new Section("Config files", "google-services.json and GoogleService-Info.plist, from the Firebase console > Project settings.")) {
                DrawConfigFile(PlatformMarks.Android, FirebaseProjectFiles.Android, FirebaseProjectFiles.AndroidFileName);
                DrawConfigFile(PlatformMarks.IOS, FirebaseProjectFiles.IOS, FirebaseProjectFiles.IOSFileName);
            }

            var root = tree.Begin(settings);
            using (new Section("Startup", "Applied before anything else touches Firebase.")) {
                root.Children[nameof(FirebaseSettings.editorStartup)].Draw();
                root.Children[nameof(FirebaseSettings.logLevel)].Draw();

                // App Check's own settings.
                var appCheck = root.Children[nameof(FirebaseSettings.appCheck)];
                // The tree is made again as the page reopens; the fold is the session's, which the section keeps each draw.
                Section.Restore(appCheck);
#if FIREBASE_SUPPORT_APPCHECK
                if (focusEditorToken) Section.SetExpandedRecursively(appCheck, true);
#endif
                using var section = Section.Foldout(appCheck, "App Check", appCheck.Info.GetAttribute<TooltipAttribute>()?.tooltip, toggle: appCheck);
                if (section.Open) {
                    root.Children[nameof(FirebaseSettings.appCheckIOSProvider)].Draw();
                    root.Children[nameof(FirebaseSettings.appCheckDebugInDevelopmentBuilds)].Draw();
#if FIREBASE_SUPPORT_APPCHECK
                    DrawEditorToken();
#endif
                }
            }

            tree.End();

            using (new Section("Console access", "How Editor tools on this machine reach the project in the Firebase console, as Remote Config's Pull and Push do. Saved for you only, in UserSettings.")) {
                DrawAccess(account);
            }



            // A missing file's box opens the console where it downloads: the project's settings, which list its apps, once the other platform's
            // file names the project; else the console's start, to pick it. Other problems select the conflicting files, open an unreadable file,
            // or open Player Settings for the app id.
            static void DrawFileProblems(string platform, BuildTarget target) {
                foreach (var (message, fix, paths) in FirebaseProjectFiles.Problems(target)) {
                    switch (fix) {
                        case FirebaseProjectFiles.ProblemFix.Console:
                            var projectId = FirebaseProjectFiles.ProjectId;
                            var url       = projectId != null ? $"https://console.firebase.google.com/project/{projectId}/settings/general" : "https://console.firebase.google.com/";
                            if (HelpBoxUtility.Draw($"{platform}: {message}", MessageType.Error, new GUIContent("Open Firebase", url))) Application.OpenURL(url);
                            break;
                        case FirebaseProjectFiles.ProblemFix.PlayerSettings:
                            if (HelpBoxUtility.Draw($"{platform}: {message}", MessageType.Error, new GUIContent("Player Settings", "Opens Project Settings > Player, whose Other Settings hold the app id"))) SettingsService.OpenProjectSettings("Project/Player");
                            break;
                        case FirebaseProjectFiles.ProblemFix.Select:
                            if (HelpBoxUtility.Draw($"{platform}: {message}", MessageType.Error, new GUIContent("Select files", string.Join("\n", paths)))) {
                                var assets = new UnityEngine.Object[paths.Count];
                                for (var i = 0; i < paths.Count; ++i) assets[i] = AssetDatabase.LoadMainAssetAtPath(paths[i]);
                                Selection.objects = assets;
                                EditorGUIUtility.PingObject(Selection.activeObject);
                            }
                            break;
                        case FirebaseProjectFiles.ProblemFix.Open:
                            if (HelpBoxUtility.Draw($"{platform}: {message}", MessageType.Error, new GUIContent("Open file", paths[0]))) AssetDatabase.OpenAsset(AssetDatabase.LoadMainAssetAtPath(paths[0]));
                            break;
                        default:
                            throw new ArgumentOutOfRangeException();
                    }
                }
            }

            // The file as an object field shows an asset, with the project it points to: a click pings it, a double click opens it, as Unity's
            // field does, and None with the file's name as Unity's has the type, both with the file's icon. No picker, as the page finds the file
            // wherever it is; a file with problems shows None, its problems at the page's top.
            // Named by the file the console gives, the platform's mark before the field.
            static void DrawConfigFile(GUIContent mark, FirebaseConfigFile file, string fileName) {
                var value   = EditorGUI.PrefixLabel(EditorGUILayout.GetControlRect(), new GUIContent(fileName, fileName), Section.CutLabel);
                var markW   = PlatformMarks.Width(mark);
                PlatformMarks.Draw(new Rect(value.x, value.y, markW, value.height), mark);
                var field   = Rect.MinMaxRect(value.x + markW + Section.LabelGap, value.y, value.xMax, value.yMax);
                var asset   = file.Exists && file.Paths.Count is 1 && file.Error == null ? AssetDatabase.LoadMainAssetAtPath(file.Path) : null;
                var content = asset ? new GUIContent($"{asset.name} ({file.ProjectId})", AssetPreview.GetMiniThumbnail(asset), file.Path) : new GUIContent($"None ({fileName})", AssetPreview.GetMiniTypeThumbnail(Path.GetExtension(fileName) is ".json" ? typeof(TextAsset) : typeof(DefaultAsset)));
                var id      = GUIUtility.GetControlID(FocusType.Passive, field);
                var e       = Event.current;
                if (e.type is EventType.Repaint) {
                    EditorStyles.objectField.Draw(field, content, id, false, field.Contains(e.mousePosition));
                } else if (asset && e.type is EventType.MouseDown && e.button is 0 && field.Contains(e.mousePosition)) {
                    if (e.clickCount is 2) AssetDatabase.OpenAsset(asset);
                    else EditorGUIUtility.PingObject(asset);
                    e.Use();
                }

                if (asset) GUI.Label(field, new GUIContent("", file.Path));
            }

            static void DrawAccess(string account) {
                ChoiceFieldUtility.Enum(new GUIContent("Access"), FirebaseAccess.Mode, picked => FirebaseAccess.Mode = picked);
                switch (FirebaseAccess.Mode) {
                    case FirebaseAccessMode.FirebaseCli:
                        DrawCli();
                        break;
                    case FirebaseAccessMode.GoogleCloudCli:
                        DrawAdc();
                        break;
                    case FirebaseAccessMode.ServiceAccount:
                        DrawServiceAccount(account);
                        break;
                    default:
                        throw new ArgumentOutOfRangeException();
                }

                static void DrawCli() {
                    var status   = FirebaseCli.LastStatus;
                    var checking = FirebaseCli.IsRefreshingStatus;
                    if (status == null && !checking) RefreshCliAsync().Forget();

                    var text = status == null          ? "Checking firebase-tools"
                             : !status.IsInstalled    ? "Not installed: npm install -g firebase-tools"
                             : !status.IsSignedIn     ? $"firebase-tools {status.Version}, not signed in"
                             : $"{status.Account}  (firebase-tools {status.Version})";

                    // One control rect cut into the label, the text, the button and the reload, so the row is one line tall as the page's other rows;
                    // controls laid out side by side each add their own margins and stand past the section's border.
                    // The label keeps its column; on a narrow page the button gives up a third of what is left to the account.
                    var line    = EditorGUILayout.GetControlRect();
                    var value   = EditorGUI.PrefixLabel(line, new GUIContent("Google account", "Google account"), Section.CutLabel);
                    var refresh = new Rect(value.xMax - Section.ButtonWidth, line.y, Section.ButtonWidth, line.height);
                    var room    = Mathf.Max(0, refresh.x - Section.LabelGap - value.x);
                    var width   = room >= 110 + 60 ? 110 : room * 2 / 3;
                    var button  = new Rect(refresh.x - Section.LabelGap - width, line.y, width, line.height);
                    value.xMax  = Mathf.Max(value.x, button.x - Section.LabelGap);
                    // A check under way spins beside what the last one found.
                    var previousIconSize = EditorGUIUtility.GetIconSize();
                    EditorGUIUtility.SetIconSize(new Vector2(Section.IconSize, Section.IconSize));
                    try {
                        // One line, cut short where the button leaves less room; the whole text on hover.
                        GUI.Label(value, checking ? SpinnerUtility.Content(text) : new GUIContent(text, text), Section.CutLabel);
                    } finally {
                        EditorGUIUtility.SetIconSize(previousIconSize);
                    }

                    // Off while checking or without firebase-tools; the tooltips say so.
                    var signIn = checking                         ? "Sign in is off.\nfirebase-tools is being checked."
                               : status is not { IsInstalled: true } ? "Sign in is off.\nInstall firebase-tools first: npm install -g firebase-tools"
                               : "Signs firebase-tools in to a Google account, in the browser";
                    using (new EditorGUI.DisabledScope(checking || status is not { IsInstalled: true })) {
                        if (GUI.Button(button, new GUIContent(status is { IsSignedIn: true } ? "Switch account" : "Sign in", signIn))) FirebaseCli.OpenSignIn();
                    }

                    using (new EditorGUI.DisabledScope(checking)) {
                        if (Section.IconButton(refresh, SdfIconType.ArrowClockwise, checking ? "Checking firebase-tools now" : "Check firebase-tools and its account again")) RefreshCliAsync().Forget();
                    }

                    static async UniTaskVoid RefreshCliAsync() {
                        try {
                            await FirebaseCli.RefreshStatusAsync();
                        } finally {
                            SettingsService.RepaintAllSettingsWindow();
                        }
                    }
                }

                static void DrawAdc() {
                    var adc = FirebaseAccess.Adc;
                    var identity = FirebaseAccess.Describe(out _);
                    var value = EditorGUI.PrefixLabel(EditorGUILayout.GetControlRect(), new GUIContent("Google account"), Section.CutLabel);
                    GUI.Label(value, new GUIContent(identity ?? "gcloud ADC", identity), Section.CutLabel);
                    using (new EditorGUILayout.HorizontalScope()) {
                        using (new EditorGUI.DisabledScope(adc.IsChecking || !adc.IsInstalled)) {
                            if (GUILayout.Button(new GUIContent("Sign in", GoogleCloudAdc.Login))) GoogleCloudAdc.OpenSignIn();
                        }
                        using (new EditorGUI.DisabledScope(adc.IsChecking)) {
                            if (GUILayout.Button("Refresh")) RefreshAdcAsync().Forget();
                        }
                    }

                    static async UniTaskVoid RefreshAdcAsync() {
                        try { await FirebaseAccess.Adc.RefreshAsync(FirebaseMessagingEditor.VerifiedProjectId); }
                        finally { SettingsService.RepaintAllSettingsWindow(); }
                    }
                }

                static void DrawServiceAccount(string account) {
                    using (new EditorGUILayout.HorizontalScope()) {
                        FirebaseAccess.ServiceAccountKeyPath = EditorGUILayout.DelayedTextField("Key file", FirebaseAccess.ServiceAccountKeyPath);
                        if (GUILayout.Button("Browse", GUILayout.Width(70))) BrowseKey();
                    }
                    if (account != null) EditorGUILayout.LabelField("Account", account);
                }
            }

            static void DrawAccessProblems(string projectId, out string account) {
                account = null;
                if (FirebaseAccess.Mode is FirebaseAccessMode.GoogleCloudCli) {
                    account = FirebaseAccess.Describe(out var adcProblem);
                    if (adcProblem != null) HelpBoxUtility.Draw(adcProblem, MessageType.Info);
                    return;
                }
                if (FirebaseAccess.Mode is not FirebaseAccessMode.ServiceAccount) return;

                if (string.IsNullOrEmpty(FirebaseAccess.ServiceAccountKeyPath)) {
                    if (HelpBoxUtility.Draw("Choose a service account key outside the project (Firebase console > Project settings > Service accounts).", MessageType.Warning, new GUIContent("Browse"))) BrowseKey();
                    return;
                }

                string problem = null;
                try {
                    var key = FirebaseAccess.LoadServiceAccountCached();
                    account = key.ClientEmail;
                    if (projectId != null && key.ProjectId != projectId) problem = $"The key is for {key.ProjectId}, the game uses {projectId}.";
                    var project = Path.GetFullPath(".").TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
                    if (Path.GetFullPath(key.Path).StartsWith(project, StringComparison.OrdinalIgnoreCase)) problem = (problem == null ? "" : problem + "\n") + "The key file is inside the project and may be committed. Move it out.";
                } catch (Exception e) {
                    problem = e.Message;
                }

                if (problem != null && HelpBoxUtility.Draw(problem, MessageType.Error, new GUIContent("Browse"))) BrowseKey();
            }

#if ((!FIREBASE_SUPPORT_APPCHECK))
            // App Check ships with the Firebase SDK in lockstep, so it takes the installed app's version.
            static async UniTaskVoid AddAppCheckAsync() {
                appCheckAdding = "Installing";
                try {
                    var app = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.google.firebase.app/package.json");
                    var request = Client.Add(app != null ? $"{AppCheckPackage}@{app.version}" : AppCheckPackage);
                    await UniTask.WaitUntil(() => request.IsCompleted);
                    if (request.Status is StatusCode.Failure) Debug.LogError($"{nameof(FirebaseSettingsProvider)}: {AppCheckPackage} could not be added ({request.Error.message})");
                } finally {
                    appCheckAdding = null;
                }
            }
#endif

            static void BrowseKey() {
                var path = EditorUtility.OpenFilePanel("Service account key", "", "json");
                if (!string.IsNullOrEmpty(path)) FirebaseAccess.ServiceAccountKeyPath = path;
            }

#if ((FIREBASE_SUPPORT_APPCHECK))
            static void DrawEditorToken() {
                var token = EditorUserSettings.GetConfigValue(FirebaseSdk.AppCheckEditorTokenKey) ?? "";
                EditorGUI.BeginChangeCheck();
                GUI.SetNextControlName(EditorTokenControl);
                token = EditorGUILayout.DelayedTextField(new GUIContent("Editor Debug Token", "A debug token made in the Firebase console, App Check > Apps > Manage debug tokens. Kept for you only, in UserSettings."), token);
                if (EditorGUI.EndChangeCheck()) EditorUserSettings.SetConfigValue(FirebaseSdk.AppCheckEditorTokenKey, token.Trim());
                if (focusEditorToken && Event.current.type is EventType.Repaint) {
                    EditorGUI.FocusTextInControl(EditorTokenControl);
                    focusEditorToken = false;
                }
            }
#endif
        }

        internal static void MoveSettings() {
            var asset = SettingsAssetUtility.Find<FirebaseSettings>(FirebaseSettings.ResourceName);
            if (!asset) return;
            const string Folder = "Assets/RiseOn/Firebase/Resources";
            System.IO.Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            var error = AssetDatabase.MoveAsset(AssetDatabase.GetAssetPath(asset), Folder + "/" + FirebaseSettings.ResourceName + ".asset");
            if (!string.IsNullOrEmpty(error)) Debug.LogError(error);
        }

        /// <summary>Finds the project settings, creating defaults when a create action is invoked.</summary>
        internal static FirebaseSettings LoadOrCreate() {
            var existing = SettingsAssetUtility.Find<FirebaseSettings>(FirebaseSettings.ResourceName);
            if (existing) return existing;
            const string Folder = "Assets/RiseOn/Firebase/Resources";
            System.IO.Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            var asset = ScriptableObject.CreateInstance<FirebaseSettings>();
            AssetDatabase.CreateAsset(asset, Folder + "/" + FirebaseSettings.ResourceName + ".asset");
            AssetDatabase.SaveAssetIfDirty(asset);
            return asset;
        }

        /// <summary>For the build steps: the asset wherever the project keeps it, or the defaults.</summary>
        internal static FirebaseSettings Find() {
            var settings = SettingsAssetUtility.Find<FirebaseSettings>(FirebaseSettings.ResourceName);
            return settings ? settings : ScriptableObject.CreateInstance<FirebaseSettings>();
        }

        /// <summary>Why the game cannot load the asset, which it reads from Resources: null when it can, or when there is none and both run with the defaults.</summary>
        internal static string OutsideResources() {
            return SettingsAssetUtility.OutsideResources<FirebaseSettings>(FirebaseSettings.ResourceName) is { } path ? $"{path} is outside a Resources folder, so the game cannot load it and runs with the defaults." : null;
        }

    }

    [CustomEditor(typeof(FirebaseSettings))]
    internal sealed class FirebaseSettingsInspector : SettingsAssetInspector {
        protected override string PagePath => FirebaseSettingsProvider.PagePath;
    }
}
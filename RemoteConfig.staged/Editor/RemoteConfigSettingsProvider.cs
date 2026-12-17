using System.Linq;
using RiseOn.Firebase.Editor;
using RiseOn.Core.Editor;
using Sirenix.OdinInspector;
using Sirenix.OdinInspector.Editor;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Firebase.RemoteConfig.Editor {
    /// <summary>
    /// Project Settings > RiseOn > Remote Config: the parameters, which code reads through RemoteKeys, the fetch settings, and pull and push with the Firebase console.<br/>
    /// Edits go straight to the asset, with undo; the keys file waits for the page to close, since writing it recompiles.
    /// </summary>
    internal static class RemoteConfigSettingsProvider {
        internal const string PagePath = "Project/RiseOn/RemoteConfig";

        private static readonly SettingsTree tree = new();
        private static readonly SectionRows  rows = new();

        // A recompile closes the page as the domain unloads: a write then would land after the compile and wait,
        // unseen, for the next one. The page comes back after the reload and still says the file waits.
        private static bool reloading;
        private static CodeRename.Plan keyPlan;
        private static CodeRename.Plan valuesPlan;
        private static string renameRevision;

        [InitializeOnLoadMethod]
        private static void WatchReload() {
            AssemblyReloadEvents.beforeAssemblyReload += () => reloading = true;
        }

        [MenuItem("RiseOn/Remote Config", priority = 1)]
        internal static void Open() {
            SettingsService.OpenProjectSettings(PagePath);
        }

        [SettingsProvider]
        private static SettingsProvider Create() {
            // Unity deactivates the page it rebuilds after a reload before it draws; only a drawn page has edits to write.
            var drawn = false;

            return new SettingsProvider(PagePath, SettingsScope.Project) {
                label = "Remote Config",
                guiHandler = _ => {
                    using var page = SettingsPage.Begin();
                    drawn = true;
                    var settings = SettingsAssetUtility.Find<FirebaseRemoteConfigSettings>(FirebaseRemoteConfigSettings.ResourceName);
                    if (!settings) {
                        if (HelpBoxUtility.Draw("Create RemoteConfig settings to configure startup.", MessageType.Info, new GUIContent("Create settings"))) LoadOrCreate();
                        return;
                    }
                    Draw(settings);
                }
              , deactivateHandler = () => {
                    // Leaving or closing the window asks once, for every edit made here: one write and one recompile, or none.
                    var settings = Find();
                    if (settings && drawn && !reloading && !RemoteKeysFile.IsCurrent(settings)) AskOnLeave(settings);
                    drawn = false;
                    tree.Dispose();
                }
              , keywords = new[] { "remote config", "firebase", "parameter", "fetch", "live", "realtime" }
            };

        }

        internal static System.Func<string, string, string, string, bool> confirmLeave = EditorUtility.DisplayDialog;

        internal const string ApplyLabel = "Apply generated keys";
        internal const string RevertLabel = "Revert parameter edits";
        internal const string LeaveMessage = "Apply generated keys writes the key definitions and recompiles. Discard parameter edits restores the saved parameter snapshot, including defaults and Live. Neither action changes scripts already refactored. Fetch and Boot settings stay saved.";

        internal static void AskOnLeave(FirebaseRemoteConfigSettings settings) {
            var canApply = RemoteKeysFile.IsPending(settings);
            var problem = RemoteKeysFile.RevertProblem();
            var apply = canApply ? ApplyLabel : "Keep invalid edits";
            var discard = problem == null ? "Discard parameter edits" : "Keep parameter edits";
            if (confirmLeave("Unapplied Remote Config keys", LeaveMessage + (canApply ? "" : " Fix invalid parameters before applying.") + (problem == null ? "" : " No matching parameter snapshot is available; edits will stay saved."), apply, discard)) {
                if (canApply) RemoteKeysFile.Sync(settings);
            } else if (problem == null) RemoteKeysFile.Revert(settings);
        }

        /// <summary>The whole page for one settings asset.</summary>
        internal static void Draw(FirebaseRemoteConfigSettings settings) {
            if (HelpBoxUtility.Draw("Remote Config starts through Bootstrapper and blocks gameplay by default. Configure its order, progress and recovery there.", MessageType.Info, new GUIContent("Configure startup"))) SettingsService.OpenProjectSettings("Project/RiseOn/Bootstrapper");

            // The same problems stop the build.
            if (OutsideResources() is { } outside && HelpBoxUtility.Draw(outside, MessageType.Error, new GUIContent("Move it"))) {
                MoveSettings();
            }

            foreach (var issue in RemoteParameterRules.Issues(settings)) {
                if (!HelpBoxUtility.Draw(issue.Message, MessageType.Error, new GUIContent("Edit"))) continue;
                SessionState.SetBool("RiseOn.Firebase.RemoteConfig.Parameters", true);
                SettingsFocus.Request(settings, $"{nameof(FirebaseRemoteConfigSettings.parameters)}.Array.data[{issue.Index}].{issue.Field}");
            }
            DrawRenames(settings);

            // The page's edits until they are applied or reverted; otherwise Unity stopping before the write, or a file edited by hand.
            if (RemoteKeysFile.IsCurrent(settings)) {
                RemoteKeysFile.Remember(settings);
            } else if (RemoteKeysFile.IsPending(settings)) {
                var revert  = RemoteKeysFile.RevertProblem();
                var picked  = HelpBoxUtility.Draw("Generated keys are out of date; builds stop until you apply them. Apply generated keys recompiles the key definitions. Revert parameter edits restores the parameter snapshot, including defaults and Live. Fetch, Boot and refactored scripts stay saved.", MessageType.Warning,
                    // Revert then Apply, as Unity's import settings order them.
                    (new GUIContent(RevertLabel, revert ?? "Takes the parameters back to the last time they matched the keys file, defaults and Live included"), revert == null), (new GUIContent(ApplyLabel, "Writes the keys file; Unity recompiles RemoteKeys"), true));
                if (picked is 1) RemoteKeysFile.Sync(settings);
                if (picked is 0) {
                    RemoteKeysFile.Revert(settings);
                    GUIUtility.ExitGUI();
                }
            }

            // The project and the access to it are set on the Firebase page; this page only says when Pull and Push cannot use them.
            var projectId = FirebaseProjectFiles.ProjectId;
            var account   = FirebaseAccess.Describe(out var accessProblem);
            var blocked   = projectId == null ? NoProjectReason : account == null ? accessProblem : null;
            if (blocked != null && !FirebaseAccess.IsChecking
             && HelpBoxUtility.Draw($"Pull and Push cannot reach the Firebase project. {blocked}", MessageType.Warning, new GUIContent("Open Firebase"))) {
                FirebaseSettingsProvider.Open();
                GUIUtility.ExitGUI();
            }

            var root       = tree.Begin(settings);
            var parameters = root.Children[nameof(FirebaseRemoteConfigSettings.parameters)];
            var resolver   = (IOrderedCollectionResolver) parameters.ChildResolver;

            // The short sections first, the parameters list, which grows long, last.
            foreach (var child in root.Children) {
                if (child != parameters) child.Draw();
            }

            using (var section = Section.Foldout("RiseOn.Firebase.RemoteConfig.Parameters", "Parameters", "The keys the game reads, with the values it uses until a fetch brings the console's.", buttons: 4, padded: false, onFold: (open, alt) => {
                if (alt) Section.SetExpandedRecursively(parameters, open);
            })) {
                using (new EditorGUI.DisabledScope(projectId == null)) {
                    if (section.Button(3, SdfIconType.BoxArrowUpRight, projectId == null ? $"Console is off.\n{NoProjectReason}" : "Open the project's Remote Config in the Firebase console")) {
                        Application.OpenURL(RemoteConfigConsole.ConsoleUrl(projectId));
                    }
                }

                // Off without a project or access; the tooltip then says which, so the button does not just sit gray.
                using (new EditorGUI.DisabledScope(blocked != null)) {
                    if (section.Button(2, SdfIconType.CloudDownload, blocked == null ? "Pull: take the console's parameters, choosing which" : $"Pull is off.\n{blocked}")) RemoteConfigSyncWindow.Open(RemoteSyncDirection.Pull);
                    if (section.Button(1, SdfIconType.CloudUpload, blocked == null ? "Push: publish these parameters to the console, choosing which" : $"Push is off.\n{blocked}")) RemoteConfigSyncWindow.Open(RemoteSyncDirection.Push);
                }

                if (section.Button(0, SdfIconType.Plus, "Add a parameter")) {
                    resolver.QueueAdd(new object[] { NewParameter(settings) });
                    // The new row shows, on a folded section too.
                    SessionState.SetBool("RiseOn.Firebase.RemoteConfig.Parameters", true);
                }

                if (section.Open) {
                    rows.Draw(parameters.Children.Count, i => parameters.Children[i].Draw(null), "None", (from, to) => {
                        // Odin's resolver has no move, so the parameter leaves its place and comes back at the other.
                        var moved = parameters.Children[from].ValueEntry.WeakSmartValue;
                        resolver.QueueRemoveAt(from);
                        resolver.QueueInsertAt(to, new[] { moved });
                    }, index => {
                        try {
                            if (RemoteKeysFile.ConfirmRemoval(new[] { settings.Parameters[index] })) resolver.QueueRemoveAt(index);
                        } catch (System.Exception e) {
                            Debug.LogError($"Remote Config: removal canceled because usage inspection failed: {e.Message}");
                        }
                    }, "Remove the parameter");
                }
            }

            tree.End();

            static void DrawRenames(FirebaseRemoteConfigSettings settings) {
                if (renameRevision != JsonUtility.ToJson(settings)) {
                    keyPlan = null;
                    valuesPlan = null;
                }
                var renames = RemoteKeysFile.Renames(settings);
                if (renames.Count is 0) return;
                if (HelpBoxUtility.Draw("Preview caller renames before Apply. Refactor changes only the reviewed scripts; Apply writes only the keys file.", MessageType.Info, new GUIContent("Preview renames"))) {
                    try {
                        keyPlan = CodeRename.Preview(typeof(RemoteKey), renames);
                        valuesPlan = CodeRename.Preview(typeof(RemoteKeys), renames);
                        renameRevision = JsonUtility.ToJson(settings);
                    } catch (System.Exception e) {
                        keyPlan = null;
                        valuesPlan = null;
                        Debug.LogError($"Remote Config: {e.Message}");
                    }
                }
                DrawPlan(keyPlan, "RemoteKey");
                DrawPlan(valuesPlan, "RemoteKeys");

                static void DrawPlan(CodeRename.Plan plan, string type) {
                    if (plan == null || plan.Paths.Count is 0) return;
                    if (!HelpBoxUtility.Draw($"{type} references:\n{string.Join("\n", plan.Paths)}", MessageType.Warning, new GUIContent("Refactor " + type))) return;
                    try {
                        CodeRename.Apply(plan);
                    } catch (System.Exception e) {
                        Debug.LogError($"Remote Config: {e.Message}");
                    } finally {
                        // Overlapping previews must be rebuilt after a script changes.
                        keyPlan = null;
                        valuesPlan = null;
                    }
                }
            }

            // A parameter numbered and keyed apart from the others, a string with no default.
            static RemoteParameter NewParameter(FirebaseRemoteConfigSettings settings) {
                return new() { Id = RemoteKeysFile.NewId(settings), Key = UnusedKey(settings), Type = RemoteValueType.String, DefaultValue = "" };

                static string UnusedKey(FirebaseRemoteConfigSettings settings) {
                    for (var i = 1;; i++) {
                        var key = $"new_parameter_{i}";
                        if (settings.Parameters.All(parameter => parameter.Key != key)) return key;
                    }
                }
            }
        }

        internal static void MoveSettings() {
            var asset = SettingsAssetUtility.Find<FirebaseRemoteConfigSettings>(FirebaseRemoteConfigSettings.ResourceName);
            if (!asset) return;
            const string Folder = "Assets/RiseOn/RemoteConfig/Resources";
            System.IO.Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            var error = AssetDatabase.MoveAsset(AssetDatabase.GetAssetPath(asset), Folder + "/" + FirebaseRemoteConfigSettings.ResourceName + ".asset");
            if (!string.IsNullOrEmpty(error)) Debug.LogError(error);
        }

        /// <summary>Finds the project settings, creating defaults when a create action is invoked.</summary>
        internal static FirebaseRemoteConfigSettings LoadOrCreate() {
            var existing = SettingsAssetUtility.Find<FirebaseRemoteConfigSettings>(FirebaseRemoteConfigSettings.ResourceName);
            if (existing) return existing;
            const string Folder = "Assets/RiseOn/RemoteConfig/Resources";
            System.IO.Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            var asset = ScriptableObject.CreateInstance<FirebaseRemoteConfigSettings>();
            AssetDatabase.CreateAsset(asset, Folder + "/" + FirebaseRemoteConfigSettings.ResourceName + ".asset");
            AssetDatabase.SaveAssetIfDirty(asset);
            return asset;
        }

        /// <summary>The project's settings asset wherever the project keeps it; null when it has none.</summary>
        internal static FirebaseRemoteConfigSettings Find() => SettingsAssetUtility.Find<FirebaseRemoteConfigSettings>(FirebaseRemoteConfigSettings.ResourceName);

        /// <summary>Why the game cannot load the asset, which it reads from Resources: null when it can, or when there is none and the game runs without parameters.</summary>
        internal static string OutsideResources() =>
            SettingsAssetUtility.OutsideResources<FirebaseRemoteConfigSettings>(FirebaseRemoteConfigSettings.ResourceName) is { } path ? $"{path} is outside a Resources folder, so the game cannot load it and runs without parameters." : null;

        private const string NoProjectReason = "No Firebase project yet: add google-services.json or GoogleService-Info.plist.";

    }

    [CustomEditor(typeof(FirebaseRemoteConfigSettings))]
    internal sealed class RemoteConfigSettingsInspector : SettingsAssetInspector {
        protected override string PagePath => RemoteConfigSettingsProvider.PagePath;
    }
}
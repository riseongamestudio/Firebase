using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using RiseOn.Firebase.Editor;
using RiseOn.Utils.Editor;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Firebase.RemoteConfig.Editor {
    /// <summary>
    /// Shows what a pull or a push would change, key by key, and applies the ticked rows.<br/>
    /// A preview belongs to one project, direction and local revision; REST publishes against that preview's ETag and rejects concurrent console edits.
    /// </summary>
    internal sealed class RemoteConfigSyncWindow : EditorWindow {
        [SerializeField] private RemoteSyncDirection direction;

        private List<RemoteDiffRow> rows;
        private string              version;
        private string              status;
        private MessageType         statusType;
        private bool                busy;
        private bool                showSame;
        private Vector2             scroll;
        private RemoteTemplate      snapshot;
        private string              snapshotProject;
        private string              snapshotLocal;
        private RemoteSyncDirection snapshotDirection;
        private FirebaseAccessMode  snapshotAccess;
        private string              snapshotKeyPath;
        private int                 generation;

        private void OnDisable() {
            generation++;
            Invalidate();
            busy = false;
        }

        private void Invalidate() {
            rows = null;
            version = null;
            snapshot = null;
        }

        public static void Open(RemoteSyncDirection direction) {
            var window = GetWindow<RemoteConfigSyncWindow>(true);
            window.direction    = direction;
            window.titleContent = new GUIContent($"Remote Config {direction}");
            window.minSize      = new Vector2(640, 360);
            window.RefreshAsync().Forget();
        }

        private void OnEnable() {
            if (rows == null && !busy) EditorApplication.delayCall += () => RefreshAsync().Forget();
        }

        private void OnGUI() {
            if (snapshot != null && !IsCurrentSnapshot(this)) {
                Invalidate();
                SetStatus("The preview is out of date. Refresh before applying changes.", MessageType.Warning);
            }
            var projectId = FirebaseProjectFiles.ProjectId;
            var account   = FirebaseAccess.Describe(out var problem);
            EditorGUILayout.LabelField(direction is RemoteSyncDirection.Pull ? "Pull from" : "Push to", $"{projectId}{(version != null ? $", version {version}" : "")}");
            if (FirebaseAccess.IsChecking) SpinnerUtils.LabelField(new GUIContent("As"), account ?? problem);
            else EditorGUILayout.LabelField("As", account ?? problem);

            // Work under way spins; its outcome stays as a message.
            if (busy && status != null) SpinnerUtils.LabelField(GUIContent.none, status);
            else if (status != null) HelpBoxUtils.Draw(status, statusType);

            using (new EditorGUI.DisabledScope(busy)) {
                using (new EditorGUILayout.HorizontalScope()) {
                    showSame = EditorGUILayout.ToggleLeft("Show unchanged", showSame, GUILayout.Width(130));
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("Refresh", GUILayout.Width(80))) RefreshAsync().Forget();
                }

                DrawRows(this);

                using (new EditorGUILayout.HorizontalScope()) {
                    GUILayout.FlexibleSpace();
                    var selected = Selected(this).Count();
                    using (new EditorGUI.DisabledScope(rows == null || selected == 0)) {
                        if (direction is RemoteSyncDirection.Pull) {
                            if (GUILayout.Button($"Pull {selected} change{(selected == 1 ? "" : "s")}", GUILayout.Width(140))) Pull(this);
                        } else {
                            if (FirebaseAccess.Mode is FirebaseAccessMode.ServiceAccount && GUILayout.Button("Validate", GUILayout.Width(80))) PushAsync(this, publish: false).Forget();
                            if (GUILayout.Button($"Publish {selected} change{(selected == 1 ? "" : "s")}", GUILayout.Width(140))) PushAsync(this, publish: true).Forget();
                        }
                    }
                }
            }

            static void DrawRows(RemoteConfigSyncWindow context) {
                if (context.rows == null) {
                    GUILayout.FlexibleSpace();
                    return;
                }

                using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar)) {
                    GUILayout.Space(20);
                    GUILayout.Label("Key", GUILayout.Width(200));
                    GUILayout.Label("Change", GUILayout.Width(70));
                    GUILayout.Label("Project", GUILayout.Width(150));
                    GUILayout.Label("Console", GUILayout.Width(150));
                    GUILayout.Label("Differs in");
                }

                context.scroll = EditorGUILayout.BeginScrollView(context.scroll);
                foreach (var row in context.rows.Where(row => context.showSame || row.Change is not RemoteChange.Same)) {
                    using (new EditorGUILayout.HorizontalScope()) {
                        using (new EditorGUI.DisabledScope(row.Change is RemoteChange.Same)) {
                            row.Selected = EditorGUILayout.Toggle(row.Selected && row.Change is not RemoteChange.Same, GUILayout.Width(16));
                        }

                        GUILayout.Space(4);
                        EditorGUILayout.SelectableLabel(row.Key, GUILayout.Width(200), GUILayout.Height(EditorGUIUtility.singleLineHeight));
                        GUILayout.Label(row.Change.ToString(), GUILayout.Width(70));
                        GUILayout.Label(new GUIContent(Shorten(row.Local?.DefaultValue), row.Local?.DefaultValue), GUILayout.Width(150));
                        GUILayout.Label(new GUIContent(ConsoleText(row.Console), ConsoleTooltip(row.Console)), GUILayout.Width(150));
                        GUILayout.Label(row.Detail);
                    }
                }

                EditorGUILayout.EndScrollView();
                if (!context.rows.Any(row => context.showSame || row.Change is not RemoteChange.Same)) HelpBoxUtils.Draw("The project and the console have the same parameters.", MessageType.Info);

                static string ConsoleText(ConsoleParameter console) {
                    if (console == null) return "";
                    if (console.DefaultValue == null) return "(in-app default)";

                    var conditions = console.ConditionalValues.Count;
                    return Shorten(console.DefaultValue) + (conditions > 0 ? $" +{conditions}" : "");
                }

                static string ConsoleTooltip(ConsoleParameter console) {
                    if (console == null) return null;

                    return $"{console.ValueType}: {console.DefaultValue ?? "in-app default"}{(console.ConditionalValues.Count > 0 ? $"\n{console.ConditionalValues.Count} conditional values, kept as they are" : "")}";
                }
            }

            static void Pull(RemoteConfigSyncWindow context) {
                try {
                    if (context.busy || context.direction is not RemoteSyncDirection.Pull) return;
                    RequireSnapshot(                    context);
                    var settings = RemoteConfigSettingsProvider.LoadOrCreate();
                    var selected = Selected(context).ToArray();
                    if (!RemoteKeysFile.ConfirmRemoval(selected.Where(row => row.Change is RemoteChange.Remove).Select(row => row.Local))) return;
                    RequireSnapshot(                    context);
                    Undo.RecordObject(settings, "Pull Remote Config");
                    RemoteConfigDiff.ApplyPull(settings, selected);
                    EditorUtility.SetDirty(settings);
                    AssetDatabase.SaveAssetIfDirty(settings);
                    RemoteKeysFile.Sync(settings);
                    context.RefreshAsync().Forget();
                } catch (Exception e) {
                    context.Invalidate();
                    context.SetStatus(e.Message, MessageType.Error);
                }
            }

            static async UniTaskVoid PushAsync(RemoteConfigSyncWindow context, bool publish) {
                if (context.busy || context.direction is not RemoteSyncDirection.Push) return;
                var request = context.generation;
                context.busy = true;
                try {
                    RequireSnapshot(                    context);
                    var projectId = context.snapshotProject;
                    var settings = RemoteConfigSettingsProvider.LoadOrCreate();
                    var problems = RemoteParameterRules.Problems(settings);
                    if (problems.Count > 0) throw new InvalidOperationException(string.Join("\n", problems));
                    var selected = Selected(context).ToArray();
                    if (selected.Length == 0) return;
                    var template = context.snapshot.Copy();
                    RemoteConfigDiff.ApplyPush(settings, template, selected);

                    if (context.snapshotAccess is FirebaseAccessMode.ServiceAccount) {
                        context.SetStatus("Validating", MessageType.None);
                        await RemoteConfigConsole.ValidateAsync(projectId, template);
                        if (request != context.generation) return;
                        RequireSnapshot(                        context);
                    }
                    if (!publish) {
                        context.SetStatus("Firebase accepts the template.", MessageType.Info);
                        return;
                    }

                    var summary = string.Join("\n", selected.Take(20).Select(row => $"{row.Change} {row.Key}")) + (selected.Length > 20 ? $"\nand {selected.Length - 20} more" : "");
                    if (!EditorUtility.DisplayDialog("Publish Remote Config", $"Publish to {projectId}? Players get it at their next fetch.\n\n{summary}", "Publish", "Cancel")) {
                        context.SetStatus(null, MessageType.None);
                        return;
                    }
                    if (request != context.generation) return;
                    RequireSnapshot(                    context);
                    context.Invalidate();
                    context.SetStatus("Publishing", MessageType.None);
                    await RemoteConfigConsole.PublishAsync(projectId, template);
                    if (request != context.generation) return;
                    await context.RefreshAsync();
                } catch (Exception e) {
                    if (request == context.generation) {
                        context.Invalidate();
                        context.SetStatus(e.Message, MessageType.Error);
                    }
                } finally {
                    if (request == context.generation) {
                        context.busy = false;
                        context.Repaint();
                    }
                }
            }

            static void RequireSnapshot(RemoteConfigSyncWindow context) {
                if (IsCurrentSnapshot(context)) return;
                context.Invalidate();
                throw new InvalidOperationException("The project, direction, access or local parameters changed. Refresh before applying changes.");
            }

            static IEnumerable<RemoteDiffRow> Selected(RemoteConfigSyncWindow context) {
                return context.rows?.Where(row => row.Selected && row.Change is not RemoteChange.Same) ?? Enumerable.Empty<RemoteDiffRow>();
            }

            static string Shorten(string text) {
                if (text == null) return "";

                text = text.Replace("\n", " ");
                return text.Length > 24 ? text.Substring(0, 23) + "…" : text;
            }

            static bool IsCurrentSnapshot(RemoteConfigSyncWindow context) {
                return context.snapshot != null && context.snapshotProject == FirebaseProjectFiles.ProjectId && context.snapshotDirection == context.direction
                    && context.snapshotLocal == JsonUtility.ToJson(RemoteConfigSettingsProvider.Find())
                    && context.snapshotAccess == FirebaseAccess.Mode && context.snapshotKeyPath == FirebaseAccess.ServiceAccountKeyPath;
            }
        }

        private async UniTask RefreshAsync() {
            var request = ++generation;
            Invalidate();
            busy = true;
            try {
                var projectId = FirebaseProjectFiles.ProjectId;
                var selectedDirection = direction;
                var settings = RemoteConfigSettingsProvider.LoadOrCreate();
                var local = JsonUtility.ToJson(settings);
                var access = FirebaseAccess.Mode;
                var keyPath = FirebaseAccess.ServiceAccountKeyPath;
                if (projectId == null) throw new InvalidOperationException("The project has no Firebase config file, or its files name different projects.");
                SetStatus("Fetching the template", MessageType.None);
                var template = await RemoteConfigConsole.FetchAsync(projectId);
                if (request != generation) return;
                if (projectId != FirebaseProjectFiles.ProjectId || selectedDirection != direction || local != JsonUtility.ToJson(settings)
                    || access != FirebaseAccess.Mode || keyPath != FirebaseAccess.ServiceAccountKeyPath) throw new InvalidOperationException("The project changed during refresh. Refresh again.");
                snapshot = template;
                snapshotProject = projectId;
                snapshotDirection = selectedDirection;
                snapshotLocal = local;
                snapshotAccess = access;
                snapshotKeyPath = keyPath;
                version = template.VersionNumber;
                rows = RemoteConfigDiff.Compare(settings, template, selectedDirection);
                SetStatus(null, MessageType.None);
            } catch (Exception e) {
                if (request != generation) return;
                Invalidate();
                SetStatus(e.Message, MessageType.Error);
            } finally {
                if (request == generation) {
                    busy = false;
                    Repaint();
                }
            }
        }

        private void SetStatus(string text, MessageType type) {
            status     = text;
            statusType = type;
            Repaint();
        }

    }
}
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using RiseOn.Core.Editor;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.Build;

namespace RiseOn.Firebase.Editor {
    /// <summary>One platform's Firebase config file, as the Firebase Unity SDK finds it: anywhere under Assets.</summary>
    internal sealed class FirebaseConfigFile {
        /// <summary>Asset path, or null when the project has none.</summary>
        public string Path { get; }

        /// <summary>Every file of this name under Assets; with several, Firebase picks one by rules of its own.</summary>
        public IReadOnlyList<string> Paths { get; }

        public string ProjectId { get; }

        /// <summary>Android package names (one per app in the file) or the iOS bundle id.</summary>
        public IReadOnlyList<string> AppIds { get; }

        /// <summary>Why the file could not be read; null when it was.</summary>
        public string Error { get; }

        public bool Exists => Path != null;

        internal FirebaseConfigFile(IReadOnlyList<string> paths, string projectId, IReadOnlyList<string> appIds, string error) {
            Paths     = Array.AsReadOnly(paths.ToArray());
            Path      = Paths.FirstOrDefault();
            ProjectId = projectId;
            AppIds    = Array.AsReadOnly((appIds ?? Array.Empty<string>()).ToArray());
            Error     = error;
        }
    }

    /// <summary>Reads google-services.json and GoogleService-Info.plist, which say which Firebase project the game uses.</summary>
    internal static class FirebaseProjectFiles {
        public const string AndroidFileName = "google-services.json";
        public const string IOSFileName     = "GoogleService-Info.plist";

        private static FirebaseConfigFile android;
        private static FirebaseConfigFile ios;

        public static FirebaseConfigFile Android {
            get {
                return android ??= ReadAndroid(Find(AndroidFileName));

                static FirebaseConfigFile ReadAndroid(string[] paths) {
                    if (paths.Length is not 1) return new FirebaseConfigFile(paths, null, null, null);

                    var path = paths[0];

                    try {
                        return ParseAndroid(paths, File.ReadAllText(path));
                    } catch (Exception e) {
                        return new FirebaseConfigFile(paths, null, null, e.Message);
                    }
                }
            }
        }

        internal static FirebaseConfigFile ParseAndroid(IReadOnlyList<string> paths, string text) {
            using var input = new StringReader(text);
            using var reader = new JsonTextReader(input) { DateParseHandling = DateParseHandling.None, MaxDepth = 32 };
            var root = JObject.Load(reader, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
            if (reader.Read()) throw new FormatException("Unexpected content after the Firebase config.");
            var projectId = ReadString((root["project_info"] as JObject)?["project_id"]);
            if (root["client"] is not JArray { Count: > 0 } clients) throw new FormatException("Expected Firebase Android clients.");
            var apps = clients.Select(client => ReadString((((client as JObject)?["client_info"] as JObject)?["android_client_info"] as JObject)?["package_name"])).ToArray();
            return new FirebaseConfigFile(paths, projectId, apps, null);

            static string ReadString(JToken token) {
                if (token?.Type is not JTokenType.String || string.IsNullOrWhiteSpace((string)token))
                    throw new FormatException("Expected a nonempty Firebase project or package string.");
                return (string)token;
            }
        }
        public static FirebaseConfigFile IOS {
            get {
                return ios ??= ReadIOS(Find(IOSFileName));

                static FirebaseConfigFile ReadIOS(string[] paths) {
                    if (paths.Length is not 1) return new FirebaseConfigFile(paths, null, null, null);

                    var path = paths[0];

                    try {
                        return ParseIOS(paths, File.ReadAllText(path));
                    } catch (Exception e) {
                        return new FirebaseConfigFile(paths, null, null, e.Message);
                    }
                }
            }
        }

        internal static FirebaseConfigFile ParseIOS(IReadOnlyList<string> paths, string text) {
            // Apple's plist has a public DOCTYPE. Never resolve external entities.
            using var input = new StringReader(text);
            using var reader = XmlReader.Create(input, new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null });
            var root = XDocument.Load(reader).Root;
            if (root?.Name is not { LocalName: "plist", NamespaceName: "" } || root.Elements().Count() is not 1 || root.Element("dict") == null)
                throw new FormatException("Expected a plist dictionary.");
            var entries = root.Element("dict").Elements().ToArray();
            if (entries.Length % 2 is not 0) throw new FormatException("A plist key has no value.");
            var values = new Dictionary<string, XElement>(StringComparer.Ordinal);
            for (var i = 0; i < entries.Length; i += 2) {
                if (entries[i].Name is not { LocalName: "key", NamespaceName: "" } || entries[i].HasElements || !values.TryAdd(entries[i].Value, entries[i + 1]))
                    throw new FormatException("Expected unique plist keys.");
            }
            return new FirebaseConfigFile(paths, ReadString(values, "PROJECT_ID"), new[] { ReadString(values, "BUNDLE_ID") }, null);

            static string ReadString(IReadOnlyDictionary<string, XElement> values, string key) {
                if (!values.TryGetValue(key, out var value) || value.Name is not { LocalName: "string", NamespaceName: "" } || value.HasElements || string.IsNullOrWhiteSpace(value.Value))
                    throw new FormatException("Expected a nonempty plist string for " + key + ".");
                return value.Value;
            }
        }

        // Read again after any asset change, so the settings pages can show them every frame.
        [InitializeOnLoadMethod]
        private static void ForgetOnProjectChange() {
            EditorApplication.projectChanged += () => {
                android = null;
                ios     = null;
            };
        }

        /// <summary>The project both files name, or the one file there is; null when there is none or they differ.</summary>
        public static string ProjectId {
            get {
                var ids = new[] { Android.ProjectId, IOS.ProjectId }.Where(id => !string.IsNullOrEmpty(id)).Distinct().ToArray();
                return ids.Length is 1 ? ids[0] : null;
            }
        }

        internal static string VerifiedProjectId {
            get {
                var hasAndroid = Android.Paths.Count > 0;
                var hasIos = IOS.Paths.Count > 0;
                if (!hasAndroid && !hasIos) return null;
                if (hasAndroid && Problems(BuildTarget.Android).Any()) return null;
                if (hasIos && Problems(BuildTarget.iOS).Any()) return null;
                return ProjectId;
            }
        }

        /// <summary>Where a config file problem is fixed, for the page's button.</summary>
        public enum ProblemFix { Select, Open, Console, PlayerSettings }

        /// <summary>
        /// What is wrong with the config file a build for <paramref name="target"/> ships: missing, more than one, unreadable, made for another app id than Player Settings builds, or naming another project than the other platform's file.
        /// </summary>
        public static IEnumerable<(string Message, ProblemFix Fix, IReadOnlyList<string> Paths)> Problems(BuildTarget target, List<SettingsIssue> diagnostics = null) {
            var (file, other, platform) = target switch {
                BuildTarget.Android => (Android, IOS, NamedBuildTarget.Android),
                BuildTarget.iOS => (IOS, Android, NamedBuildTarget.iOS),
                _ => throw new ArgumentOutOfRangeException(nameof(target))
            };
            return Problems(file, other, PlayerSettings.GetApplicationIdentifier(platform), target is BuildTarget.iOS ? IOSFileName : AndroidFileName, diagnostics, target);
        }

        internal static IEnumerable<(string Message, ProblemFix Fix, IReadOnlyList<string> Paths)> Problems(FirebaseConfigFile file, FirebaseConfigFile other, string applicationId, string name = "Firebase config", List<SettingsIssue> diagnostics = null, BuildTarget target = BuildTarget.NoTarget) {
            (string Message, ProblemFix Fix, IReadOnlyList<string> Paths) Report(string rule, string safeMessage, (string Message, ProblemFix Fix, IReadOnlyList<string> Paths) problem) {
                diagnostics?.Add(new SettingsIssue(target, true, problem.Message).WithIdentity(rule, "config", safeMessage));
                return problem;
            }

            if (!file.Exists) {
                yield return Report("config-missing", "Add the platform Firebase config file under Assets.", ($"No {name} under Assets. Download it from the Firebase console, Project settings > Your apps.", ProblemFix.Console, file.Paths));
                yield break;
            }

            // The SDK picks among several by app id and path order, and the Android and iOS steps by different rules.
            if (file.Paths.Count > 1) {
                yield return Report("config-duplicate", "Keep exactly one platform Firebase config file under Assets.", ($"{file.Paths.Count} {name} files under Assets ({string.Join(", ", file.Paths)}); keep one.", ProblemFix.Select, file.Paths));
                yield break;
            }

            if (file.Error != null) {
                yield return Report("config-unreadable", "The platform Firebase config file cannot be read. Review its format.", ($"{file.Path} could not be read ({file.Error}).", ProblemFix.Open, file.Paths));
                yield break;
            }

            if (!Regex.IsMatch(file.ProjectId ?? "", @"\A[a-z][a-z0-9-]{4,28}[a-z0-9]\z"))
                yield return Report("project-invalid", "The platform Firebase config needs a valid project identifier.", ($"{file.Path} needs a valid Firebase project ID.", ProblemFix.Open, file.Paths));
            if (!file.AppIds.Contains(applicationId)) yield return Report("application-mismatch", "The platform Firebase config does not match the Player Settings application identifier.", ($"{file.Path} is for {string.Join(", ", file.AppIds)}, but Player Settings build {applicationId}.", ProblemFix.PlayerSettings, file.Paths));
            if (other.ProjectId != null && other.ProjectId != file.ProjectId) yield return Report("project-mismatch", "The Firebase config files name different projects.", ($"{file.Path} names project {file.ProjectId}, {other.Path} names {other.ProjectId}.", ProblemFix.Select, new[] { file.Path, other.Path }));
        }

        private static string[] Find(string fileName) {
            var name = System.IO.Path.GetFileNameWithoutExtension(fileName);
            return AssetDatabase.FindAssets(name)
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(path => path.StartsWith("Assets/", StringComparison.Ordinal) && System.IO.Path.GetFileName(path) == fileName)
                .Distinct()
                .ToArray();
        }

    }
}
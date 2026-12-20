using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using RiseOn.Core.Editor;
using UnityEditor;

namespace RiseOn.Firebase.Editor {
    internal sealed class FirebaseSetupBackend : IFirebaseSetupBackend {
        internal const string SettingsPath = "Assets/RiseOn/Firebase/Resources/" + FirebaseSettings.ResourceName + ".asset";
        public string Revision => RiseOn.Core.Editor.Revision.Current();
        public string State => AuthoringState();
        internal static string AuthoringState() {
            var settings = SettingsAssetUtility.Find<FirebaseSettings>(FirebaseSettings.ResourceName);
            return Hash(Encoding.UTF8.GetBytes((settings ? AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(settings)) + "\n" + EditorJsonUtility.ToJson(settings) : "absent") + "\n" + FileHash(SettingsPath) + ":" + FileHash(SettingsPath + ".meta")));
        }
        public List<FileChange> Preview(string id) {
            var settings = SettingsAssetUtility.Find<FirebaseSettings>(FirebaseSettings.ResourceName);
            if (id == FirebaseSetupAction.Create) {
                if (settings)
                    return new List<FileChange>();
                RequireFree(SettingsPath);
                var changes = new List<FileChange> { Change(SettingsPath, null, "create") };
                AddMetadata(changes, SettingsPath);
                return changes.OrderBy(change => change.path, StringComparer.Ordinal).ToList();
            }
            Validate(settings);
            return new List<FileChange>();
        }
        public void Apply(string id) {
            IssueService.RequireMutation();
            if (id == FirebaseSetupAction.Create) {
                FirebaseSettingsProvider.LoadOrCreate();
                return;
            }
            Validate(SettingsAssetUtility.Find<FirebaseSettings>(FirebaseSettings.ResourceName));
        }
        public List<FileChange> Readback(List<FileChange> changes) {
            return changes.Select(change => {
                if (!File.Exists(change.path))
                    throw new IOException("Firebase setup did not create " + change.path + ".");
                return new FileChange(change.path, change.beforeHash, FileHash(change.path), change.operation);
            }).ToList();
        }
        static void Validate(FirebaseSettings settings) {
            if (!settings)
                throw new InvalidOperationException("Create Firebase settings before validating them.");
            if (FirebaseSettingsProvider.OutsideResources() is { } outside)
                throw new InvalidOperationException($"Firebase settings are outside Resources: {outside}.");
#if !FIREBASE_SUPPORT_APPCHECK
            if (settings.AppCheck)
                throw new InvalidOperationException("App Check is enabled but its Firebase SDK package is not installed. Install it or turn App Check off.");
#endif
        }
        static void RequireFree(string path) {
            if (File.Exists(path) || Directory.Exists(path) || File.Exists(path + ".meta") || AssetDatabase.LoadMainAssetAtPath(path) != null)
                throw new InvalidOperationException("A Firebase settings path is occupied. Resolve it before creating settings.");
        }
        static FileChange Change(string path, string after, string operation) => new(path, FileHash(path), after, operation);
        static string FileHash(string path) => File.Exists(path) ? Hash(File.ReadAllBytes(path)) : "";
        internal static string Hash(byte[] bytes) {
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }
        static void AddMetadata(List<FileChange> changes, string output) {
            var path = output;
            while (path.StartsWith("Assets/", StringComparison.Ordinal)) {
                if (!File.Exists(path + ".meta") && !changes.Any(change => change.path == path + ".meta"))
                    changes.Add(Change(path + ".meta", null, "create"));
                path = Path.GetDirectoryName(path)?.Replace('\\', '/') ?? "";
            }
        }
    }
}
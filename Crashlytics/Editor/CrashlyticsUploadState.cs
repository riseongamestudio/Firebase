using System.IO;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;

namespace RiseOn.Firebase.Crashlytics.Editor {
    [FilePath("UserSettings/RiseOn/CrashlyticsUpload.asset", FilePathAttribute.Location.ProjectFolder)]
    internal sealed class CrashlyticsUploadState : ScriptableSingleton<CrashlyticsUploadState> {
        [UnityEngine.SerializeField] private string resultPath;
        [UnityEngine.SerializeField] private string pending = "No release symbol upload has run on this machine.";
        private readonly Dictionary<string, (DateTime Time, long Length, string Text)> cache = new();
        internal string Result {
            get {
                if (string.IsNullOrEmpty(resultPath)) return pending;
                if (Path.GetFileName(resultPath).Contains("*")) {
                    var directory = Path.GetDirectoryName(resultPath);
                    var files = Directory.Exists(directory) ? Directory.GetFiles(directory, Path.GetFileName(resultPath)).OrderBy(path => path).ToArray() : new string[0];
                    return files.Length == 0 ? pending : string.Join("\n", files.Select(Read));
                }
                return File.Exists(resultPath) ? Read(resultPath) : pending;
            }
        }
        private string Read(string path) {
            var file = new FileInfo(path);
            if (cache.TryGetValue(path, out var found) && found.Time == file.LastWriteTimeUtc && found.Length == file.Length) return found.Text;
            var text = File.ReadAllText(path);
            cache[path] = (file.LastWriteTimeUtc, file.Length, text);
            return text;
        }
        internal void Track(string path, string message) {
            resultPath = Path.GetFullPath(path);
            pending = message;
            Save(true);
        }
    }
}
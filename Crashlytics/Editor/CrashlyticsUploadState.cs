using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Firebase.Crashlytics.Editor {
    internal sealed class UploadStatus {
        public string Title, Result, Reason, RetryMessage, LogPath;
        public bool Failed, CanRetry, Running;
    }
    [FilePath("UserSettings/RiseOn/CrashlyticsUpload.asset", FilePathAttribute.Location.ProjectFolder)]
    internal sealed class CrashlyticsUploadState : ScriptableSingleton<CrashlyticsUploadState> {
        [SerializeField] private string receiptPattern, platform, appVersion, pending, executable, arguments, buildFolder, sourceLog, logPath, timestamp, savedReceipt;
        private readonly Dictionary<string, (DateTime Time, long Length, string Text)> cache = new();
        private Process process;
        private readonly StringBuilder output = new();
        private readonly Queue<Command> commands = new();
        private Command active;
        private bool timedOut;
        private double started, repaintAt;
        private sealed class Command {
            internal string Executable, Arguments, Directory;
        }
        internal UploadStatus Status {
            get {
                Refresh();
                var result = Describe(savedReceipt ?? pending);
                var failed = result == "upload failed";
                var retry = failed ? RetryCommands() : new List<Command>();
                var when = DateTime.TryParse(timestamp, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var time)
                    ? ", " + time.ToLocalTime().ToString("d MMM HH:mm", CultureInfo.InvariantCulture) : "";
                return new UploadStatus {
                    Title = string.IsNullOrEmpty(platform) ? "No build yet" : platform + " " + appVersion + ": " + (process != null ? "uploading" : result) + when,
                    Result = result, Failed = failed, Reason = failed ? FailureReason(savedReceipt) : "",
                    CanRetry = process == null && !BuildPipeline.isBuildingPlayer && retry.Count > 0 && retry.All(Available),
                    RetryMessage = "Build again to upload",
                    LogPath = logPath, Running = process != null
                };
            }
        }
        internal void Track(string path, string target, string version, string message, string program = null, string args = null, string folder = null, string outputLog = null) {
            receiptPattern = Path.GetFullPath(path); platform = target; appVersion = version; pending = message;
            executable = program; arguments = args; buildFolder = folder; sourceLog = outputLog;
            timestamp = DateTime.UtcNow.ToString("O"); savedReceipt = null; cache.Clear();
            logPath = Path.GetFullPath(Path.Combine("Logs", "RiseOn", "Crashlytics", DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff") + "-" + Guid.NewGuid().ToString("N").Substring(0, 8) + "-" + target + ".log"));
            Directory.CreateDirectory(Path.GetDirectoryName(logPath));
            File.WriteAllText(logPath, target + " " + version + "\n" + message + "\n");
            Save(true);
        }
        private string[] Receipts() {
            if (string.IsNullOrEmpty(receiptPattern)) return Array.Empty<string>();
            if (!Path.GetFileName(receiptPattern).Contains("*")) return File.Exists(receiptPattern) ? new[] { receiptPattern } : Array.Empty<string>();
            var directory = Path.GetDirectoryName(receiptPattern);
            return Directory.Exists(directory) ? Directory.GetFiles(directory, Path.GetFileName(receiptPattern)).OrderBy(path => path).ToArray() : Array.Empty<string>();
        }
        private string Read(string path) {
            var file = new FileInfo(path);
            if (cache.TryGetValue(path, out var found) && found.Time == file.LastWriteTimeUtc && found.Length == file.Length) return found.Text;
            var text = File.ReadAllText(path);
            cache[path] = (file.LastWriteTimeUtc, file.Length, text);
            return text;
        }
        private void Refresh() {
            var files = Receipts();
            if (files.Length == 0) return;
            var raw = string.Join("\n", files.Select(Read));
            if (raw == savedReceipt) return;
            savedReceipt = raw;
            timestamp = files.Max(File.GetLastWriteTimeUtc).ToString("O");
            if (!string.IsNullOrEmpty(logPath)) {
                var sourceFiles = string.IsNullOrEmpty(sourceLog) || !Directory.Exists(Path.GetDirectoryName(sourceLog)) ? Array.Empty<string>()
                    : Directory.GetFiles(Path.GetDirectoryName(sourceLog), Path.GetFileName(sourceLog));
                var detail = sourceFiles.Length > 0 ? string.Join("\n", sourceFiles.Select(File.ReadAllText)) : raw;
                File.AppendAllText(logPath, "\n" + detail + "\n");
            }
            Save(true);
        }
        internal static string Describe(string raw) {
            if (string.IsNullOrEmpty(raw)) return "no build yet";
            if (raw.Contains("Upload incomplete")) return "upload failed";
            if (raw.Contains("Uploaded")) return "uploaded";
            if (raw.Contains("Dry run:")) return "dry run; nothing uploaded";
            if (raw.Contains("upload explicitly skipped")) return "generated; upload skipped";
            if (raw.Contains("Skipped:")) return "upload skipped";
            return "waiting for upload";
        }
        internal static string FailureReason(string raw) {
            if (string.IsNullOrEmpty(raw)) return "The upload could not finish. Open the log for details.";
            if (Regex.IsMatch(raw, @"UnknownHostException|ConnectException|NoRouteToHostException|SocketTimeoutException|SSLHandshakeException|SSL handshake|Could not resolve|offline mode", RegexOptions.IgnoreCase))
                return "Could not reach Google. Check the connection.";
            if (raw.Contains("No Unity native symbols")) return "Native symbols are missing. Build again.";
            var match = Regex.Match(raw, @"Symbol (upload|generation) exited (-?\d+)");
            if (match.Success) return "Symbol " + match.Groups[1].Value + " failed (exit " + match.Groups[2].Value + ").";
            return "The upload could not finish. Open the log for details.";
        }
        private List<Command> RetryCommands() {
            return new List<Command> { new() { Executable = executable, Arguments = arguments, Directory = buildFolder } };
        }
        private bool Available(Command command) {
            if (string.IsNullOrEmpty(command.Executable) || !File.Exists(command.Executable) || !Directory.Exists(command.Directory)) return false;
            return File.Exists(Path.Combine(command.Directory, "riseon-crashlytics.gradle"))
                && Directory.Exists(Path.Combine(command.Directory, "unityLibrary", "symbols"));
        }
        internal void Retry(bool wait) {
            var status = Status;
            if (!status.CanRetry) throw new InvalidOperationException(status.Running ? "An upload is already running." : status.RetryMessage);
            commands.Clear(); foreach (var command in RetryCommands()) commands.Enqueue(command);
            StartNext();
            if (!wait) return;
            while (process != null) {
                if (!process.WaitForExit(600000)) { timedOut = true; process.Kill(); process.WaitForExit(); }
                process.WaitForExit();
                Complete();
            }
        }
        private void StartNext() {
            active = commands.Dequeue(); output.Clear(); timedOut = false; started = EditorApplication.timeSinceStartup;
            File.AppendAllText(logPath, "\nRetry " + DateTime.UtcNow.ToString("O") + "\nCommand: " + Quote(active.Executable) + " " + active.Arguments + "\n");
            process = new Process { StartInfo = new ProcessStartInfo(active.Executable, active.Arguments) {
                WorkingDirectory = active.Directory, UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true
            } };
            process.OutputDataReceived += Capture;
            process.ErrorDataReceived += Capture;
            try { process.Start(); process.BeginOutputReadLine(); process.BeginErrorReadLine(); }
            catch (Exception error) {
                process.Dispose(); process = null; commands.Clear();
                savedReceipt = "Upload incomplete: " + error.Message;
                File.WriteAllText(receiptPattern, savedReceipt); timestamp = DateTime.UtcNow.ToString("O");
                File.AppendAllText(logPath, error + "\n"); Save(true); throw;
            }
            EditorApplication.update -= Poll; EditorApplication.update += Poll;
        }
        private void Capture(object sender, DataReceivedEventArgs data) { if (data.Data != null) lock (output) output.AppendLine(data.Data); }
        private void Poll() {
            if (process == null) { EditorApplication.update -= Poll; return; }
            if (!process.HasExited && EditorApplication.timeSinceStartup - started > 600) { timedOut = true; process.Kill(); process.WaitForExit(); }
            if (process.HasExited) { process.WaitForExit(); Complete(); }
            if (EditorApplication.timeSinceStartup < repaintAt) return;
            repaintAt = EditorApplication.timeSinceStartup + .2;
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        }
        private void Complete() {
            var code = process.ExitCode;
            string text; lock (output) text = output.ToString();
            File.AppendAllText(logPath, text + "\nExit: " + code + (timedOut ? " (timed out)" : "") + "\n");
            process.Dispose(); process = null;
            if (code != 0 || timedOut) {
                File.WriteAllText(receiptPattern, "Upload incomplete: retry process " + (timedOut ? "timed out" : "exited " + code) + ". Open the upload log for details.");
            }
            Refresh();
            if (code == 0 && !timedOut && commands.Count > 0) { StartNext(); return; }
            commands.Clear(); EditorApplication.update -= Poll;
        }
        internal static string Quote(string value) { return "\"" + (value ?? "").Replace("\\", "/").Replace("\"", "\\\"") + "\""; }
    }
}
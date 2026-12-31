using System;
using System.IO;
using NUnit.Framework;
using RiseOn.Firebase.Crashlytics.Editor;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Firebase.Crashlytics.Tests.EditMode {
    internal sealed class UploadTests {
        [TestCase("Uploaded Android release symbols", "uploaded")]
        [TestCase("Uploaded app\nUpload incomplete for framework", "upload failed")]
        [TestCase("Dry run: upload task wired; nothing uploaded", "dry run; nothing uploaded")]
        [TestCase("Generated native symbols; upload explicitly skipped", "generated; upload skipped")]
        public void ReceiptDistinguishesUploadFromFixturesAndPartialFailure(string receipt, string expected) {
            Assert.That(CrashlyticsUploadState.Describe(receipt), Is.EqualTo(expected));
        }
        [TestCase("Upload incomplete: Could not resolve https://example.invalid/private", "Could not reach Google. Check the connection.")]
        [TestCase("Upload incomplete: Symbol upload exited 17: java C:/private/path", "Symbol upload failed (exit 17).")]
        [TestCase("Upload incomplete: Symbol upload exited -1: java.net.ConnectException: Connection refused", "Could not reach Google. Check the connection.")]
        [TestCase("Upload incomplete: Symbol upload exited -1: HTTP 403; connection closed; network logger; offline retry", "Symbol upload failed (exit -1).")]
        [TestCase("Upload incomplete: Symbol generation exited 1: java.lang.IllegalStateException: connection", "Symbol generation failed (exit 1).")]
        [TestCase("Upload incomplete: Symbol upload exited -1: HTTP 400: invalid app id", "Symbol upload failed (exit -1).")]
        [TestCase("Upload incomplete: java.net.UnknownHostException: host", "Could not reach Google. Check the connection.")]
        [TestCase("Upload incomplete: java.net.NoRouteToHostException", "Could not reach Google. Check the connection.")]
        [TestCase("Upload incomplete: java.net.SocketTimeoutException", "Could not reach Google. Check the connection.")]
        [TestCase("Upload incomplete: javax.net.ssl.SSLHandshakeException", "Could not reach Google. Check the connection.")]
        [TestCase("Upload incomplete: No cached version available for offline mode", "Could not reach Google. Check the connection.")]
        public void ShortFailureReasonKeepsPathsAndCommandsInTheLog(string receipt, string expected) {
            Assert.That(CrashlyticsUploadState.FailureReason(receipt), Is.EqualTo(expected));
        }
        [TestCase(0)]
        [TestCase(17)]
        public void RetryUsesHiddenProcessAndUpdatesReceiptAndLog(int exitCode) {
            WithFixture((state, folder, receipt) => {
                var windows = Application.platform is RuntimePlatform.WindowsEditor;
                var script = Path.Combine(folder, windows ? "upload.cmd" : "upload.sh");
                File.WriteAllText(script, windows
                    ? "@echo off\r\necho uploader-output\r\necho Uploaded fixture symbols>\"" + receipt + "\"\r\nexit /b " + exitCode
                    : "echo uploader-output\nprintf 'Uploaded fixture symbols' > '" + receipt + "'\nexit " + exitCode);
                var program = windows ? Environment.GetEnvironmentVariable("ComSpec") : "/bin/sh";
                var args = windows ? "/d /c " + CrashlyticsUploadState.Quote(script) : CrashlyticsUploadState.Quote(script);
                state.Track(receipt, "Android", "1.0 (12)", "Waiting for upload", program, args, folder);
                var log = state.Status.LogPath;
                try {
                    Assert.That(state.Status.CanRetry, Is.True);
                    state.Retry(true);
                    Assert.That(state.Status.Running, Is.False);
                    Assert.That(state.Status.Failed, Is.EqualTo(exitCode != 0));
                    StringAssert.Contains("uploader-output", File.ReadAllText(log));
                    StringAssert.Contains("Command:", File.ReadAllText(log));
                    Directory.Delete(Path.Combine(folder, "unityLibrary"), true);
                    if (exitCode != 0) {
                        Assert.That(state.Status.CanRetry, Is.False);
                        Assert.That(state.Status.RetryMessage, Is.EqualTo("Build again to upload"));
                    }
                } finally { if (File.Exists(log)) File.Delete(log); }
            });
        }
        static void WithFixture(Action<CrashlyticsUploadState, string, string> test) {
            var state = CrashlyticsUploadState.instance;
            var saved = EditorJsonUtility.ToJson(state);
            const string asset = "UserSettings/RiseOn/CrashlyticsUpload.asset";
            var bytes = File.Exists(asset) ? File.ReadAllBytes(asset) : null;
            var folder = Path.GetFullPath(Path.Combine("Library", "CrashlyticsUploadTest-" + Guid.NewGuid().ToString("N")));
            Directory.CreateDirectory(Path.Combine(folder, "unityLibrary", "symbols"));
            File.WriteAllText(Path.Combine(folder, "riseon-crashlytics.gradle"), "// fixture");
            var receipt = Path.Combine(folder, "receipt.txt"); File.WriteAllText(receipt, "Upload incomplete: fixture failure");
            try { test(state, folder, receipt); }
            finally {
                EditorJsonUtility.FromJsonOverwrite(saved, state);
                if (bytes != null) File.WriteAllBytes(asset, bytes); else if (File.Exists(asset)) File.Delete(asset);
                Directory.Delete(folder, true);
            }
        }
    }
}
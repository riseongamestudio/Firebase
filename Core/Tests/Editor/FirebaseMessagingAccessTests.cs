using System;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Threading.Tasks;
using NUnit.Framework;
using RiseOn.Firebase.Editor;
using UnityEditor;

namespace RiseOn.Firebase.Tests {
    public sealed class FirebaseMessagingAccessTests {
        private static async Task<T> ThrowsExactlyAsync<T>(Func<Task> action) where T : Exception {
            try { await action(); }
            catch (Exception error) {
                Assert.That(error, Is.TypeOf<T>());
                return (T)error;
            }
            Assert.Fail("Expected " + typeof(T).FullName);
            return null;
        }

        private const BindingFlags Flags = BindingFlags.Static | BindingFlags.NonPublic;
        private FieldInfo android, ios;
        private object previousAndroid, previousIos;
        private string previousMode;
        private GoogleCloudAdc previousAdc;
        private int commands;

        [SetUp]
        public void SetUp() {
            android = typeof(FirebaseProjectFiles).GetField("android", Flags);
            ios = typeof(FirebaseProjectFiles).GetField("ios", Flags);
            previousAndroid = android.GetValue(null);
            previousIos = ios.GetValue(null);
            previousMode = EditorUserSettings.GetConfigValue("RiseOn.Firebase.AccessMode");
            previousAdc = FirebaseAccess.Adc;
            android.SetValue(null, new FirebaseConfigFile(new[] { "Assets/synthetic-android" }, "target-project",
                new[] { FirebaseMessagingEditor.AndroidAppId }, null));
            ios.SetValue(null, new FirebaseConfigFile(Array.Empty<string>(), null, Array.Empty<string>(), null));
            commands = 0;
            FirebaseAccess.Adc = new GoogleCloudAdc(command => {
                commands++;
                return Task.FromResult((0, command is "--version" ? "SDK" : "fake-access-token", ""));
            }, request => {
                Assert.That(request.Headers.GetValues("x-goog-user-project"), Is.EqualTo(new[] { "target-project" }));
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"expires_in\":3600}") });
            });
            FirebaseAccess.Mode = FirebaseAccessMode.GoogleCloudCli;
        }

        [TearDown]
        public void TearDown() {
            FirebaseAccess.Adc = previousAdc;
            EditorUserSettings.SetConfigValue("RiseOn.Firebase.AccessMode", previousMode);
            android.SetValue(null, previousAndroid);
            ios.SetValue(null, previousIos);
        }

        [Test]
        public async Task FacadeProvidesBearerAndTargetQuotaWithFallbackIdentity() {
            await FirebaseAccess.Adc.RefreshAsync("target-project");
            var account = FirebaseMessagingEditor.DescribeAccess(out var supported, out var problem);
            Assert.That(supported, Is.True);
            Assert.That(problem, Is.Null);
            Assert.That(account, Is.EqualTo("gcloud ADC"));
            var credential = await FirebaseMessagingEditor.GetAccessAsync("target-project", account);
            Assert.That(credential.Bearer, Is.EqualTo("fake-access-token"));
            Assert.That(credential.QuotaProject, Is.EqualTo("target-project"));
            Assert.That(commands, Is.EqualTo(2));
        }

        [Test]
        public async Task FacadeRejectsWrongProjectBeforeRunningGcloud() {
            await ThrowsExactlyAsync<InvalidOperationException>(async () => await FirebaseMessagingEditor.GetAccessAsync("other-project", "gcloud ADC"));
            Assert.That(commands, Is.Zero);
        }

        [TestCase("abcde")]
        [TestCase("abcde-")]
        [TestCase("a123456789012345678901234567890")]
        public async Task BuildAndMessagingRejectTheSameMalformedProjectWithoutAuthorization(string project) {
            android.SetValue(null, new FirebaseConfigFile(new[] { "Assets/synthetic-android" }, project,
                new[] { FirebaseMessagingEditor.AndroidAppId }, null));
            Assert.That(FirebaseProjectFiles.Problems(BuildTarget.Android), Is.Not.Empty);
            Assert.That(FirebaseMessagingEditor.Problems(BuildTarget.Android), Is.Not.Empty);
            Assert.That(FirebaseMessagingEditor.VerifiedProjectId, Is.Null);
            await ThrowsExactlyAsync<InvalidOperationException>(async () => await FirebaseMessagingEditor.GetAccessAsync(project, "gcloud ADC"));
            Assert.That(commands, Is.Zero);
        }

        [Test]
        public async Task FacadeRejectsChangedAccount() {
            await FirebaseAccess.Adc.RefreshAsync("target-project");
            var error = await ThrowsExactlyAsync<InvalidOperationException>(async () => await FirebaseMessagingEditor.GetAccessAsync("target-project", "different@example.invalid"));
            Assert.That(error.Message, Does.Contain("changed"));
        }

        [Test]
        public async Task FacadeRejectsModeSwitchDuringAuthorization() {
            var release = new TaskCompletionSource<(int, string, string)>();
            FirebaseAccess.Adc = new GoogleCloudAdc(command => command is "--version" ? release.Task : Task.FromResult((0, "fake-access-token", "")),
                _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"expires_in\":3600}") }));
            var pending = FirebaseMessagingEditor.GetAccessAsync("target-project", "gcloud ADC");
            var failure = ThrowsExactlyAsync<InvalidOperationException>(async () => await pending);
            try {
                Assert.That(pending.IsCompleted, Is.False);
                Assert.That(failure.IsCompleted, Is.False);
                FirebaseAccess.Mode = FirebaseAccessMode.FirebaseCli;
            } finally {
                release.TrySetResult((0, "SDK", ""));
                await failure;
            }
            var error = await failure;
            Assert.That(error.Message, Does.Contain("changed"));
        }

        [Test]
        public async Task FirebaseCliFacadeGuidesToGoogleCloudOrServiceAccount() {
            FirebaseAccess.Mode = FirebaseAccessMode.FirebaseCli;
            var error = await ThrowsExactlyAsync<InvalidOperationException>(async () => await FirebaseMessagingEditor.GetAccessAsync("target-project", "CLI account"));
            Assert.That(error.Message, Does.Contain("Google Cloud CLI").And.Contain("Service Account"));
            Assert.That(commands, Is.Zero);
        }
    }
}
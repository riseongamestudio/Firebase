using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using NUnit.Framework;
using RiseOn.Firebase.Editor;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Firebase.Tests {
    public sealed class GoogleCloudAdcTests {
        private static async Task<T> ThrowsExactlyAsync<T>(Func<Task> action) where T : Exception {
            try { await action(); }
            catch (Exception error) {
                Assert.That(error, Is.TypeOf<T>());
                return (T)error;
            }
            Assert.Fail("Expected " + typeof(T).FullName);
            return null;
        }

        private DateTimeOffset now;
        private List<string> commands;
        private int requests;
        private string body;
        private HttpStatusCode status;
        private GoogleCloudAdc adc;

        [SetUp]
        public void SetUp() {
            now = DateTimeOffset.Parse("2026-12-10T00:00:00Z");
            commands = new List<string>();
            requests = 0;
            body = "{\"expires_in\":3600,\"email\":\"qa@example.invalid\"}";
            status = HttpStatusCode.OK;
            adc = new GoogleCloudAdc(Run, Send, () => now);
        }

        private Task<(int, string, string)> Run(string command) {
            commands.Add(command);
            return Task.FromResult((0, command is "--version" ? "Google Cloud SDK test" : "fake-access-token", ""));
        }

        private Task<HttpResponseMessage> Send(HttpRequestMessage request) {
            requests++;
            Assert.That(request.RequestUri.Host, Is.EqualTo("oauth2.googleapis.com"));
            Assert.That(request.RequestUri.AbsolutePath, Is.EqualTo("/tokeninfo"));
            Assert.That(request.RequestUri.Query, Does.Contain("access_token=fake-access-token"));
            Assert.That(request.Headers.GetValues("x-goog-user-project").Single(), Is.EqualTo("target-project"));
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) });
        }

        [TestCase("FirebaseCli")]
        [TestCase("ServiceAccount")]
        [TestCase("GoogleCloudCli")]
        public void ModeRoundTripsThroughEditorUserSettings(string value) {
            var mode = FirebaseAccess.ParseMode(value);
            var previous = EditorUserSettings.GetConfigValue("RiseOn.Firebase.AccessMode");
            try {
                FirebaseAccess.Mode = mode;
                Assert.That(EditorUserSettings.GetConfigValue("RiseOn.Firebase.AccessMode"), Is.EqualTo(mode.ToString()));
                Assert.That(FirebaseAccess.Mode, Is.EqualTo(mode));
            } finally { EditorUserSettings.SetConfigValue("RiseOn.Firebase.AccessMode", previous); }
        }

        [TestCase(null)]
        [TestCase("unknown")]
        public void UnknownModeUsesFirebaseCli(string value) { Assert.That(FirebaseAccess.ParseMode(value), Is.EqualTo(FirebaseAccessMode.FirebaseCli)); }

        [Test]
        public async Task TokenAndIdentityAreCachedUntilOneMinuteBeforeExpiry() {
            var first = await adc.GetTokenAsync("target-project");
            Assert.That(first.Bearer, Is.EqualTo("fake-access-token"));
            Assert.That(first.Account, Is.EqualTo("qa@example.invalid (Google Cloud CLI)"));
            now = now.AddSeconds(3539);
            Assert.That(await adc.GetTokenAsync("target-project"), Is.EqualTo(first));
            Assert.That(commands, Is.EqualTo(new[] { "--version", "auth application-default print-access-token" }));
            now = now.AddSeconds(1);
            await adc.GetTokenAsync("target-project");
            Assert.That(commands.Count, Is.EqualTo(4));
            Assert.That(requests, Is.EqualTo(2));
        }

        [Test]
        public async Task RemainingLifetimeAndExplicitRefreshAreRespected() {
            body = "{\"expires_in\":120}";
            Assert.That((await adc.GetTokenAsync("target-project")).Account, Is.EqualTo("gcloud ADC"));
            now = now.AddSeconds(60);
            await adc.GetTokenAsync("target-project");
            await adc.RefreshAsync("target-project");
            Assert.That(requests, Is.EqualTo(3));
        }

        [Test]
        public async Task ConcurrentRequestsShareOneProcessAndTokeninfoCheck() {
            var release = new TaskCompletionSource<bool>();
            var shared = new GoogleCloudAdc(async command => { await release.Task; return await Run(command); }, Send, () => now);
            var first = shared.GetTokenAsync("target-project");
            var second = shared.GetTokenAsync("target-project");
            release.SetResult(true);
            await Task.WhenAll(first, second);
            Assert.That(commands.Count, Is.EqualTo(2));
            Assert.That(requests, Is.EqualTo(1));
        }

        [Test]
        public async Task TargetChangeRechecksTokeninfoWithTheNewQuotaHeader() {
            var headers = new List<string>();
            var scoped = new GoogleCloudAdc(Run, request => {
                headers.Add(request.Headers.GetValues("x-goog-user-project").Single());
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) });
            });
            await scoped.GetTokenAsync("target-project");
            await scoped.GetTokenAsync("other-project");
            Assert.That(headers, Is.EqualTo(new[] { "target-project", "other-project" }));
        }

        [TestCase(9009, "not installed")]
        [TestCase(127, "not installed")]
        public async Task MissingCliHasAnInstallationProblem(int exit, string message) {
            adc = new GoogleCloudAdc(_ => Task.FromResult((exit, "", "private-detail")), Send);
            var error = await ThrowsExactlyAsync<InvalidOperationException>(async () => await adc.GetTokenAsync("target-project"));
            Assert.That(error.Message, Does.Contain(message).And.Not.Contain("private-detail"));
            Assert.That(adc.IsInstalled, Is.False);
            Assert.That(adc.Problem, Is.EqualTo(error.Message));
            Assert.That(requests, Is.Zero);
        }

        [Test]
        public async Task MissingAdcHasALoginProblemWithoutPrintingProcessOutput() {
            adc = new GoogleCloudAdc(command => Task.FromResult(command is "--version" ? (0, "SDK", "") : (1, "private-token", "private-detail")), Send);
            var error = await ThrowsExactlyAsync<InvalidOperationException>(async () => await adc.GetTokenAsync("target-project"));
            Assert.That(error.Message, Does.Contain("application-default login").And.Not.Contain("private"));
            Assert.That(adc.IsInstalled, Is.True);
            Assert.That(requests, Is.Zero);
        }

        [TestCase(HttpStatusCode.Unauthorized, "token")]
        [TestCase(HttpStatusCode.Forbidden, "serviceusage.services.use")]
        [TestCase(HttpStatusCode.BadRequest, "token")]
        public async Task TokeninfoErrorsHaveActionableProblems(HttpStatusCode code, string message) {
            status = code;
            body = "private-detail";
            var error = await ThrowsExactlyAsync<InvalidOperationException>(async () => await adc.GetTokenAsync("target-project"));
            Assert.That(error.Message, Does.Contain(message).And.Not.Contain(body));
            Assert.That(adc.Account, Is.Null);
            Assert.That(adc.IsChecking, Is.False);
        }

        [TestCase("{}")]
        [TestCase("invalid-json")]
        [TestCase("{\"expires_in\":0}")]
        [TestCase("{\"expires_in\":60}")]
        [TestCase("{\"expires_in\":\"NaN\"}")]
        public async Task InvalidOrExpiringTokensAreNotCached(string json) {
            body = json;
            await ThrowsExactlyAsync<InvalidOperationException>(async () => await adc.GetTokenAsync("target-project"));
            Assert.That(adc.NeedsRefresh("target-project"), Is.True);
            Assert.That(adc.Account, Is.Null);
        }

        [Test]
        public async Task ProcessAndNetworkExceptionsDoNotExposeSecrets() {
            adc = new GoogleCloudAdc(_ => throw new InvalidOperationException("private-token"), Send);
            var error = await ThrowsExactlyAsync<InvalidOperationException>(async () => await adc.GetTokenAsync("target-project"));
            Assert.That(error.Message, Does.Not.Contain("private-token"));
        }

        [TestCase("")]
        [TestCase("unexpected output with spaces")]
        public async Task MalformedProcessTokenIsRejectedBeforeNetwork(string output) {
            adc = new GoogleCloudAdc(command => Task.FromResult((0, command is "--version" ? "SDK" : output, "")), Send);
            await ThrowsExactlyAsync<InvalidOperationException>(async () => await adc.GetTokenAsync("target-project"));
            Assert.That(requests, Is.Zero);
        }

        [Test]
        public async Task TokeninfoNetworkErrorsAreSanitized() {
            adc = new GoogleCloudAdc(Run, _ => throw new HttpRequestException("private-token"));
            var error = await ThrowsExactlyAsync<InvalidOperationException>(async () => await adc.GetTokenAsync("target-project"));
            Assert.That(error.Message, Does.Contain("network").And.Not.Contain("private-token"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task DelayedCommandAndTransportFailuresAreAwaitedAndSanitized(bool transport) {
            var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            adc = new GoogleCloudAdc(async command => {
                var result = await Run(command);
                if (!transport) {
                    await release.Task;
                    throw new InvalidOperationException("private-token");
                }
                return result;
            }, async request => {
                using var response = await Send(request);
                await release.Task;
                throw new HttpRequestException("private-token");
            }, () => now);
            var pending = adc.GetTokenAsync("target-project");
            var failure = ThrowsExactlyAsync<InvalidOperationException>(async () => await pending);
            try {
                Assert.That(commands.Count, Is.EqualTo(transport ? 2 : 1));
                Assert.That(requests, Is.EqualTo(transport ? 1 : 0));
                Assert.That(adc.IsChecking, Is.True);
                Assert.That(pending.IsCompleted, Is.False);
                Assert.That(failure.IsCompleted, Is.False);
                await Task.Yield();
                Assert.That(pending.IsCompleted, Is.False);
                Assert.That(failure.IsCompleted, Is.False);
            } finally {
                release.TrySetResult(true);
                await failure;
            }
            var error = await failure;
            Assert.That(error.Message, Does.Contain("network").And.Not.Contain("private-token"));
            Assert.That(adc.Problem, Is.EqualTo(error.Message));
            Assert.That(adc.Account, Is.Null);
            Assert.That(adc.IsChecking, Is.False);
            Assert.That(adc.NeedsRefresh("target-project"), Is.True);
            Assert.That(commands.Count, Is.EqualTo(transport ? 2 : 1));
            Assert.That(requests, Is.EqualTo(transport ? 1 : 0));
        }

        [Test]
        public async Task RefreshAfterFailureCanRecover() {
            status = HttpStatusCode.Unauthorized;
            await adc.RefreshAsync("target-project");
            Assert.That(adc.Problem, Is.Not.Null);
            status = HttpStatusCode.OK;
            await adc.RefreshAsync("target-project");
            Assert.That(adc.Problem, Is.Null);
            Assert.That(adc.Account, Does.Contain("qa@"));
        }

        [TestCase(RuntimePlatform.WindowsEditor, "cmd.exe", "gcloud.cmd")]
        [TestCase(RuntimePlatform.OSXEditor, "/bin/zsh", "-lc")]
        [TestCase(RuntimePlatform.LinuxEditor, "/bin/bash", "-lc")]
        public void CommandsUsePlatformPathAndAdcLogin(RuntimePlatform platform, string executable, string marker) {
            var command = GoogleCloudAdc.Command(platform, "auth application-default print-access-token");
            Assert.That(command.FileName, Is.EqualTo(executable));
            Assert.That(command.Arguments, Does.Contain(marker).And.Contain("auth application-default print-access-token"));
            Assert.That(command.CreateNoWindow, Is.True);
            Assert.That(command.RedirectStandardOutput, Is.True);
            var login = GoogleCloudAdc.SignInCommand(platform);
            Assert.That(login.Arguments, Does.Contain("auth application-default login"));
            Assert.That(login.FileName, Is.EqualTo(platform is RuntimePlatform.WindowsEditor ? "cmd.exe" : platform is RuntimePlatform.OSXEditor ? "osascript" : "x-terminal-emulator"));
        }
    }
}
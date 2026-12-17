using System;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using RiseOn.Bootstrap;

namespace RiseOn.RemoteConfig.Tests {
    internal sealed class BootTests {
        private EditorStartup previous;
        [SetUp] public void Setup() { previous = FirebaseRemoteConfigSettings.Current.editorStartup; RemoteConfigInit.ResetStatics(); }
        [TearDown] public void Cleanup() { FirebaseRemoteConfigSettings.Current.editorStartup = previous; RemoteConfigInit.ResetStatics(); }
        [Test] public void BeforeBootFailsWithoutStarting() { Assert.Throws<InvalidOperationException>(() => RemoteConfigInit.WaitUntilCompleteAsync()); Assert.That(RemoteConfigInit.IsReady, Is.False); }
        [Test] public async Task SuccessComesFromSimulationAndBlocksByDefault() {
            FirebaseRemoteConfigSettings.Current.editorStartup = EditorStartup.Success;
            Assert.That(RemoteConfigInit.Boot.CreateDefaults().Background, Is.False);
            var result = await RemoteConfigInit.Boot.ExecuteAsync(null, default);
            Assert.That(result.Outcome, Is.EqualTo(BootOutcome.Succeeded));
            Assert.That(result.Source, Is.EqualTo("Editor simulation"));
            Assert.That(RemoteConfigInit.IsReady, Is.True);
            await RemoteConfigInit.WaitUntilCompleteAsync();
        }
        [Test] public async Task FailurePreservesExceptionAndRetryUsesNewAttempt() {
            FirebaseRemoteConfigSettings.Current.editorStartup = EditorStartup.Failure;
            var failed = await RemoteConfigInit.Boot.ExecuteAsync(null, default);
            Assert.That(failed.Outcome, Is.EqualTo(BootOutcome.Failed));
            Assert.That(failed.Failure.Exception, Is.Not.Null);
            Assert.That(RemoteConfigInit.IsReady, Is.False);
            FirebaseRemoteConfigSettings.Current.editorStartup = EditorStartup.Success;
            var retry = await RemoteConfigInit.Boot.RecoverAsync(BootAction.Retry, null, default);
            Assert.That(retry.Outcome, Is.EqualTo(BootOutcome.Succeeded));
        }
        [Test] public async Task CanceledAttemptDoesNotInitialize() {
            using var source = new CancellationTokenSource(); source.Cancel();
            var result = await RemoteConfigInit.Boot.ExecuteAsync(null, source.Token);
            Assert.That(result.Outcome, Is.EqualTo(BootOutcome.Canceled));
            Assert.That(RemoteConfigInit.IsReady, Is.False);
        }
        [Test] public async Task ContinueReportsDegradedDefaults() {
            FirebaseRemoteConfigSettings.Current.editorStartup = EditorStartup.Failure;
            await RemoteConfigInit.Boot.ExecuteAsync(null, default);
            var result = await RemoteConfigInit.Boot.RecoverAsync(BootAction.Continue, null, default);
            Assert.That(result.Outcome, Is.EqualTo(BootOutcome.Degraded));
            Assert.That(result.Source, Does.Contain("defaults"));
            Assert.That(RemoteConfigInit.IsReady, Is.True);
        }
    }
}

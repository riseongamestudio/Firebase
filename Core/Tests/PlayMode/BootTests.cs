using System;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using RiseOn.Bootstrap;

namespace RiseOn.Firebase.Tests {
    internal sealed class BootTests {
        private EditorStartup previous;
        [SetUp] public void Setup() { previous = FirebaseSettings.Current.editorStartup; FirebaseSdk.ResetStatics(); }
        [TearDown] public void Cleanup() { FirebaseSettings.Current.editorStartup = previous; FirebaseSdk.ResetStatics(); }
        [Test] public void BeforeBootFailsWithoutStarting() { Assert.Throws<InvalidOperationException>(() => FirebaseSdk.WaitUntilCompleteAsync()); Assert.That(FirebaseSdk.IsReady, Is.False); }
        [Test] public async Task SuccessComesFromSimulationAndBlocksByDefault() {
            FirebaseSettings.Current.editorStartup = EditorStartup.Success;
            Assert.That(FirebaseSdk.Boot.CreateDefaults().Background, Is.False);
            var result = await FirebaseSdk.Boot.ExecuteAsync(null, default);
            Assert.That(result.Outcome, Is.EqualTo(BootOutcome.Succeeded));
            Assert.That(result.Source, Is.EqualTo("Editor simulation"));
            Assert.That(FirebaseSdk.IsReady, Is.True);
            await FirebaseSdk.WaitUntilCompleteAsync();
        }
        [Test] public async Task FailurePreservesExceptionAndRetryUsesNewAttempt() {
            FirebaseSettings.Current.editorStartup = EditorStartup.Failure;
            var failed = await FirebaseSdk.Boot.ExecuteAsync(null, default);
            Assert.That(failed.Outcome, Is.EqualTo(BootOutcome.Failed));
            Assert.That(failed.Failure.Exception, Is.Not.Null);
            Assert.That(FirebaseSdk.IsReady, Is.False);
            FirebaseSettings.Current.editorStartup = EditorStartup.Success;
            var retry = await FirebaseSdk.Boot.RecoverAsync(BootAction.Retry, null, default);
            Assert.That(retry.Outcome, Is.EqualTo(BootOutcome.Succeeded));
        }
        [Test] public async Task FirstAttemptMilestoneCompletesOnFailureWithoutNativeReadiness() {
            FirebaseSettings.Current.editorStartup = EditorStartup.Failure;
            var failed = await FirebaseSdk.Boot.ExecuteAsync(null, default);
            Assert.That(failed.Outcome, Is.EqualTo(BootOutcome.Failed));
            await FirebaseSdk.WaitUntilFirstAttemptFinishedAsync();
            Assert.That(FirebaseSdk.IsReady, Is.False);
            FirebaseSettings.Current.editorStartup = EditorStartup.Success;
            await FirebaseSdk.Boot.RecoverAsync(BootAction.Retry, null, default);
            await FirebaseSdk.WaitUntilFirstAttemptFinishedAsync();
            Assert.That(FirebaseSdk.IsReady, Is.True);
        }
        [Test] public async Task CanceledAttemptDoesNotInitialize() {
            using var source = new CancellationTokenSource(); source.Cancel();
            var result = await FirebaseSdk.Boot.ExecuteAsync(null, source.Token);
            Assert.That(result.Outcome, Is.EqualTo(BootOutcome.Canceled));
            Assert.That(FirebaseSdk.IsReady, Is.False);
        }

    }
}
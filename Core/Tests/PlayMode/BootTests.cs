using System;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using RiseOn.Bootstrapper;

namespace RiseOn.Firebase.Tests {
    internal sealed class BootTests {
        private EditorStartup previous;
        [SetUp] public void Setup() { previous = FirebaseSettings.Current.editorStartup; FirebaseInit.ResetStatics(); }
        [TearDown] public void Cleanup() { FirebaseSettings.Current.editorStartup = previous; FirebaseInit.ResetStatics(); }
        [Test] public void BeforeBootFailsWithoutStarting() { Assert.Throws<InvalidOperationException>(() => FirebaseInit.WaitUntilCompleteAsync()); Assert.That(FirebaseInit.IsReady, Is.False); }
        [Test] public async Task SuccessComesFromSimulationAndBlocksByDefault() {
            FirebaseSettings.Current.editorStartup = EditorStartup.Success;
            Assert.That(FirebaseInit.Boot.CreateDefaults().Background, Is.False);
            var result = await FirebaseInit.Boot.ExecuteAsync(null, default);
            Assert.That(result.Outcome, Is.EqualTo(BootOutcome.Succeeded));
            Assert.That(result.Source, Is.EqualTo("Editor simulation"));
            Assert.That(FirebaseInit.IsReady, Is.True);
            await FirebaseInit.WaitUntilCompleteAsync();
        }
        [Test] public async Task FailurePreservesExceptionAndRetryUsesNewAttempt() {
            FirebaseSettings.Current.editorStartup = EditorStartup.Failure;
            var failed = await FirebaseInit.Boot.ExecuteAsync(null, default);
            Assert.That(failed.Outcome, Is.EqualTo(BootOutcome.Failed));
            Assert.That(failed.Failure.Exception, Is.Not.Null);
            Assert.That(FirebaseInit.IsReady, Is.False);
            FirebaseSettings.Current.editorStartup = EditorStartup.Success;
            var retry = await FirebaseInit.Boot.RecoverAsync(BootAction.Retry, null, default);
            Assert.That(retry.Outcome, Is.EqualTo(BootOutcome.Succeeded));
        }
        [Test] public async Task FirstAttemptMilestoneCompletesOnFailureWithoutNativeReadiness() {
            FirebaseSettings.Current.editorStartup = EditorStartup.Failure;
            var failed = await FirebaseInit.Boot.ExecuteAsync(null, default);
            Assert.That(failed.Outcome, Is.EqualTo(BootOutcome.Failed));
            await FirebaseInit.WaitUntilFirstAttemptFinishedAsync();
            Assert.That(FirebaseInit.IsReady, Is.False);
            FirebaseSettings.Current.editorStartup = EditorStartup.Success;
            await FirebaseInit.Boot.RecoverAsync(BootAction.Retry, null, default);
            await FirebaseInit.WaitUntilFirstAttemptFinishedAsync();
            Assert.That(FirebaseInit.IsReady, Is.True);
        }
        [Test] public async Task CanceledAttemptDoesNotInitialize() {
            using var source = new CancellationTokenSource(); source.Cancel();
            var result = await FirebaseInit.Boot.ExecuteAsync(null, source.Token);
            Assert.That(result.Outcome, Is.EqualTo(BootOutcome.Canceled));
            Assert.That(FirebaseInit.IsReady, Is.False);
        }

    }
}
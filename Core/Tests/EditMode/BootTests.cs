using System;
using System.Collections;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using RiseOn.Bootstrapper;
using UnityEngine.TestTools;

namespace RiseOn.Firebase.Tests {
    internal sealed class BootTests {
        private EditorStartup previous;
        [SetUp] public void Setup() { previous = FirebaseSettings.Current.editorStartup; FirebaseInit.ResetStatics(); }
        [TearDown] public void Cleanup() { FirebaseSettings.Current.editorStartup = previous; FirebaseInit.ResetStatics(); }
        [TestCase(false)]
        [TestCase(true)]
        public async System.Threading.Tasks.Task FailureKeepsDefaultPlayerTextAndSdkDiagnostics(bool caughtException) {
            var step = FirebaseInit.Boot;
            var boot = step.CreateDefaults();
            RiseOn.Bootstrapper.BootContext context = null;
            if (caughtException) {
                // A context without a session makes Begin throw before the SDK runs.
                context = (RiseOn.Bootstrapper.BootContext)Activator.CreateInstance(typeof(RiseOn.Bootstrapper.BootContext), System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic, null, new object[] { null, null }, null);
            } else {
                FirebaseSettings.Current.editorStartup = EditorStartup.Failure;
            }
            var result = await step.ExecuteAsync(context, default);
            Assert.That(result.Outcome, Is.EqualTo(RiseOn.Bootstrapper.BootOutcome.Failed));
            Assert.That(result.Failure.Title, Is.EqualTo(boot.FailureTitle));
            Assert.That(result.Failure.Message, Is.EqualTo(boot.FailureMessage));
            Assert.That(result.Failure.Domain, Is.EqualTo("RiseOn.Firebase"));
            Assert.That(result.Failure.Phase, Is.EqualTo("Initialize"));
            Assert.That(result.Failure.Code, Is.EqualTo(caughtException ? nameof(NullReferenceException) : "FirebaseInitException"));
            Assert.That(result.Failure.Exception, Is.Not.Null);
            Assert.That(result.Failure.Exception.Message, Is.Not.EqualTo(boot.FailureMessage));
            Assert.That(result.Failure.Actions, Is.EqualTo(new[] { RiseOn.Bootstrapper.BootAction.Retry }));


        }

        [Test] public void BeforeBootFailsWithoutStarting() {
            Assert.Throws<InvalidOperationException>(() => FirebaseInit.WaitUntilCompleteAsync());
            Assert.Throws<InvalidOperationException>(() => FirebaseInit.WaitUntilReadyAsync());
            Assert.That(FirebaseInit.IsReady, Is.False);
        }
        [Test] public async Task SuccessComesFromSimulationAndBlocksByDefault() {
            FirebaseSettings.Current.editorStartup = EditorStartup.Success;
            Assert.That(FirebaseInit.Boot.CreateDefaults().Background, Is.False);
            var result = await FirebaseInit.Boot.ExecuteAsync(null, default);
            Assert.That(result.Outcome, Is.EqualTo(BootOutcome.Succeeded));
            Assert.That(result.Source, Is.EqualTo("Editor simulation"));
            Assert.That(FirebaseInit.IsReady, Is.True);
            await FirebaseInit.WaitUntilCompleteAsync();
            await Task.WhenAll(FirebaseInit.WaitUntilReadyAsync(), FirebaseInit.WaitUntilReadyAsync());
            using var canceled = new CancellationTokenSource();
            canceled.Cancel();
            Exception error = null;
            try { await FirebaseInit.WaitUntilReadyAsync(canceled.Token); }
            catch (Exception caught) { error = caught; }
            Assert.That(error, Is.InstanceOf<OperationCanceledException>());
            await FirebaseInit.WaitUntilReadyAsync();
        }
        [Test] public async Task ReadinessTaskFailsWithTheInitializationAttempt() {
            FirebaseSettings.Current.editorStartup = EditorStartup.Failure;
            var failed = await FirebaseInit.Boot.ExecuteAsync(null, default);
            Assert.That(failed.Outcome, Is.EqualTo(BootOutcome.Failed));
            var error = Assert.ThrowsAsync<FirebaseInitException>(async () => await FirebaseInit.WaitUntilReadyAsync());
            Assert.That(error.Message, Does.Contain("Editor simulation failure"));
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
            await FirebaseInit.WaitUntilReadyAsync();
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

        [UnityTest] public IEnumerator FailedAttemptDroppedByRetryLeavesNoUnobservedException() {
            DropFailedAttempt();
            for (var i = 0; i < 2; i++) {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                yield return null;
            }
            LogAssert.NoUnexpectedReceived();
        }
        [Test] public void FailedAttemptStillFaultsItsAwaiters() {
            var attempt = new FirebaseInit.Attempt();
            attempt.Fail(new InvalidOperationException("startup failed"));
            Assert.Throws<InvalidOperationException>(() => attempt.Result.Task.GetAwaiter().GetResult());
            Assert.Throws<InvalidOperationException>(() => attempt.Result.Task.GetAwaiter().GetResult());
        }
        [MethodImpl(MethodImplOptions.NoInlining)] private static void DropFailedAttempt() { new FirebaseInit.Attempt().Fail(new InvalidOperationException("startup failed")); }
    }
}
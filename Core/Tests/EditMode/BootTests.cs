using System;
using System.Collections;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using RiseOn.Bootstrap;
using UnityEngine.TestTools;

namespace RiseOn.Firebase.Tests {
    internal sealed class BootTests {
        private static async Task<T> ThrowsExactlyAsync<T>(Func<Task> action) where T : Exception {
            try { await action(); }
            catch (Exception error) {
                Assert.That(error, Is.TypeOf<T>());
                return (T)error;
            }
            Assert.Fail("Expected " + typeof(T).FullName);
            return null;
        }

        private EditorStartup previous;
        [SetUp] public void Setup() { previous = FirebaseSettings.Current.editorStartup; FirebaseSdk.ResetStatics(); }
        [TearDown] public void Cleanup() { FirebaseSettings.Current.editorStartup = previous; FirebaseSdk.ResetStatics(); }
        [TestCase(false)]
        [TestCase(true)]
        public async System.Threading.Tasks.Task FailureKeepsDefaultPlayerTextAndSdkDiagnostics(bool caughtException) {
            var step = FirebaseSdk.Boot;
            var boot = step.CreateDefaults();
            RiseOn.Bootstrap.BootContext context = null;
            if (caughtException) {
                // A context without a session makes Begin throw before the SDK runs.
                context = (RiseOn.Bootstrap.BootContext)Activator.CreateInstance(typeof(RiseOn.Bootstrap.BootContext), System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic, null, new object[] { null, null }, null);
            } else {
                FirebaseSettings.Current.editorStartup = EditorStartup.Failure;
            }
            var result = await step.ExecuteAsync(context, default);
            Assert.That(result.Outcome, Is.EqualTo(RiseOn.Bootstrap.BootOutcome.Failed));
            Assert.That(result.Failure.Title, Is.EqualTo(boot.FailureTitle));
            Assert.That(result.Failure.Message, Is.EqualTo(boot.FailureMessage));
            Assert.That(result.Failure.Domain, Is.EqualTo("RiseOn.Firebase"));
            Assert.That(result.Failure.Phase, Is.EqualTo("Initialize"));
            Assert.That(result.Failure.Code, Is.EqualTo(caughtException ? nameof(NullReferenceException) : "FirebaseInitException"));
            Assert.That(result.Failure.Exception, Is.Not.Null);
            Assert.That(result.Failure.Exception.Message, Is.Not.EqualTo(boot.FailureMessage));
            Assert.That(result.Failure.Actions, Is.EqualTo(new[] { RiseOn.Bootstrap.BootAction.Retry }));


        }

        [Test] public void BeforeBootFailsWithoutStarting() {
            Assert.Throws<InvalidOperationException>(() => FirebaseSdk.WaitUntilCompleteAsync());
            Assert.That(FirebaseSdk.IsReady, Is.False);
        }
        [Test] public async Task SuccessComesFromSimulationAndBlocksByDefault() {
            FirebaseSettings.Current.editorStartup = EditorStartup.Success;
            Assert.That(FirebaseSdk.Boot.CreateDefaults().Background, Is.False);
            var result = await FirebaseSdk.Boot.ExecuteAsync(null, default);
            Assert.That(result.Outcome, Is.EqualTo(BootOutcome.Succeeded));
            Assert.That(result.Source, Is.EqualTo("Editor simulation"));
            Assert.That(FirebaseSdk.IsReady, Is.True);
            await FirebaseSdk.WaitUntilCompleteAsync();
            await Task.WhenAll(FirebaseSdk.WaitUntilCompleteAsync().AsTask(), FirebaseSdk.WaitUntilCompleteAsync().AsTask());
            using var canceled = new CancellationTokenSource();
            canceled.Cancel();
            Exception error = null;
            try { await FirebaseSdk.WaitUntilCompleteAsync().AttachExternalCancellation(canceled.Token); }
            catch (Exception caught) { error = caught; }
            Assert.That(error, Is.InstanceOf<OperationCanceledException>());
            await FirebaseSdk.WaitUntilCompleteAsync();
        }
        [Test] public async Task ReadinessWaitFailsWithTheInitializationAttempt() {
            FirebaseSettings.Current.editorStartup = EditorStartup.Failure;
            var failed = await FirebaseSdk.Boot.ExecuteAsync(null, default);
            Assert.That(failed.Outcome, Is.EqualTo(BootOutcome.Failed));
            var error = await ThrowsExactlyAsync<FirebaseInitException>(async () => await FirebaseSdk.WaitUntilCompleteAsync());
            Assert.That(error.Message, Does.Contain("Editor simulation failure"));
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
            await FirebaseSdk.WaitUntilCompleteAsync();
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
            var attempt = new FirebaseSdk.Attempt();
            attempt.Fail(new InvalidOperationException("startup failed"));
            Assert.Throws<InvalidOperationException>(() => attempt.Result.Task.GetAwaiter().GetResult());
            Assert.Throws<InvalidOperationException>(() => attempt.Result.Task.GetAwaiter().GetResult());
        }
        [MethodImpl(MethodImplOptions.NoInlining)] private static void DropFailedAttempt() { new FirebaseSdk.Attempt().Fail(new InvalidOperationException("startup failed")); }
    }
}
using System;
using System.Collections;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using RiseOn.Bootstrap;
using UnityEngine.TestTools;

namespace RiseOn.Firebase.RemoteConfig.Tests {
    internal sealed class BootTests {
        private EditorStartup previous;
        [SetUp] public void Setup() { previous = FirebaseRemoteConfigSettings.Current.editorStartup; FirebaseRemoteConfigSdk.ResetStatics(); }
        [TearDown] public void Cleanup() { FirebaseRemoteConfigSettings.Current.editorStartup = previous; FirebaseRemoteConfigSdk.ResetStatics(); }
        [TestCase(false)]
        [TestCase(true)]
        public async System.Threading.Tasks.Task FailureKeepsDefaultPlayerTextAndSdkDiagnostics(bool caughtException) {
            var step = FirebaseRemoteConfigSdk.Boot;
            var boot = step.CreateDefaults();
            RiseOn.Bootstrap.BootContext context = null;
            if (caughtException) {
                // A context without a session makes Begin throw before the SDK runs.
                context = (RiseOn.Bootstrap.BootContext)Activator.CreateInstance(typeof(RiseOn.Bootstrap.BootContext), System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic, null, new object[] { null, null }, null);
            } else {
                FirebaseRemoteConfigSettings.Current.editorStartup = EditorStartup.Failure;
            }
            var result = await step.ExecuteAsync(context, default);
            Assert.That(result.Outcome, Is.EqualTo(RiseOn.Bootstrap.BootOutcome.Failed));
            Assert.That(result.Failure.Title, Is.EqualTo(boot.FailureTitle));
            Assert.That(result.Failure.Message, Is.EqualTo(boot.FailureMessage));
            Assert.That(result.Failure.Domain, Is.EqualTo("RiseOn.Firebase.RemoteConfig"));
            Assert.That(result.Failure.Phase, Is.EqualTo("Load"));
            Assert.That(result.Failure.Code, Is.EqualTo(caughtException ? nameof(NullReferenceException) : "InvalidOperationException"));
            Assert.That(result.Failure.Exception, Is.Not.Null);
            Assert.That(result.Failure.Exception.Message, Is.Not.EqualTo(boot.FailureMessage));
            Assert.That(result.Failure.Actions, Is.EqualTo(!caughtException ? new[] { RiseOn.Bootstrap.BootAction.Retry, RiseOn.Bootstrap.BootAction.Continue } : new[] { RiseOn.Bootstrap.BootAction.Retry }));


        }

        [Test] public void BeforeBootFailsWithoutStarting() { Assert.Throws<InvalidOperationException>(() => FirebaseRemoteConfigSdk.WaitUntilCompleteAsync()); Assert.That(FirebaseRemoteConfigSdk.IsReady, Is.False); Assert.Throws<InvalidOperationException>(() => RemoteValues.Get<int>(1)); }
        [Test] public async Task SuccessComesFromSimulationAndBlocksByDefault() {
            FirebaseRemoteConfigSettings.Current.editorStartup = EditorStartup.Success;
            Assert.That(FirebaseRemoteConfigSdk.Boot.CreateDefaults().Background, Is.False);
            var result = await FirebaseRemoteConfigSdk.Boot.ExecuteAsync(null, default);
            Assert.That(result.Outcome, Is.EqualTo(BootOutcome.Succeeded));
            Assert.That(result.Source, Is.EqualTo("Editor simulation"));
            Assert.That(FirebaseRemoteConfigSdk.IsReady, Is.True);
            await FirebaseRemoteConfigSdk.WaitUntilCompleteAsync();
        }
        [Test] public async Task FailurePreservesExceptionAndRetryUsesNewAttempt() {
            FirebaseRemoteConfigSettings.Current.editorStartup = EditorStartup.Failure;
            var failed = await FirebaseRemoteConfigSdk.Boot.ExecuteAsync(null, default);
            Assert.That(failed.Outcome, Is.EqualTo(BootOutcome.Failed));
            Assert.That(failed.Failure.Exception, Is.Not.Null);
            Assert.That(FirebaseRemoteConfigSdk.IsReady, Is.False);
            FirebaseRemoteConfigSettings.Current.editorStartup = EditorStartup.Success;
            var retry = await FirebaseRemoteConfigSdk.Boot.RecoverAsync(BootAction.Retry, null, default);
            Assert.That(retry.Outcome, Is.EqualTo(BootOutcome.Succeeded));
        }
        [Test] public async Task CanceledAttemptDoesNotInitialize() {
            using var source = new CancellationTokenSource(); source.Cancel();
            var result = await FirebaseRemoteConfigSdk.Boot.ExecuteAsync(null, source.Token);
            Assert.That(result.Outcome, Is.EqualTo(BootOutcome.Canceled));
            Assert.That(FirebaseRemoteConfigSdk.IsReady, Is.False);
        }
        [Test] public void EmptySdkMessageStillPreservesCauseAndReason() {
            var error = new Exception("");
            var method = typeof(FirebaseRemoteConfigSdkBootStep).GetMethod("Failure", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var result = (BootResult)method.Invoke(FirebaseRemoteConfigSdk.Boot, new object[] { error, false, true });
            Assert.That(result.Failure.Exception, Is.SameAs(error));
            Assert.That(result.Failure.Code, Is.EqualTo("Throttled"));
            Assert.That(result.Failure.Message, Is.Not.Empty);
            Assert.That(result.Failure.Actions, Is.EqualTo(new[] { BootAction.Retry }));
        }
        [Test] public async Task ContinueReportsDegradedDefaults() {
            FirebaseRemoteConfigSettings.Current.editorStartup = EditorStartup.Failure;
            await FirebaseRemoteConfigSdk.Boot.ExecuteAsync(null, default);
            var result = await FirebaseRemoteConfigSdk.Boot.RecoverAsync(BootAction.Continue, null, default);
            Assert.That(result.Outcome, Is.EqualTo(BootOutcome.Degraded));
            Assert.That(result.Source, Does.Contain("defaults"));
            Assert.That(FirebaseRemoteConfigSdk.IsReady, Is.True);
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
            var attempt = new FirebaseRemoteConfigSdk.Attempt();
            attempt.Fail(new InvalidOperationException("startup failed"));
            Assert.Throws<InvalidOperationException>(() => attempt.Result.Task.GetAwaiter().GetResult());
            Assert.Throws<InvalidOperationException>(() => attempt.Result.Task.GetAwaiter().GetResult());
        }
        [MethodImpl(MethodImplOptions.NoInlining)] private static void DropFailedAttempt() { new FirebaseRemoteConfigSdk.Attempt().Fail(new InvalidOperationException("startup failed")); }
    }
}
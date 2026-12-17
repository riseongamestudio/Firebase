using System;
using System.Threading;
using System.Threading.Tasks;
using RiseOn.Bootstrap;
using UnityEngine;
using RiseOn.Firebase;

namespace RiseOn.Firebase.RemoteConfig {
    internal enum RemoteConfigBootStage { Load }

    internal sealed class FirebaseRemoteConfigSdkBootStep : BootStep {
        private FirebaseRemoteConfigSdkFailed failure;
        public override BootStepSettings CreateDefaults() {
            var result = new BootStepSettings { FailureTitle = "Game settings unavailable", FailureMessage = "We could not load the game settings. Try again or continue with the stored settings." };
            result.Stages.Add(new("Load", "Loading game settings"));
            result.Actions.Add(BootAction.Continue);
            return result;
        }
        public override string Name => "Remote Config";
        public override bool CanRetry => true;
        public override void Declare(BootDeclaration declaration) {
            declaration.Requires(FirebaseSdk.Boot);
            declaration.Stages<RemoteConfigBootStage>();
        }
        public override async Task<BootResult> ExecuteAsync(BootContext context, CancellationToken token) {
            try {
                context?.Begin(RemoteConfigBootStage.Load);
                context?.Indeterminate();
                failure = null;
                var result = await FirebaseRemoteConfigSdk.StartAsync(token);
                failure = result as FirebaseRemoteConfigSdkFailed;
                return result switch {
                    FirebaseRemoteConfigSdkUnsupported => BootResult.NotApplicable("RemoteConfig supports Android and iOS only", postcondition: true),
                    FirebaseRemoteConfigSdkFailed failed => Failure(failed.Error, failed.CanContinue, failed.Throttled),
                    FirebaseRemoteConfigSdkSucceeded => BootResult.Succeeded(Application.isEditor && FirebaseRemoteConfigSettings.Current.editorStartup is not EditorStartup.Native ? "Editor simulation" : "Firebase SDK"),
                    _ => throw new InvalidOperationException("Unknown RemoteConfig result")
                };
            } catch (OperationCanceledException) { return BootResult.Canceled("RemoteConfig startup canceled"); }
            catch (Exception error) { return Failure(error); }
        }
        public override async Task<BootResult> RecoverAsync(BootAction action, BootContext context, CancellationToken token) {
            if (action is BootAction.Retry) return await ExecuteAsync(context, token);
            if (action is not BootAction.Continue || failure == null) throw new InvalidOperationException("No Remote Config failure can be continued.");
            try {
                token.ThrowIfCancellationRequested();
                await failure.ContinueAsync();
                token.ThrowIfCancellationRequested();
                return BootResult.Degraded("Player chose stored values and in-app defaults after Remote Config failed", postcondition: FirebaseRemoteConfigSdk.IsReady);
            } catch (OperationCanceledException) { return BootResult.Canceled("Remote Config recovery canceled"); }
            catch (Exception error) { return Failure(error); }
        }
        private BootResult Failure(Exception error, bool canContinue = false, bool throttled = false) {
            return BootResult.Failed(new BootFailure("RiseOn.Firebase.RemoteConfig", throttled ? "Throttled" : error.GetType().Name, "Load", CreateDefaults().FailureTitle, CreateDefaults().FailureMessage,
                (canContinue ? new[] { BootAction.Retry, BootAction.Continue } : new[] { BootAction.Retry }), exception: error));
        }
    }
}
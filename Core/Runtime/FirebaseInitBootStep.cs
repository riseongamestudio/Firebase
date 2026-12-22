using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using RiseOn.Bootstrap;
using UnityEngine;

namespace RiseOn.Firebase {
    internal enum FirebaseBootStage { Initialize }

    internal sealed class FirebaseInitBootStep : BootStep {
        public override BootStepSettings CreateDefaults() {
            var result = new BootStepSettings { FailureTitle = "Connection unavailable", FailureMessage = "We could not connect to the game services. Please check your connection and try again." };
            result.Stages.Add(new("Initialize", "Connecting services"));

            return result;
        }
        public override string Name => "Firebase";
        public override bool CanRetry => true;
        public override void Declare(BootDeclaration declaration) {
            declaration.Stages<FirebaseBootStage>();
        }
        public override async UniTask<BootResult> ExecuteAsync(BootContext context, CancellationToken token) {
            try {
                context?.Begin(FirebaseBootStage.Initialize);
                context?.Indeterminate();

                var result = await FirebaseSdk.StartAsync(token);

                return result switch {
                    FirebaseInitUnsupported => BootResult.NotApplicable("Firebase supports Android and iOS only", postcondition: true),
                    FirebaseInitFailed failed => Failure(failed.Error),
                    FirebaseInitSucceeded => BootResult.Succeeded(Application.isEditor && FirebaseSettings.Current.editorStartup is not EditorStartup.Native ? "Editor simulation" : "Firebase SDK"),
                    _ => throw new InvalidOperationException("Unknown Firebase result")
                };
            } catch (OperationCanceledException) { return BootResult.Canceled("Firebase startup canceled"); }
            catch (Exception error) { return Failure(error); }
        }
        public override async UniTask<BootResult> RecoverAsync(BootAction action, BootContext context, CancellationToken token) {
            if (action is not BootAction.Retry) throw new InvalidOperationException("This step only supports Retry.");
            return await ExecuteAsync(context, token);
        }
        private BootResult Failure(Exception error) {
            return BootResult.Failed(new BootFailure("RiseOn.Firebase", error.GetType().Name, "Initialize", CreateDefaults().FailureTitle, CreateDefaults().FailureMessage,
                new[] { BootAction.Retry }, exception: error));
        }
    }
}
using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using RiseOn.Bootstrap;
using RiseOn.Consent;
using UnityEngine;

namespace RiseOn.Firebase.Crashlytics {
    internal sealed class CrashlyticsBootStep : BootStep {
        internal enum Stage { Initialize }
        public override string Name => "Firebase Crashlytics";
        public override bool CanRetry => true;
        public override BootStepSettings CreateDefaults() {
            var settings = new BootStepSettings { Background = true };
            settings.Stages.Add(new("Initialize", "Preparing crash reports"));
            return settings;
        }
        public override void Declare(BootDeclaration declaration) {
            declaration.Requires(FirebaseSdk.Boot);
            declaration.Requires(ConsentSdk.Boot);
            declaration.Stages<Stage>();
        }
        public override UniTask<BootResult> ExecuteAsync(BootContext context, CancellationToken token) {
            try {
                token.ThrowIfCancellationRequested();
                context?.Begin(Stage.Initialize);
                if (!FirebaseSdk.IsSupported) {
                    FirebaseCrashlyticsSdk.DisableUnsupported();
                    if (!FirebaseCrashlyticsSdk.unsupportedLogged) {
                        FirebaseCrashlyticsSdk.unsupportedLogged = true;
                        Debug.LogError("Crashlytics supports Android and iOS only; crash reporting is unavailable on this platform.");
                    }
                    return UniTask.FromResult(BootResult.NotApplicable("Crashlytics supports Android and iOS only.", true));
                }
                if (!FirebaseSdk.IsReady) throw new InvalidOperationException("Firebase must start successfully before Crashlytics.");
                if (ConsentSdk.State == null) throw new InvalidOperationException("Consent must complete before Crashlytics.");
                FirebaseCrashlyticsSdk.Start(new FirebaseCrashlyticsClient(), CrashlyticsSettings.Current.uncaughtExceptionsFatal);
                if (Application.isEditor || FirebaseSdk.IsSimulated)
                    return UniTask.FromResult(BootResult.Succeeded("Editor preview; no crash reports sent."));
                return UniTask.FromResult(BootResult.Succeeded("Crash collection follows Consent."));
            } catch (OperationCanceledException) { return UniTask.FromResult(BootResult.Canceled("Crashlytics startup canceled.")); }
            catch (Exception error) {
                return UniTask.FromResult(BootResult.Failed(new BootFailure("RiseOn.Firebase.Crashlytics", error.GetType().Name, "Initialize", "Crash reports could not start", error.Message, exception: error)));
            }
        }
    }
}
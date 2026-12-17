using System;
using Cysharp.Threading.Tasks;

namespace RiseOn.Firebase.RemoteConfig {
    internal abstract class FirebaseRemoteConfigSdkResult {
        private protected FirebaseRemoteConfigSdkResult() { }
    }

    internal sealed class FirebaseRemoteConfigSdkSucceeded : FirebaseRemoteConfigSdkResult {
        internal FirebaseRemoteConfigSdkSucceeded() { }
    }

    internal sealed class FirebaseRemoteConfigSdkUnsupported : FirebaseRemoteConfigSdkResult {
        internal FirebaseRemoteConfigSdkUnsupported() { }
    }

    internal sealed class FirebaseRemoteConfigSdkFailed : FirebaseRemoteConfigSdkResult {
        private readonly Func<UniTask<FirebaseRemoteConfigSdkResult>> retry;
        private readonly Func<UniTask>                         proceed;
        private          bool                                  resolved;

        internal Exception Error { get; }
        internal bool CanContinue => proceed != null && !resolved;

        internal bool Throttled { get; }

        internal FirebaseRemoteConfigSdkFailed(Exception error, bool throttled, Func<UniTask<FirebaseRemoteConfigSdkResult>> retry, Func<UniTask> proceed) {
            Error        = error;
            Throttled    = throttled;
            this.retry   = retry;
            this.proceed = proceed;
        }

        internal UniTask<FirebaseRemoteConfigSdkResult> RetryAsync() {
            Resolve();
            return retry();
        }

        internal UniTask ContinueAsync() {
            Resolve();
            return proceed();
        }

        private void Resolve() {
            if (resolved) throw new InvalidOperationException($"{nameof(FirebaseRemoteConfigSdkFailed)}: this failure was already retried or continued");
            resolved = true;
        }
    }
}
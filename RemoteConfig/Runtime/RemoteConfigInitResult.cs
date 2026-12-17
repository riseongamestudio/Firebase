using System;
using Cysharp.Threading.Tasks;

namespace RiseOn.RemoteConfig {
    internal abstract class RemoteConfigInitResult {
        private protected RemoteConfigInitResult() { }
    }

    internal sealed class RemoteConfigInitSucceeded : RemoteConfigInitResult {
        internal RemoteConfigInitSucceeded() { }
    }

    internal sealed class RemoteConfigInitUnsupported : RemoteConfigInitResult {
        internal RemoteConfigInitUnsupported() { }
    }

    internal sealed class RemoteConfigInitFailed : RemoteConfigInitResult {
        private readonly Func<UniTask<RemoteConfigInitResult>> retry;
        private readonly Func<UniTask>                         proceed;
        private          bool                                  resolved;

        internal Exception Error { get; }
        internal bool CanContinue => proceed != null && !resolved;

        internal bool Throttled { get; }

        internal RemoteConfigInitFailed(Exception error, bool throttled, Func<UniTask<RemoteConfigInitResult>> retry, Func<UniTask> proceed) {
            Error        = error;
            Throttled    = throttled;
            this.retry   = retry;
            this.proceed = proceed;
        }

        internal UniTask<RemoteConfigInitResult> RetryAsync() {
            Resolve();
            return retry();
        }

        internal UniTask ContinueAsync() {
            Resolve();
            return proceed();
        }

        private void Resolve() {
            if (resolved) throw new InvalidOperationException($"{nameof(RemoteConfigInitFailed)}: this failure was already retried or continued");
            resolved = true;
        }
    }
}
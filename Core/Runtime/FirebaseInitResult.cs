using System;

namespace RiseOn.Firebase {
    internal abstract class FirebaseInitResult { }
    internal sealed class FirebaseInitSucceeded : FirebaseInitResult { }
    internal sealed class FirebaseInitUnsupported : FirebaseInitResult { }
    internal sealed class FirebaseInitFailed : FirebaseInitResult {
        internal FirebaseInitException Error { get; }
        internal FirebaseInitFailed(FirebaseInitException error) { Error = error; }
    }
    public sealed class FirebaseInitException : Exception {
        internal FirebaseInitException(string message, Exception inner = null) : base(message, inner) { }
    }
}
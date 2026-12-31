using System;
using RiseOn.Consent;

namespace RiseOn.Firebase.Crashlytics {
    internal sealed class CrashlyticsSession {
        private ICrashlyticsClient client;
        internal void Start(ICrashlyticsClient value, bool fatal, ConsentState? consent) {
            if (client != null) return;
            if (value == null) throw new ArgumentNullException(nameof(value));
            // Publish the client only after initialization succeeds, so Bootstrap can retry failures.
            value.SetFatal(fatal);
            if (consent.HasValue) value.SetCollection(Allows(consent.Value));
            client = value;
        }
        internal static bool Allows(ConsentState state) { return !state.ChildDirected && (!state.GdprApplies || state.HasUserConsent); }
        internal void ApplyConsent(ConsentState state) { client?.SetCollection(Allows(state)); }
    }
}
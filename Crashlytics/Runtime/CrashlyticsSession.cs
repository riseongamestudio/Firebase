using System;
using System.Collections.Generic;
using RiseOn.Consent;

namespace RiseOn.Firebase.Crashlytics {
    internal sealed class CrashlyticsSession {
        private readonly Queue<Action<ICrashlyticsClient>> pending = new();
        private ICrashlyticsClient client;
        private bool? allowed;
        private bool draining;

        internal void Start(ICrashlyticsClient value, bool fatal, ConsentState? consent) {
            if (client != null) { Drain(); return; }
            if (value == null) throw new ArgumentNullException(nameof(value));
            // Do not publish a partially initialized client; Boot can retry the failed attempt.
            value.SetCollection(false);
            value.SetFatal(fatal);
            if (consent.HasValue) value.SetCollection(Allows(consent.Value));
            client = value;
            allowed = consent.HasValue ? Allows(consent.Value) : null;
            if (allowed is false) pending.Clear();
            Drain();
        }

        internal static bool Allows(ConsentState state) { return !state.ChildDirected && (!state.GdprApplies || state.HasUserConsent); }

        internal void ApplyConsent(ConsentState state) {
            var next = Allows(state);
            // Close the managed gate before calling native code, even if that call fails.
            allowed = false;
            if (!next) pending.Clear();
            client?.SetCollection(next);
            allowed = next;
            Drain();
        }

        internal void Send(Action<ICrashlyticsClient> call) {
            if (allowed is false) return;
            pending.Enqueue(call);
            Drain();
        }

        internal void Disable() {
            allowed = false;
            pending.Clear();
        }

        private void Drain() {
            if (draining || client == null || allowed is not true) return;
            draining = true;
            try {
                while (allowed is true && pending.Count > 0) {
                    var call = pending.Dequeue();
                    call(client);
                }
            } finally { draining = false; }
        }
    }
}
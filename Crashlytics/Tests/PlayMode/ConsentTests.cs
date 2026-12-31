using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using RiseOn.Consent;
using UnityEngine.TestTools;

namespace RiseOn.Firebase.Crashlytics.Tests.PlayMode {
    internal sealed class ConsentTests {
        [UnityTest]
        public IEnumerator ConsentChangesAcrossFramesUpdateNativeCollection() {
            var session = new CrashlyticsSession(); var fake = new FakeClient();
            session.Start(fake, true, null);
            yield return null;
            session.ApplyConsent(State(true));
            yield return null;
            session.ApplyConsent(State(false));
            yield return null;
            session.ApplyConsent(State(true));
            CollectionAssert.AreEqual(new[] { true, false, true }, fake.Collection);
        }
        [UnityTest]
        public IEnumerator FirstResultWithoutAnEventIsAppliedAfterStartup() {
            var property = typeof(ConsentSdk).GetProperty(nameof(ConsentSdk.State));
            var original = ConsentSdk.State;
            FirebaseCrashlyticsSdk.Reset();
            property.SetValue(null, null);
            var fake = new FakeClient();
            try {
                FirebaseCrashlyticsSdk.Start(fake, true);
                yield return null;
                Assert.That(fake.Collection, Is.Empty);
                property.SetValue(null, State(true));
                yield return null;
                yield return null;
                CollectionAssert.AreEqual(new[] { true }, fake.Collection);
                var changed = (Action<ConsentState>)typeof(ConsentSdk).GetField("StateChanged", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
                changed.Invoke(State(false));
                CollectionAssert.AreEqual(new[] { true, false }, fake.Collection);
            } finally {
                FirebaseCrashlyticsSdk.Reset();
                property.SetValue(null, original);
            }
        }
        private static ConsentState State(bool accepted) {
            return (ConsentState)Activator.CreateInstance(typeof(ConsentState), BindingFlags.Instance | BindingFlags.NonPublic, null,
                new object[] { true, true, accepted, TrackingStatus.Denied, false, false, true }, null);
        }
        private sealed class FakeClient : ICrashlyticsClient {
            internal readonly List<bool> Collection = new();
            public void SetCollection(bool enabled) { Collection.Add(enabled); }
            public void SetFatal(bool fatal) { }
        }
    }
}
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
        public IEnumerator ConsentChangesAcrossFramesGateQueuedCalls() {
            var session = new CrashlyticsSession();
            var fake = new FakeClient();
            session.Send(sdk => sdk.Log("before boot"));
            yield return null;
            session.Start(fake, true, null);
            Assert.That(fake.Lines, Is.Empty);
            session.ApplyConsent(State(true));
            session.Send(sdk => sdk.Log("after grant"));
            yield return null;
            session.ApplyConsent(State(false));
            session.Send(sdk => sdk.Log("after withdrawal"));
            yield return null;
            session.ApplyConsent(State(true));
            CollectionAssert.AreEqual(new[] { "before boot", "after grant" }, fake.Lines);
            CollectionAssert.AreEqual(new[] { false, true, false, true }, fake.Collection);
        }
        private static ConsentState State(bool accepted) {
            return (ConsentState)Activator.CreateInstance(typeof(ConsentState), BindingFlags.Instance | BindingFlags.NonPublic, null,
                new object[] { true, true, accepted, TrackingStatus.Denied, false, false, true }, null);
        }
        private sealed class FakeClient : ICrashlyticsClient {
            internal readonly List<string> Lines = new();
            internal readonly List<bool> Collection = new();
            public void SetCollection(bool enabled) { Collection.Add(enabled); }
            public void SetFatal(bool fatal) { }
            public void Log(string message) { Lines.Add(message); }
            public void ReportException(Exception exception) { }
            public void SetKey(string key, string value) { }
            public void SetUserId(string id) { }
        }
    }
}
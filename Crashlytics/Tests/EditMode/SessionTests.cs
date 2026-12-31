using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using RiseOn.Consent;

namespace RiseOn.Firebase.Crashlytics.Tests.EditMode {
    internal sealed class SessionTests {
        internal static ConsentState Consent(bool gdpr, bool accepted, bool child = false) {
            return (ConsentState)Activator.CreateInstance(typeof(ConsentState), BindingFlags.Instance | BindingFlags.NonPublic, null,
                new object[] { gdpr, true, accepted, TrackingStatus.Denied, false, child, false }, null);
        }
        [TestCase(true, true, false, true)]
        [TestCase(true, false, false, false)]
        [TestCase(false, false, false, true)]
        [TestCase(false, true, true, false)]
        public void ConsentUsesDeviceStoragePermissionRatherThanAdsOrAtt(bool gdpr, bool accepted, bool child, bool enabled) {
            Assert.That(CrashlyticsSession.Allows(Consent(gdpr, accepted, child)), Is.EqualTo(enabled));
        }
        [Test]
        public void EarlyCallsStayOrderedUntilConsentAndStart() {
            var session = new CrashlyticsSession();
            var sdk = new FakeClient();
            session.Send(client => client.Log("first"));
            session.Send(client => client.SetKey("second", "2"));
            session.Send(client => client.SetUserId("third"));
            session.Send(client => client.ReportException(new Exception("fourth")));
            session.Start(sdk, true, null);
            CollectionAssert.AreEqual(new[] { "collection:False", "fatal:True" }, sdk.Calls);
            session.ApplyConsent(Consent(true, true));
            CollectionAssert.AreEqual(new[] { "collection:False", "fatal:True", "collection:True", "log:first", "key:second=2", "user:third", "exception:fourth" }, sdk.Calls);
        }
        [Test]
        public void WithdrawalDiscardsDataAndGrantDoesNotReplayIt() {
            var session = new CrashlyticsSession();
            var sdk = new FakeClient();
            session.Send(client => client.Log("before decision"));
            session.Start(sdk, false, Consent(true, false));
            session.Send(client => client.Log("denied"));
            session.ApplyConsent(Consent(true, true));
            session.Send(client => client.Log("allowed"));
            session.ApplyConsent(Consent(true, false));
            session.Send(client => client.Log("withdrawn"));
            session.ApplyConsent(Consent(true, true));
            Assert.That(sdk.Calls.FindAll(call => call.StartsWith("log:")), Is.EqualTo(new[] { "log:allowed" }));
            Assert.That(sdk.Calls.FindAll(call => call.StartsWith("collection:")), Is.EqualTo(new[] { "collection:False", "collection:False", "collection:True", "collection:False", "collection:True" }));
        }
        [Test]
        public void ReentrantCallsFollowAlreadyQueuedCalls() {
            var session = new CrashlyticsSession();
            var sdk = new FakeClient();
            session.Send(client => {
                client.Log("first");
                session.Send(next => next.Log("third"));
            });
            session.Send(client => client.Log("second"));
            session.Start(sdk, true, Consent(true, true));
            Assert.That(sdk.Calls.FindAll(call => call.StartsWith("log:")), Is.EqualTo(new[] { "log:first", "log:second", "log:third" }));
        }
        [Test]
        public void FailedNativeStartupKeepsTheQueueForAnExplicitBootRetry() {
            var session = new CrashlyticsSession();
            var failing = new FakeClient { FailCollection = true };
            session.Send(client => client.Log("queued"));
            Assert.Throws<InvalidOperationException>(() => session.Start(failing, true, Consent(true, true)));
            var recovered = new FakeClient();
            session.Start(recovered, true, Consent(true, true));
            Assert.That(recovered.Calls, Does.Contain("log:queued"));
            var unused = new FakeClient();
            session.Start(unused, true, Consent(true, true));
            Assert.That(unused.Calls, Is.Empty);
        }
        [Test]
        public void FailedWithdrawalClosesManagedGateBeforeNativeFailure() {
            var session = new CrashlyticsSession();
            var sdk = new FakeClient();
            session.Start(sdk, true, Consent(true, true));
            sdk.FailCollection = true;
            Assert.Throws<InvalidOperationException>(() => session.ApplyConsent(Consent(true, false)));
            session.Send(client => client.Log("must not send"));
            Assert.That(sdk.Calls, Does.Not.Contain("log:must not send"));
        }
        internal sealed class FakeClient : ICrashlyticsClient {
            internal readonly List<string> Calls = new();
            internal bool FailCollection;
            public void SetCollection(bool enabled) { if (FailCollection) throw new InvalidOperationException("SDK fixture failure"); Calls.Add("collection:" + enabled); }
            public void SetFatal(bool fatal) { Calls.Add("fatal:" + fatal); }
            public void Log(string message) { Calls.Add("log:" + message); }
            public void ReportException(Exception exception) { Calls.Add("exception:" + exception.Message); }
            public void SetKey(string key, string value) { Calls.Add("key:" + key + "=" + value); }
            public void SetUserId(string id) { Calls.Add("user:" + id); }
        }
    }
}
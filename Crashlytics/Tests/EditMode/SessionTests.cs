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
        [TestCase(false, true, false, true)]
        [TestCase(false, false, true, false)]
        [TestCase(false, true, true, false)]
        [TestCase(true, false, true, false)]
        [TestCase(true, true, true, false)]
        public void ConsentUsesDeviceStoragePermissionRatherThanAdsOrAtt(bool gdpr, bool accepted, bool child, bool enabled) {
            Assert.That(CrashlyticsSession.Allows(Consent(gdpr, accepted, child)), Is.EqualTo(enabled));
        }
        [TestCase(true)]
        [TestCase(false)]
        public void StartupAppliesFatalAndAvailableConsent(bool fatal) {
            var session = new CrashlyticsSession(); var sdk = new FakeClient();
            session.Start(sdk, fatal, Consent(true, true));
            CollectionAssert.AreEqual(new[] { "fatal:" + fatal, "collection:True" }, sdk.Calls);
        }
        [Test]
        public void StartupWithoutConsentPreservesRememberedNativeCollection() {
            var sdk = new FakeClient();
            new CrashlyticsSession().Start(sdk, true, null);
            CollectionAssert.AreEqual(new[] { "fatal:True" }, sdk.Calls);
        }
        [Test]
        public void EveryConsentChangeUpdatesCollection() {
            var session = new CrashlyticsSession(); var sdk = new FakeClient();
            session.Start(sdk, true, null);
            session.ApplyConsent(Consent(true, true));
            session.ApplyConsent(Consent(true, false));
            session.ApplyConsent(Consent(true, true));
            CollectionAssert.AreEqual(new[] { "fatal:True", "collection:True", "collection:False", "collection:True" }, sdk.Calls);
        }
        [Test]
        public void FailedNativeStartupCanBeRetriedWithoutPublishingPartialClient() {
            var session = new CrashlyticsSession();
            Assert.Throws<InvalidOperationException>(() => session.Start(new FakeClient { FailCollection = true }, true, Consent(true, true)));
            var recovered = new FakeClient(); session.Start(recovered, true, Consent(true, true));
            CollectionAssert.AreEqual(new[] { "fatal:True", "collection:True" }, recovered.Calls);
            var unused = new FakeClient(); session.Start(unused, true, Consent(true, true));
            Assert.That(unused.Calls, Is.Empty);
        }
        [Test]
        public void NativeConsentFailureIsNotReportedAsSuccessfulWithdrawal() {
            var session = new CrashlyticsSession(); var sdk = new FakeClient();
            session.Start(sdk, true, Consent(true, true)); sdk.FailCollection = true;
            Assert.Throws<InvalidOperationException>(() => session.ApplyConsent(Consent(true, false)));
        }
        internal sealed class FakeClient : ICrashlyticsClient {
            internal readonly List<string> Calls = new();
            internal bool FailCollection;
            public void SetCollection(bool enabled) { if (FailCollection) throw new InvalidOperationException("SDK fixture failure"); Calls.Add("collection:" + enabled); }
            public void SetFatal(bool fatal) { Calls.Add("fatal:" + fatal); }
        }
    }
}
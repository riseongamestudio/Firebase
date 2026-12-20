using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RiseOn.Core.Editor;
using RiseOn.Firebase.Editor;

namespace RiseOn.Firebase.Tests {
    public sealed class FirebaseSetupActionTests {
        sealed class Backend : IFirebaseSetupBackend {
            internal string revision = "before", state = "state";
            internal int writes;
            internal Exception failure;
            internal List<FileChange> changes = new() { new FileChange("Assets/RiseOn/Firebase/Resources/RiseOnFirebaseSettings.asset", "old", "new", "create") };
            public string Revision => revision;
            public string State => state;
            public List<FileChange> Preview(string id) => changes.Select(x => new FileChange(x.path, x.beforeHash, x.afterHash, x.operation)).ToList();
            public void Apply(string id) {
                writes++;
                if (failure != null)
                    throw failure;
            }
            public List<FileChange> Readback(List<FileChange> x) => x;
        }
        [TestCase(FirebaseSetupAction.Create)]
        [TestCase(FirebaseSetupAction.Validate)]
        public void DiscoveryRegistersTypedHeadlessActions(string id) {
            Assert.That(ProviderRegistry.TryGetAction(id, out var action), Is.True);
            Assert.That(action, Is.InstanceOf<ITypedCoreAction>());
            Assert.That(action.Descriptor.headless, Is.True);
        }
        [Test]
        public void ValidateIsReadOnlyAndCreateAppliesOnce() {
            var b = new Backend();
            var v = new FirebaseSetupAction(FirebaseSetupAction.Validate, b);
            var r = v.Apply(v.Preview("{}"), b.revision);
            Assert.That(r.status, Is.EqualTo("validated"));
            Assert.That(b.writes, Is.Zero);
            var c = new FirebaseSetupAction(FirebaseSetupAction.Create, b);
            r = c.Apply(c.Preview("{}"), b.revision);
            Assert.That(r.status, Is.EqualTo("applied"));
            Assert.That(b.writes, Is.EqualTo(1));
        }
        [Test]
        public void StalePlanCannotWrite() {
            var b = new Backend();
            var a = new FirebaseSetupAction(FirebaseSetupAction.Create, b);
            var p = a.Preview("{}");
            b.state = "changed";
            Assert.That(a.Apply(p, p.revision).status, Is.EqualTo("stalePlan"));
            Assert.That(b.writes, Is.Zero);
        }
        [Test]
        public void NoOpAndSanitizedFailure() {
            var b = new Backend { changes = new List<FileChange>() };
            var a = new FirebaseSetupAction(FirebaseSetupAction.Create, b);
            var p = a.Preview("{}");
            Assert.That(a.Apply(p, p.revision).status, Is.EqualTo("noOp"));
            b.changes.Add(new FileChange("x", "", "x", "create"));
            b.failure = new InvalidOperationException("PRIVATE");
            var r = a.Apply(a.Preview("{}"), b.revision);
            Assert.That(r.status, Is.EqualTo("needsInput"));
            StringAssert.DoesNotContain("PRIVATE", r.message);
        }
    }
}
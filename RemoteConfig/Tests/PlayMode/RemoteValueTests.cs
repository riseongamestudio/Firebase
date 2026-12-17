using System;
using System.Collections;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace RiseOn.RemoteConfig.Tests {
    public sealed class RemoteValueTests {
        [UnityTest]
        public IEnumerator TypedValueKeepsDefaultAndEmitsOnlyChanges() {
            var value = (RemoteValue<int>)RemoteValue.Create(new RemoteParameter { id = 9, key = "coins", type = RemoteValueType.Int, defaultValue = "20", live = true });
            var changes = 0;
            value.Changed += _ => ++changes;
            Assert.That(value.Value, Is.EqualTo(20));
            value.Set("30");
            yield return null;
            value.Set("30");
            Assert.That(value.Value, Is.EqualTo(30));
            Assert.That(changes, Is.EqualTo(1));
            value.Set(null);
            Assert.That(value.Value, Is.EqualTo(20));
            Assert.That(changes, Is.EqualTo(2));
        }

        [Test]
        public void FailedFetchHandsRetryToOneOwner() {
            var count = 0;
            var failure = new RemoteConfigInitFailed(new Exception("offline"), false,
                () => { ++count; return UniTask.FromResult<RemoteConfigInitResult>(new RemoteConfigInitSucceeded()); },
                () => UniTask.CompletedTask);
            Assert.That(failure.RetryAsync().GetAwaiter().GetResult(), Is.TypeOf<RemoteConfigInitSucceeded>());
            Assert.That(count, Is.EqualTo(1));
            Assert.Throws<InvalidOperationException>(() => failure.RetryAsync());
        }

        [Test]
        public void FailedFetchCanContinueOnlyOnce() {
            var count = 0;
            var failure = new RemoteConfigInitFailed(new Exception("offline"), true,
                () => UniTask.FromResult<RemoteConfigInitResult>(new RemoteConfigInitSucceeded()),
                () => { ++count; return UniTask.CompletedTask; });
            failure.ContinueAsync().GetAwaiter().GetResult();
            Assert.That(count, Is.EqualTo(1));
            Assert.That(failure.Throttled, Is.True);
            Assert.Throws<InvalidOperationException>(() => failure.ContinueAsync());
        }
    }
}
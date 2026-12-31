using System.Collections.Generic;
using NUnit.Framework;
using RiseOn.Ads;
using RiseOn.Firebase.Crashlytics.Ads;

namespace RiseOn.Firebase.Crashlytics.Tests.Ads {
    internal sealed class AdKeysTests {
        [Test]
        public void BeforeReadyKeepsLatestLoadedAdPerFormat() {
            var written = new Dictionary<string, string>();
            var keys = new AdCrashContext.AdKeys((key, value) => written[key] = value);
            keys.Load(new LoadedAd(AdFormat.Interstitial, "MAX", "old", "old-id"));
            keys.Load(new LoadedAd(AdFormat.Interstitial, "AdMob", "new", "new-id"));
            keys.Load(new LoadedAd(AdFormat.NativeAppOpen, "LevelPlay", "native", "native-id"));
            Assert.That(written, Is.Empty);
            keys.SetReady();
            Assert.That(written["interstitial_ad_network"], Is.EqualTo("new"));
            Assert.That(written["interstitial_ad_response_id"], Is.EqualTo("new-id"));
            Assert.That(written["native_app_open_ad_response_id"], Is.EqualTo("native-id"));
            Assert.That(written.Count, Is.EqualTo(4));
        }
        [Test]
        public void AfterReadyEmptyIdentifierClearsPreviousIdentifierAndKeepsNetwork() {
            var written = new Dictionary<string, string>();
            var keys = new AdCrashContext.AdKeys((key, value) => written[key] = value);
            keys.SetReady();
            keys.Load(new LoadedAd(AdFormat.Banner, "AdMob", "first", "first-id"));
            keys.Load(new LoadedAd(AdFormat.Banner, "MAX", "second", ""));
            Assert.That(written["banner_ad_network"], Is.EqualTo("second"));
            Assert.That(written["banner_ad_response_id"], Is.Empty);
        }
    }
}
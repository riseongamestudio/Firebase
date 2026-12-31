using RiseOn.Ads;
using UnityEngine;
using System.Collections.Generic;

namespace RiseOn.Firebase.Crashlytics.Ads {
    internal static class AdCrashContext {
        private static bool bannerVisible;
        private static bool mRecVisible;
        private static bool fullScreen;
        private static AdImpression? banner;
        private static AdImpression? mRec;
        private static AdFormat activeFormat;
        private static readonly Dictionary<AdFormat, AdImpression> paid = new();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() {
            bannerVisible = false;
            mRecVisible = false;
            fullScreen = false;
            banner = null;
            mRec = null;
            paid.Clear();
            AdsSdk.Paid -= OnPaid;
            AdsSdk.Paid += OnPaid;
            AdsSdk.Displayed -= OnDisplayed;
            AdsSdk.Displayed += OnDisplayed;
            AdsSdk.BannerInsetChanged -= OnBanner;
            AdsSdk.BannerInsetChanged += OnBanner;
            AdsSdk.MRecInsetChanged -= OnMRec;
            AdsSdk.MRecInsetChanged += OnMRec;
            AdsSdk.Loaded -= OnLoaded;
            AdsSdk.Loaded += OnLoaded;
            var host = new GameObject("Crashlytics ad context");
            Object.DontDestroyOnLoad(host);
            host.AddComponent<AdCrashContextHost>();
        }
        private static void OnDisplayed(AdFullScreenFormat format, string placement) {
            fullScreen = true;
            activeFormat = format.ToFormat();
            FirebaseCrashlyticsSdk.SetKey("ad_format", format.ToString());
            FirebaseCrashlyticsSdk.SetKey("ad_placement", placement);
            FirebaseCrashlyticsSdk.SetKey("ad_network", "");
            FirebaseCrashlyticsSdk.SetKey("ad_sdk", "");
            if (paid.TryGetValue(activeFormat, out var impression)) Apply(impression);
        }
        private static void OnPaid(AdImpression impression) {
            if (impression.Format is AdFormat.Banner) banner = impression;
            if (impression.Format is AdFormat.MRec or AdFormat.NativeMRec) mRec = impression;
            if (impression.Format.IsFullScreen()) {
                paid[impression.Format] = impression;
                if (fullScreen && AdsSdk.IsShowingFullScreen && impression.Format == activeFormat) Apply(impression);
                return;
            }
            RefreshSlots();
        }
        private static void Apply(AdImpression impression) {
            FirebaseCrashlyticsSdk.SetKey("ad_format", impression.Format.ToString());
            FirebaseCrashlyticsSdk.SetKey("ad_network", impression.Network);
            FirebaseCrashlyticsSdk.SetKey("ad_placement", impression.Placement);
            FirebaseCrashlyticsSdk.SetKey("ad_sdk", impression.Mediation);
        }
        private static void OnBanner(AdBannerInset value) { bannerVisible = value.HeightPx > 0; RefreshSlots(); }
        private static void OnMRec(AdMRecInset value) { mRecVisible = value.HeightPx > 0; RefreshSlots(); }
        private static void OnLoaded(AdFormat format, string mediation) { paid.Remove(format); }
        private static void RefreshSlots() {
            if (fullScreen) return;
            if (mRecVisible && mRec.HasValue) { Apply(mRec.Value); return; }
            if (bannerVisible && banner.HasValue) { Apply(banner.Value); return; }
            FirebaseCrashlyticsSdk.SetKey("ad_format", "");
            FirebaseCrashlyticsSdk.SetKey("ad_network", "");
            FirebaseCrashlyticsSdk.SetKey("ad_placement", "");
            FirebaseCrashlyticsSdk.SetKey("ad_sdk", "");
        }
        internal static void UpdateVisibility() {
            if (!fullScreen || AdsSdk.IsShowingFullScreen) return;
            fullScreen = false;
            paid.Remove(activeFormat);
            RefreshSlots();
        }
    }
    internal sealed class AdCrashContextHost : MonoBehaviour {
        private void LateUpdate() { AdCrashContext.UpdateVisibility(); }
    }
}
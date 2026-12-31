using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using RiseOn.Ads;
using RiseOn.Bootstrap;
using UnityEngine;

namespace RiseOn.Firebase.Crashlytics.Ads {
    internal static class AdCrashContext {
        private static AdKeys keys;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() {
            AdsSdk.Loaded -= OnLoaded;
            FirebaseCrashlyticsSdk.Started -= OnReady;
            keys = new AdKeys(Write);
            if (Application.isEditor || Application.platform is not RuntimePlatform.Android and not RuntimePlatform.IPhonePlayer) return;
            AdsSdk.Loaded += OnLoaded;
            FirebaseCrashlyticsSdk.Started += OnReady;
            if (FirebaseCrashlyticsSdk.Boot.Result?.Outcome is BootOutcome.Succeeded) OnReady();
        }
        private static void OnReady() { keys.SetReady(); }
        private static void OnLoaded(LoadedAd ad) { keys.Load(ad); }
        private static void Write(string key, string value) {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            global::Firebase.Crashlytics.Crashlytics.SetCustomKey(key, value);
#endif
        }
        internal sealed class AdKeys {
            private readonly Dictionary<AdFormat, LoadedAd> latest = new();
            private readonly Action<string, string> write;
            private bool ready;
            internal AdKeys(Action<string, string> write) { this.write = write; }
            internal void Load(LoadedAd ad) {
                latest[ad.Format] = ad;
                if (ready) Apply(ad);
            }
            internal void SetReady() {
                ready = true;
                foreach (var ad in latest.Values) Apply(ad);
                latest.Clear();
            }
            private void Apply(LoadedAd ad) {
                var format = Regex.Replace(Regex.Replace(ad.Format.ToString(), "([A-Z]+)([A-Z][a-z])", "$1_$2"), "([a-z0-9])([A-Z])", "$1_$2").ToLowerInvariant();
                write(format + "_ad_network", ad.Network ?? "");
                write(format + "_ad_response_id", ad.AdId ?? "");
            }
        }
    }
}
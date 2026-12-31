using RiseOn.Ads;
using UnityEngine;

namespace RiseOn.Firebase.Crashlytics.Ads {
    internal static class AdCrashContext {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() {
            AdsSdk.Displayed -= OnDisplayed;
            AdsSdk.Displayed += OnDisplayed;
            AdsSdk.Paid -= OnPaid;
            AdsSdk.Paid += OnPaid;
        }
        private static void OnDisplayed(AdFullScreenFormat format, string placement) {
            // Displayed exposes format/placement only; Paid supplies the actual mediation and network.
            Record("Displayed", format.ToString(), "unknown", "unknown", placement);
        }
        private static void OnPaid(AdImpression impression) {
            Record("Paid", impression.Format.ToString(), impression.Mediation, impression.Network, impression.Placement);
        }
        private static void Record(string name, string format, string mediation, string network, string placement) {
            FirebaseCrashlyticsSdk.Log($"Ad {name}: format={format}, mediation={mediation}, network={network}, placement={placement}");
            FirebaseCrashlyticsSdk.SetKey("last_ad_format", format);
            FirebaseCrashlyticsSdk.SetKey("last_ad_network", network);
            FirebaseCrashlyticsSdk.SetKey("last_ad_placement", placement);
            FirebaseCrashlyticsSdk.SetKey("last_ad_mediation", mediation);
        }
    }
}
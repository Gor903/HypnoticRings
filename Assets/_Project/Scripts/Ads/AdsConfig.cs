using UnityEngine;

namespace HR.Ads
{
    [CreateAssetMenu(menuName = "Hypnotic Rings/Ads Config", fileName = "AdsConfig")]
    public sealed class AdsConfig : ScriptableObject
    {
        public bool useTestUnits = true;

        public string rewardedUnitId = string.Empty;

        public string mrecUnitId = string.Empty;

        public string[] testDeviceIds = new string[0];

        public bool rewardedContinue = true;

        public bool mrecAtRest = true;

        public string privacyPolicyUrl = "https://gor903.github.io/HypnoticRings/privacy/";

        public string Rewarded => useTestUnits ? AdIds.Current.TestRewarded : rewardedUnitId;

        public string Mrec => useTestUnits ? AdIds.Current.TestMrec : mrecUnitId;

        public bool Ready =>
            useTestUnits
            || (!string.IsNullOrEmpty(rewardedUnitId)
                && (!mrecAtRest || !string.IsNullOrEmpty(mrecUnitId)));
    }
}

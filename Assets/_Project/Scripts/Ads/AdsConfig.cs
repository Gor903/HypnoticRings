using UnityEngine;

namespace HR.Ads
{
    [CreateAssetMenu(menuName = "Hypnotic Rings/Ads Config", fileName = "AdsConfig")]
    public sealed class AdsConfig : ScriptableObject
    {
        public const string TestRewardedUnit = "ca-app-pub-3940256099942544/5224354917";

        public const string TestMrecUnit = "ca-app-pub-3940256099942544/6300978111";

        public bool useTestUnits = true;

        public string rewardedUnitId = string.Empty;

        public string mrecUnitId = string.Empty;

        public string[] testDeviceIds = new string[0];

        public bool rewardedContinue = true;

        public bool mrecAtRest = true;

        public string Rewarded => useTestUnits ? TestRewardedUnit : rewardedUnitId;

        public string Mrec => useTestUnits ? TestMrecUnit : mrecUnitId;

        public bool Ready =>
            useTestUnits
            || (!string.IsNullOrEmpty(rewardedUnitId)
                && (!mrecAtRest || !string.IsNullOrEmpty(mrecUnitId)));
    }
}

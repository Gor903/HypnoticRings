using UnityEngine;

namespace HR.Ads
{
    [CreateAssetMenu(menuName = "Hypnotic Rings/Ads Config", fileName = "AdsConfig")]
    public sealed class AdsConfig : ScriptableObject
    {
        public const string TestRewardedUnit = "ca-app-pub-3940256099942544/5224354917";

        public bool useTestUnits = true;

        public string rewardedUnitId = string.Empty;

        public bool rewardedContinue = true;

        public string Rewarded => useTestUnits ? TestRewardedUnit : rewardedUnitId;

        public bool Ready => useTestUnits || !string.IsNullOrEmpty(rewardedUnitId);
    }
}

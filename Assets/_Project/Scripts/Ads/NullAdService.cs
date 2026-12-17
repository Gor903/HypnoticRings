using System;
using HR.Core;

namespace HR.Ads
{
    public sealed class NullAdService : IAdService
    {
        public bool RewardedReady => false;

        public bool PrivacyOptionsRequired => false;

        public event Action RewardedEarned;

        public event Action RewardedClosed;

        public void Initialise(Action done) => done?.Invoke();

        public bool TryShowRewarded() => false;

        public void OpenPrivacyOptions() { }

        public void Tick(double dt) { }

        public void Quiet()
        {
            RewardedEarned = null;
            RewardedClosed = null;
        }
    }
}

using System;
using HR.Core;

namespace HR.Ads
{
    public sealed class NullAdService : IAdService
    {
        public bool RewardedReady => false;

        public bool PrivacyOptionsRequired => false;

        public bool Quiet { get; set; }

        public double MrecHeightPx => 0.0;

        public event Action RewardedEarned;

        public event Action RewardedClosed;

        public void Initialise(Action done) => done?.Invoke();

        public bool TryShowRewarded() => false;

        public void ShowMrec(double centreXPx, double centreYPxFromTop) { }

        public void HideMrec() { }

        public void OpenPrivacyOptions() { }

        public void Tick(double dt) { }
    }
}

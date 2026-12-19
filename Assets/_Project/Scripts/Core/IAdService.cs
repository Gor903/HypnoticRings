using System;

namespace HR.Core
{
    public interface IAdService
    {
        bool RewardedReady { get; }

        bool PrivacyOptionsRequired { get; }

        bool Quiet { get; set; }

        double MrecHeightPx { get; }

        event Action RewardedEarned;

        event Action RewardedClosed;

        void Initialise(Action done);

        bool TryShowRewarded();

        void ShowMrec(double centreXPx, double centreYPxFromTop);

        void HideMrec();

        void OpenPrivacyOptions();

        void Tick(double dt);
    }
}

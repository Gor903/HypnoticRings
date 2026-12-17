using System;

namespace HR.Core
{
    public interface IAdService
    {
        bool RewardedReady { get; }

        bool PrivacyOptionsRequired { get; }

        event Action RewardedEarned;

        event Action RewardedClosed;

        void Initialise(Action done);

        bool TryShowRewarded();

        void OpenPrivacyOptions();

        void Tick(double dt);
    }
}

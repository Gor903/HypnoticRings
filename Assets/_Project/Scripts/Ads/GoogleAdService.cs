using System;
using GoogleMobileAds.Api;
using GoogleMobileAds.Common;
using GoogleMobileAds.Ump.Api;
using HR.Core;
using UnityEngine;

namespace HR.Ads
{
    public sealed class GoogleAdService : IAdService
    {
        public const double RetrySeconds = 8.0;

        public const int RetryLimit = 4;

        readonly AdsConfig _config;

        RewardedAd _rewarded;

        bool _started;
        bool _loading;
        double _retryClock;
        int _rewardedTries;

        public GoogleAdService(AdsConfig config) =>
            _config = config != null ? config : throw new ArgumentNullException(nameof(config));

        public bool RewardedReady => _rewarded != null && _rewarded.CanShowAd();

        public bool PrivacyOptionsRequired =>
            ConsentInformation.PrivacyOptionsRequirementStatus
            == PrivacyOptionsRequirementStatus.Required;

        public event Action RewardedEarned;

        public event Action RewardedClosed;

        public void Initialise(Action done)
        {
            MobileAdsEventExecutor.Initialize();

            var request = new ConsentRequestParameters();

            ConsentInformation.Update(request, error => OnMainThread(() =>
            {
                if (error != null) Debug.LogWarning($"[HR] consent update: {error}");

                ConsentForm.LoadAndShowConsentFormIfRequired(formError => OnMainThread(() =>
                {
                    if (formError != null) Debug.LogWarning($"[HR] consent form: {formError}");
                    Start(done);
                }));
            }));
        }

        static void OnMainThread(Action action)
        {
            if (action == null) return;

            if (MobileAdsEventExecutor.IsOnMainThread() || !MobileAdsEventExecutor.IsActive())
            {
                action();
                return;
            }

            MobileAdsEventExecutor.ExecuteInUpdate(action);
        }

        void Start(Action done)
        {
            if (!ConsentInformation.CanRequestAds()) { done?.Invoke(); return; }

            MobileAds.Initialize(_ => OnMainThread(() =>
            {
                _started = true;
                LoadRewarded();
                done?.Invoke();
            }));
        }

        public void Tick(double dt)
        {
            if (!_started || dt <= 0.0) return;

            _retryClock += dt;
            if (_retryClock < RetrySeconds) return;
            _retryClock = 0.0;

            if (!_loading && !RewardedReady && _rewardedTries < RetryLimit) LoadRewarded();
        }

        void LoadRewarded()
        {
            if (!_started || !_config.rewardedContinue || _loading) return;

            _rewardedTries++;
            _loading = true;
            if (_rewarded != null) { _rewarded.Destroy(); _rewarded = null; }

            RewardedAd.Load(_config.Rewarded, new AdRequest(), (ad, error) => OnMainThread(() =>
            {
                _loading = false;

                if (error != null || ad == null)
                {
                    Debug.LogWarning($"[HR] rewarded failed: {error}");
                    return;
                }

                _rewardedTries = 0;
                _rewarded = ad;
                Listen(ad);
            }));
        }

        void Listen(RewardedAd ad)
        {
            ad.OnAdFullScreenContentClosed += () => OnMainThread(() => Finish(ad));

            ad.OnAdFullScreenContentFailed += error => OnMainThread(() =>
            {
                Debug.LogWarning($"[HR] rewarded could not open: {error}");
                Finish(ad);
            });
        }

        void Finish(RewardedAd ad)
        {
            if (_rewarded == ad) _rewarded = null;
            ad.Destroy();
            RewardedClosed?.Invoke();
            LoadRewarded();
        }

        public bool TryShowRewarded()
        {
            if (!RewardedReady) return false;

            _rewarded.Show(_ => OnMainThread(() => RewardedEarned?.Invoke()));
            return true;
        }

        public void OpenPrivacyOptions()
        {
            ConsentForm.ShowPrivacyOptionsForm(error => OnMainThread(() =>
            {
                if (error != null) Debug.LogWarning($"[HR] privacy form: {error}");
            }));
        }
    }
}

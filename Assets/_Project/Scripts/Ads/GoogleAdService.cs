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

        public const int MrecWidthDp = 300;

        public const int MrecHeightDp = 250;

        readonly AdsConfig _config;

        RewardedAd _rewarded;
        BannerView _mrec;

        bool _started;
        bool _rewardedLoading;
        bool _mrecWanted;
        bool _mrecLoaded;
        double _mrecRetryClock;
        int _mrecXDp;
        int _mrecYDp;
        double _retryClock;
        int _rewardedTries;

        public GoogleAdService(AdsConfig config) =>
            _config = config != null ? config : throw new ArgumentNullException(nameof(config));

        public bool RewardedReady => _rewarded != null && _rewarded.CanShowAd();

        public bool PrivacyOptionsRequired =>
            ConsentInformation.PrivacyOptionsRequirementStatus
            == PrivacyOptionsRequirementStatus.Required;

        public bool Quiet { get; set; }

        public double MrecHeightPx =>
            _started && _config.mrecAtRest ? MrecHeightDp * DeviceScale : 0.0;

        public event Action RewardedEarned;

        public event Action RewardedClosed;

        static float DeviceScale
        {
            get
            {
                float scale = MobileAds.Utils.GetDeviceScale();
                return scale > 0f ? scale : 1f;
            }
        }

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

            TrackingPrompt.Ask(() => OnMainThread(() => StartSdk(done)));
        }

        void StartSdk(Action done)
        {
            if (_config.testDeviceIds != null && _config.testDeviceIds.Length > 0)
                MobileAds.SetRequestConfiguration(new RequestConfiguration
                {
                    TestDeviceIds = new System.Collections.Generic.List<string>(_config.testDeviceIds)
                });

            MobileAds.Initialize(_ => OnMainThread(() =>
            {
                _started = true;
                if (!Quiet) { LoadRewarded(); LoadMrec(); }
                done?.Invoke();
            }));
        }

        public void Tick(double dt)
        {
            if (!_started || Quiet || dt <= 0.0) return;

            if (_mrecRetryClock > 0.0) _mrecRetryClock -= dt;
            else if (_mrec == null) LoadMrec();

            if (_retryClock > 0.0)
            {
                _retryClock -= dt;
                return;
            }

            if (!_rewardedLoading && !RewardedReady && _rewardedTries < RetryLimit) LoadRewarded();
        }

        void LoadRewarded()
        {
            if (!_started || !_config.rewardedContinue || _rewardedLoading) return;

            _rewardedTries++;
            _rewardedLoading = true;
            if (_rewarded != null) { _rewarded.Destroy(); _rewarded = null; }

            RewardedAd.Load(_config.Rewarded, new AdRequest(), (ad, error) => OnMainThread(() =>
            {
                _rewardedLoading = false;

                if (error != null || ad == null)
                {
                    Debug.LogWarning($"[HR] rewarded failed: {error}");
                    _retryClock = RetrySeconds;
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
        }

        public bool TryShowRewarded()
        {
            if (!RewardedReady) return false;

            _rewarded.Show(_ => OnMainThread(() => RewardedEarned?.Invoke()));
            return true;
        }

        public void ShowMrec(double centreXPx, double centreYPxFromTop)
        {
            if (!_started || !_config.mrecAtRest) return;

            float scale = DeviceScale;
            _mrecXDp = (int)Math.Round(centreXPx / scale - MrecWidthDp / 2.0);
            _mrecYDp = (int)Math.Round(centreYPxFromTop / scale - MrecHeightDp / 2.0);
            _mrecWanted = true;

            if (_mrec == null) { LoadMrec(); return; }
            if (!_mrecLoaded) return;

            _mrec.SetPosition(_mrecXDp, _mrecYDp);
            _mrec.Show();
        }

        void LoadMrec()
        {
            if (!_started || !_config.mrecAtRest || _mrec != null) return;

            _mrecLoaded = false;
            var view = new BannerView(_config.Mrec, new AdSize(MrecWidthDp, MrecHeightDp),
                                      _mrecXDp, _mrecYDp);
            _mrec = view;

            view.OnBannerAdLoaded += () => OnMainThread(() =>
            {
                if (_mrec != view) return;
                _mrecLoaded = true;
                view.SetPosition(_mrecXDp, _mrecYDp);
                if (_mrecWanted) view.Show();
                else view.Hide();
            });

            view.OnBannerAdLoadFailed += error => OnMainThread(() =>
            {
                Debug.LogWarning($"[HR] mrec failed: {error}");
                if (_mrec != view) return;
                _mrec = null;
                _mrecRetryClock = RetrySeconds;
                view.Destroy();
            });

            view.Hide();
            view.LoadAd(new AdRequest());
        }

        public void HideMrec()
        {
            _mrecWanted = false;
            if (_mrec != null) _mrec.Hide();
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

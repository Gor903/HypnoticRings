using System;
using System.Collections;
using System.IO;
using HR.App;
using HR.Core;
using HR.Gameplay;
using HR.Save;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HR.Tests.PlayMode
{
    public sealed class RewardContinueTests
    {
        GameConfig _config;
        GameObject _root;
        GameBootstrap _boot;
        Camera _camera;
        string _directory;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<GameConfig>();
            _directory = Path.Combine(Path.GetTempPath(), "hr-reward-" + Path.GetRandomFileName());
            Directory.CreateDirectory(_directory);

            var cameraGo = new GameObject("Main Camera", typeof(Camera));
            cameraGo.tag = "MainCamera";
            _camera = cameraGo.GetComponent<Camera>();
            _camera.orthographic = true;
            _camera.orthographicSize = _config.orthoSize;

            _root = new GameObject("Boot");
            cameraGo.transform.SetParent(_root.transform, false);
            _root.SetActive(false);
            _boot = _root.AddComponent<GameBootstrap>();
            _boot.Configure(_config, 20261027,
                new SaveService(Path.Combine(_directory, SaveService.FileName)), view: _camera);
            _root.SetActive(true);
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null) UnityEngine.Object.DestroyImmediate(_root);
            if (_config != null) UnityEngine.Object.DestroyImmediate(_config);
            Time.timeScale = 1f;
            AudioListener.pause = false;
            try { if (Directory.Exists(_directory)) Directory.Delete(_directory, true); } catch { }
        }

        IEnumerator DieWith(int score)
        {
            _boot.Game.StartRun(20261027);
            _boot.Game.StartPlaying();
            _boot.Game.ScoreKeeper.AddRings(score);
            yield return null;

            _boot.Game.States.Fire(GameTrigger.Crushed);
            yield return null;
        }

        [UnityTest]
        public IEnumerator A_continue_keeps_the_score_the_run_died_with()
        {
            yield return DieWith(47);
            Assert.AreEqual(47, _boot.Game.Score);

            var snapshot = _boot.Game.Snapshot(0);
            Assert.IsTrue(_boot.Game.Continue(snapshot), "the continue was refused");
            yield return null;

            Assert.AreEqual(47, _boot.Game.Score, "the score was reset instead of carried over");
            Assert.AreEqual(GameState.Countdown, _boot.Game.State,
                "a continue comes back through the countdown");
        }

        [UnityTest]
        public IEnumerator A_continue_keeps_the_tempo_the_run_died_with()
        {
            yield return DieWith(60);

            var before = _boot.Game.CurrentDifficulty;
            Assert.IsTrue(_boot.Game.Continue(_boot.Game.Snapshot(0)));
            yield return null;

            var after = _boot.Game.CurrentDifficulty;
            Assert.AreEqual(before.Step, after.Step, 1e-9, "the rings got easier after a continue");
            Assert.AreEqual(before.MaxCompressionSpeed, after.MaxCompressionSpeed, 1e-9,
                "the tunnel slowed down after a continue");
        }

        [UnityTest]
        public IEnumerator A_continue_keeps_the_mode_so_hardcore_stays_hardcore()
        {
            _boot.Game.Mode = GameMode.Hardcore;
            yield return DieWith(12);

            Assert.IsTrue(_boot.Game.Continue(_boot.Game.Snapshot(0)));
            yield return null;

            Assert.AreEqual(GameMode.Hardcore, _boot.Game.Mode,
                "a hardcore continue dropped back to the normal game");
        }

        [UnityTest]
        public IEnumerator A_continue_puts_the_collapsed_tunnel_back_under_the_ball()
        {
            var tunnel = _boot.Tunnel.transform;
            Vector3 home = tunnel.position;

            yield return DieWith(12);
            yield return new WaitForSeconds(_config.crushSeconds + 0.1f);

            Assert.Less(tunnel.localScale.x, 0.99f,
                "the death collapse never shrank the tunnel, so this test proves nothing");

            Assert.IsTrue(_boot.ContinueRun(_boot.Game.Snapshot(0)), "the continue was refused");
            yield return null;

            Assert.AreEqual(1f, tunnel.localScale.x, 1e-4f,
                "the rings stayed shrunk; a ball measured in world units never clears them again");
            Assert.AreEqual(home.x, tunnel.position.x, 1e-4f);
            Assert.AreEqual(home.y, tunnel.position.y, 1e-4f,
                "the tunnel stayed pulled toward where the last run died");
        }

        [UnityTest]
        public IEnumerator A_continue_leaves_the_rings_as_wide_as_the_game_believes_they_are()
        {
            yield return DieWith(12);
            yield return new WaitForSeconds(_config.crushSeconds + 0.1f);

            Assert.IsTrue(_boot.ContinueRun(_boot.Game.Snapshot(0)));
            yield return null;

            var ring = _boot.Tunnel.ResolveBallRing();
            Assert.IsNotNull(ring, "the ball came back outside every ring");

            Assert.AreEqual(_config.thickness, ring.MeasureWorldThickness(), 1e-3,
                "the ring is drawn smaller than the radius the pass is measured against");
        }

        [UnityTest]
        public IEnumerator A_continue_is_refused_anywhere_but_game_over()
        {
            _boot.Game.StartRun(20261027);
            _boot.Game.StartPlaying();
            yield return null;

            Assert.IsFalse(_boot.Game.Continue(_boot.Game.Snapshot(0)),
                "a continue in the middle of a live run should be refused");
        }

        [UnityTest]
        public IEnumerator Without_an_ad_service_the_reward_button_never_shows()
        {
            yield return DieWith(5);

            Assert.IsFalse(_boot.Ads.RewardedReady, "the null service claims it has an ad");
            Assert.IsFalse(_boot.Ui.RewardButton.gameObject.activeSelf,
                "the reward button is offered with no ad behind it");
        }

        [UnityTest]
        public IEnumerator The_back_button_does_nothing_while_an_ad_is_open()
        {
            yield return DieWith(5);
            Assert.IsFalse(_boot.AdOpen);

            _boot.SystemBack();
            yield return null;
            Assert.AreEqual(GameState.Menu, _boot.Game.State,
                "back from game over should reach the menu when no ad is open");
        }

        sealed class ScriptedAds : IAdService
        {
            public bool Ready = true;
            public bool Showing;
            public int Shown;

            public bool RewardedReady => Ready && !Showing;

            public bool PrivacyOptionsRequired => false;

            public bool Quiet { get; set; }

            public double MrecHeightPx => 1.0;

            public bool MrecShown;

            public Vector2 MrecCentre;

            public event Action RewardedEarned;

            public event Action RewardedClosed;

            public void Initialise(Action done) => done?.Invoke();

            public bool TryShowRewarded()
            {
                if (!RewardedReady) return false;
                Showing = true;
                Shown++;
                return true;
            }

            public void ShowMrec(double centreXPx, double centreYPxFromTop)
            {
                MrecShown = true;
                MrecCentre = new Vector2((float)centreXPx, (float)centreYPxFromTop);
            }

            public void HideMrec() => MrecShown = false;

            public void Finish(bool earned)
            {
                Showing = false;
                if (earned) RewardedEarned?.Invoke();
                RewardedClosed?.Invoke();
            }

            public void OpenPrivacyOptions() { }

            public void Tick(double dt) { }
        }

        ScriptedAds UseScriptedAds()
        {
            var ads = new ScriptedAds();
            _boot.UseAdService(ads);
            return ads;
        }

        void PressRetry()
        {
            var screen = _boot.Ui.ScreenFor(GameState.GameOver);
            foreach (var button in screen.GetComponentsInChildren<UnityEngine.UI.Button>(true))
                if (button.name == "over.retry") { button.onClick.Invoke(); return; }
            Assert.Fail("game over has no retry button");
        }

        [UnityTest]
        public IEnumerator A_ready_ad_offers_the_continue_button_on_game_over()
        {
            UseScriptedAds();
            yield return DieWith(9);

            Assert.IsTrue(_boot.Ui.RewardButton.gameObject.activeSelf,
                "an ad is ready and the run has its continue, but the button is hidden");
        }

        [UnityTest]
        public IEnumerator Watching_the_ad_to_the_end_continues_with_the_same_score()
        {
            var ads = UseScriptedAds();
            yield return DieWith(33);

            _boot.Ui.RewardButton.onClick.Invoke();
            Assert.AreEqual(1, ads.Shown, "pressing the button did not open the ad");
            Assert.IsTrue(_boot.AdOpen);
            Assert.AreEqual(0f, Time.timeScale, "the game kept running under the ad");

            ads.Finish(earned: true);
            yield return null;

            Assert.IsFalse(_boot.AdOpen);
            Assert.AreEqual(1f, Time.timeScale);
            Assert.AreEqual(GameState.Countdown, _boot.Game.State);
            Assert.AreEqual(33, _boot.Game.Score, "the continue lost the score");
            Assert.AreEqual(1, _boot.ContinuesUsed);
        }

        [UnityTest]
        public IEnumerator Closing_the_ad_early_gives_no_continue()
        {
            var ads = UseScriptedAds();
            yield return DieWith(8);

            _boot.Ui.RewardButton.onClick.Invoke();
            ads.Finish(earned: false);
            yield return null;

            Assert.AreEqual(GameState.GameOver, _boot.Game.State,
                "a skipped ad still continued the run");
            Assert.AreEqual(0, _boot.ContinuesUsed);
            Assert.AreEqual(1f, Time.timeScale);
        }

        [UnityTest]
        public IEnumerator A_run_gets_one_continue_and_a_new_run_gets_its_own()
        {
            var ads = UseScriptedAds();
            yield return DieWith(20);

            _boot.Ui.RewardButton.onClick.Invoke();
            ads.Finish(earned: true);
            yield return null;

            _boot.Game.StartPlaying();
            _boot.Game.States.Fire(GameTrigger.Crushed);
            yield return null;

            Assert.AreEqual(GameState.GameOver, _boot.Game.State);
            Assert.IsFalse(_boot.Ui.RewardButton.gameObject.activeSelf,
                "the second death of the same run offered another continue");

            _boot.Ui.RewardButton.onClick.Invoke();
            Assert.AreEqual(1, ads.Shown, "a hidden button still opened an ad");

            PressRetry();
            yield return null;
            Assert.AreEqual(0, _boot.ContinuesUsed, "a fresh run inherited the spent continue");
        }

        [UnityTest]
        public IEnumerator No_ad_loaded_means_no_continue_button()
        {
            var ads = UseScriptedAds();
            ads.Ready = false;
            yield return DieWith(5);

            Assert.IsFalse(_boot.Ui.RewardButton.gameObject.activeSelf);
        }

        [UnityTest]
        public IEnumerator The_back_button_is_ignored_while_the_ad_is_open()
        {
            var ads = UseScriptedAds();
            yield return DieWith(5);

            _boot.Ui.RewardButton.onClick.Invoke();
            _boot.SystemBack();
            yield return null;

            Assert.AreEqual(GameState.GameOver, _boot.Game.State,
                "back under the ad left game over behind the player's back");

            ads.Finish(earned: false);
        }

        [UnityTest]
        public IEnumerator The_middle_ad_shows_on_game_over_and_pause_and_never_in_play()
        {
            var ads = UseScriptedAds();
            yield return DieWith(14);

            Assert.IsTrue(ads.MrecShown, "game over asked for no middle ad");
            Assert.IsFalse(ads.Quiet, "game over kept ads from loading");

            PressRetry();
            yield return null;
            Assert.IsFalse(ads.MrecShown, "the middle ad outlived game over");
            Assert.IsTrue(ads.Quiet, "ads may load during the countdown");

            _boot.Game.StartPlaying();
            yield return null;
            Assert.IsFalse(ads.MrecShown);
            Assert.IsTrue(ads.Quiet, "ads may load while the player plays");

            _boot.Game.Pause();
            yield return null;
            Assert.AreEqual(GameState.Paused, _boot.Game.State);
            Assert.IsTrue(ads.MrecShown, "pause asked for no middle ad");

            _boot.Game.Resume();
            yield return null;
            Assert.IsFalse(ads.MrecShown, "the middle ad stayed over the running game");
        }

        [UnityTest]
        public IEnumerator The_middle_ad_hides_while_the_rewarded_ad_plays()
        {
            var ads = UseScriptedAds();
            yield return DieWith(14);
            Assert.IsTrue(ads.MrecShown);

            _boot.Ui.RewardButton.onClick.Invoke();
            Assert.IsFalse(ads.MrecShown, "the middle ad stayed under the rewarded ad");

            ads.Finish(earned: false);
            yield return null;

            Assert.IsTrue(ads.MrecShown, "a skipped rewarded ad left game over without its middle ad");
        }
    }
}

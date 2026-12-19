using System;
using System.Collections;
using System.IO;
using HR.App;
using HR.Core;
using HR.Gameplay;
using HR.Save;
using HR.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;

namespace HR.Tests.PlayMode
{
    public class UiScreenshotTests
    {
        static string OutputDir => ArtifactPaths.Ensure("screenshots", "screens");

        static readonly (string Name, int Width, int Height)[] Shapes =
        {
            ("9x16", 1080, 1920),
            ("9x18", 1080, 2160),
            ("9x20", 1080, 2400),
            ("9x21", 1080, 2520),
            ("3x4", 1536, 2048),
        };

        static readonly (string Name, GameState State)[] Screens =
        {
            ("menu", GameState.Menu),
            ("countdown", GameState.Countdown),
            ("hud", GameState.Playing),
            ("pause", GameState.Paused),
            ("gameover", GameState.GameOver),
            ("themes", GameState.ThemeSelect),
            ("settings", GameState.Settings),
        };

        GameConfig _config;
        GameObject _root;
        GameBootstrap _boot;
        Camera _camera;
        string _directory;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<GameConfig>();
            _directory = Path.Combine(Path.GetTempPath(), "hr-shot-" + Path.GetRandomFileName());
            Directory.CreateDirectory(_directory);
            Strings.Use(Language.English);

            var cameraGo = new GameObject("Main Camera", typeof(Camera));
            cameraGo.tag = "MainCamera";
            _camera = cameraGo.GetComponent<Camera>();
            _camera.orthographic = true;
            _camera.orthographicSize = _config.orthoSize;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.transform.position = new Vector3(0f, _config.CameraOffsetY, -10f);
            if (cameraGo.GetComponent<UniversalAdditionalCameraData>() == null)
                cameraGo.AddComponent<UniversalAdditionalCameraData>();

            _root = new GameObject("Boot");
            cameraGo.transform.SetParent(_root.transform, false);
            _root.SetActive(false);
            _boot = _root.AddComponent<GameBootstrap>();
            _boot.Configure(_config, runSeed: 20261027,
                new SaveService(Path.Combine(_directory, SaveService.FileName)),
                view: _camera);
            _root.SetActive(true);
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null) UnityEngine.Object.DestroyImmediate(_root);
            if (_config != null) UnityEngine.Object.DestroyImmediate(_config);
            try { if (Directory.Exists(_directory)) Directory.Delete(_directory, true); } catch { }
        }

        [UnityTest]
        [Category("Art")]
        [Timeout(600_000)]
        public IEnumerator Capture_every_screen_at_every_shape()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                Assert.Ignore("needs a renderer — run tools/screenshots.sh, which keeps one");

            Directory.CreateDirectory(OutputDir);

            _boot.Game.ScoreKeeper.RestoreBest(37);
            _boot.Ui.RefreshStrings();
            _boot.Juice.Enabled = false;

            var palette = ThemePalette.For(_boot.Settings.Theme);
            var expected = new Color(palette.Background.R / 255f, palette.Background.G / 255f,
                                     palette.Background.B / 255f, 1f);
            Assert.AreEqual(expected.r, _camera.backgroundColor.r, 0.01f, "camera is not themed");
            Assert.AreEqual(expected.g, _camera.backgroundColor.g, 0.01f, "camera is not themed");
            Assert.AreEqual(expected.b, _camera.backgroundColor.b, 0.01f, "camera is not themed");

            int written = 0;
            foreach (var screen in Screens)
            {
                PrepareFor(screen.State);
                yield return null;

                foreach (var shape in Shapes)
                {
                    yield return Capture(screen.Name, shape);
                    written++;
                }
            }

            foreach (var modal in new[] { "set.about", "set.reset" })
            {
                _boot.Ui.Show(GameState.Settings);
                Press(GameState.Settings, modal);
                yield return null;

                string name = modal == "set.about" ? "about" : "confirm-reset";
                foreach (var shape in Shapes)
                {
                    yield return Capture(name, shape);
                    written++;
                }
            }

            Assert.AreEqual((Screens.Length + 2) * Shapes.Length, written);
            Debug.Log($"[HR] ui screenshots: {written} frames in {OutputDir}");
        }

        sealed class LoadedAd : IAdService
        {
            public bool RewardedReady => true;

            public bool PrivacyOptionsRequired => false;

            public bool Quiet { get; set; }

            public double MrecHeightPx => 1.0;

            public void ShowMrec(double centreXPx, double centreYPxFromTop) { }

            public void HideMrec() { }

            public event Action RewardedEarned;

            public event Action RewardedClosed;

            public void Initialise(Action done) => done?.Invoke();

            public bool TryShowRewarded() => true;

            public void WatchedToTheEnd()
            {
                RewardedEarned?.Invoke();
                RewardedClosed?.Invoke();
            }

            public void OpenPrivacyOptions() { }

            public void Tick(double dt) { }
        }

        [UnityTest]
        [Category("Art")]
        [Timeout(300_000)]
        public IEnumerator Capture_the_rewarded_continue()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                Assert.Ignore("needs a renderer — run tools/screenshots.sh, which keeps one");

            Directory.CreateDirectory(OutputDir);
            var ad = new LoadedAd();
            _boot.UseAdService(ad);
            _boot.Game.ScoreKeeper.RestoreBest(37);
            _boot.Juice.Enabled = false;

            _boot.Game.States.Fire(GameTrigger.Home);
            _boot.Game.StartRun(20261027);
            _boot.Game.StartPlaying();
            _boot.Game.ScoreKeeper.AddRings(23);
            _boot.Game.States.Fire(GameTrigger.Crushed);
            _boot.Juice.Clear();
            _boot.Effects.Clear();
            yield return null;

            Assert.IsTrue(_boot.Ui.RewardButton.gameObject.activeSelf, "no continue button to show");
            yield return Capture("continue-gameover", SkinShape);

            _boot.Ui.RewardButton.onClick.Invoke();
            ad.WatchedToTheEnd();
            yield return null;

            Assert.AreEqual(GameState.Countdown, _boot.Game.State);
            Assert.AreEqual(23, _boot.Game.Score);
            _boot.Ui.SetCountdown(CountdownClock.FirstDigit);
            _boot.Juice.Clear();
            yield return Capture("continue-countdown", SkinShape);

            yield return CaptureWhenPlaying();

            Assert.IsFalse(_boot.Ui.RewardButton.gameObject.activeSelf);
        }

        const float PhoneDensity = 2.625f;

        const float MrecWidthDp = 300f;

        const float MrecHeightDp = 250f;

        GameObject PlaceAdStandIn(GameState state, (string Name, int Width, int Height) shape)
        {
            _camera.aspect = (float)shape.Width / shape.Height;
            _boot.Ui.OverrideLayoutShape(_camera, shape.Width, shape.Height);

            Assert.IsTrue(_boot.Ui.TryAdSlot(state, out var slot), $"{state} has no room for an ad");

            float unitsPerDp = PhoneDensity / GameUi.ScaleFactorFor(shape.Width, shape.Height);
            var size = new Vector2(MrecWidthDp, MrecHeightDp) * unitsPerDp;
            Assert.GreaterOrEqual(slot.height, size.y,
                $"a 300x250 ad does not fit on {state} at {shape.Name}");

            var standIn = new GameObject("AdStandIn", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            var rect = (RectTransform)standIn.transform;
            rect.SetParent(_boot.Ui.ScreenFor(state), false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = slot.center;
            rect.sizeDelta = size;
            standIn.GetComponent<UnityEngine.UI.Image>().color = new Color(0.55f, 0.55f, 0.58f, 1f);

            UiBuilder.CreateLabel("AdLabel", rect, "Ad 300×250 (test stand-in)", UiBuilder.BodySize);
            return standIn;
        }

        [UnityTest]
        [Category("Art")]
        [Timeout(300_000)]
        public IEnumerator Capture_the_middle_ad_on_pause_and_game_over()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                Assert.Ignore("needs a renderer — run tools/screenshots.sh, which keeps one");

            Directory.CreateDirectory(OutputDir);
            _boot.UseAdService(new LoadedAd());
            _boot.Game.ScoreKeeper.RestoreBest(37);
            _boot.Juice.Enabled = false;

            foreach (var shape in new[] { Shapes[0], Shapes[2] })
            {
                PrepareFor(GameState.Paused);
                _boot.Ui.SetScore(12);
                yield return null;
                var standIn = PlaceAdStandIn(GameState.Paused, shape);
                yield return Capture("ad-pause", shape);
                UnityEngine.Object.DestroyImmediate(standIn);

                _boot.Game.States.Fire(GameTrigger.Home);
                _boot.Game.StartRun(20261027);
                _boot.Game.StartPlaying();
                _boot.Game.ScoreKeeper.AddRings(23);
                _boot.Game.States.Fire(GameTrigger.Crushed);
                _boot.Juice.Clear();
                _boot.Effects.Clear();
                yield return null;
                Assert.IsTrue(_boot.Ui.RewardButton.gameObject.activeSelf);

                standIn = PlaceAdStandIn(GameState.GameOver, shape);
                yield return Capture("ad-gameover", shape);
                UnityEngine.Object.DestroyImmediate(standIn);
            }
        }

        [UnityTest]
        [Category("Art")]
        [Timeout(300_000)]
        public IEnumerator Capture_hardcore_rest_screens_over_a_chosen_theme()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                Assert.Ignore("needs a renderer — run tools/screenshots.sh, which keeps one");

            Directory.CreateDirectory(OutputDir);
            _boot.Game.ScoreKeeper.RestoreBest(999);
            _boot.Juice.Enabled = false;
            _boot.ChooseTheme(Theme.Deco);
            _boot.Game.States.Fire(GameTrigger.Home);
            _boot.Ui.Show(GameState.Menu);
            yield return null;

            Press(GameState.Menu, "menu.hardcore");
            yield return null;
            Assert.AreEqual(GameMode.Hardcore, _boot.Game.Mode);
            Assert.AreEqual(Theme.Ember, _boot.Themes.Current, "countdown");

            _boot.Game.StartPlaying();
            _boot.Juice.Clear();
            yield return Capture("hardcore-playing", SkinShape);
            Assert.AreEqual(Theme.Ember, _boot.Themes.Current, "playing");

            _boot.Game.Pause();
            _boot.Juice.Clear();
            yield return Capture("hardcore-pause", SkinShape);
            Assert.AreEqual(Theme.Ember, _boot.Themes.Current, "pause");

            _boot.Game.Resume();
            _boot.Game.States.Fire(GameTrigger.Crushed);
            _boot.Juice.Clear();
            _boot.Effects.Clear();
            yield return Capture("hardcore-gameover", SkinShape);
            Assert.AreEqual(Theme.Ember, _boot.Themes.Current, "game over");
        }

        IEnumerator CaptureWhenPlaying()
        {
            _boot.Game.StartPlaying();
            _boot.Ui.Show(GameState.Playing);
            _boot.Ui.SetScore(_boot.Game.Score);
            _boot.Ui.RefreshHud();
            _boot.Juice.Clear();
            yield return Capture("continue-playing", SkinShape);

            _boot.Game.States.Fire(GameTrigger.Crushed);
            yield return null;
        }

        static readonly (string Name, int Width, int Height) SkinShape = ("9x16", 1080, 1920);

        static readonly (string Name, GameState State)[] SkinScreens =
        {
            ("menu", GameState.Menu),
            ("settings", GameState.Settings),
            ("gameover", GameState.GameOver),
        };

        [UnityTest]
        [Category("Art")]
        [Timeout(600_000)]
        public IEnumerator Capture_every_theme_wearing_its_own_skin()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                Assert.Ignore("needs a renderer — run tools/screenshots.sh, which keeps one");

            Directory.CreateDirectory(SkinDir);

            _boot.Game.ScoreKeeper.RestoreBest(999);
            _boot.Ui.RefreshStrings();

            _boot.Juice.Enabled = false;
            _boot.Juice.Clear();

            int written = 0;
            foreach (var theme in Choosable)
            {
                _boot.ChooseTheme(theme);
                yield return null;

                foreach (var screen in SkinScreens)
                {
                    PrepareFor(screen.State);
                    yield return null;

                    _boot.Juice.Clear();
                    _boot.Effects.Clear();
                    yield return null;

                    yield return Capture($"{theme}-{screen.Name}", SkinShape, SkinDir);
                    written++;
                }
            }

            Assert.AreEqual(Choosable.Length * SkinScreens.Length, written);
            Debug.Log($"[HR] skin screenshots: {written} frames in {SkinDir}");
        }

        static Theme[] Choosable =>
            System.Array.FindAll(ThemePalette.Every, theme => theme != Theme.Ember);

        static string SkinDir => ArtifactPaths.Ensure("screenshots", "skins");

        void Press(GameState screen, string button)
        {
            foreach (var candidate in _boot.Ui.ScreenFor(screen)
                         .GetComponentsInChildren<UnityEngine.UI.Button>(includeInactive: true))
                if (candidate.name == button) { candidate.onClick.Invoke(); return; }

            Assert.Fail($"no button '{button}' on {screen}");
        }

        void PrepareFor(GameState state)
        {
            _boot.Game.States.Fire(GameTrigger.Home);

            switch (state)
            {
                case GameState.Playing:
                case GameState.Paused:
                    _boot.Game.StartRun(20261027);
                    _boot.Game.StartPlaying();
                    _boot.Ui.SetScore(12);
                    _boot.Ui.RefreshHud();
                    if (state == GameState.Paused) _boot.Game.Pause();
                    break;

                case GameState.Countdown:
                    _boot.Game.StartRun(20261027);
                    _boot.Ui.SetCountdown(CountdownClock.FirstDigit);
                    _boot.Ui.RefreshHud();
                    break;

                case GameState.GameOver:
                    _boot.Game.StartRun(20261027);
                    _boot.Game.StartPlaying();
                    _boot.Game.States.Fire(GameTrigger.Crushed);
                    break;

                case GameState.Settings:
                    _boot.Game.States.Fire(GameTrigger.OpenSettings);
                    break;

                case GameState.ThemeSelect:
                    _boot.Game.States.Fire(GameTrigger.OpenThemes);
                    break;
            }

            Assert.AreEqual(state, _boot.Game.State,
                            $"the capture would show {state} without the game ever reaching it");
            _boot.Ui.Show(state);

            _boot.Juice.Enabled = false;
            _boot.Juice.Clear();
            _boot.Effects.Clear();
        }

        const int RenderAttempts = 4;

        static bool ShowsMoreThanOneColour(Texture2D frame)
        {
            var pixels = frame.GetPixels32();
            var first = pixels[0];
            for (int i = 1; i < pixels.Length; i += 53)
                if (pixels[i].r != first.r || pixels[i].g != first.g || pixels[i].b != first.b)
                    return true;
            return false;
        }

        IEnumerator Capture(string screen, (string Name, int Width, int Height) shape,
                            string directory = null)
        {
            _camera.aspect = (float)shape.Width / shape.Height;
            _boot.Ui.OverrideLayoutShape(_camera, shape.Width, shape.Height);
            yield return null;

            var target = new RenderTexture(shape.Width, shape.Height, 24, RenderTextureFormat.ARGB32);
            var readback = new Texture2D(shape.Width, shape.Height, TextureFormat.RGB24, false);

            bool varied = false;
            for (int attempt = 0; attempt < RenderAttempts && !varied; attempt++)
            {
                var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
                Assert.IsTrue(RenderPipeline.SupportsRenderRequest(_camera, request));
                RenderPipeline.SubmitRenderRequest(_camera, request);
                yield return null;

                var previous = RenderTexture.active;
                RenderTexture.active = target;
                readback.ReadPixels(new Rect(0, 0, shape.Width, shape.Height), 0, 0);
                readback.Apply();
                RenderTexture.active = previous;

                varied = ShowsMoreThanOneColour(readback);
            }

            string path = Path.Combine(directory ?? OutputDir, $"{screen}-{shape.Name}.png");
            Assert.IsTrue(varied, $"{path} is a single flat colour — nothing rendered");
            File.WriteAllBytes(path, readback.EncodeToPNG());

            UnityEngine.Object.DestroyImmediate(readback);
            target.Release();
            UnityEngine.Object.DestroyImmediate(target);
        }
    }
}

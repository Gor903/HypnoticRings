using System.Collections;
using System.IO;
using HR.App;
using HR.Core;
using HR.Gameplay;
using HR.Save;
using HR.Themes;
using HR.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace HR.Tests.PlayMode
{
    public sealed class PressAcrossThemesTests
    {
        GameConfig _config;
        GameObject _root;
        GameBootstrap _boot;
        string _directory;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<GameConfig>();
            _directory = Path.Combine(Path.GetTempPath(), "hr-press-" + Path.GetRandomFileName());
            Directory.CreateDirectory(_directory);

            var cameraGo = new GameObject("Main Camera", typeof(Camera));
            cameraGo.tag = "MainCamera";
            var camera = cameraGo.GetComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = _config.orthoSize;

            _root = new GameObject("Boot");
            cameraGo.transform.SetParent(_root.transform, false);
            _root.SetActive(false);
            _boot = _root.AddComponent<GameBootstrap>();
            _boot.Configure(_config, 20261219,
                new SaveService(Path.Combine(_directory, SaveService.FileName)), view: camera);
            _root.SetActive(true);
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null) Object.DestroyImmediate(_root);
            if (_config != null) Object.DestroyImmediate(_config);
            try { if (Directory.Exists(_directory)) Directory.Delete(_directory, true); } catch { }
        }

        PressFeedback PressOn(GameState screen, string button)
        {
            foreach (var candidate in _boot.Ui.ScreenFor(screen)
                         .GetComponentsInChildren<Button>(includeInactive: true))
                if (candidate.name == button) return candidate.GetComponent<PressFeedback>();

            Assert.Fail($"no button '{button}' on {screen}");
            return null;
        }

        static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++)
            {
                Canvas.ForceUpdateCanvases();
                yield return null;
            }
        }

        static IEnumerator Linger(float seconds)
        {
            float waited = 0f;
            while (waited < seconds)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        void Tap(PressFeedback press)
        {
            var pointer = new PointerEventData(EventSystem.current);
            press.OnPointerDown(pointer);
            press.OnPointerUp(pointer);
        }

        void Wear(Theme theme) => _boot.Ui.ApplyTheme(ThemePalette.For(theme));

        static float Gap(Color a, Color b) =>
            Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b);

        IEnumerator FillAfterTheHandOver(Theme before, Theme after, GameState screen, string button,
                                         System.Action<PressFeedback, ThemePalette> check)
        {
            Wear(before);
            _boot.Ui.Show(screen);
            yield return Frames(3);

            var press = PressOn(screen, button);
            Tap(press);
            Assert.IsTrue(press.Pressing, "the tap left no press in flight, so this proves nothing");

            _boot.Ui.Show(GameState.Playing);
            yield return Frames(2);
            Wear(after);
            yield return Frames(2);

            _boot.Ui.Show(screen);
            yield return Linger(PressFeedback.Recovery * 4f);

            Assert.IsFalse(press.Pressing);
            check(press, ThemePalette.For(after));
        }

        [UnityTest]
        public IEnumerator A_tap_that_closes_its_screen_leaves_no_old_colour_for_the_next_theme()
        {
            yield return FillAfterTheHandOver(Theme.MinimalDark, Theme.Ember, GameState.GameOver, "over.retry",
                (press, palette) =>
                {
                    var accent = ThemeApplier.ToColor(palette.Accent);
                    var paper = ThemeApplier.ToColor(palette.Background);
                    float breath = (float)palette.ShimmerDepth * Gap(accent, paper) + 0.03f;
                    var old = ThemeApplier.ToColor(ThemePalette.For(Theme.MinimalDark).Accent);
                    Assert.LessOrEqual(Gap(press.Fill.color, accent), breath,
                        $"retry is {press.Fill.color}, hardcore wants {accent}, the old theme was {old}");
                });
        }

        [UnityTest]
        public IEnumerator A_tap_on_home_leaves_no_neon_on_the_theme_chosen_after_it()
        {
            yield return FillAfterTheHandOver(Theme.Neon, Theme.MinimalDark, GameState.Paused, "pause.home",
                (press, palette) =>
                {
                    var surface = ThemeApplier.ToColor(palette.Surface);
                    var accent = ThemeApplier.ToColor(palette.Accent);
                    float gap = Mathf.Min(Gap(press.Fill.color, surface), Gap(press.Fill.color, accent));
                    Assert.LessOrEqual(gap, 0.03f,
                        $"home is {press.Fill.color}, minimal dark has {surface} and {accent}");
                });
        }

        [UnityTest]
        public IEnumerator A_sunk_button_whose_screen_closed_mid_press_comes_back_up()
        {
            Wear(Theme.MinimalLight);
            _boot.Ui.Show(GameState.Paused);
            yield return Frames(3);

            var press = PressOn(GameState.Paused, "pause.home");
            var rect = (RectTransform)press.transform;
            var home = rect.anchoredPosition;

            Tap(press);
            Assert.AreNotEqual(home, rect.anchoredPosition, "the tap did not sink it");

            _boot.Ui.Show(GameState.Playing);
            yield return Frames(2);
            Wear(Theme.Neon);
            _boot.Ui.Show(GameState.Paused);
            yield return Linger(PressFeedback.Recovery * 4f);

            Assert.AreEqual(home.x, rect.anchoredPosition.x, 0.5f, "it stayed sideways");
            Assert.AreEqual(home.y, rect.anchoredPosition.y, 0.5f, "it stayed sunk under the new theme");
        }
    }
}

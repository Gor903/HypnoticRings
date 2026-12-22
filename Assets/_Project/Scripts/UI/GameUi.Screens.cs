using System;
using HR.Core;
using HR.Themes;
using UnityEngine;
using UnityEngine.UI;

namespace HR.UI
{
    public sealed partial class GameUi
    {
        void BuildMenu(Transform parent)
        {
            var screen = UiBuilder.CreatePanel("Menu", parent);
            _screens[GameState.Menu] = screen;
            Plate(GameState.Menu, new Color(1f, 1f, 1f, 0.88f));

            var hero = UiBuilder.CreateColumn("Hero", screen, MenuHeroSpacing);
            hero.padding = new RectOffset(0, 0, 0, 0);
            var heroRect = (RectTransform)hero.transform;
            heroRect.offsetMin = new Vector2(0f, MenuColumnHeight);

            _menuEmblem = MenuEmblem.Create(hero.transform, MenuEmblemSize, _tinted, _scrims, out var ball);
            _accents.Add(ball);

            var title = Label(hero.transform, "app.title", UiBuilder.TitleSize, FontRole.Display);
            _menuBestLabel = UiBuilder.CreateLabel("Best", hero.transform, string.Empty, UiBuilder.BodySize);
            Track(_menuBestLabel);

            var column = UiBuilder.CreateColumn("Column", screen, MenuSpacing);
            column.childAlignment = TextAnchor.LowerCenter;
            column.padding = new RectOffset(column.padding.left, column.padding.right,
                                            0, (int)MenuBottomPadding);
            var columnRect = (RectTransform)column.transform;
            columnRect.anchorMin = Vector2.zero;
            columnRect.anchorMax = new Vector2(1f, 0f);
            columnRect.pivot = new Vector2(0.5f, 0f);
            columnRect.offsetMin = Vector2.zero;
            columnRect.offsetMax = new Vector2(0f, MenuColumnHeight);

            Button(column.transform, "menu.play", () => PlayPressed?.Invoke(),
                   MenuPlayHeight, primary: true);

            _hardcoreButton = Button(column.transform, "menu.hardcore",
                                     () => HardcorePressed?.Invoke());
            _hardcoreLockLabel = UiBuilder.CreateLabel("HardcoreLock", column.transform,
                                                       string.Empty, UiBuilder.BodySize);
            Track(_hardcoreLockLabel);

            var utilities = UiBuilder.CreateRow("Utilities", column.transform);
            Button(utilities.transform, "menu.themes", () => ThemesPressed?.Invoke());
            Button(utilities.transform, "menu.settings", () => SettingsPressed?.Invoke());

            Track(title);
        }

        public const float SettingsSpacing = 12f;
        public const float SettingsFooterGap = 32f;

        public const float MenuEmblemSize = 300f;
        public const float MenuHeroSpacing = 24f;
        public const float MenuSpacing = 20f;
        public const float MenuBottomPadding = 48f;
        public const float MenuPlayHeight = UiBuilder.TouchTarget * 1.3f;
        public const float MenuLockLabelHeight = 64f;
        public const float MenuColumnHeight = MenuBottomPadding + MenuPlayHeight
                                              + UiBuilder.TouchTarget * 2f + MenuLockLabelHeight
                                              + MenuSpacing * 3f;

        public const float HeaderInset = 24f;
        public const float HeaderBand = UiBuilder.TouchTarget + HeaderInset * 2f;

        void Header(Transform screen, string titleKey)
        {
            var header = UiBuilder.CreatePanel("Header", screen);
            UiBuilder.PinTop(header, UiBuilder.TouchTarget, HeaderInset);

            float side = UiBuilder.TouchTarget + HeaderInset * 2f;
            var title = Label(header, titleKey, UiBuilder.TitleSize, FontRole.Display);
            var titleRect = (RectTransform)title.transform;
            UiBuilder.Stretch(titleRect);
            titleRect.offsetMin = new Vector2(side, 0f);
            titleRect.offsetMax = new Vector2(-side, 0f);
            Track(title);

            var back = UiBuilder.CreateButton(BackArrowName, header, BackArrow,
                                              Clicking(() => BackPressed?.Invoke()));
            if (back.targetGraphic is Image fill) fill.color = new Color(1f, 1f, 1f, 0f);
            var arrow = back.GetComponentInChildren<Text>();
            UiBuilder.Resize(arrow, UiBuilder.TitleSize);
            Track(arrow);
            _presses.Add(Press(back));

            var backRect = (RectTransform)back.transform;
            backRect.anchorMin = new Vector2(0f, 0.5f);
            backRect.anchorMax = new Vector2(0f, 0.5f);
            backRect.pivot = new Vector2(0f, 0.5f);
            backRect.sizeDelta = new Vector2(UiBuilder.TouchTarget, UiBuilder.TouchTarget);
            backRect.anchoredPosition = new Vector2(HeaderInset, 0f);
        }

        static void BelowHeader(Component column) =>
            ((RectTransform)column.transform).offsetMax = new Vector2(0f, -HeaderBand);

        public const string BackArrowName = "BackArrow";
        const string BackArrow = "←";

        void BuildHud(Transform parent)
        {
            var screen = UiBuilder.CreatePanel("Hud", parent);
            _screens[GameState.Playing] = screen;

            _scoreLabel = UiBuilder.CreateLabel("Score", screen, "0", UiBuilder.ScoreSize,
                                                role: FontRole.Display);
            UiBuilder.PinTop((RectTransform)_scoreLabel.transform, 220f, 40f);
            Track(_scoreLabel);

            _hudBestLabel = UiBuilder.CreateLabel("Best", screen, string.Empty, UiBuilder.BodySize);
            UiBuilder.PinTop((RectTransform)_hudBestLabel.transform, 70f, 270f);

            _hudBestLabel.color = new Color(1f, 1f, 1f, 0.6f);
            Track(_hudBestLabel);

            _scoreOutline = Outline(_scoreLabel, ScoreOutlineWidth);
            _bestOutline = Outline(_hudBestLabel, BestOutlineWidth);

            var pause = UiBuilder.CreateButton("Pause", screen, "II", () => PausePressed?.Invoke());
            _pauseButton = pause;

            TrackSurface(pause.targetGraphic);
            Track(pause.GetComponentInChildren<Text>());
            _presses.Add(Press(pause));
            var pauseRect = (RectTransform)pause.transform;
            pauseRect.anchorMin = new Vector2(1f, 1f);
            pauseRect.anchorMax = new Vector2(1f, 1f);

            pauseRect.pivot = new Vector2(0.5f, 0.5f);
            pauseRect.sizeDelta = new Vector2(PauseButtonSize, PauseButtonSize);
            pauseRect.anchoredPosition =
                new Vector2(-(PauseButtonSize * 0.5f + PauseInset),
                            -(PauseButtonSize * 0.5f + PauseInset));

            _pauseFill = pause.targetGraphic as Image;

            _hintLabel = UiBuilder.CreateLabel("Hint", screen, Strings.Get(ModeRules.Normal.HintKey), UiBuilder.BodySize);
            var hintRect = (RectTransform)_hintLabel.transform;
            hintRect.anchorMin = new Vector2(0f, 0f);
            hintRect.anchorMax = new Vector2(1f, 0f);
            hintRect.pivot = new Vector2(0.5f, 0f);
            hintRect.offsetMin = new Vector2(0f, 180f);
            hintRect.offsetMax = new Vector2(0f, 260f);
            _stringRefreshers.Add(() => _hintLabel.text = Strings.Get(_hintKey));
            Track(_hintLabel);

            _countdownLabel = UiBuilder.CreateLabel("Countdown", _centreLayer, string.Empty,
                                                    UiBuilder.CountdownSize, role: FontRole.Display);
            PinToTunnelCentre((RectTransform)_countdownLabel.transform);
            Track(_countdownLabel);
            Outline(_countdownLabel, 6f);
            _countdownLabel.gameObject.SetActive(false);
        }

        void PinToTunnelCentre(RectTransform rect)
        {
            rect.anchorMin = new Vector2(0f, _centreFraction);
            rect.anchorMax = new Vector2(1f, _centreFraction);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(0f, rect.sizeDelta.y);
            rect.anchoredPosition = Vector2.zero;
        }

        void BuildPause(Transform parent)
        {
            var screen = UiBuilder.CreatePanel("Pause", parent);
            _screens[GameState.Paused] = screen;
            Plate(GameState.Paused, Color.white);

            _pauseScoreLabel = UiBuilder.CreateLabel("Score", screen, "0", UiBuilder.ScoreSize,
                                                     role: FontRole.Display);
            UiBuilder.PinTop((RectTransform)_pauseScoreLabel.transform, ScoreBand, ScoreTop);
            Track(_pauseScoreLabel);

            var card = Card("Card", screen, anchorY: 0f, inset: CardInset);
            _pauseCard = (RectTransform)card.transform;
            Track(Label(card.transform, "pause.title", UiBuilder.TitleSize, FontRole.Display));
            Button(card.transform, "pause.home", () => HomePressed?.Invoke());
            Button(card.transform, "pause.resume", () => ResumePressed?.Invoke(),
                   UiBuilder.TouchTarget * 1.4f, primary: true);
        }

        void BuildGameOver(Transform parent)
        {
            var screen = UiBuilder.CreatePanel("GameOver", parent);
            _screens[GameState.GameOver] = screen;
            Plate(GameState.GameOver, Color.white);

            var card = Card("Card", screen, anchorY: 0f, inset: CardInset);
            _overCard = (RectTransform)card.transform;

            _overCardScoreLabel = UiBuilder.CreateLabel("CardScore", card.transform, "0",
                                                        UiBuilder.ScoreSize, role: FontRole.Display);
            ((RectTransform)_overCardScoreLabel.transform).sizeDelta = new Vector2(0f, ScoreBand);
            Track(_overCardScoreLabel);

            _overCardBestLabel = UiBuilder.CreateLabel("CardBest", card.transform, string.Empty,
                                                       UiBuilder.BodySize);
            ((RectTransform)_overCardBestLabel.transform).sizeDelta = new Vector2(0f, RecordBand);
            Track(_overCardBestLabel);

            _overUnlockLabel = UiBuilder.CreateLabel("Unlocked", card.transform, string.Empty,
                                                     UiBuilder.BodySize);
            Track(_overUnlockLabel);

            _overRewardButton = Button(card.transform, "over.continue",
                                       () => RewardPressed?.Invoke());
            _overRewardButton.gameObject.SetActive(false);

            var exits = UiBuilder.CreateRow("Exits", card.transform, spacing: 16f);
            Button(exits.transform, "over.home", () => HomePressed?.Invoke());
            Button(exits.transform, "over.themes", () => ThemesPressed?.Invoke());

            Button(card.transform, "over.retry", () => RetryPressed?.Invoke(), RetryTall, primary: true);
        }

        VerticalLayoutGroup Card(string name, Transform parent, float anchorY, float inset)
        {
            var card = UiBuilder.CreateCard(name, parent, CardMargin, anchorY, inset);

            var plate = card.GetComponent<Image>();
            plate.color = new Color(1f, 1f, 1f, CardOpacity);
            Scrim(plate);
            TrackShape(plate, CardCornerHeight);
            return card;
        }

        void BuildThemes(Transform parent)
        {
            var screen = UiBuilder.CreatePanel("Themes", parent);
            _screens[GameState.ThemeSelect] = screen;
            Plate(GameState.ThemeSelect, new Color(1f, 1f, 1f, 0.92f));

            Header(screen, "themes.title");

            var column = UiBuilder.CreateColumn("Column", screen, 24f);
            BelowHeader(column);

            var carousel = UiBuilder.CreateCarousel("Carousel", column.transform, CardHeight + 20f,
                                                    CarouselSpacing);
            _carousel = carousel.gameObject.AddComponent<CarouselSnapping>();
            _carousel.CardWidth = CardWidth;
            _carousel.Spacing = CarouselSpacing;

            foreach (var theme in ThemePalette.All)
            {
                var captured = theme;
                var card = UiBuilder.CreateButton($"Theme{theme}", carousel.content,
                    string.Empty,
                    () => { Clicked?.Invoke(); ThemeChosen?.Invoke(captured); }, CardHeight);

                var cardRect = (RectTransform)card.transform;
                cardRect.sizeDelta = new Vector2(CardWidth, CardHeight);

                TrackShadow(card.targetGraphic as Image, CardCornerHeight);
                _presses.Add(Press(card));

                var palette = ThemePalette.For(theme);
                var rings = RingColoursOf(palette);

                bool split = ThemeCatalog.HasVariants(theme);
                var preview = split
                    ? SplitPreview(card.transform, palette, rings)
                    : UiBuilder.CreateRingPreview("Preview", card.transform, PreviewSize,
                        ThemeApplier.ToColor(palette.Background), rings,
                        ThemeApplier.ToColor(palette.Ball));

                if (split) BuildVariantHalves(card, theme);

                preview.anchorMin = new Vector2(0.5f, 1f);
                preview.anchorMax = new Vector2(0.5f, 1f);
                preview.pivot = new Vector2(0.5f, 1f);
                preview.anchoredPosition = new Vector2(0f, -40f);

                var label = card.GetComponentInChildren<Text>();
                var labelRect = (RectTransform)label.transform;
                labelRect.anchorMin = new Vector2(0f, 0f);
                labelRect.anchorMax = new Vector2(1f, 0f);
                labelRect.pivot = new Vector2(0.5f, 0f);
                labelRect.offsetMin = new Vector2(16f, 150f);
                labelRect.offsetMax = new Vector2(-16f, 230f);
                label.text = Strings.ThemeName(theme);

                var lockLabel = UiBuilder.CreateLabel("Lock", card.transform, string.Empty,
                    UiBuilder.BodySize);
                var lockRect = (RectTransform)lockLabel.transform;
                lockRect.anchorMin = new Vector2(0f, 0f);
                lockRect.anchorMax = new Vector2(1f, 0f);
                lockRect.pivot = new Vector2(0.5f, 0f);
                lockRect.offsetMin = new Vector2(16f, 60f);
                lockRect.offsetMax = new Vector2(-16f, 130f);

                _themeButtons[theme] = card;
                _themeLabels[theme] = label;
                _themeLocks[theme] = lockLabel;
            }

            RefreshThemes();
        }

        static Color[] RingColoursOf(ThemePalette palette)
        {
            var rings = new Color[palette.RingColours.Length];
            for (int i = 0; i < rings.Length; i++)
                rings[i] = ThemeApplier.ToColor(palette.RingColours[i]);

            return rings;
        }

        static RectTransform SplitPreview(Transform parent, ThemePalette light, Color[] lightRings)
        {
            var dark = ThemePalette.For(ThemeCatalog.VariantsOf(light.Theme)[1]);

            return UiBuilder.CreateSplitRingPreview("Preview", parent, PreviewSize,
                ThemeApplier.ToColor(light.Background), lightRings,
                ThemeApplier.ToColor(light.Ball),
                ThemeApplier.ToColor(dark.Background), RingColoursOf(dark),
                ThemeApplier.ToColor(dark.Ball));
        }

        void BuildVariantHalves(Button card, Theme family)
        {
            var variants = ThemeCatalog.VariantsOf(family);
            Half("PickLight", 0f, 0.5f, variants[0]);
            Half("PickDark", 0.5f, 1f, variants[1]);

            void Half(string name, float from, float to, Theme variant)
            {
                var go = new GameObject(name, typeof(RectTransform), typeof(Image),
                                        typeof(VariantPicker));
                go.transform.SetParent(card.transform, false);

                var rect = (RectTransform)go.transform;
                rect.anchorMin = new Vector2(from, 0f);
                rect.anchorMax = new Vector2(to, 1f);
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;

                var image = go.GetComponent<Image>();
                image.color = new Color(1f, 1f, 1f, 0f);

                var picker = go.GetComponent<VariantPicker>();
                picker.Picked += () =>
                {
                    Clicked?.Invoke();
                    ThemeChosen?.Invoke(variant);
                };

                _variantPickers.Add(picker);
            }
        }

        void BuildSettings(Transform parent)
        {
            var screen = UiBuilder.CreatePanel("Settings", parent);
            _screens[GameState.Settings] = screen;
            Plate(GameState.Settings, new Color(1f, 1f, 1f, 0.95f));

            Header(screen, "set.title");

            var column = UiBuilder.CreateColumn("Column", screen, SettingsSpacing);
            BelowHeader(column);

            var audio = UiBuilder.CreateRow("Audio", column.transform);
            Toggle(audio.transform, "set.sound", _settings.soundEnabled,
                v => { _settings.soundEnabled = v; SettingsChanged?.Invoke(); });
            Toggle(audio.transform, "set.music", _settings.musicEnabled,
                v => { _settings.musicEnabled = v; SettingsChanged?.Invoke(); });

            var device = UiBuilder.CreateRow("Device", column.transform);
            Toggle(device.transform, "set.vibration", _settings.vibrationEnabled,
                v => { _settings.vibrationEnabled = v; SettingsChanged?.Invoke(); });
            Toggle(device.transform, "set.fps60", _settings.smoothFrames,
                v => { _settings.smoothFrames = v; SettingsChanged?.Invoke(); });

            Level(column.transform, "set.sensitivity",
                SaveData.MinSensitivity, SaveData.MaxSensitivity, _settings.sensitivity,
                v => { _settings.sensitivity = v; SettingsChanged?.Invoke(); });

            Toggle(column.transform, "set.invert", _settings.invertRotation,
                v => { _settings.invertRotation = v; SettingsChanged?.Invoke(); });

            Toggle(column.transform, "set.lowfx", _settings.reduceEffects,
                v => { _settings.reduceEffects = v; SettingsChanged?.Invoke(); });

            _languageChip = Chip(column.transform, "set.language", CycleLanguage);

            RefreshLanguageChip();

            _privacyLink = Link(column.transform, "set.privacy", () => PrivacyPressed?.Invoke());
            _privacyLink.gameObject.SetActive(false);

            Link(column.transform, "set.policy", () => PolicyPressed?.Invoke());

            var gap = new GameObject("FooterGap", typeof(RectTransform));
            gap.transform.SetParent(column.transform, false);
            ((RectTransform)gap.transform).sizeDelta = new Vector2(0f, SettingsFooterGap);

            Button(column.transform, "set.reset", ShowResetConfirm);

            column.gameObject.AddComponent<ColumnFit>();

            BuildResetConfirm(screen);
        }

        void BuildResetConfirm(Transform parent)
        {
            _confirmPanel = UiBuilder.CreatePanel("ConfirmReset", parent, new Color(1f, 1f, 1f, 0.97f));
            Scrim(_confirmPanel);

            var column = UiBuilder.CreateColumn("Column", _confirmPanel);
            Track(Label(column.transform, "set.reset.confirm", UiBuilder.BodySize));

            Button(column.transform, "common.no", () => _confirmPanel.gameObject.SetActive(false));
            Button(column.transform, "common.yes", () =>
            {
                _confirmPanel.gameObject.SetActive(false);
                ResetProgressConfirmed?.Invoke();
            });

            _confirmPanel.gameObject.SetActive(false);
        }

        void ShowResetConfirm() => _confirmPanel.gameObject.SetActive(true);
    }
}

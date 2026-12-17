using System;
using System.Collections.Generic;

namespace HR.Core
{
    public sealed class ThemeDefinition
    {
        public readonly Theme Theme;
        public readonly Theme Family;
        public readonly bool Selectable;
        public readonly int UnlockBest;
        public readonly UiSkin Skin;

        readonly Func<Theme, ThemePalette> _palette;
        readonly Func<BackdropElement[]> _backdrop;

        public ThemeDefinition(Theme theme, int unlockBest, UiSkin skin,
                               Func<Theme, ThemePalette> palette, Func<BackdropElement[]> backdrop,
                               Theme? family = null, bool selectable = true)
        {
            Theme = theme;
            Family = family ?? theme;
            Selectable = selectable;
            UnlockBest = unlockBest;
            Skin = skin;
            _palette = palette;
            _backdrop = backdrop;
        }

        public ThemePalette Palette() => _palette(Theme);

        public BackdropElement[] Backdrop() => _backdrop();
    }

    public static class ThemeCatalog
    {
        public const int NeverByScore = int.MaxValue;

        static readonly ThemeDefinition[] Rows =
        {
            new ThemeDefinition(Theme.MinimalLight, 0,
                new UiSkin(0.20, 2.0, PressKind.Sink, KnobShape.Round),
                t => new ThemePalette(t, "#F7F7F5", new[] { "#141414" }, "#141414",
                    "#F7F7F5", "#141414", 0.55, 0.0),
                Array.Empty<BackdropElement>),

            new ThemeDefinition(Theme.MinimalDark, 0,
                new UiSkin(0.20, 2.0, PressKind.Flash, KnobShape.Round),
                t => new ThemePalette(t, "#0E0E10", new[] { "#F2F2F0" }, "#F2F2F0",
                    "#0E0E10", "#F2F2F0", 0.55, 0.0),
                Array.Empty<BackdropElement>,
                family: Theme.MinimalLight),

            new ThemeDefinition(Theme.Neon, 0,
                new UiSkin(0.30, 4.0, PressKind.Flash, KnobShape.Round),
                t => new ThemePalette(t, "#05060F",
                    new[] { "#19F0FF", "#FF2BD6", "#8B5CFF" }, "#FFFFFF",
                    "#05060F", "#E8F0FF", 0.50, 0.80,
                    shimmerSeconds: 2.4, shimmerDepth: 0.10),
                HR.Core.Backdrop.NeonCosmos),

            new ThemeDefinition(Theme.Deco, 25,
                new UiSkin(0.0, 3.0, PressKind.Flash, KnobShape.Square, chamfer: 0.18),
                t => new ThemePalette(t, "#0C1412",
                    new[] { "#D9B25F", "#F0E2B6", "#2E8B72" }, "#FFF6DC",
                    "#0C1412", "#F0E2B6", 0.55, 0.25),
                HR.Core.Backdrop.ArtDeco),

            new ThemeDefinition(Theme.Sumie, 50,
                UiSkin.Default,
                t => new ThemePalette(t, "#F1EAD9",
                    new[] { "#1B1B1B", "#4A4A4A", "#6B6B6B" }, "#D7381F",
                    "#F1EAD9", "#1B1B1B", 0.50, 0.0),
                HR.Core.Backdrop.SumiE),

            new ThemeDefinition(Theme.Ocean, 75,
                new UiSkin(0.37, 2.0, PressKind.Ripple, KnobShape.Round),
                t => new ThemePalette(t, "#03161F",
                    new[] { "#3DE8D0", "#5AB8FF", "#7A7CFF" }, "#FFD6A5",
                    "#03161F", "#D6F5F2", 0.55, 0.45,
                    shimmerSeconds: 3.6, shimmerDepth: 0.12),
                HR.Core.Backdrop.DeepOcean),

            new ThemeDefinition(Theme.Bauhaus, 100,
                new UiSkin(0.0, 3.0, PressKind.Sink, KnobShape.Square, hardShadow: 6.0),
                t => new ThemePalette(t, "#F2E9DC",
                    new[] { "#D62828", "#1E40AF", "#111111" }, "#111111",
                    "#F2E9DC", "#111111", 0.50, 0.0),
                HR.Core.Backdrop.BauhausShapes),

            new ThemeDefinition(Theme.Crt, 150,
                new UiSkin(0.06, 3.0, PressKind.Flash, KnobShape.Square),
                t => new ThemePalette(t, "#020A04",
                    new[] { "#4DFF7A", "#2BBF55", "#8CFFA8" }, "#FFB000",
                    "#020A04", "#B8FFC9", 0.50, 0.35),
                HR.Core.Backdrop.RetroCrt),

            new ThemeDefinition(Theme.Ember, NeverByScore,
                new UiSkin(0.15, 3.0, PressKind.Flash, KnobShape.Round),
                t => new ThemePalette(t, "#140604",
                    new[] { "#FF7A1A", "#FFB02E", "#E8431F" }, "#FFF4D9",
                    "#140604", "#FFE4CC", 0.50, 0.70,
                    trailHot: "#FFF4D9", trailCool: "#8A1403"),
                HR.Core.Backdrop.EmberSparks,
                selectable: false),
        };

        public static bool TryGet(Theme theme, out ThemeDefinition definition)
        {
            foreach (var row in Rows)
            {
                if (row.Theme != theme) continue;
                definition = row;
                return true;
            }

            definition = null;
            return false;
        }

        public static ThemeDefinition Get(Theme theme) =>
            TryGet(theme, out var definition)
                ? definition
                : throw new ArgumentOutOfRangeException(nameof(theme));

        public static Theme FamilyOf(Theme theme) => Get(theme).Family;

        public static bool HasVariants(Theme family)
        {
            int count = 0;
            foreach (var row in Rows)
                if (row.Family == family) count++;
            return count > 1;
        }

        public static List<Theme> VariantsOf(Theme family)
        {
            var variants = new List<Theme>();
            foreach (var row in Rows)
                if (row.Family == family) variants.Add(row.Theme);
            return variants;
        }

        public static Theme[] Every()
        {
            var every = new Theme[Rows.Length];
            for (int i = 0; i < Rows.Length; i++) every[i] = Rows[i].Theme;
            return every;
        }

        public static Theme[] Cards()
        {
            var cards = new List<Theme>();
            foreach (var row in Rows)
                if (row.Selectable && row.Family == row.Theme) cards.Add(row.Theme);
            return cards.ToArray();
        }
    }
}

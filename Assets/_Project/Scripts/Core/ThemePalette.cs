using System;
using System.Collections.Generic;

namespace HR.Core
{
    public sealed class ThemePalette
    {
        public readonly Theme Theme;
        public readonly Rgb Background;
        public readonly Rgb[] RingColours;
        public readonly Rgb Ball;

        public readonly Rgb BallOutline;

        public readonly Rgb Ui;

        public readonly double ShimmerSeconds;

        public readonly double ShimmerDepth;

        public const double MinShimmerSeconds = 1.2;

        public Rgb Surface => MixUntilVisible(0.14, SurfaceVisible);

        public Rgb SurfaceText => Ui;

        public Rgb Outline => MixUntilVisible(0.45, SurfaceVisible);

        public Rgb Accent => RingColourAt(0);

        public Rgb AccentText =>
            Contrast.Ratio(Background, Accent) >= Contrast.Ratio(Ui, Accent) ? Background : Ui;

        public Rgb TrackOff => MixUntilVisible(0.22, SurfaceVisible);

        public Rgb TrackOn => Accent;

        public bool IsDark => Contrast.Luminance(Background) < 0.5;

        Rgb MixUntilVisible(double from, double floor)
        {
            const double Ceiling = 0.5;
            const double Step = 0.02;

            for (double amount = from; amount <= Ceiling; amount += Step)
            {
                var candidate = Rgb.Mix(Background, Ui, amount);
                if (Contrast.Ratio(candidate, Background) >= floor) return candidate;
            }

            return Rgb.Mix(Background, Ui, Ceiling);
        }

        public const double SurfaceVisible = 1.25;

        public const double LargeTextRequired = 3.0;

        public readonly double DepthFade;

        public readonly double Glow;

        public readonly Rgb TrailHot;

        public readonly Rgb TrailCool;

        public ThemePalette(Theme theme, string background, string[] ringColours, string ball,
                            string ballOutline, string ui, double depthFade, double glow,
                            double shimmerSeconds = 0.0, double shimmerDepth = 0.0,
                            string trailHot = null, string trailCool = null)
        {
            ShimmerSeconds = shimmerSeconds;
            ShimmerDepth = shimmerDepth;
            if (ringColours == null || ringColours.Length == 0)
                throw new ArgumentException("a theme needs at least one ring colour", nameof(ringColours));

            Theme = theme;
            Background = Rgb.Parse(background);
            RingColours = Array.ConvertAll(ringColours, Rgb.Parse);
            Ball = Rgb.Parse(ball);
            BallOutline = Rgb.Parse(ballOutline);
            Ui = Rgb.Parse(ui);
            DepthFade = depthFade;
            Glow = glow;
            TrailHot = trailHot != null ? Rgb.Parse(trailHot) : Ball;
            TrailCool = trailCool != null ? Rgb.Parse(trailCool) : RingColours[0];
        }

        public Rgb RingColourAt(int index) =>
            RingColours[((index % RingColours.Length) + RingColours.Length) % RingColours.Length];

        public List<string> Validate()
        {
            var problems = new List<string>();

            double ballOnBackground = Contrast.Ratio(Ball, Background);
            if (ballOnBackground < Contrast.Required)
                problems.Add($"ball on background is {ballOnBackground:F2}, needs {Contrast.Required:F1}");

            for (int i = 0; i < RingColours.Length; i++)
            {
                double ringOnBackground = Contrast.Ratio(RingColours[i], Background);
                if (ringOnBackground < Contrast.Required)
                    problems.Add($"ring {i} ({RingColours[i]}) on background is {ringOnBackground:F2}, "
                                 + $"needs {Contrast.Required:F1}");

                if (!Contrast.BallReadsAgainstRing(Ball, RingColours[i], BallOutline))
                    problems.Add($"ball is lost against ring {i} ({RingColours[i]}): colour ratio "
                                 + $"{Contrast.Ratio(Ball, RingColours[i]):F2} and the outline "
                                 + $"{BallOutline} does not separate them either");
            }

            double uiOnBackground = Contrast.Ratio(Ui, Background);
            if (uiOnBackground < Contrast.Required)
                problems.Add($"interface on background is {uiOnBackground:F2}, needs {Contrast.Required:F1}");

            return problems;
        }

        public static ThemePalette For(Theme theme) => ThemeCatalog.Get(theme).Palette();

        public static Theme[] All => ThemeCatalog.Cards();

        public static Theme[] Every => ThemeCatalog.Every();
    }
}

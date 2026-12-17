using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using HR.Core;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace HR.Editor
{
    public static class BalanceReport
    {
        public const int RunsPerLevel = 5000;
        const int MaxRings = 300;
        static string RawPath => Path.Combine(ArtifactPaths.Benchmarks, "balance-raw.csv");
        static string CurvePath => Path.Combine(ArtifactPaths.Benchmarks, "balance-curve.csv");

        [MenuItem("Hypnotic Rings/Benchmarks/Balance sweep")]
        public static void RunFromMenu() => Run();

        public static void CIRun()
        {
            try { Run(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogError($"[HR] balance sweep failed: {e}"); EditorApplication.Exit(1); }
        }

        public static void Run()
        {
            var config = ConfigBuilder.Load();
            var settings = config.ToSettings();
            var curve = new DifficultyCurve(settings);
            var simulator = new BalanceSimulator(settings, curve);

            Directory.CreateDirectory(ArtifactPaths.Benchmarks);
            WriteCurve(curve, settings);

            var ci = CultureInfo.InvariantCulture;
            var raw = new StringBuilder();
            raw.AppendLine("level,seed,score,clamped,ended_on_time");

            var watch = Stopwatch.StartNew();
            foreach (string level in new[] { "weak", "medium", "strong" })
            {
                int total = 0, min = int.MaxValue, max = 0, clampedRuns = 0;

                for (int i = 0; i < RunsPerLevel; i++)
                {
                    var bot = MakeBot(level, i);
                    var result = simulator.Run(bot, seed: i, maxRings: MaxRings);

                    raw.AppendLine($"{level},{result.Seed},{result.Score},{result.ClampedRings},"
                                   + $"{(result.EndedOnTime ? 1 : 0)}");

                    total += result.Score;
                    if (result.Score < min) min = result.Score;
                    if (result.Score > max) max = result.Score;
                    if (result.ClampedRings > 0) clampedRuns++;
                }

                Debug.Log($"[HR] balance {level}: mean {(double)total / RunsPerLevel:F1}, "
                          + $"min {min}, max {max}, runs needing a clamp {clampedRuns}");
            }
            watch.Stop();

            File.WriteAllText(RawPath, raw.ToString());
            Debug.Log($"[HR] balance sweep: {RunsPerLevel} runs x 3 levels in "
                      + $"{watch.Elapsed.TotalSeconds.ToString("F1", ci)}s -> {RawPath}");
        }

        static BotBrain MakeBot(string level, int seed)
        {
            switch (level)
            {
                case "weak": return BotBrain.Weak(seed);
                case "medium": return BotBrain.Medium(seed);
                case "strong": return BotBrain.Strong(seed);
                default: throw new ArgumentOutOfRangeException(nameof(level), level, null);
            }
        }

        static void WriteCurve(DifficultyCurve curve, in TunnelSettings settings)
        {
            var sb = new StringBuilder();
            sb.AppendLine("ring,compression,gap_width,auto_spin,time_budget,spin_ceiling");

            var ci = CultureInfo.InvariantCulture;
            for (int n = 0; n <= 120; n++)
            {
                double budget = curve.TimeBudgetAt(n);
                double ceiling = TunnelMath.MaxReachableSpinDeg(settings.ComfortSpinDeg, budget);
                sb.AppendLine(string.Join(",",
                    n.ToString(ci),
                    curve.CompressionSpeedAt(n).ToString("F4", ci),
                    curve.GapArcWidthAt(n).ToString("F4", ci),
                    curve.AutoSpinAt(n).ToString("F4", ci),
                    budget.ToString("F4", ci),
                    ceiling.ToString("F4", ci)));
            }

            File.WriteAllText(CurvePath, sb.ToString());
        }
    }
}

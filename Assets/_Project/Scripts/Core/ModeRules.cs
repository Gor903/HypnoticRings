using System;

namespace HR.Core
{
    public sealed class ModeRules
    {
        public static readonly ModeRules Normal = new ModeRules(
            GameMode.Normal, "hint.swipe", runTheme: null, awardsThemes: true,
            touchAllowance: null, unlockBest: 0,
            save => save.bestScore, (save, best) => save.bestScore = best,
            save => save.hintSeen, save => save.hintSeen = true);

        public static readonly ModeRules Hardcore = new ModeRules(
            GameMode.Hardcore, "hardcore.hint", runTheme: Theme.Ember, awardsThemes: false,
            touchAllowance: 1, unlockBest: 30,
            save => save.hardcoreBest, (save, best) => save.hardcoreBest = best,
            save => save.hardcoreHintSeen, save => save.hardcoreHintSeen = true);

        public static ModeRules For(GameMode mode) =>
            mode == GameMode.Hardcore ? Hardcore : Normal;

        public const int FreeRingIndex = 0;

        readonly Func<SaveData, int> _best;
        readonly Action<SaveData, int> _setBest;
        readonly Func<SaveData, bool> _hintSeen;
        readonly Action<SaveData> _markHintSeen;

        ModeRules(GameMode mode, string hintKey, Theme? runTheme, bool awardsThemes,
                  int? touchAllowance, int unlockBest,
                  Func<SaveData, int> best, Action<SaveData, int> setBest,
                  Func<SaveData, bool> hintSeen, Action<SaveData> markHintSeen)
        {
            Mode = mode;
            HintKey = hintKey;
            RunTheme = runTheme;
            AwardsThemes = awardsThemes;
            TouchAllowance = touchAllowance;
            UnlockBest = unlockBest;
            _best = best;
            _setBest = setBest;
            _hintSeen = hintSeen;
            _markHintSeen = markHintSeen;
        }

        public GameMode Mode { get; }

        public string HintKey { get; }

        public Theme? RunTheme { get; }

        public bool AwardsThemes { get; }

        public int? TouchAllowance { get; }

        public int UnlockBest { get; }

        public bool IsOpen(int normalBest) => normalBest >= UnlockBest;

        public int BestIn(SaveData save) => _best(save);

        public void RaiseBest(SaveData save, int score)
        {
            if (score > _best(save)) _setBest(save, score);
        }

        public bool HintSeen(SaveData save) => _hintSeen(save);

        public void MarkHintSeen(SaveData save) => _markHintSeen(save);

        public Theme LookFor(GameState state, Theme chosen) =>
            RunTheme.HasValue && GameStateMachine.IsInRun(state) ? RunTheme.Value : chosen;

        public TouchOutcome Judge(int touches, int ringIndex)
        {
            if (!TouchAllowance.HasValue || ringIndex == FreeRingIndex) return TouchOutcome.None;
            if (touches == TouchAllowance.Value) return TouchOutcome.Warn;
            return touches > TouchAllowance.Value ? TouchOutcome.Kill : TouchOutcome.None;
        }
    }

    public enum TouchOutcome
    {
        None,
        Warn,
        Kill,
    }
}

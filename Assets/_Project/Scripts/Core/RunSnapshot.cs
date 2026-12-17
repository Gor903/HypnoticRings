namespace HR.Core
{
    public readonly struct RunSnapshot
    {
        public const int ContinuesPerRun = 1;

        public readonly int Score;
        public readonly GameMode Mode;
        public readonly int ContinuesUsed;

        public RunSnapshot(int score, GameMode mode, int continuesUsed)
        {
            Score = score;
            Mode = mode;
            ContinuesUsed = continuesUsed;
        }

        public bool CanContinue => ContinuesUsed < ContinuesPerRun;

        public RunSnapshot Spent() => new RunSnapshot(Score, Mode, ContinuesUsed + 1);
    }
}

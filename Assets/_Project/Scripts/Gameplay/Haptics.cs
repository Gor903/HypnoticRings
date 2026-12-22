namespace HR.Gameplay
{
    public sealed class Haptics
    {
        public interface IDriver
        {
            void Buzz(int milliseconds);
        }

        public sealed class Silent : IDriver
        {
            public int Calls { get; private set; }
            public int LastMilliseconds { get; private set; } = -1;

            public void Buzz(int milliseconds)
            {
                Calls++;
                LastMilliseconds = milliseconds;
            }
        }

        readonly int _passMs;
        readonly int _loseMs;

        public IDriver Driver { get; set; }

        public bool Enabled { get; set; } = true;

        public Haptics(int passMilliseconds, int loseMilliseconds, IDriver driver = null)
        {
            _passMs = passMilliseconds;
            _loseMs = loseMilliseconds;
            Driver = driver ?? new Silent();
        }

        public void Pass() => Buzz(_passMs);
        public void Lose() => Buzz(_loseMs);

        void Buzz(int milliseconds)
        {
            if (!Enabled || milliseconds <= 0 || Driver == null) return;
            Driver.Buzz(milliseconds);
        }
    }
}

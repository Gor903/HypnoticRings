using HR.Core;
using NUnit.Framework;

namespace HR.Tests.EditMode
{
    public sealed class ModeRulesTests
    {
        [Test]
        public void Normal_mode_never_judges_a_touch()
        {
            for (int touches = 0; touches < 5; touches++)
                Assert.AreEqual(TouchOutcome.None, ModeRules.Normal.Judge(touches, 7));
        }

        [Test]
        public void Hardcore_warns_on_the_allowance_and_kills_past_it()
        {
            var rules = ModeRules.Hardcore;
            int allowance = rules.TouchAllowance.Value;

            Assert.AreEqual(TouchOutcome.None, rules.Judge(allowance - 1, 3));
            Assert.AreEqual(TouchOutcome.Warn, rules.Judge(allowance, 3));
            Assert.AreEqual(TouchOutcome.Kill, rules.Judge(allowance + 1, 3));
        }

        [Test]
        public void The_first_ring_is_free_in_hardcore()
        {
            var rules = ModeRules.Hardcore;
            Assert.AreEqual(TouchOutcome.None, rules.Judge(5, ModeRules.FreeRingIndex));
        }

        [Test]
        public void Each_mode_keeps_its_own_record()
        {
            var save = SaveData.Defaults();
            ModeRules.Normal.RaiseBest(save, 40);
            ModeRules.Hardcore.RaiseBest(save, 12);
            ModeRules.Hardcore.RaiseBest(save, 9);

            Assert.AreEqual(40, save.bestScore);
            Assert.AreEqual(12, save.hardcoreBest);
            Assert.AreEqual(12, ModeRules.Hardcore.BestIn(save));
        }

        [Test]
        public void Each_mode_keeps_its_own_hint_flag()
        {
            var save = SaveData.Defaults();
            ModeRules.Hardcore.MarkHintSeen(save);

            Assert.IsTrue(ModeRules.Hardcore.HintSeen(save));
            Assert.IsFalse(ModeRules.Normal.HintSeen(save));
        }

        [Test]
        public void Hardcore_forces_ember_only_inside_a_run()
        {
            Assert.AreEqual(Theme.Ember, ModeRules.Hardcore.LookFor(GameState.Playing, Theme.MinimalLight));
            Assert.AreEqual(Theme.MinimalLight, ModeRules.Hardcore.LookFor(GameState.Menu, Theme.MinimalLight));
            Assert.AreEqual(Theme.MinimalLight, ModeRules.Normal.LookFor(GameState.Playing, Theme.MinimalLight));
        }

        [Test]
        public void Hardcore_opens_at_its_unlock_best()
        {
            var rules = ModeRules.Hardcore;
            Assert.IsFalse(rules.IsOpen(rules.UnlockBest - 1));
            Assert.IsTrue(rules.IsOpen(rules.UnlockBest));
        }
    }
}

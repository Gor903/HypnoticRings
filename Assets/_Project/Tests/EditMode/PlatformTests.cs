using System.Collections.Generic;
using HR.Ads;
using HR.Editor;
using HR.Gameplay;
using NUnit.Framework;

namespace HR.Tests.EditMode
{
    public class PlatformTests
    {
        static Dictionary<string, string> Live(AdIds ids) => new Dictionary<string, string>
        {
            [ids.AppVariable] = "ca-app-pub-1~1",
            [ids.RewardedVariable] = "ca-app-pub-1/2",
            [ids.MrecVariable] = "ca-app-pub-1/3",
        };

        static List<string> Problems(AdIds ids, Dictionary<string, string> values) =>
            ids.Problems(name => values.TryGetValue(name, out string value) ? value : null);

        [Test]
        public void The_two_platforms_share_no_ad_id_and_no_variable()
        {
            var a = AdIds.Android;
            var i = AdIds.Ios;
            var all = new HashSet<string>
            {
                a.TestApp, a.TestRewarded, a.TestMrec, i.TestApp, i.TestRewarded, i.TestMrec,
                a.AppVariable, a.RewardedVariable, a.MrecVariable,
                i.AppVariable, i.RewardedVariable, i.MrecVariable,
            };
            Assert.AreEqual(12, all.Count);
        }

        [Test]
        public void A_full_set_of_live_ids_passes() =>
            Assert.IsEmpty(Problems(AdIds.Ios, Live(AdIds.Ios)));

        [Test]
        public void Missing_test_and_malformed_ids_are_each_named()
        {
            var ids = AdIds.Android;
            Assert.AreEqual(3, Problems(ids, new Dictionary<string, string>()).Count);

            var values = Live(ids);
            values[ids.RewardedVariable] = ids.TestRewarded;
            values[ids.MrecVariable] = values[ids.AppVariable];
            var problems = Problems(ids, values);
            Assert.AreEqual(2, problems.Count);
            StringAssert.Contains(ids.RewardedVariable, problems[0]);
            StringAssert.Contains(ids.MrecVariable, problems[1]);
        }

        [Test]
        public void The_repository_carries_no_live_ad_unit()
        {
            var config = ConfigBuilder.EnsureAdsConfig();
            Assert.IsTrue(config.useTestUnits);
            Assert.IsEmpty(config.rewardedUnitId);
            Assert.IsEmpty(config.mrecUnitId);
            StringAssert.StartsWith("https://", config.privacyPolicyUrl);
        }

        [Test]
        public void An_iphone_tap_is_as_strong_as_the_android_one_is_long()
        {
            var driver = new IosHaptics(60);
            Assert.AreEqual(1f, driver.IntensityFor(60));
            Assert.AreEqual(1f / 3f, driver.IntensityFor(20), 1e-6f);
            Assert.AreEqual(1f, driver.IntensityFor(500));
            Assert.AreEqual(0f, driver.IntensityFor(0));
        }
    }
}

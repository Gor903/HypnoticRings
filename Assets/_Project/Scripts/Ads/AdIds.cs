using System;
using System.Collections.Generic;

namespace HR.Ads
{
    public sealed class AdIds
    {
        const string TestPublisher = "ca-app-pub-3940256099942544";
        const string LivePrefix = "ca-app-pub-";

        public static readonly AdIds Android = new AdIds("HYPNOTICRINGS_ADMOB_",
            TestPublisher + "~3347511713",
            TestPublisher + "/5224354917",
            TestPublisher + "/6300978111");

        public static readonly AdIds Ios = new AdIds("HYPNOTICRINGS_ADMOB_IOS_",
            TestPublisher + "~1458002511",
            TestPublisher + "/1712485313",
            TestPublisher + "/2934735716");

#if UNITY_IOS
        public static AdIds Current => Ios;
#else
        public static AdIds Current => Android;
#endif

        public readonly string AppVariable;
        public readonly string RewardedVariable;
        public readonly string MrecVariable;

        public readonly string TestApp;
        public readonly string TestRewarded;
        public readonly string TestMrec;

        AdIds(string prefix, string testApp, string testRewarded, string testMrec)
        {
            AppVariable = prefix + "APP_ID";
            RewardedVariable = prefix + "REWARDED_CONTINUE_ID";
            MrecVariable = prefix + "MREC_ID";
            TestApp = testApp;
            TestRewarded = testRewarded;
            TestMrec = testMrec;
        }

        public List<string> Problems(Func<string, string> environment)
        {
            var problems = new List<string>();
            Check(AppVariable, '~');
            Check(RewardedVariable, '/');
            Check(MrecVariable, '/');
            return problems;

            void Check(string variable, char separator)
            {
                string value = environment(variable)?.Trim();
                if (string.IsNullOrEmpty(value))
                    problems.Add($"{variable} is not set; the build has no live ad id.");
                else if (value.StartsWith(TestPublisher, StringComparison.Ordinal))
                    problems.Add($"{variable} is one of Google's test ids.");
                else if (!value.StartsWith(LivePrefix, StringComparison.Ordinal)
                         || value.IndexOf(separator) < 0)
                    problems.Add($"{variable} is not a '{LivePrefix}…{separator}…' id.");
            }
        }
    }
}

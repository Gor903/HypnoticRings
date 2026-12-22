using HR.Ads;
using HR.Core;
using HR.Gameplay;

namespace HR.App
{
    public static class PlatformServices
    {
#if UNITY_IOS && !UNITY_EDITOR
        public static bool BackLeavesTheApp => false;
#else
        public static bool BackLeavesTheApp => true;
#endif

        public static IAdService Ads(AdsConfig config)
        {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            return new GoogleAdService(config);
#else
            return new NullAdService();
#endif
        }

        public static Haptics.IDriver HapticsDriver(int fullStrengthMilliseconds)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            return new AndroidHaptics();
#elif UNITY_IOS && !UNITY_EDITOR
            return new IosHaptics(fullStrengthMilliseconds);
#else
            return new Haptics.Silent();
#endif
        }
    }
}

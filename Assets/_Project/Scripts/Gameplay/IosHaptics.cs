using System;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace HR.Gameplay
{
    public sealed class IosHaptics : Haptics.IDriver
    {
        readonly int _fullStrengthMs;

        public IosHaptics(int fullStrengthMilliseconds) =>
            _fullStrengthMs = Math.Max(1, fullStrengthMilliseconds);

        public float IntensityFor(int milliseconds) =>
            Math.Min(1f, Math.Max(0f, milliseconds / (float)_fullStrengthMs));

        public void Buzz(int milliseconds) => Impact(IntensityFor(milliseconds));

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")]
        static extern void HRHapticImpact(float intensity);

        static void Impact(float intensity) => HRHapticImpact(intensity);
#else
        static void Impact(float intensity) { }
#endif
    }
}

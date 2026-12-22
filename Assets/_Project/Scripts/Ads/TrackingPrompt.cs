using System;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace HR.Ads
{
    public static class TrackingPrompt
    {
#if UNITY_IOS && !UNITY_EDITOR
        delegate void Answered();

        [DllImport("__Internal")]
        static extern void HRRequestTracking(Answered answered);

        static Action _done;

        [AOT.MonoPInvokeCallback(typeof(Answered))]
        static void OnAnswered()
        {
            var done = _done;
            _done = null;
            done?.Invoke();
        }

        public static void Ask(Action done)
        {
            _done = done;
            HRRequestTracking(OnAnswered);
        }
#else
        public static void Ask(Action done) => done?.Invoke();
#endif
    }
}

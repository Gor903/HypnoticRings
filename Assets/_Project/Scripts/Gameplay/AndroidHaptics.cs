using UnityEngine;

namespace HR.Gameplay
{
    public sealed class AndroidHaptics : Haptics.IDriver
    {
        AndroidJavaObject _vibrator;
        bool _looked;

        public void Buzz(int milliseconds)
        {
            var vibrator = Resolve();
            if (vibrator == null) return;

            using (var effects = new AndroidJavaClass("android.os.VibrationEffect"))
            {
                var effect = effects.CallStatic<AndroidJavaObject>(
                    "createOneShot", (long)milliseconds, -1);
                vibrator.Call("vibrate", effect);
            }
        }

        AndroidJavaObject Resolve()
        {
            if (_looked) return _vibrator;
            _looked = true;

            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            {
                _vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
            }

            return _vibrator;
        }
    }
}

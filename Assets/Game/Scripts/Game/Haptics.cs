using System;
using UnityEngine;

namespace SevenDawns
{
    /// <summary>Short vibrations for a hit and a miss. Does nothing in the Editor or on desktop.</summary>
    public static class Haptics
    {
        public static bool Enabled => ProfileStore.Current.haptics;

        public static void Hit() => Buzz(15);

        public static void Miss() => Buzz(60);

        static void Buzz(long milliseconds)
        {
            if (!Enabled) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                Vibrator().Call("vibrate", milliseconds);
            }
            catch (Exception)
            {
                Handheld.Vibrate();   // also what makes Unity add the VIBRATE permission
            }
#elif UNITY_IOS && !UNITY_EDITOR
            // iOS offers one fixed buzz through this call, so it is kept for misses only.
            if (milliseconds >= 40) Handheld.Vibrate();
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject vibrator;

        static AndroidJavaObject Vibrator()
        {
            if (vibrator != null) return vibrator;
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
            return vibrator;
        }
#endif
    }
}

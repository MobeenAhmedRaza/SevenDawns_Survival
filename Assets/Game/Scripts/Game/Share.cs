using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace SevenDawns
{
    /// <summary>Opens the phone's own share sheet with a line about the game and a link to its store page.</summary>
    static class Share
    {
        // The number in the App Store link, known once the app has been created in App Store Connect.
        // Until it is filled in, the iPhone message has no link.
        const string AppStoreId = "";

        public static string Link
        {
            get
            {
#if UNITY_IOS
                if (AppStoreId.Length == 0) return "";
                return "https://apps.apple.com/app/id" + AppStoreId;
#else
                return "https://play.google.com/store/apps/details?id=" + Application.identifier;
#endif
            }
        }

        public static string Message => Loc.T("I'm playing Last Haven. Seven days, one shelter: can you keep the light on?");

        /// <summary>Returns false where there is no share sheet. The message is then on the clipboard instead.</summary>
        public static bool Game()
        {
            Services.Track("share");
#if UNITY_ANDROID && !UNITY_EDITOR
            using (var intentClass = new AndroidJavaClass("android.content.Intent"))
            using (var intent = new AndroidJavaObject("android.content.Intent", intentClass.GetStatic<string>("ACTION_SEND")))
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            {
                intent.Call<AndroidJavaObject>("setType", "text/plain").Dispose();
                intent.Call<AndroidJavaObject>("putExtra", intentClass.GetStatic<string>("EXTRA_TEXT"), Message + "\n" + Link).Dispose();
                using (var chooser = intentClass.CallStatic<AndroidJavaObject>("createChooser", intent, Application.productName))
                    activity.Call("startActivity", chooser);
            }
            return true;
#elif UNITY_IOS && !UNITY_EDITOR
            LastHavenShare(Message, Link);
            return true;
#else
            GUIUtility.systemCopyBuffer = (Message + "\n" + Link).Trim();
            return false;
#endif
        }

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")]
        static extern void LastHavenShare(string text, string link);
#endif
    }
}

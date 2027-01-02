using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace SevenDawns
{
    /// <summary>
    /// What belongs to the player rather than to one run: settings, endings found, tokens and
    /// purchases. Kept in its own file so starting a new game never wipes it.
    /// </summary>
    [Serializable]
    public class Profile
    {
        public const int CurrentVersion = 1;

        public int version = CurrentVersion;

        // Settings
        public bool music = true;
        public bool sound = true;
        public bool haptics = true;
        public int textSize = 1;                 // 0 small, 1 normal, 2 large

        public bool easyMinigames;               // more time in every minigame
        public bool calmScreen;                  // no shake, flicker or flash
        public string language = "en";

        // Progress across runs
        public List<string> endings = new List<string>();
        public List<string> minigameFails = new List<string>();   // one entry per failed try, by node id

        // Tokens, purchases and the wait before later chapters
        public int tokens;
        public bool welcomed;                    // set once the starting tokens are given
        public bool removeAds;
        public List<string> purchases = new List<string>();      // one-time products owned
        public List<string> openChapters = new List<string>();   // chapters whose wait is over for good
        public string gateChapter;               // the chapter being waited for
        public long gateReadyAt;                 // when its wait ends, in seconds since 1970

        // Privacy: see Consent and AgeBand
        public int consent;
        public int ageBand;

        /// <summary>Keeps the age group. Only adults are asked about play data and personal ads; for the rest both are off.</summary>
        public void SetAge(int band)
        {
            ageBand = band;
            if (band != AgeBand.Adult) consent = Consent.Declined;
        }

        public int FailsAt(string nodeId) => minigameFails.FindAll(id => id == nodeId).Count;

        public bool HasEnding(string id) => endings.Contains(id);

        /// <summary>Returns true the first time an ending is found.</summary>
        public bool AddEnding(string id)
        {
            if (string.IsNullOrEmpty(id) || endings.Contains(id)) return false;
            endings.Add(id);
            return true;
        }
    }

    /// <summary>Loads and saves the profile. One copy is shared by the whole game.</summary>
    public static class ProfileStore
    {
        const string FileName = "profile.json";

        static Profile current;

        public static Profile Current => current ?? (current = Load());

        /// <summary>Tests swap in a profile of their own; null goes back to the file.</summary>
        public static void Use(Profile profile) => current = profile;

        public static string ToJson(Profile profile) => JsonUtility.ToJson(profile);

        /// <summary>Unreadable text gives a fresh profile: settings are never worth blocking the game for.</summary>
        public static Profile FromJson(string json) => Parse(json) ?? new Profile();

        /// <summary>Returns null for text that is not a profile this version can read.</summary>
        public static Profile Parse(string json)
        {
            try
            {
                var profile = JsonUtility.FromJson<Profile>(json);
                if (profile == null || profile.version != Profile.CurrentVersion) return null;
                profile.endings = profile.endings ?? new List<string>();
                profile.minigameFails = profile.minigameFails ?? new List<string>();
                profile.purchases = profile.purchases ?? new List<string>();
                profile.openChapters = profile.openChapters ?? new List<string>();
                return profile;
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        public static void Save()
        {
            try
            {
                SafeFile.Write(PathOf(), ToJson(Current));
            }
            catch (IOException e)
            {
                Debug.LogWarning("Could not save the profile: " + e.Message);
            }
        }

        /// <summary>The profile, or the one before it if the newest file is damaged: tokens and purchases are worth keeping.</summary>
        static Profile Load()
        {
            foreach (var text in SafeFile.Read(PathOf()))
            {
                var profile = Parse(text);
                if (profile != null) return profile;
            }
            return new Profile();
        }

        /// <summary>Where the file is kept. Tests point this at a folder of their own.</summary>
        public static string Folder;

        static string PathOf() => Path.Combine(Folder ?? Application.persistentDataPath, FileName);
    }
}

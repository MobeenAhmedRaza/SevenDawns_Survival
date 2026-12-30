using System;
using System.IO;
using UnityEngine;

namespace SevenDawns
{
    /// <summary>
    /// One save slot, written as JSON every time the story enters a node, and one checkpoint,
    /// written at the start of each chapter for the retry after a game over.
    /// </summary>
    public static class SaveSystem
    {
        const string SaveFile = "save.json", CheckpointFile = "checkpoint.json";

        public static string ToJson(GameState state) => JsonUtility.ToJson(state);

        /// <summary>Returns null for text that is not a save this version can read.</summary>
        public static GameState FromJson(string json)
        {
            try
            {
                var state = JsonUtility.FromJson<GameState>(json);
                return state != null && state.version == GameState.CurrentVersion ? state : null;
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        public static void Save(GameState state) => Write(SaveFile, state);

        public static GameState Load() => Read(SaveFile);

        public static void SaveCheckpoint(GameState state) => Write(CheckpointFile, state);

        public static GameState LoadCheckpoint() => Read(CheckpointFile);

        public static void Delete()
        {
            SafeFile.Delete(PathOf(SaveFile));
            SafeFile.Delete(PathOf(CheckpointFile));
        }

        /// <summary>Where the files are kept. Tests point this at a folder of their own.</summary>
        public static string Folder;

        static string PathOf(string file) => Path.Combine(Folder ?? Application.persistentDataPath, file);

        static void Write(string file, GameState state) => SafeFile.Write(PathOf(file), ToJson(state));

        /// <summary>The save, or the one before it if the newest file is damaged.</summary>
        static GameState Read(string file)
        {
            foreach (var text in SafeFile.Read(PathOf(file)))
            {
                var state = FromJson(text);
                if (state != null) return state;
            }
            return null;
        }
    }
}

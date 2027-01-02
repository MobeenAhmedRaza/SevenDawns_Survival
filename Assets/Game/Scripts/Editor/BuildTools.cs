using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace SevenDawns.EditorTools
{
    /// <summary>The Seven Dawns menu: check the story data, play it by bot, build for a phone, clear the save.</summary>
    public static class BuildTools
    {
        const string Scene = "Assets/Game/Scenes/Game.unity";
        public const string ApkPath = "Builds/Android/SevenDawns.apk";
        public const string ResultKey = "SevenDawns.LastBuild";

        static readonly string[] Chapters = { "chapter1", "chapter2", "chapter3", "chapter4", "chapter5" };

        [MenuItem("Seven Dawns/Check Story Data")]
        public static void CheckStoryData() => Debug.Log(StoryReport());

        public static string StoryReport()
        {
            Balance.Current = null;
            var errors = new List<string>();
            foreach (var id in Chapters) errors.AddRange(StoryValidator.Validate(Chapter.Load(id)));
            errors.AddRange(StoryValidator.Validate(EventTable.Load()));
            errors.AddRange(StoryValidator.Validate(EndingTable.Load()));
            errors.AddRange(Shop.Validate(ShopCatalog.Load()));
            var art = ArtLibrary.Load();
            foreach (var id in Chapters)
                foreach (var picture in ArtLibrary.UsedBy(Chapter.Load(id)))
                    if (art == null || art.Find(picture) == null) errors.Add(id + ": no picture named " + picture + " in Assets/Art.");
            return errors.Count == 0 ? "Story data: no errors." : "Story data: " + errors.Count + " error(s)\n" + string.Join("\n", errors);
        }

        [MenuItem("Seven Dawns/Play 1000 Runs By Bot")]
        public static void PlayByBot()
        {
            Balance.Current = null;
            Debug.Log("Careless bot\n" + PlaythroughBot.Run(1000, 1, careful: false));
            Debug.Log("Careful first-time player\n" + PlaythroughBot.Run(1000, 5000, careful: true));
        }

        [MenuItem("Seven Dawns/Delete Save And Profile")]
        public static void DeleteSave()
        {
            SaveSystem.Delete();
            SafeFile.Delete(Path.Combine(Application.persistentDataPath, "profile.json"));
            ProfileStore.Use(null);
            PlayerPrefs.DeleteKey("stub_store_owned");
            Debug.Log("Save, checkpoint and profile deleted.");
        }

        [MenuItem("Seven Dawns/Build Android APK (development)")]
        public static void BuildAndroidDevelopment() => BuildAndroid(BuildOptions.Development);

        [MenuItem("Seven Dawns/Build Android APK (release)")]
        public static void BuildAndroidRelease()
        {
            Debug.LogWarning("This build shows Google's test ads, which earn nothing. Put the Android ad unit ids in AdMobAds.cs " +
                "and the Android app id in Assets/GoogleMobileAds/Resources/GoogleMobileAdsSettings, then remove this warning.");
            BuildAndroid(BuildOptions.None);
        }

        public static void BuildAndroid(BuildOptions options)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ApkPath));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { Scene },
                locationPathName = ApkPath,
                target = BuildTarget.Android,
                options = options,
            });
            var summary = report.summary;
            var size = File.Exists(ApkPath) ? new FileInfo(ApkPath).Length / (1024 * 1024) : 0;
            var result = summary.result + ": " + ApkPath + ", " + size + " MB, " +
                summary.totalErrors + " error(s), " + (int)summary.totalTime.TotalSeconds + " s";
            SessionState.SetString(ResultKey, result);
            if (summary.result == BuildResult.Succeeded) Debug.Log("Android build " + result);
            else Debug.LogError("Android build " + result);
        }

        /// <summary>
        /// Writes Resources/Text/ui_template.csv: every piece of interface text found in the scripts, with an
        /// empty translation beside it. Copy it to ui_&lt;language&gt;.csv and fill in the second column.
        /// </summary>
        [MenuItem("Seven Dawns/Write Translation Template")]
        public static void WriteTranslationTemplate()
        {
            var patterns = new[]
            {
                new Regex("Loc\\.T\\(\"((?:[^\"\\\\]|\\\\.)*)\""),
                new Regex("Ui\\.(?:Label|Heading|Button)\\(\"[^\"]*\",\\s*[^,]+,\\s*\"((?:[^\"\\\\]|\\\\.)*)\""),
                new Regex("\\?\\s*\"((?:[^\"\\\\]|\\\\.)*)\"\\s*:\\s*\"(?:[^\"\\\\]|\\\\.)*\""),
                new Regex("\\?\\s*\"(?:[^\"\\\\]|\\\\.)*\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\""),
                new Regex("(?:Flash|Toast)\\(\"((?:[^\"\\\\]|\\\\.)*)\""),
            };
            var found = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var file in Directory.GetFiles("Assets/Game/Scripts/Game", "*.cs", SearchOption.AllDirectories))
            {
                var source = File.ReadAllText(file);
                foreach (var pattern in patterns)
                    foreach (Match match in pattern.Matches(source))
                    {
                        var text = Regex.Unescape(match.Groups[1].Value);
                        // Colours, object names and other code strings are not for translators.
                        if (text.Length < 2 || text.StartsWith("#") || text.Contains("<") || text != text.Trim() || !Regex.IsMatch(text, "[A-Za-z]{2}")) continue;
                        if (Regex.IsMatch(text, "^[A-Z][a-z]+([A-Z][a-z]+)+$") || text.Contains("_")) continue;
                        found.Add(text);
                    }
            }

            var csv = new StringBuilder("# Interface text. Copy this file to ui_<language>.csv and write each translation in the second column.\n" +
                "# {0}, {1} stand for numbers or names and must stay in the translation.\n");
            foreach (var text in found) csv.Append(Loc.Row(text.Replace("\n", "\\n"))).Append('\n');
            Directory.CreateDirectory("Assets/Game/Resources/Text");
            File.WriteAllText("Assets/Game/Resources/Text/ui_template.csv", csv.ToString());
            AssetDatabase.Refresh();
            Debug.Log("Wrote " + found.Count + " texts to Assets/Game/Resources/Text/ui_template.csv");
        }
    }
}

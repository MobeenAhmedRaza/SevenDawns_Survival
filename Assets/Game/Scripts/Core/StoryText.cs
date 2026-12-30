using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace SevenDawns
{
    /// <summary>
    /// Caption markup: **keyword** is a highlight, !!keyword!! is danger, {name} is the player's name.
    /// </summary>
    public static class StoryText
    {
        public const string HighlightColor = "#FFD23F";
        public const string DangerColor = "#FF5A4F";

        static readonly Regex Highlight = new Regex(@"\*\*(.+?)\*\*");
        static readonly Regex Danger = new Regex(@"!!(.+?)!!");

        /// <summary>Text with TextMeshPro colour tags.</summary>
        public static string Rich(string text, GameState state)
        {
            text = Names(text, state);
            text = Highlight.Replace(text, "<color=" + HighlightColor + ">$1</color>");
            return Danger.Replace(text, "<color=" + DangerColor + ">$1</color>");
        }

        /// <summary>Text with the markup removed.</summary>
        public static string Plain(string text, GameState state)
        {
            text = Names(text, state);
            text = Highlight.Replace(text, "$1");
            return Danger.Replace(text, "$1");
        }

        static readonly string[] ShownStats = { "water", "food", "batteries", "medicine", "hope", "noise" };

        /// <summary>
        /// The cost and reward pills for a set of effects, such as "+14 Water". Written tags come
        /// first; the numbers are read from the effects, so they cannot drift from what happens.
        /// </summary>
        public static List<string> Tags(IEnumerable<string> written, IEnumerable<string> effects)
        {
            var tags = new List<string>(written ?? new string[0]);
            foreach (var effect in effects ?? new string[0])
            {
                var p = Effects.Split(effect);
                if (p.Length != 2 || System.Array.IndexOf(ShownStats, p[0]) < 0) continue;
                if (!Effects.TryNumber(p[1], out var delta) || delta == 0) continue;
                tags.Add((delta > 0 ? "+" : "") + delta + " " + char.ToUpperInvariant(p[0][0]) + p[0].Substring(1));
            }
            return tags;
        }

        static string Names(string text, GameState state) =>
            (text ?? "").Replace("{name}", state == null ? "" : state.playerName);
    }
}

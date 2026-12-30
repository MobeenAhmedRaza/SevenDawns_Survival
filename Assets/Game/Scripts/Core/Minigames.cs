using System;
using System.Collections.Generic;

namespace SevenDawns
{
    /// <summary>What a minigame hands back to the story when it ends.</summary>
    public class MinigameResult
    {
        public bool success;
        public int score;                                    // compared with each outcome's minScore
        public List<string> rewards = new List<string>();    // extra effects earned in play, such as "water +3"

        public MinigameResult() { }

        public MinigameResult(bool success, int score)
        {
            this.success = success;
            this.score = score;
        }
    }

    /// <summary>
    /// How story data talks to minigames. A minigame node lists its settings ("time 30",
    /// "quota_water $match3_quota") and its outcomes: options with a minScore, best first.
    /// </summary>
    public static class Minigames
    {
        /// <summary>The first outcome, in the order written, whose minScore the score reaches.</summary>
        public static Option Outcome(Node node, int score)
        {
            foreach (var option in node.options)
                if (score >= option.minScore) return option;
            return node.options[node.options.Count - 1];
        }

        /// <summary>A whole-number setting of a minigame node, or the fallback if it is not written.</summary>
        public static int Setting(Node node, string key, int fallback)
        {
            foreach (var setting in node.settings)
            {
                var p = Effects.Split(setting);
                if (p.Length != 2 || p[0] != key) continue;
                if (Effects.TryNumber(p[1], out var value)) return value;
                throw new FormatException("Bad setting: '" + setting + "'");
            }
            return fallback;
        }
    }
}

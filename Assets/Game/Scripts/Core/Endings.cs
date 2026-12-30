using System;
using System.Collections.Generic;
using UnityEngine;

namespace SevenDawns
{
    [Serializable]
    public class Ending
    {
        public string id;
        public string title;
        public string tone;            // one word shown under the title: "true ending", "bittersweet"
        public string art;             // placeholder art id, such as END_01
        public string text;            // the last lines
    }

    /// <summary>"This ending, if all of these hold." Rules are tried in the order written.</summary>
    [Serializable]
    public class EndingRule
    {
        public string ending;
        public List<string> conditions = new List<string>();
    }

    /// <summary>The endings and the rules that choose between them, from Resources/Story/endings.json.</summary>
    [Serializable]
    public class EndingTable
    {
        public List<Ending> endings = new List<Ending>();
        public List<EndingRule> rules = new List<EndingRule>();

        public Ending Find(string id) => endings.Find(e => e.id == id);

        /// <summary>The ending of the first rule whose conditions all hold, or null if none does.</summary>
        public Ending Pick(GameState state)
        {
            foreach (var rule in rules)
                if (Conditions.All(state, rule.conditions)) return Find(rule.ending);
            return null;
        }

        public static EndingTable FromJson(string json)
        {
            var table = JsonUtility.FromJson<EndingTable>(json) ?? new EndingTable();
            table.endings = table.endings ?? new List<Ending>();
            table.rules = table.rules ?? new List<EndingRule>();
            foreach (var rule in table.rules) rule.conditions = rule.conditions ?? new List<string>();
            return table;
        }

        public static EndingTable Load()
        {
            var asset = Loc.Story("endings");
            return asset == null ? new EndingTable() : FromJson(asset.text);
        }
    }
}

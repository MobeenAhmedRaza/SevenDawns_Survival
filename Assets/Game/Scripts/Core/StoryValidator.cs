using System;
using System.Collections.Generic;

namespace SevenDawns
{
    /// <summary>Finds mistakes in chapter data before a player does.</summary>
    public static class StoryValidator
    {
        public static List<string> Validate(Chapter chapter)
        {
            var errors = new List<string>();
            if (chapter == null) { errors.Add("Chapter did not load."); return errors; }

            var ids = new HashSet<string>();
            foreach (var node in chapter.nodes)
            {
                if (string.IsNullOrEmpty(node.id)) errors.Add("A node has no id.");
                else if (!ids.Add(node.id)) errors.Add("Duplicate node id '" + node.id + "'.");
            }
            if (!ids.Contains(chapter.start ?? "")) errors.Add("Start node '" + chapter.start + "' does not exist.");

            foreach (var node in chapter.nodes) CheckNode(node, ids, errors);

            foreach (var line in chapter.recap)
            {
                if (string.IsNullOrEmpty(line.text)) errors.Add("A recap line has no text.");
                CheckConditions(line.conditions, "Recap: ", errors);
            }

            foreach (var id in Unreachable(chapter)) errors.Add("Node '" + id + "' can never be reached.");
            return errors;
        }

        /// <summary>Checks the endings and the rules that choose between them.</summary>
        public static List<string> Validate(EndingTable table)
        {
            var errors = new List<string>();
            var ids = new HashSet<string>();
            foreach (var ending in table.endings)
            {
                if (string.IsNullOrEmpty(ending.id)) errors.Add("An ending has no id.");
                else if (!ids.Add(ending.id)) errors.Add("Duplicate ending id '" + ending.id + "'.");
                if (string.IsNullOrEmpty(ending.title)) errors.Add("Ending '" + ending.id + "' has no title.");
                if (string.IsNullOrEmpty(ending.text)) errors.Add("Ending '" + ending.id + "' has no text.");
            }

            var reachable = new HashSet<string>();
            for (var i = 0; i < table.rules.Count; i++)
            {
                var rule = table.rules[i];
                var where = "Ending rule " + (i + 1) + ": ";
                if (!ids.Contains(rule.ending ?? "")) errors.Add(where + "ending '" + rule.ending + "' does not exist.");
                CheckConditions(rule.conditions, where, errors);
                reachable.Add(rule.ending);
            }
            if (table.rules.Count == 0 || table.rules[table.rules.Count - 1].conditions.Count > 0)
                errors.Add("The last ending rule needs no conditions, so every run gets an ending.");
            foreach (var id in ids)
                if (!reachable.Contains(id)) errors.Add("No rule leads to ending '" + id + "'.");
            return errors;
        }

        /// <summary>Checks the random event table, the fail state texts and the balance sheet.</summary>
        public static List<string> Validate(EventTable table)
        {
            var errors = new List<string>();
            foreach (var key in Balance.RequiredKeys)
                if (!Balance.Current.Has(key)) errors.Add("The balance sheet has no '" + key + "'.");
            if (errors.Count > 0) return errors;   // the checks below need those numbers

            var ids = new HashSet<string>();
            foreach (var e in table.events)
            {
                var where = "Event '" + e.id + "': ";
                if (string.IsNullOrEmpty(e.id) || !ids.Add(e.id)) errors.Add(where + "id is missing or repeated.");
                if (string.IsNullOrEmpty(e.text)) errors.Add(where + "has no text.");
                if (e.weight < 1) errors.Add(where + "weight must be 1 or more.");
                CheckEffects(e.effects, where, errors);
                CheckConditions(e.conditions, where, errors);
            }

            foreach (var id in new[] { FailStates.Wasted, FailStates.Overrun })
            {
                var failure = table.FindFailure(id);
                if (failure == null || string.IsNullOrEmpty(failure.title) || string.IsNullOrEmpty(failure.text))
                    errors.Add("Fail state '" + id + "' needs a title and text.");
            }
            return errors;
        }

        static void CheckNode(Node node, HashSet<string> ids, List<string> errors)
        {
            var where = "Node '" + node.id + "': ";
            if (Array.IndexOf(NodeType.All, node.type) < 0) errors.Add(where + "unknown type '" + node.type + "'.");
            if (node.chance < 0f || node.chance > 1f) errors.Add(where + "chance must be between 0 and 1.");

            CheckEffects(node.effects, where, errors);
            CheckTarget(node.next, ids, where + "next", errors, optional: true);
            foreach (var branch in node.branches)
            {
                CheckConditions(branch.conditions, where, errors);
                CheckTarget(branch.next, ids, where + "branch", errors, optional: false);
            }

            var optionIds = new HashSet<string>();
            foreach (var option in node.options)
            {
                if (string.IsNullOrEmpty(option.id) || !optionIds.Add(option.id))
                    errors.Add(where + "option id '" + option.id + "' is missing or repeated.");
                CheckEffects(option.effects, where, errors);
                CheckConditions(option.conditions, where, errors);
                CheckTarget(option.next, ids, where + "option '" + option.id + "'", errors, optional: true);
                if (string.IsNullOrEmpty(option.next) && string.IsNullOrEmpty(node.next) && node.branches.Count == 0)
                    errors.Add(where + "option '" + option.id + "' leads nowhere.");
            }

            foreach (var fx in node.fx)
                if (Array.IndexOf(NodeFx.All, fx) < 0) errors.Add(where + "unknown fx '" + fx + "'.");

            foreach (var setting in node.settings)
            {
                var p = Effects.Split(setting);
                try
                {
                    if (p.Length != 2 || !Effects.TryNumber(p[1], out _)) errors.Add(where + "bad setting '" + setting + "'.");
                }
                catch (KeyNotFoundException e) { errors.Add(where + e.Message); }
            }

            if (node.type == NodeType.Minigame && node.options.Count > 0)
            {
                // Outcomes are tried in order, so they must run from the best score down to a catch-all.
                for (var i = 1; i < node.options.Count; i++)
                    if (node.options[i].minScore >= node.options[i - 1].minScore)
                        errors.Add(where + "outcomes must be listed from the highest minScore to the lowest.");
                if (node.options[node.options.Count - 1].minScore > 0)
                    errors.Add(where + "the last outcome needs minScore 0, so every score has an outcome.");
            }

            if (NodeType.HasOptions(node))
            {
                var needed = node.type == NodeType.Choice ? 2 : 1;
                if (node.options.Count < needed) errors.Add(where + "needs at least " + needed + " option(s).");
                if (node.timer > 0 && !optionIds.Contains(node.defaultOption ?? ""))
                    errors.Add(where + "a timed node needs a valid defaultOption.");
            }
            else if (!NodeType.IsTerminal(node.type) && string.IsNullOrEmpty(node.next) && node.branches.Count == 0)
            {
                errors.Add(where + "has no next node.");
            }
        }

        static void CheckTarget(string target, HashSet<string> ids, string where, List<string> errors, bool optional)
        {
            if (string.IsNullOrEmpty(target))
            {
                if (!optional) errors.Add(where + " has no target.");
            }
            else if (!ids.Contains(target))
            {
                errors.Add(where + " points to missing node '" + target + "'.");
            }
        }

        static void CheckEffects(List<string> effects, string where, List<string> errors)
        {
            foreach (var effect in effects)
            {
                try { Effects.Apply(GameState.NewGame(null), effect); }
                catch (Exception e) when (IsDataError(e)) { errors.Add(where + e.Message); }
            }
        }

        static void CheckConditions(List<string> conditions, string where, List<string> errors)
        {
            foreach (var condition in conditions)
            {
                try { Conditions.Check(GameState.NewGame(null), condition); }
                catch (Exception e) when (IsDataError(e)) { errors.Add(where + e.Message); }
            }
        }

        // A typo in an effect or condition, or a "$key" the balance sheet does not have.
        static bool IsDataError(Exception e) =>
            e is FormatException || e is ArgumentException || e is KeyNotFoundException;

        static List<string> Unreachable(Chapter chapter)
        {
            var seen = new HashSet<string>();
            var queue = new Queue<string>();
            queue.Enqueue(chapter.start);
            while (queue.Count > 0)
            {
                var node = chapter.Find(queue.Dequeue() ?? "");
                if (node == null || !seen.Add(node.id)) continue;
                queue.Enqueue(node.next);
                foreach (var branch in node.branches) queue.Enqueue(branch.next);
                foreach (var option in node.options) queue.Enqueue(option.next);
            }

            var missing = new List<string>();
            foreach (var node in chapter.nodes)
                if (!string.IsNullOrEmpty(node.id) && !seen.Contains(node.id)) missing.Add(node.id);
            return missing;
        }
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;

namespace SevenDawns
{
    /// <summary>One chapter of story, loaded from Resources/Story/&lt;id&gt;.json.</summary>
    [Serializable]
    public class Chapter
    {
        public string id;
        public int number;
        public string title;
        public string start;
        public string nextChapter;
        public List<Node> nodes = new List<Node>();
        public List<RecapLine> recap = new List<RecapLine>();   // shown on the chapter-complete screen

        public Node Find(string nodeId) => nodes.Find(n => n.id == nodeId);

        public static Chapter FromJson(string json)
        {
            var chapter = JsonUtility.FromJson<Chapter>(json);
            chapter?.Normalize();
            return chapter;
        }

        public static Chapter Load(string chapterId)
        {
            if (string.IsNullOrEmpty(chapterId)) return null;
            var asset = Loc.Story(chapterId);
            return asset == null ? null : FromJson(asset.text);
        }

        // Lists left out of the JSON must never be null for the code that walks them.
        void Normalize()
        {
            nodes = nodes ?? new List<Node>();
            recap = recap ?? new List<RecapLine>();
            foreach (var line in recap) line.conditions = line.conditions ?? new List<string>();
            foreach (var node in nodes)
            {
                node.characters = node.characters ?? new List<string>();
                node.lines = node.lines ?? new List<Line>();
                node.effects = node.effects ?? new List<string>();
                node.branches = node.branches ?? new List<Branch>();
                node.options = node.options ?? new List<Option>();
                node.settings = node.settings ?? new List<string>();
                node.fx = node.fx ?? new List<string>();
                foreach (var branch in node.branches)
                    branch.conditions = branch.conditions ?? new List<string>();
                foreach (var option in node.options)
                {
                    option.tags = option.tags ?? new List<string>();
                    option.conditions = option.conditions ?? new List<string>();
                    option.effects = option.effects ?? new List<string>();
                }
            }
        }
    }

    /// <summary>One line of the chapter recap, shown when its conditions hold: what the player did.</summary>
    [Serializable]
    public class RecapLine
    {
        public List<string> conditions = new List<string>();
        public string text;
    }

    /// <summary>Screen effects a node can ask for in its "fx" list.</summary>
    public static class NodeFx
    {
        public const string Shake = "shake";       // the screen jolts
        public const string Flicker = "flicker";   // the light stutters
        public const string Flash = "flash";       // one white flash

        public static readonly string[] All = { Shake, Flicker, Flash };
    }

    /// <summary>The random event table and the fail state texts, from Resources/Story/events.json.</summary>
    [Serializable]
    public class EventTable
    {
        public List<RandomEvent> events = new List<RandomEvent>();
        public List<FailState> failures = new List<FailState>();

        public RandomEvent FindEvent(string id) => events.Find(e => e.id == id);

        public FailState FindFailure(string id) => failures.Find(f => f.id == id);

        public static EventTable FromJson(string json)
        {
            var table = JsonUtility.FromJson<EventTable>(json) ?? new EventTable();
            table.events = table.events ?? new List<RandomEvent>();
            table.failures = table.failures ?? new List<FailState>();
            foreach (var e in table.events)
            {
                e.conditions = e.conditions ?? new List<string>();
                e.effects = e.effects ?? new List<string>();
            }
            return table;
        }

        public static EventTable Load()
        {
            var asset = Loc.Story("events");
            return asset == null ? new EventTable() : FromJson(asset.text);
        }

        /// <summary>
        /// Rolls for an event node. Returns null when the node's chance misses or nothing is eligible.
        /// An event is eligible once per run, and only while its conditions hold.
        /// </summary>
        public RandomEvent Pick(GameState state, Node node)
        {
            // Seed and roll count come from the save, so a resumed run rolls the same way.
            var random = new System.Random(GameState.Mix(state.seed, state.rolls));
            state.rolls++;
            if (node.chance > 0f && random.NextDouble() >= node.chance) return null;

            var open = events.FindAll(e => !state.seenEvents.Contains(e.id) && Conditions.All(state, e.conditions));
            var total = 0;
            foreach (var e in open) total += Math.Max(1, e.weight);
            if (total == 0) return null;

            var roll = random.Next(total);
            foreach (var e in open)
            {
                roll -= Math.Max(1, e.weight);
                if (roll < 0) return e;
            }
            return null;
        }


    }

    [Serializable]
    public class RandomEvent
    {
        public string id;
        public string text;
        public string background;
        public int weight = 1;         // relative chance against the other eligible events
        public List<string> conditions = new List<string>();
        public List<string> effects = new List<string>();
    }

    [Serializable]
    public class FailState
    {
        public string id;
        public string title;
        public string text;
    }

    public static class NodeType
    {
        public const string ChapterCard = "card";
        public const string Beat = "beat";
        public const string Chat = "chat";
        public const string Choice = "choice";
        public const string Minigame = "minigame";
        public const string Rations = "rations";
        public const string Event = "event";
        public const string Gate = "gate";         // never shown: applies its effects and moves on by its branches
        public const string ChapterEnd = "chapterEnd";
        public const string Ending = "ending";

        public static readonly string[] All =
            { ChapterCard, Beat, Chat, Choice, Minigame, Rations, Event, Gate, ChapterEnd, Ending };

        /// <summary>The player picks one of the node's options. A chat needs a pick only when it offers replies.</summary>
        public static bool HasOptions(Node node) =>
            node.type == Choice || node.type == Minigame || (node.type == Chat && node.options.Count > 0);

        /// <summary>Nothing follows inside this chapter.</summary>
        public static bool IsTerminal(string type) => type == ChapterEnd || type == Ending;
    }

    [Serializable]
    public class Node
    {
        public string id;
        public string type;

        // Presentation. Art ids are file names in Assets/Art.
        public string background;
        public List<string> characters = new List<string>();   // see CharacterLook
        public string speaker;
        public string text;
        public List<Line> lines = new List<Line>();   // chat only
        public List<string> fx = new List<string>();  // played on entering: "shake", "flicker", "flash"
        public string sfx;             // a sound played once on entering
        public string vo;              // voice-over clip for the caption
        public string view;            // how the screen is drawn: "peephole" (beat), "plan" (choice), "lock" (timing ring)

        // Flow. Effects are applied once, on entering the node.
        public List<string> effects = new List<string>();
        public List<Branch> branches = new List<Branch>();
        public string next;

        // Choice options, or the possible outcomes of a minigame.
        public List<Option> options = new List<Option>();
        public float timer;            // seconds; 0 means no time limit
        public string defaultOption;   // picked when the timer runs out
        public string minigame;        // which minigame to run: "match3", "timing_ring", "drag_drop"
        public string title;           // minigame banner
        public List<string> settings = new List<string>();   // minigame difficulty: "time 30", "hits $ring_hits"
        public float chance;           // event only: 0 to 1; 0 means an event always happens
        public string ending;          // ending only: a fixed ending id; left out, the rules in endings.json decide

        public Option FindOption(string optionId) => options.Find(o => o.id == optionId);
    }

    [Serializable]
    public class Line
    {
        public string speaker;
        public string text;
        public bool failed;            // a message of the player's that did not send
    }

    [Serializable]
    public class Branch
    {
        public List<string> conditions = new List<string>();
        public string next;
    }

    [Serializable]
    public class Option
    {
        public string id;
        public string title;
        public string subtitle;
        public List<string> tags = new List<string>();
        public List<string> conditions = new List<string>();
        public string lockedReason;
        public List<string> effects = new List<string>();
        public string next;
        public int minScore;           // minigame outcome: the lowest score that earns it
        public string icon;            // art id of the picture on a choice card; a BG_ id fills the card
    }
}

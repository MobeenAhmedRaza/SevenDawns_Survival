using System;
using System.Collections.Generic;

namespace SevenDawns
{
    [Serializable]
    public class Member
    {
        public const int MaxHealth = 3;   // 3 healthy, 2 weak, 1 critical, 0 dead

        public string id;
        public int health = MaxHealth;
        public int shortNights;
    }

    /// <summary>Everything a run needs to resume. This object is the save file.</summary>
    [Serializable]
    public class GameState
    {
        public const int CurrentVersion = 2;
        public const string Player = "elias";
        public const string Dog = "biscuit";
        public const int NameMaxLength = 16;

        public int version = CurrentVersion;
        public string playerName = "Elias";
        public string chapterId;
        public string nodeId;

        public int day = 1;
        public int hour;               // hour of the day, 0 to 23; the story moves it, not real time
        public int water;
        public int food;
        public int batteries;
        public int medicine;
        public int hope;
        public int noise;
        public int trust;              // Victor's trust

        public List<string> flags = new List<string>();
        public List<Member> party = new List<Member>();

        // Random events: the seed and roll count make a run repeatable from its save.
        public int seed;
        public int rolls;
        public List<string> seenEvents = new List<string>();
        public string eventId;         // the event showing on the current node, if any
        public string failure;         // set once the run is lost
        public int roll;               // the last "roll" effect, 0 to 99, for "roll < 50" conditions
        public string endingId;        // the ending reached, once the story is over
        public List<string> bought = new List<string>();   // shop purchases, as "chapter2:water"

        // What is playing. Kept in the save so a resumed game sounds the same.
        public string music;
        public string ambience;

        public static GameState NewGame(string playerName, int seed = 0)
        {
            var state = new GameState
            {
                seed = seed,
                hour = Balance.Get("start_hour"),
                water = Balance.Get("start_water"),
                food = Balance.Get("start_food"),
                batteries = Balance.Get("start_batteries"),
                medicine = Balance.Get("start_medicine"),
                hope = Balance.Get("start_hope"),
                noise = Balance.Get("start_noise"),
            };
            var name = CleanName(playerName);
            if (name.Length > 0) state.playerName = name;
            state.Join(Player);
            return state;
        }

        // The name is shown inside rich text, so angle brackets are removed.
        static string CleanName(string raw)
        {
            var name = (raw ?? "").Replace("<", "").Replace(">", "").Trim();
            return name.Length > NameMaxLength ? name.Substring(0, NameMaxLength).Trim() : name;
        }

        /// <summary>Hours until the helicopter arrives. Never below zero.</summary>
        public int HoursToRescue =>
            Math.Max(0, (Balance.Get("total_days") - day) * 24 + Balance.Get("rescue_hour") - hour);

        public bool HasFlag(string flag) => flags.Contains(flag);

        public void SetFlag(string flag, bool on)
        {
            if (on && !flags.Contains(flag)) flags.Add(flag);
            if (!on) flags.Remove(flag);
        }

        public Member Find(string id) => party.Find(m => m.id == id);

        public void Join(string id)
        {
            if (Find(id) == null) party.Add(new Member { id = id });
        }

        public void Leave(string id) => party.RemoveAll(m => m.id == id);

        /// <summary>A companion dies: they leave, hope falls, and the flag "lost_&lt;id&gt;" remembers it.</summary>
        public void Lose(string id)
        {
            if (Find(id) == null) return;
            Leave(id);
            Add("hope", -Balance.Get("companion_death_hope"));
            SetFlag("lost_" + id, true);
        }

        /// <summary>The next number from 0 to sides - 1. Seed and roll count are saved, so a resumed run rolls the same.</summary>
        public int Roll(int sides) => new Random(Mix(seed, rolls++)).Next(sides);

        // System.Random gives related numbers for neighbouring seeds, so the seed is scrambled first.
        internal static int Mix(int seed, int roll)
        {
            unchecked
            {
                var h = (uint)seed * 2654435761u + (uint)roll * 40503u + 0x9E3779B9u;
                h ^= h >> 16;
                h *= 0x85EBCA6Bu;
                h ^= h >> 13;
                h *= 0xC2B2AE35u;
                h ^= h >> 16;
                return (int)h;
            }
        }

        /// <summary>Numbers a condition can test but no effect can set: "people" (party without the dog) and "roll".</summary>
        public static bool IsReadable(string name) => IsStat(name) || name == "people" || name == "roll";

        public static readonly string[] StatNames =
            { "water", "food", "batteries", "medicine", "hope", "noise", "trust", "day", "hour" };

        public static bool IsStat(string name) => Array.IndexOf(StatNames, name) >= 0;

        public int Get(string stat)
        {
            switch (stat)
            {
                case "water": return water;
                case "food": return food;
                case "batteries": return batteries;
                case "medicine": return medicine;
                case "hope": return hope;
                case "noise": return noise;
                case "trust": return trust;
                case "day": return day;
                case "hour": return hour;
                case "roll": return roll;
                case "people": return party.FindAll(m => m.id != Dog).Count;
                default: throw new ArgumentException("Unknown stat: " + stat);
            }
        }

        /// <summary>Adds to a stat. Supplies never go below 0; meters stay within 0 and meter_max.</summary>
        public void Add(string stat, int delta)
        {
            switch (stat)
            {
                case "water": water = Math.Max(0, water + delta); break;
                case "food": food = Math.Max(0, food + delta); break;
                case "batteries": batteries = Math.Max(0, batteries + delta); break;
                case "medicine": medicine = Math.Max(0, medicine + delta); break;
                case "hope": hope = Clamp(hope + delta, 0, Balance.Get("meter_max")); break;
                case "noise": noise = Clamp(noise + delta, 0, Balance.Get("meter_max")); break;
                case "trust": trust += delta; break;
                case "day": day = Math.Max(1, day + delta); break;
                case "hour": hour = Clamp(hour + delta, 0, 23); break;
                default: throw new ArgumentException("Unknown stat: " + stat);
            }
        }

        internal static int Clamp(int value, int min, int max) => value < min ? min : value > max ? max : value;
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;

namespace SevenDawns
{
    /// <summary>
    /// Effects, one per string:
    ///   "water +4"   "hope -1"   "water +$haul_great" (a balance sheet key)   "time 19" (set the hour)
    ///   "flag stash_hidden"   "unflag x"   "join juno"   "leave juno"   "health juno -1"
    ///   "music MUS_TENSE"   "ambience AMB_STREET"   ("music none" stops it)
    ///   "health all +1" (everyone but the dog)   "roll" (a number 0 to 99 for "roll &lt; 50" conditions)
    /// </summary>
    public static class Effects
    {
        public static void Apply(GameState state, IEnumerable<string> effects)
        {
            if (effects == null) return;
            foreach (var effect in effects) Apply(state, effect);
        }

        public static void Apply(GameState state, string effect)
        {
            var p = Split(effect);
            if (p.Length == 1 && p[0] == "roll")
            {
                state.roll = state.Roll(100);
                return;
            }
            if (p.Length == 2)
            {
                switch (p[0])
                {
                    case "flag": state.SetFlag(p[1], true); return;
                    case "unflag": state.SetFlag(p[1], false); return;
                    case "join": state.Join(p[1]); return;
                    case "leave": state.Leave(p[1]); return;
                    case "music": state.music = p[1] == "none" ? null : p[1]; return;
                    case "ambience": state.ambience = p[1] == "none" ? null : p[1]; return;
                }
                if (p[0] == "time" && TryNumber(p[1], out var hour))
                {
                    state.hour = GameState.Clamp(hour, 0, 23);
                    return;
                }
                if (GameState.IsStat(p[0]) && TryNumber(p[1], out var delta))
                {
                    state.Add(p[0], delta);
                    return;
                }
            }
            if (p.Length == 3 && p[0] == "health" && TryNumber(p[2], out var change))
            {
                foreach (var member in state.party.ToArray())
                {
                    if (member.id == GameState.Dog || (p[1] != "all" && p[1] != member.id)) continue;
                    member.health = GameState.Clamp(member.health + change, 0, Member.MaxHealth);
                    // The player reaching 0 is a fail state, which the story runner picks up.
                    if (member.health == 0 && member.id != GameState.Player) state.Lose(member.id);
                }
                return;
            }
            throw new FormatException("Bad effect: '" + effect + "'");
        }

        internal static string[] Split(string s) =>
            (s ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

        /// <summary>Reads "4", "+4", "-4", or a balance sheet key such as "+$haul_great".</summary>
        internal static bool TryNumber(string s, out int value)
        {
            value = 0;
            if (string.IsNullOrEmpty(s)) return false;

            var sign = s[0] == '-' ? -1 : 1;
            var body = s[0] == '-' || s[0] == '+' ? s.Substring(1) : s;
            if (body.StartsWith("$", StringComparison.Ordinal))
            {
                value = sign * Balance.Get(body.Substring(1));
                return true;
            }
            if (!int.TryParse(body, NumberStyles.None, CultureInfo.InvariantCulture, out var number)) return false;
            value = sign * number;
            return true;
        }
    }

    /// <summary>
    /// Conditions, one per string, all of which must hold:
    ///   "flag x"  "!flag x"  "has juno"  "!has juno"  "batteries >= 1"  "health nadia >= 2"
    /// </summary>
    public static class Conditions
    {
        public static bool All(GameState state, IEnumerable<string> conditions)
        {
            if (conditions == null) return true;
            var result = true;
            // Every entry is evaluated, so a typo is reported even after a false one.
            foreach (var condition in conditions) result &= Check(state, condition);
            return result;
        }

        public static bool Check(GameState state, string condition)
        {
            var p = Effects.Split(condition);
            if (p.Length == 2)
            {
                switch (p[0])
                {
                    case "flag": return state.HasFlag(p[1]);
                    case "!flag": return !state.HasFlag(p[1]);
                    case "has": return state.Find(p[1]) != null;
                    case "!has": return state.Find(p[1]) == null;
                }
            }
            if (p.Length == 3 && GameState.IsReadable(p[0]) && Effects.TryNumber(p[2], out var value))
                return Compare(state.Get(p[0]), p[1], value, condition);
            if (p.Length == 4 && p[0] == "health" && Effects.TryNumber(p[3], out var health))
                return Compare(state.Find(p[1])?.health ?? 0, p[2], health, condition);
            throw new FormatException("Bad condition: '" + condition + "'");
        }

        static bool Compare(int a, string op, int b, string source)
        {
            switch (op)
            {
                case ">=": return a >= b;
                case "<=": return a <= b;
                case ">": return a > b;
                case "<": return a < b;
                case "==": return a == b;
                default: throw new FormatException("Bad condition: '" + source + "'");
            }
        }
    }

    /// <summary>The ways a run is lost. Each sends the player back to the start of the chapter.</summary>
    public static class FailStates
    {
        public const string Wasted = "wasted";     // the player starved
        public const string Overrun = "overrun";   // noise brought the dead in

        /// <summary>The id of the fail state the game is in, or null.</summary>
        public static string Check(GameState state)
        {
            var player = state.Find(GameState.Player);
            if (player == null || player.health <= 0) return Wasted;
            if (state.noise >= Balance.Get("noise_overrun")) return Overrun;
            return null;
        }
    }

    public enum Portion { None = 0, Half = 1, Full = 2 }

    /// <summary>The night rations rules from the story bible, with numbers from the balance sheet.</summary>
    public static class Rations
    {
        /// <summary>Units of water, and also of food, that a portion uses.</summary>
        public static int Cost(string memberId, Portion portion)
        {
            if (portion == Portion.None) return 0;
            if (memberId == GameState.Dog) return Balance.Get("ration_dog");
            return Balance.Get(portion == Portion.Full ? "ration_full" : "ration_half");
        }

        public static int TotalCost(IReadOnlyDictionary<string, Portion> plan)
        {
            var total = 0;
            foreach (var pair in plan) total += Cost(pair.Key, pair.Value);
            return total;
        }

        public static bool CanServe(GameState state, IReadOnlyDictionary<string, Portion> plan)
        {
            var cost = TotalCost(plan);
            return cost <= state.water && cost <= state.food;
        }

        /// <summary>What a night on this portion would do to a member, without changing them.</summary>
        public static void Forecast(Member member, Portion portion, out int health, out int shortNights)
        {
            health = member.health;
            shortNights = 0;
            switch (portion)
            {
                case Portion.Full:
                    health = Math.Min(Member.MaxHealth, health + 1);
                    break;
                case Portion.Half:
                    shortNights = member.shortNights + 1;
                    if (shortNights >= Balance.Get("half_nights_to_lose"))
                    {
                        shortNights = 0;
                        health = Math.Max(0, health - 1);
                    }
                    break;
                default:
                    health = Math.Max(0, health - 1);
                    break;
            }
        }

        /// <summary>Feeds the party and ends the night. A member missing from the plan gets nothing.</summary>
        public static void Serve(GameState state, IReadOnlyDictionary<string, Portion> plan)
        {
            if (!CanServe(state, plan)) throw new InvalidOperationException("Not enough supplies.");

            foreach (var member in state.party.ToArray())
            {
                plan.TryGetValue(member.id, out var portion);
                var cost = Cost(member.id, portion);
                state.Add("water", -cost);
                state.Add("food", -cost);

                if (member.id == GameState.Dog)
                {
                    if (portion == Portion.None) state.Add("hope", -Balance.Get("dog_skip_hope"));
                    continue;
                }

                Forecast(member, portion, out var health, out var shortNights);
                member.health = health;
                member.shortNights = shortNights;
                if (member.id == "victor")
                {
                    if (portion == Portion.Full) state.Add("trust", Balance.Get("trust_full_night"));
                    if (portion == Portion.None) state.Add("trust", -Balance.Get("trust_empty_night"));
                }

                // The player reaching 0 is a fail state, which the story runner picks up.
                if (member.health == 0 && member.id != GameState.Player) state.Lose(member.id);
            }

            state.Add("noise", -Balance.Get("noise_decay"));
            state.Add("day", 1);
            state.hour = Balance.Get("morning_hour");
        }
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace SevenDawns
{
    /// <summary>
    /// The tuning numbers, read from Resources/Balance/balance.csv (key,value,note).
    /// Story data can use them too: "water +$haul_great".
    /// </summary>
    public class Balance
    {
        /// <summary>Keys the code reads. A sheet without one of these is broken.</summary>
        public static readonly string[] RequiredKeys =
        {
            "start_water", "start_food", "start_batteries", "start_medicine", "start_hope", "start_noise", "start_hour",
            "total_days", "rescue_hour", "morning_hour",
            "meter_max", "noise_stirring", "noise_swarming", "noise_overrun", "noise_decay", "low_supply", "low_hope",
            "ration_full", "ration_half", "ration_dog", "half_nights_to_lose", "dog_skip_hope",
            "companion_death_hope", "trust_full_night", "trust_empty_night",
            "tokens_start", "tokens_chapter", "tokens_ending", "tokens_ad",
            "gate_free_chapters", "gate_minutes", "gate_tokens", "assist_fails", "assist_time_percent",
        };

        static Balance current;
        readonly Dictionary<string, int> values = new Dictionary<string, int>();

        /// <summary>The sheet in use. Set to null to read the file again.</summary>
        public static Balance Current
        {
            get => current ?? (current = Load());
            set => current = value;
        }

        public static int Get(string key) => Current[key];

        public bool Has(string key) => values.ContainsKey(key);

        public int this[string key] =>
            values.TryGetValue(key, out var value)
                ? value
                : throw new KeyNotFoundException("The balance sheet has no '" + key + "'.");

        public static Balance Parse(string csv)
        {
            var sheet = new Balance();
            foreach (var raw in (csv ?? "").Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;

                var cells = line.Split(',');
                var key = cells[0].Trim();
                if (key == "key") continue;   // header row
                if (cells.Length < 2 ||
                    !int.TryParse(cells[1].Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value))
                    throw new FormatException("Balance sheet row needs 'key,whole number': " + line);
                if (sheet.values.ContainsKey(key))
                    throw new FormatException("Balance sheet repeats '" + key + "'.");
                sheet.values[key] = value;
            }
            return sheet;
        }

        static Balance Load()
        {
            var asset = Resources.Load<TextAsset>("Balance/balance");
            if (asset == null) throw new InvalidOperationException("Resources/Balance/balance.csv is missing.");
            return Parse(asset.text);
        }
    }
}

using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace SevenDawns
{
    /// <summary>
    /// Translation tables. Interface text is looked up by its English wording in
    /// Resources/Text/ui_&lt;language&gt;.csv ("English","Translation" on each line); text with no row stays English.
    /// Story files are read from Resources/Story/&lt;language&gt;/ when a translated copy is there.
    /// </summary>
    public static class Loc
    {
        public const string Default = "en";

        static Dictionary<string, string> table = new Dictionary<string, string>();

        public static string Language { get; private set; } = Default;

        /// <summary>When set, every text asked for is remembered, to make the list a translator starts from.</summary>
        public static HashSet<string> Seen;

        public static void Use(string language)
        {
            Language = string.IsNullOrEmpty(language) ? Default : language;
            var asset = Language == Default ? null : Resources.Load<TextAsset>("Text/ui_" + Language);
            table = asset == null ? new Dictionary<string, string>() : Parse(asset.text);
        }

        public static void Use(string language, string csv)
        {
            Language = language;
            table = Parse(csv);
        }

        public static string T(string english)
        {
            if (string.IsNullOrEmpty(english)) return english;
            Seen?.Add(english);
            return table.TryGetValue(english, out var translated) && translated.Length > 0 ? translated : english;
        }

        /// <summary>A text with numbers or names in it: "CHAPTER {0}" is the row to translate.</summary>
        public static string T(string english, params object[] values) => string.Format(T(english), values);

        /// <summary>The resource path of a story file: the translated copy if there is one, else the original.</summary>
        public static TextAsset Story(string file)
        {
            if (Language != Default)
            {
                var translated = Resources.Load<TextAsset>("Story/" + Language + "/" + file);
                if (translated != null) return translated;
            }
            return Resources.Load<TextAsset>("Story/" + file);
        }

        /// <summary>Reads two-column CSV. Values may be quoted, with "" for a quote inside one.</summary>
        public static Dictionary<string, string> Parse(string csv)
        {
            var rows = new Dictionary<string, string>();
            foreach (var raw in (csv ?? "").Replace("\r", "").Split('\n'))
            {
                if (raw.Trim().Length == 0 || raw.StartsWith("#")) continue;
                var cells = Cells(raw);
                if (cells.Count >= 2) rows[cells[0]] = cells[1];
            }
            return rows;
        }

        static List<string> Cells(string line)
        {
            var cells = new List<string>();
            var cell = new StringBuilder();
            var quoted = false;
            for (var i = 0; i < line.Length; i++)
            {
                var c = line[i];
                if (quoted)
                {
                    if (c != '"') cell.Append(c);
                    else if (i + 1 < line.Length && line[i + 1] == '"') { cell.Append('"'); i++; }
                    else quoted = false;
                }
                else if (c == '"') quoted = true;
                else if (c == ',') { cells.Add(cell.ToString()); cell.Length = 0; }
                else cell.Append(c);
            }
            cells.Add(cell.ToString());
            return cells;
        }

        /// <summary>One CSV line for a text, with an empty translation.</summary>
        public static string Row(string english) => "\"" + english.Replace("\"", "\"\"") + "\",\"\"";
    }
}

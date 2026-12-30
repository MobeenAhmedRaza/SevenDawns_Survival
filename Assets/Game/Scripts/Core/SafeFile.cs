using System.Collections.Generic;
using System.IO;

namespace SevenDawns
{
    /// <summary>
    /// Writes a file so that a kill at any moment leaves something readable: the new text goes to a
    /// temporary file first, and the file it replaces is kept beside it as a backup.
    /// </summary>
    public static class SafeFile
    {
        const string Temp = ".tmp", Backup = ".bak";

        public static void Write(string path, string text)
        {
            var temp = path + Temp;
            File.WriteAllText(temp, text);
            if (File.Exists(path)) File.Replace(temp, path, path + Backup);
            else File.Move(temp, path);
        }

        /// <summary>
        /// The texts to try, best first: the file, then its backup. A caller that cannot read the
        /// first one (cut short, or damaged) moves on to the next.
        /// </summary>
        public static IEnumerable<string> Read(string path)
        {
            foreach (var candidate in new[] { path, path + Backup })
            {
                string text = null;
                try
                {
                    if (File.Exists(candidate)) text = File.ReadAllText(candidate);
                }
                catch (IOException) { }
                if (!string.IsNullOrEmpty(text)) yield return text;
            }
        }

        public static void Delete(string path)
        {
            foreach (var file in new[] { path, path + Backup, path + Temp })
                File.Delete(file);
        }
    }
}

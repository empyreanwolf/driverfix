using System;
using System.Collections.Generic;
using System.IO;

namespace WifiFix.Core
{
    /// <summary>Remembers the technician's checkbox choices in settings.ini next to the exe (key=value lines). Never throws: a read-only stick just forgets.</summary>
    public class AppSettings
    {
        readonly Dictionary<string, string> _v = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public static AppSettings Load(string path)
        {
            var s = new AppSettings();
            try
            {
                if (File.Exists(path))
                    foreach (var line in File.ReadAllLines(path))
                    {
                        var i = line.IndexOf('=');
                        if (i > 0) s._v[line.Substring(0, i).Trim()] = line.Substring(i + 1).Trim();
                    }
            }
            catch { }
            return s;
        }

        /// <summary>The saved choice, or null when nothing was saved yet.</summary>
        public bool? GetBool(string key) => _v.TryGetValue(key, out var x) ? (x == "1" ? true : x == "0" ? false : (bool?)null) : null;

        public void SetBool(string key, bool value) => _v[key] = value ? "1" : "0";

        public void Save(string path)
        {
            try
            {
                var lines = new List<string>();
                foreach (var kv in _v) lines.Add(kv.Key + "=" + kv.Value);
                File.WriteAllLines(path, lines);
            }
            catch { }
        }
    }
}

using System.Collections.Generic;

namespace RuneTrap
{
    // All texts of the interface go through here. A new language needs only a table: English text -> translated text.
    public static class Words
    {
        public static Dictionary<string, string> Table = new Dictionary<string, string>();
        public static string T(string s) { string t; return s != null && Table.TryGetValue(s, out t) ? t : s; }
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace RuneTrap
{
    // A small JSON reader and writer. Missing values read as empty, so screens never crash on an older server.
    public class Js
    {
        object value;
        static readonly Js none = new Js();

        public bool Empty { get { return value == null; } }
        public Js this[string key] { get { var d = value as Dictionary<string, Js>; Js v; return d != null && d.TryGetValue(key, out v) ? v : none; } }
        public List<Js> List { get { return value as List<Js> ?? new List<Js>(); } }
        public Dictionary<string, Js> Map { get { return value as Dictionary<string, Js> ?? new Dictionary<string, Js>(); } }
        public string Str { get { return value as string ?? (value is double ? ((double)value).ToString(CultureInfo.InvariantCulture) : ""); } }
        public double Num { get { return value is double ? (double)value : 0; } }
        public int Int { get { return (int)Math.Max(int.MinValue, Math.Min(int.MaxValue, Num)); } }
        public bool Bool { get { return value is bool && (bool)value; } }
        public DateTime Date { get { DateTime d; return DateTime.TryParse(Str, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out d) ? d : DateTime.MinValue; } }

        public static Js Read(string text)
        {
            int i = 0;
            try { return Value(text ?? "", ref i, 0); } catch (Exception) { return none; }
        }

        static void Skip(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }

        static Js Value(string s, ref int i, int depth)
        {
            if (depth > 40) throw new FormatException();
            Skip(s, ref i);
            char c = s[i];
            if (c == '{')
            {
                var d = new Dictionary<string, Js>();
                i++;
                for (Skip(s, ref i); s[i] != '}'; Skip(s, ref i))
                {
                    if (s[i] == ',') { i++; Skip(s, ref i); }
                    string k = Text(s, ref i);
                    Skip(s, ref i);
                    if (s[i++] != ':') throw new FormatException();
                    d[k] = Value(s, ref i, depth + 1);
                }
                i++;
                return new Js { value = d };
            }
            if (c == '[')
            {
                var l = new List<Js>();
                i++;
                for (Skip(s, ref i); s[i] != ']'; Skip(s, ref i))
                {
                    if (s[i] == ',') i++;
                    l.Add(Value(s, ref i, depth + 1));
                }
                i++;
                return new Js { value = l };
            }
            if (c == '"') return new Js { value = Text(s, ref i) };
            int from = i;
            while (i < s.Length && ",]}".IndexOf(s[i]) < 0 && !char.IsWhiteSpace(s[i])) i++;
            string word = s.Substring(from, i - from);
            if (word == "true") return new Js { value = true };
            if (word == "false") return new Js { value = false };
            if (word == "null") return none;
            return new Js { value = double.Parse(word, CultureInfo.InvariantCulture) };
        }

        static string Text(string s, ref int i)
        {
            if (s[i++] != '"') throw new FormatException();
            var b = new StringBuilder();
            while (s[i] != '"')
            {
                char c = s[i++];
                if (c != '\\') { b.Append(c); continue; }
                c = s[i++];
                if (c == 'u') { b.Append((char)Convert.ToInt32(s.Substring(i, 4), 16)); i += 4; }
                else b.Append(c == 'n' ? '\n' : c == 't' ? '\t' : c == 'r' ? '\r' : c);
            }
            i++;
            return b.ToString();
        }

        public static string Quote(string s)
        {
            var b = new StringBuilder("\"");
            foreach (char c in s ?? "") { if (c == '"' || c == '\\') b.Append('\\').Append(c); else if (c < ' ') b.Append("\\u").Append(((int)c).ToString("x4")); else b.Append(c); }
            return b.Append('"').ToString();
        }

        // Write("name", "Ann", "age", 3, "ok", true)
        public static string Write(params object[] pairs)
        {
            var b = new StringBuilder("{");
            for (int i = 0; i + 1 < pairs.Length; i += 2)
            {
                if (i > 0) b.Append(',');
                b.Append(Quote((string)pairs[i])).Append(':');
                object v = pairs[i + 1];
                var map = v as IDictionary<string, int>;
                var list = v as IList<long>;
                if (v == null) b.Append("null");
                else if (v is bool) b.Append((bool)v ? "true" : "false");
                else if (v is string) b.Append(Quote((string)v));
                else if (map != null)
                {
                    b.Append('{');
                    bool first = true;
                    foreach (KeyValuePair<string, int> p in map) { if (!first) b.Append(','); first = false; b.Append(Quote(p.Key)).Append(':').Append(p.Value.ToString(CultureInfo.InvariantCulture)); }
                    b.Append('}');
                }
                else if (list != null) b.Append('[').Append(string.Join(",", list)).Append(']');
                else b.Append(Convert.ToString(v, CultureInfo.InvariantCulture));
            }
            return b.Append('}').ToString();
        }
    }
}

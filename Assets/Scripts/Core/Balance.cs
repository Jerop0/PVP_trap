using System;
using System.Collections.Generic;

namespace RuneTrap.Core
{
    // Live balancing: the server can change numbers without a new app version.
    // Names look like "ak47.damage" (a weapon) or "Scan.wait" (a skill). Values multiply the original and stay between a quarter and four.
    public static class Balance
    {
        static readonly Dictionary<string, float> original = new Dictionary<string, float>();
        public static bool Known(string name) { float v; return Access(name, null, out v); }

        public static void Apply(IDictionary<string, float> changes)
        {
            foreach (KeyValuePair<string, float> o in new List<KeyValuePair<string, float>>(original)) { float v; Access(o.Key, o.Value, out v); }
            foreach (KeyValuePair<string, float> c in changes)
            {
                float now;
                if (!Access(c.Key, null, out now)) continue;
                if (!original.ContainsKey(c.Key)) original[c.Key] = now;
                float k = Math.Max(0.25f, Math.Min(4, c.Value)), ignore;
                Access(c.Key, original[c.Key] * k, out ignore);
            }
        }

        static bool Access(string name, float? set, out float v)
        {
            v = 0;
            int dot = (name ?? "").LastIndexOf('.');
            if (dot < 1) return false;
            string who = name.Substring(0, dot), field = name.Substring(dot + 1);
            Weapon w = Weapons.Get(who);
            if (w != null)
                switch (field)
                {
                    case "damage": v = w.Damage; if (set.HasValue) w.Damage = set.Value; return true;
                    case "rate": v = w.Rate; if (set.HasValue) w.Rate = set.Value; return true;
                    case "reload": v = w.Reload; if (set.HasValue) w.Reload = set.Value; return true;
                    case "spread": v = w.Hip; if (set.HasValue) { w.Aimed *= set.Value / w.Hip; w.Hip = set.Value; } return true;
                    default: return false;
                }
            foreach (SkillDef s in Men.Skills)
                if (s.Id.ToString() == who)
                    switch (field)
                    {
                        case "wait": v = s.Wait; if (set.HasValue) s.Wait = set.Value; return true;
                        case "time": v = s.Time; if (set.HasValue) s.Time = set.Value; return true;
                        default: return false;
                    }
            return false;
        }
    }
}

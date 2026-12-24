using System;
using System.Collections.Generic;

namespace RuneTrap.Core
{
    // Live balancing: the server can change numbers without a new app version.
    // Names look like "Fireball.power" (hero spells), "Gravelord.hp" (units) or "Gravelord/Charge.cooldown" (a unit's spell).
    // Values are multipliers and are kept between a quarter and four times the original.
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

        static bool Access(string name, float? set, out float value)
        {
            value = 0;
            int dot = (name ?? "").LastIndexOf('.');
            if (dot < 1) return false;
            string who = name.Substring(0, dot), field = name.Substring(dot + 1);
            int slash = who.IndexOf('/');
            string unit = slash > 0 ? who.Substring(0, slash) : who;
            foreach (ClassInfo c in Units.All)
            {
                if (slash < 0 && c.Name == who) return Unit(c, field, set, out value);
                if (c.Monster ? c.Name != unit || slash < 0 : slash >= 0) continue;
                string spell = slash > 0 ? who.Substring(slash + 1) : who;
                foreach (Ability a in c.Abilities) if (a.Name == spell) return Spell(a, field, set, out value);
                if (c.Ultimate != null && c.Ultimate.Name == spell) return Spell(c.Ultimate, field, set, out value);
            }
            return false;
        }

        static bool Unit(ClassInfo c, string field, float? set, out float v)
        {
            switch (field)
            {
                case "hp": v = c.Hp; if (set.HasValue) c.Hp = set.Value; return true;
                case "damage": v = c.AttackDamage; if (set.HasValue) c.AttackDamage = set.Value; return true;
                case "speed": v = c.Speed; if (set.HasValue) c.Speed = set.Value; return true;
                default: v = 0; return false;
            }
        }

        static bool Spell(Ability a, string field, float? set, out float v)
        {
            switch (field)
            {
                case "power": v = a.Power; if (set.HasValue) a.Power = set.Value; return true;
                case "cooldown": v = a.Cooldown; if (set.HasValue) a.Cooldown = set.Value; return true;
                case "mana": v = a.Mana; if (set.HasValue) a.Mana = set.Value; return true;
                default: v = 0; return false;
            }
        }
    }
}

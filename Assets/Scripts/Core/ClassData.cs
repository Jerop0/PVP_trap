// EDIT THIS FILE to change classes, spells and balance.
// Nothing here depends on Unity, so the same rules can later run online.
namespace RuneTrap.Core
{
    public enum ClassId { Guardian, Hunter, Flamecaller, Shaman }

    public enum Effect
    {
        None,
        Charge,      // dash to the enemy, damage and stun
        Whirl,       // damage everything close to you
        ShieldUp,    // take less damage for a while
        TripleShot,  // three arrows in a fan
        Roll,        // quick dodge in the direction you walk
        Snare,       // hidden trap that roots
        Fireball,    // projectile that explodes
        Meteor,      // delayed blast where the enemy is standing
        RuneWall,    // stone wall that blocks walking and shots
        Heal,        // restore your health
        FrostBolt,   // projectile that slows
        Gust,        // push the enemy away
        Slam,        // boss: big blast around itself after a warning circle
        MeteorRain,  // boss: several meteors around you
        SnareField   // boss: three traps at once
    }

    public class Ability
    {
        public string Name;
        public Effect Effect;
        public float Mana, Cooldown, Power, Range;
        public Ability(string name, Effect effect, float mana, float cooldown, float power, float range)
        { Name = name; Effect = effect; Mana = mana; Cooldown = cooldown; Power = power; Range = range; }
    }

    public class ClassInfo
    {
        public ClassId Id;                 // only meaningful for the four hero classes
        public string Name, Role;
        public string Model;               // file in Resources/Models (empty = same as Id)
        public string Texture;
        public bool Monster;
        public float Body = 0.45f;         // how wide it is, for walking and getting hit
        public float Height = 1.75f;       // how tall the model is drawn
        public uint Tint = 0xFFFFFF;       // colour, red-green-blue
        public float Hp, HpPerLevel;       // like the old-school idea: each class grows differently
        public float Mana, ManaPerLevel, ManaRegen;
        public float Speed;
        public float AttackDamage, AttackRange, AttackDelay;
        public bool AttackIsShot;          // true = arrow / magic bolt, false = weapon swing
        public float BotRange;             // distance the bot likes to keep
        public Ability[] Abilities;
    }

    public static class Classes
    {
        public static readonly ClassInfo[] All =
        {
            new ClassInfo
            {
                Id = ClassId.Guardian, Name = "Guardian", Role = "Tough melee fighter",
                Hp = 220, HpPerLevel = 15, Mana = 50, ManaPerLevel = 2, ManaRegen = 6,
                Speed = 4.4f, AttackDamage = 10, AttackRange = 1.9f, AttackDelay = 0.9f, BotRange = 1.3f,
                Abilities = new[]
                {
                    new Ability("Charge",    Effect.Charge,   15, 8.5f, 8.5f, 7.5f),
                    new Ability("Whirl",     Effect.Whirl,    15, 4f, 18, 2.6f),
                    new Ability("Shield Up", Effect.ShieldUp, 15, 6f, 0.55f, 0),
                }
            },
            new ClassInfo
            {
                Id = ClassId.Hunter, Name = "Hunter", Role = "Fast ranged fighter",
                Hp = 138, HpPerLevel = 9, Mana = 80, ManaPerLevel = 5, ManaRegen = 6,
                Speed = 5.0f, AttackDamage = 8, AttackRange = 7.5f, AttackDelay = 1.0f, AttackIsShot = true, BotRange = 6.3f,
                Abilities = new[]
                {
                    new Ability("Triple Shot", Effect.TripleShot, 18, 5.7f, 10.5f, 9f),
                    new Ability("Roll",        Effect.Roll,       12, 4.3f, 0, 3.2f),
                    new Ability("Snare",       Effect.Snare,      18, 8f, 14.5f, 0),
                }
            },
            new ClassInfo
            {
                Id = ClassId.Flamecaller, Name = "Flamecaller", Role = "Fragile, huge damage",
                Hp = 135, HpPerLevel = 8.5f, Mana = 120, ManaPerLevel = 9, ManaRegen = 10,
                Speed = 4.7f, AttackDamage = 6.4f, AttackRange = 6.5f, AttackDelay = 1.0f, AttackIsShot = true, BotRange = 5.8f,
                Abilities = new[]
                {
                    new Ability("Fireball",  Effect.Fireball, 20, 2.6f, 28, 9f),
                    new Ability("Meteor",    Effect.Meteor,   30, 8.5f, 36, 8f),
                    new Ability("Rune Wall", Effect.RuneWall, 20, 10f, 4.2f, 2.2f),
                }
            },
            new ClassInfo
            {
                Id = ClassId.Shaman, Name = "Shaman", Role = "Heals and controls",
                Hp = 123, HpPerLevel = 7.5f, Mana = 115, ManaPerLevel = 8, ManaRegen = 7,
                Speed = 4.7f, AttackDamage = 5.5f, AttackRange = 6.2f, AttackDelay = 1.0f, AttackIsShot = true, BotRange = 5.2f,
                Abilities = new[]
                {
                    new Ability("Heal",       Effect.Heal,      35, 8f, 27, 0),
                    new Ability("Frost Bolt", Effect.FrostBolt, 18, 4f, 14, 8.5f),
                    new Ability("Gust",       Effect.Gust,      18, 8.5f, 11, 4f),
                }
            },
        };

        public static ClassInfo Get(ClassId id) { return All[(int)id]; }

        // Text for the hero page.
        public static string Describe(Ability a)
        {
            switch (a.Effect)
            {
                case Effect.Charge: return "Dash to the enemy, hit and stun for a moment.";
                case Effect.Whirl: return "Spin and hit an enemy standing close to you.";
                case Effect.ShieldUp: return "Block " + (a.Power * 100).ToString("0") + "% of all damage for 2.5 seconds.";
                case Effect.TripleShot: return "Three arrows in a fan. Close up, all three can hit.";
                case Effect.Roll: return "Quick dodge in the direction you walk.";
                case Effect.Snare: return "Leave a trap. It hurts and holds the enemy in place.";
                case Effect.Fireball: return "Flies straight and explodes. Near misses still hurt.";
                case Effect.Meteor: return "Falls where the enemy stands. Best on a slowed enemy.";
                case Effect.RuneWall: return "Stone wall that blocks walking and shots for " + a.Power.ToString("0") + " seconds.";
                case Effect.Heal: return "Restore your own health.";
                case Effect.FrostBolt: return "Hits and slows the enemy for 2 seconds.";
                case Effect.Gust: return "Push a close enemy away. Great near the red ring.";
                default: return "";
            }
        }

        // Damage or healing at the hero's level, or 0 when the spell does neither.
        public static float Strength(Ability a, Progress p)
        {
            if (a.Effect == Effect.ShieldUp || a.Effect == Effect.Roll || a.Effect == Effect.RuneWall) return 0;
            bool magic = a.Effect == Effect.Fireball || a.Effect == Effect.Meteor || a.Effect == Effect.Heal || a.Effect == Effect.FrostBolt || a.Effect == Effect.Gust;
            var f = new Fighter { Progress = p };
            return a.Power * (magic ? f.MagicPower : f.WeaponPower);
        }
    }
}

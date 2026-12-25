// EDIT THIS FILE to change hero classes, spells and balance.
// Nothing here depends on Unity: the phone, the tests and the ranked server all run these same rules.
using System;

namespace RuneTrap.Core
{
    public enum ClassId { Guardian, Hunter, Flamecaller, Shaman }

    public enum School { Physical, Fire, Frost, Nature, Storm }

    // How the player points a spell.
    public enum AimKind { Self, Direction, Point, Wall }

    public enum Status
    {
        Burn, Poison, Slow, Root, Stun, Silence, Fear, Shield, Reflect, HealCut, Vulnerable, Marked, Fortress, Link, Haste, Immune
    }

    // The numbers are sent over the network, so only ever add new ones at the end.
    public enum Effect
    {
        None, Charge, Whirl, ShieldUp, TripleShot, Roll, Snare, Fireball, Meteor, RuneWall, Heal, FrostBolt, Gust,
        Slam, MeteorRain, SnareField,
        ShieldBash, IronHook, Counterguard, Citadel,
        PiercingArrow, HuntersMark, ArrowVolley, FalconDive,
        CinderStep, FlameFan, EmberSeal, SolarCollapse,
        SpiritTotem, StormThread, SpiritLink, AncestralStorm,
        Dodge,
        Shockwave, RockFall, Teleport, FireTornado, BurnGround, FireBarrier, FlameSectors, IceSpikes, IceBurst,
        Summon, PoisonPool, HealingRoots, ToxicBurst, Portal, BreakFloor, Ambush, MendAlly, VoidLance, IceClones,
        Grenade, RuneSnap
    }

    public class Ability
    {
        public string Name, Text = "";
        public Effect Effect;
        public float Mana, Cooldown, Power, Range;
        public float Radius, Time, Windup, Speed = 12;
        public int Count = 1, Unlock = 1;
        public School School;
        public bool Magic;
        public AimKind Aim = AimKind.Direction;
        public Status Status;
        public float StatusTime, StatusPower;      // StatusTime 0 = no status
        public ClassInfo Unit;                     // what a summoning spell calls

        public Ability(string name, Effect effect, float mana, float cooldown, float power, float range)
        { Name = name; Effect = effect; Mana = mana; Cooldown = cooldown; Power = power; Range = range; }

        public bool Heals { get { return Effect == Effect.Heal || Effect == Effect.SpiritTotem || Effect == Effect.MendAlly; } }
        public bool Hurts { get { return !Heals && Power > 0 && Effect != Effect.ShieldUp && Effect != Effect.RuneWall && Effect != Effect.HuntersMark && Effect != Effect.SpiritLink && Effect != Effect.Counterguard; } }
    }

    public enum Brain { Hero, Melee, Ranged, Mage, Assassin, Tank, Healer, Summoner, Boss, Totem, Portal, Root, Crystal, Walker }

    public class ClassInfo
    {
        public ClassId Id;                 // only meaningful for the four hero classes
        public int Uid;                    // place in Units.All, set there
        public string Name, Role = "";
        public string Model;               // file in Resources/Models (empty = same as Id)
        public string Texture;
        public string Prop = "";           // extra weapon or shape the game draws in code
        public bool Monster, Boss, Elite, Fixed;     // Fixed = cannot walk or be pushed
        public Brain Brain = Brain.Hero;
        public float Body = 0.45f;         // how wide it is, for walking and getting hit
        public float Height = 1.75f;       // how tall the model is drawn
        public uint Tint = 0xFFFFFF;       // colour, red-green-blue
        public float Hp, HpPerLevel;       // each class grows differently
        public float Mana, ManaPerLevel, ManaRegen;
        public float Speed, Armor;
        public float[] Resist = new float[5];
        public float AttackDamage, AttackRange, AttackDelay;
        public bool AttackIsShot;          // true = arrow / magic bolt, false = weapon swing
        public School AttackSchool;
        public float BotRange;             // distance the bot likes to keep
        public float Reaction = 0.3f;      // seconds between decisions of a monster
        public float Aggression = 0.7f;    // 0 careful, 1 always attacks
        public int Xp = 6, Gold = 3;       // reward for each one beaten
        public Ability[] Abilities;        // heroes: the six choices. Monsters: everything they can do
        public Ability Ultimate;
        public int[][] Phases;             // bosses: which abilities are used in each phase, in this order
        public string[] Strengths = { }, Weaknesses = { };
        public int[] Rating = { 3, 3, 3, 3, 3 };      // damage, defence, mobility, control, healing: 1..5
        public string Difficulty = "Normal";
        public string[] Passives = { }, PassiveText = { };
    }

    // What one player brings to a fight. The numbers point into ClassInfo.Abilities.
    public struct Loadout
    {
        public int A, B, C, Passive;       // Passive -1 = none
        public int Gun, Side;              // numbers from Guns.All
        public static Loadout Starter { get { return new Loadout { A = 0, B = 1, C = 2, Passive = -1, Gun = Guns.Warden, Side = Guns.Sidewinder }; } }
        public Loadout Arm(int gun, int side) { Loadout l = this; l.Gun = gun; l.Side = side; return l; }

        public int Slot(int i) { return i == 0 ? A : i == 1 ? B : C; }
        public Loadout With(int slot, int ability)
        {
            Loadout l = this;
            int old = Slot(slot);
            for (int i = 0; i < 3; i++) if (i != slot && Slot(i) == ability) l.Set(i, old);     // swap instead of a double
            l.Set(slot, ability);
            return l;
        }
        void Set(int slot, int ability) { if (slot == 0) A = ability; else if (slot == 1) B = ability; else C = ability; }

        // The one check used by the phone, the Wi-Fi host and the server.
        public bool Legal(ClassInfo c, int level)
        {
            for (int i = 0; i < 3; i++)
            {
                int a = Slot(i);
                if (a < 0 || a >= c.Abilities.Length || c.Abilities[a].Unlock > level) return false;
            }
            if (A == B || B == C || A == C || !Guns.Legal(Gun, Side)) return false;
            return Passive == -1 || (Passive >= 0 && Passive < c.Passives.Length && level >= Classes.PassiveLevel);
        }
    }

    public static class Classes
    {
        public const int PassiveLevel = 7, UltimateLevel = 10, TalentLevel = 15, Talent2Level = 25, FocusLevel = 30;

        public static readonly Ability DodgeRoll = new Ability("Dodge", Effect.Dodge, 0, 3.6f, 0, 2.7f)
        { Speed = 12.5f, Text = "Quick step in the direction you walk. Passes through shockwaves." };

        public static readonly ClassInfo[] All =
        {
            new ClassInfo
            {
                Id = ClassId.Guardian, Name = "Guardian", Role = "Tank and melee fighter", Difficulty = "Easy",
                Strengths = new[] { "Survives long fights", "Stuns and interrupts" }, Weaknesses = new[] { "Must get close", "Kited by archers" },
                Rating = new[] { 3, 5, 2, 4, 1 },
                Hp = 190, HpPerLevel = 12, Mana = 50, ManaPerLevel = 2, ManaRegen = 6,
                Speed = 4.4f, AttackDamage = 10, AttackRange = 1.9f, AttackDelay = 0.9f, BotRange = 1.3f,
                Abilities = new[]
                {
                    new Ability("Charge", Effect.Charge, 15, 8.5f, 8.5f, 7.5f) { Speed = 17, StatusTime = 0.6f, Status = Status.Stun, Text = "Rush forward. The first enemy hit is hurt and stunned." },
                    new Ability("Whirl", Effect.Whirl, 15, 4f, 18, 2.6f) { Aim = AimKind.Self, Radius = 2.6f, Text = "Spin your weapon and hit everybody close to you." },
                    new Ability("Shield Up", Effect.ShieldUp, 15, 6f, 0.55f, 0) { Aim = AimKind.Self, Time = 2.5f, Text = "Block 55% of all damage from the front and the sides for 2.5 seconds." },
                    new Ability("Shield Bash", Effect.ShieldBash, 14, 7f, 13, 2.4f) { Unlock = 3, Windup = 0.1f, Status = Status.Silence, StatusTime = 1.2f, Text = "Hit in front of you. Interrupts a cast and silences." },
                    new Ability("Iron Hook", Effect.IronHook, 16, 10f, 9, 7.5f) { Unlock = 5, Windup = 0.15f, Speed = 15, Radius = 0.3f, Text = "Throw a hook and pull the enemy to you. Pulls you to heavy enemies." },
                    new Ability("Counterguard", Effect.Counterguard, 12, 9f, 0.6f, 0) { Unlock = 7, Aim = AimKind.Self, Time = 0.9f, Text = "For 0.9 seconds the next hit is turned back on the attacker." },
                },
                Ultimate = new Ability("Citadel", Effect.Citadel, 30, 45f, 34, 3.4f) { Unlock = 10, Aim = AimKind.Self, Radius = 3.4f, Time = 4f, Windup = 0.2f, Text = "A ring of spectral shields blocks 60% of damage, then a shockwave throws enemies back." },
                Passives = new[] { "Iron Skin", "Battle Fury", "Last Stand" },
                PassiveText = new[] { "Take 10% less damage.", "Below half health you deal 18% more damage.", "Once per fight, a deadly hit leaves you standing behind a shield." },
            },
            new ClassInfo
            {
                Id = ClassId.Hunter, Name = "Hunter", Role = "Ranged damage and mobility", Difficulty = "Normal",
                Strengths = new[] { "Longest reach", "Hard to catch" }, Weaknesses = new[] { "Weak when cornered", "Needs clean shots" },
                Rating = new[] { 4, 2, 5, 3, 1 },
                Hp = 138, HpPerLevel = 9, Mana = 80, ManaPerLevel = 5, ManaRegen = 6,
                Speed = 5.0f, AttackDamage = 8, AttackRange = 7.5f, AttackDelay = 1.0f, AttackIsShot = true, BotRange = 6.3f,
                Abilities = new[]
                {
                    new Ability("Triple Shot", Effect.TripleShot, 18, 5.7f, 10.5f, 9f) { Speed = 14, Count = 3, Text = "Three arrows in a fan. Close up, all three can hit." },
                    new Ability("Roll", Effect.Roll, 12, 4.3f, 0, 3.2f) { Speed = 13, Text = "Tumble away and reload your gun at once. Shots hit 20% harder for a moment." },
                    new Ability("Snare", Effect.Snare, 18, 8f, 14.5f, 0) { Aim = AimKind.Self, Radius = 0.9f, Time = 12, Status = Status.Root, StatusTime = 1.3f, Text = "Leave a trap. It hurts and holds the first enemy crossing it." },
                    new Ability("Piercing Arrow", Effect.PiercingArrow, 20, 7.5f, 25, 11f) { Unlock = 3, Windup = 0.45f, Speed = 19, Radius = 0.3f, Text = "A slow draw, then an arrow through every enemy in line. Half ignores shields." },
                    new Ability("Hunter's Mark", Effect.HuntersMark, 12, 11f, 0.2f, 10f) { Unlock = 5, Aim = AimKind.Point, Time = 6, Status = Status.Marked, StatusTime = 6, StatusPower = 0.2f, Text = "The marked enemy takes 20% more damage for 6 seconds." },
                    new Ability("Arrow Volley", Effect.ArrowVolley, 24, 10f, 15, 8.5f) { Unlock = 7, Aim = AimKind.Point, Radius = 2.1f, Time = 0.75f, Windup = 0.2f, Count = 2, Text = "Two waves of arrows fall on the marked ground." },
                },
                Ultimate = new Ability("Falcon Dive", Effect.FalconDive, 35, 42f, 46, 10f) { Unlock = 10, Radius = 1.25f, Time = 1f, Windup = 0.2f, Text = "A spectral falcon sweeps along a line. Marked enemies take a quarter more." },
                Passives = new[] { "Eagle Eye", "Quick Reflexes", "Deadly Precision" },
                PassiveText = new[] { "Hits from far away deal 12% more damage.", "Dodge is ready 30% faster and makes you quick.", "Every fourth weapon hit deals 60% more damage." },
            },
            new ClassInfo
            {
                Id = ClassId.Flamecaller, Name = "Flamecaller", Role = "Magic damage over an area", Difficulty = "Hard",
                Strengths = new[] { "Highest damage", "Controls the ground" }, Weaknesses = new[] { "Fragile", "Big spells can be dodged" },
                Rating = new[] { 5, 1, 3, 3, 1 },
                Hp = 154, HpPerLevel = 9.6f, Mana = 120, ManaPerLevel = 9, ManaRegen = 10,
                Speed = 4.7f, AttackDamage = 6.4f, AttackRange = 6.5f, AttackDelay = 1.0f, AttackIsShot = true, AttackSchool = School.Fire, BotRange = 5.8f,
                Abilities = new[]
                {
                    new Ability("Fireball", Effect.Fireball, 20, 2.6f, 28, 9f) { Speed = 11, Radius = 1.05f, School = School.Fire, Magic = true, Windup = 0.1f, Text = "Flies straight and explodes. Near misses still hurt." },
                    new Ability("Meteor", Effect.Meteor, 30, 8.5f, 36, 8f) { Aim = AimKind.Point, Radius = 1.9f, Time = 0.9f, Windup = 0.1f, School = School.Fire, Magic = true, Text = "Falls on the marked ground after a warning. Best on a slowed enemy." },
                    new Ability("Rune Wall", Effect.RuneWall, 20, 10f, 4.2f, 4f) { Aim = AimKind.Wall, Magic = true, Text = "Stone wall that blocks walking and shots for 4 seconds." },
                    new Ability("Cinder Step", Effect.CinderStep, 18, 8f, 7, 3.6f) { Unlock = 3, Speed = 14, Radius = 0.85f, Time = 2.6f, School = School.Fire, Magic = true, Text = "Dash and leave a burning trail behind you." },
                    new Ability("Flame Fan", Effect.FlameFan, 20, 7f, 21, 3.7f) { Unlock = 5, Radius = 0.62f, Windup = 0.2f, School = School.Fire, Magic = true, Status = Status.Burn, StatusTime = 3, StatusPower = 3, Text = "A cone of fire that burns and pushes back." },
                    new Ability("Ember Seal", Effect.EmberSeal, 18, 9f, 34, 7f) { Unlock = 7, Aim = AimKind.Point, Radius = 2.2f, Time = 9, School = School.Fire, Magic = true, Text = "Draw a rune. Any of your fire spells makes it explode." },
                },
                Ultimate = new Ability("Solar Collapse", Effect.SolarCollapse, 45, 48f, 62, 8f) { Unlock = 10, Aim = AimKind.Point, Radius = 3.3f, Time = 1.8f, Windup = 0.3f, School = School.Fire, Magic = true, Text = "A sphere of fire pulls enemies in and explodes after 1.8 seconds." },
                Passives = new[] { "Burning Soul", "Mana Mastery", "Inferno" },
                PassiveText = new[] { "Fire spells leave the enemy burning.", "Mana returns 35% faster.", "Burning enemies take 14% more damage from you." },
            },
            new ClassInfo
            {
                Id = ClassId.Shaman, Name = "Shaman", Role = "Healing and elemental control", Difficulty = "Normal",
                Strengths = new[] { "Heals itself", "Slows and pushes" }, Weaknesses = new[] { "Low burst damage", "Needs time" },
                Rating = new[] { 2, 3, 3, 4, 5 },
                Hp = 144, HpPerLevel = 9f, Mana = 115, ManaPerLevel = 8, ManaRegen = 7,
                Speed = 4.7f, AttackDamage = 5.5f, AttackRange = 6.2f, AttackDelay = 1.0f, AttackIsShot = true, AttackSchool = School.Nature, BotRange = 5.2f,
                Abilities = new[]
                {
                    new Ability("Heal", Effect.Heal, 35, 8f, 27, 0) { Aim = AimKind.Self, School = School.Nature, Magic = true, Text = "Restore your own health." },
                    new Ability("Frost Bolt", Effect.FrostBolt, 18, 4f, 14, 8.5f) { Speed = 12, School = School.Frost, Magic = true, Status = Status.Slow, StatusTime = 2.2f, StatusPower = 0.45f, Text = "Hits and slows the enemy for 2 seconds." },
                    new Ability("Gust", Effect.Gust, 18, 8.5f, 11, 4f) { Radius = 0.7f, School = School.Storm, Magic = true, Text = "Push close enemies away. Great near the red ring." },
                    new Ability("Spirit Totem", Effect.SpiritTotem, 26, 14f, 6, 5f) { Unlock = 3, Aim = AimKind.Point, Radius = 3f, Time = 8, School = School.Nature, Magic = true, Text = "A totem heals you every second while you stay close. Enemies can break it." },
                    new Ability("Storm Thread", Effect.StormThread, 22, 9f, 6.5f, 6.5f) { Unlock = 5, Aim = AimKind.Point, Radius = 2.9f, Time = 4, School = School.Storm, Magic = true, Text = "A lightning rune strikes enemies until they walk away from it." },
                    new Ability("Spirit Link", Effect.SpiritLink, 20, 12f, 0.35f, 8f) { Unlock = 7, Aim = AimKind.Point, Time = 5, School = School.Nature, Magic = true, Status = Status.Link, StatusTime = 5, Text = "35% of the damage you deal to the linked enemy heals you. Breaks at a distance." },
                },
                Ultimate = new Ability("Ancestral Storm", Effect.AncestralStorm, 45, 46f, 17, 6f) { Unlock = 10, Aim = AimKind.Point, Radius = 3.4f, Time = 6, Windup = 0.3f, School = School.Storm, Magic = true, Text = "A storm that heals you on one beat and strikes enemies on the next." },
                Passives = new[] { "Nature's Blessing", "Spiritual Recovery", "Frozen Touch" },
                PassiveText = new[] { "Your healing is 18% stronger.", "Every spell gives back 3% of your health.", "Weapon hits slow the enemy for a moment." },
            },
        };

        public static ClassInfo Get(ClassId id) { return All[(int)id]; }

        public static string Describe(Ability a) { return a.Text; }

        // Damage or healing at the hero's level, or 0 when the spell does neither.
        public static float Strength(Ability a, Progress p, int rank = 0)
        {
            if (!a.Heals && !a.Hurts) return 0;
            var f = new Fighter { Progress = p };
            return a.Power * (a.Magic ? f.MagicPower : f.WeaponPower) * RankPower(rank);
        }

        public const int MaxRank = 5;
        public static float RankPower(int rank) { return 1 + 0.04f * rank; }

        // Choices at level 15 and 25 (two each, for every class) and the level 30 focus.
        public static readonly string[][] Talents =
        {
            new[] { "Vigour", "+8% health", "Wrath", "+7% damage" },
            new[] { "Haste", "+8% cooldown speed", "Swiftness", "+6% walking speed" },
            new[] { "Focus: Power", "+8% spell damage", "Focus: Endurance", "+6% armour" },
        };

        public static Power TalentPower(int t1, int t2, int focus)
        {
            Power p = Power.None;
            if (t1 == 1) p.Health += 0.08f; else if (t1 == 2) p.Damage += 0.07f;
            if (t2 == 1) p.Cooldown += 0.08f; else if (t2 == 2) p.Speed += 0.06f;
            if (focus == 1) p.Damage += 0.08f; else if (focus == 2) p.Armor += 0.06f;
            return p;
        }

        // Permanent bonuses for reaching these levels.
        public static Power MasteryPower(int level)
        {
            Power p = Power.None;
            if (level >= 40) { p.Health += 0.04f; p.Damage += 0.04f; }
            if (level >= 50) p.Crit += 0.03f;
            if (level >= 75) { p.Health += 0.05f; p.Damage += 0.05f; }
            if (level >= 100) { p.Crit += 0.04f; p.Cooldown += 0.05f; }
            return p;
        }

        // Changes the look of the hero: 0 plain, 1 cape glow, 2 weapon glow, 3 full aura.
        public static int Evolution(int level) { return level >= 75 ? 3 : level >= 50 ? 2 : level >= 20 ? 1 : 0; }
    }

    // Bonuses from gear, talents and trophies. Equal duels always use Power.None.
    public struct Power
    {
        public float Health, Damage;        // multipliers
        public float Armor, Speed, Haste, Crit, CritDamage, Cooldown, Healing, Resist;      // extra fractions, 0.1 = 10%
        public Power(float health, float damage) : this() { Health = health; Damage = damage; }
        public static Power None { get { return new Power(1, 1); } }

        public Power Plus(Power o)
        {
            return new Power(Health + o.Health - 1, Damage + o.Damage - 1)
            {
                Armor = Armor + o.Armor, Speed = Speed + o.Speed, Haste = Haste + o.Haste, Crit = Crit + o.Crit, CritDamage = CritDamage + o.CritDamage,
                Cooldown = Cooldown + o.Cooldown, Healing = Healing + o.Healing, Resist = Resist + o.Resist
            };
        }

        // Hard limits, so no mix of gear can break the game.
        public Power Capped()
        {
            Power p = this;
            p.Armor = Math.Min(0.5f, p.Armor); p.Speed = Math.Min(0.25f, p.Speed); p.Haste = Math.Min(0.5f, p.Haste);
            p.Crit = Math.Min(0.5f, p.Crit); p.CritDamage = Math.Min(1f, p.CritDamage); p.Cooldown = Math.Min(0.35f, p.Cooldown);
            p.Healing = Math.Min(0.6f, p.Healing); p.Resist = Math.Min(0.5f, p.Resist);
            return p;
        }
    }
}

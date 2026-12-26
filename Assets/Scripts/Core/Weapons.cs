using System;

namespace RuneTrap.Core
{
    // EDIT THIS FILE to change the weapons. Health is 100, a vest adds up to 50. Angles are degrees, times seconds, ways metres.
    // Saved numbers: only add new weapons at the end.
    public enum Kind { Rifle, Smg, Shotgun, Sniper, Gunner, Pistol, Knife, Throw }
    public enum Fire { Auto, Burst, Single, Bolt }

    public class Weapon
    {
        public int Id;
        public string Key, Name, Text;
        public Kind Kind;
        public Fire Mode;
        public float Damage, Head = 2.4f, Limb = 0.8f;         // Limb: legs. Arms count like the chest, because they hold the gun in front of it.
        public float Rate;                          // shots per second
        public int Magazine, Spare, Pellets = 1, Burst = 3;
        public float Reload, Draw = 0.5f;
        public float Full = 25, Far = 0.6f;         // full damage up to here, this share from twice the way on
        public float Hip = 2.4f, Aimed = 0.5f, Moving = 1.6f, Bloom = 0.35f;
        public float Kick = 0.6f, Side = 0.25f;     // how the view climbs
        public float Walk = 1, Zoom = 1.35f;
        public bool Scope;
        public int Price, Level;

        public int Slot { get { return Kind == Kind.Pistol ? 1 : Kind == Kind.Knife ? 2 : Kind == Kind.Throw ? 3 : 0; } }
        public string Icon { get { return Kind == Kind.Rifle ? "rifle" : Kind == Kind.Smg ? "smg" : Kind == Kind.Shotgun ? "shotgun" : Kind == Kind.Sniper ? "sniper" : Kind == Kind.Gunner ? "mg" : Kind == Kind.Pistol ? "pistol" : Kind == Kind.Knife ? "knife" : Key == "frag" ? "grenade" : Key; } }
        public string Type { get { return Kind == Kind.Rifle ? "RIFLE" : Kind == Kind.Smg ? "SMG" : Kind == Kind.Shotgun ? "SHOTGUN" : Kind == Kind.Sniper ? "SNIPER" : Kind == Kind.Gunner ? "MACHINE GUN" : Kind == Kind.Pistol ? "PISTOL" : Kind == Kind.Knife ? "MELEE" : "THROW"; } }

        // The part of the damage that is left after this way.
        public float Share(float way) { return way <= Full ? 1 : Num.Lerp(1, Far, Num.Clamp01((way - Full) / Full)); }
    }

    public static class Weapons
    {
        public static readonly Weapon[] All =
        {
            // rifles
            new Weapon { Key = "ak47", Name = "AK-47", Text = "Hits hard and climbs. The favourite of the world.", Kind = Kind.Rifle, Damage = 27, Head = 2.6f, Rate = 9.6f, Magazine = 30, Spare = 120, Reload = 2.4f, Full = 32, Hip = 2.7f, Aimed = 0.55f, Bloom = 0.42f, Kick = 0.86f, Side = 0.36f, Walk = 0.95f },
            new Weapon { Key = "m4a1", Name = "M4A1", Text = "Calm and exact. Good for every fight.", Kind = Kind.Rifle, Damage = 23, Head = 2.4f, Rate = 11.6f, Magazine = 30, Spare = 120, Reload = 2.2f, Full = 34, Hip = 2.3f, Aimed = 0.42f, Bloom = 0.32f, Kick = 0.58f, Side = 0.2f, Walk = 0.96f, Zoom = 1.5f },
            new Weapon { Key = "m16", Name = "M16", Text = "Three bullets with every pull. Aim at the chest.", Kind = Kind.Rifle, Mode = Fire.Burst, Damage = 26, Head = 2.4f, Rate = 14, Magazine = 30, Spare = 120, Reload = 2.2f, Full = 42, Hip = 2.3f, Aimed = 0.3f, Bloom = 0.22f, Kick = 0.5f, Side = 0.12f, Walk = 0.95f, Zoom = 1.6f, Price = 900, Level = 3 },
            new Weapon { Key = "scar", Name = "SCAR", Text = "Heavy bullets for long streets.", Kind = Kind.Rifle, Damage = 29, Head = 2.4f, Rate = 8.6f, Magazine = 25, Spare = 100, Reload = 2.4f, Full = 42, Hip = 2.6f, Aimed = 0.38f, Bloom = 0.36f, Kick = 0.74f, Side = 0.2f, Walk = 0.94f, Zoom = 1.6f, Price = 1800, Level = 8 },
            new Weapon { Key = "aug", Name = "AUG", Text = "Its own sight on top. Strong at a distance.", Kind = Kind.Rifle, Damage = 24, Head = 2.4f, Rate = 10.6f, Magazine = 30, Spare = 120, Reload = 2.6f, Full = 44, Hip = 2.6f, Aimed = 0.28f, Bloom = 0.3f, Kick = 0.56f, Side = 0.18f, Walk = 0.94f, Zoom = 2.2f, Price = 2600, Level = 14 },
            new Weapon { Key = "famas", Name = "FAMAS", Text = "Very quick shots, small magazine.", Kind = Kind.Rifle, Damage = 21, Head = 2.4f, Rate = 14.2f, Magazine = 25, Spare = 125, Reload = 2.3f, Full = 26, Hip = 2.4f, Aimed = 0.5f, Bloom = 0.36f, Kick = 0.62f, Side = 0.3f, Walk = 0.96f, Price = 2200, Level = 11 },
            // close range
            new Weapon { Key = "mp5", Name = "MP5", Text = "Light and steady. Run and shoot.", Kind = Kind.Smg, Damage = 19, Head = 2.2f, Rate = 13, Magazine = 30, Spare = 150, Reload = 2, Draw = 0.4f, Full = 16, Far = 0.45f, Hip = 1.9f, Aimed = 0.7f, Moving = 0.8f, Bloom = 0.24f, Kick = 0.4f, Side = 0.2f, Walk = 1.04f },
            new Weapon { Key = "uzi", Name = "UZI", Text = "Empties itself in a moment. Stay close.", Kind = Kind.Smg, Damage = 16, Head = 2.2f, Rate = 16.6f, Magazine = 32, Spare = 160, Reload = 1.9f, Draw = 0.35f, Full = 13, Far = 0.4f, Hip = 2.4f, Aimed = 1, Moving = 0.7f, Bloom = 0.22f, Kick = 0.44f, Side = 0.34f, Walk = 1.07f, Price = 700, Level = 2 },
            new Weapon { Key = "p90", Name = "P90", Text = "Fifty bullets without a pause.", Kind = Kind.Smg, Damage = 17, Head = 2.1f, Rate = 15, Magazine = 50, Spare = 150, Reload = 2.9f, Draw = 0.45f, Full = 18, Far = 0.45f, Hip = 2, Aimed = 0.75f, Moving = 0.8f, Bloom = 0.2f, Kick = 0.42f, Side = 0.24f, Walk = 1.02f, Price = 2400, Level = 12 },
            new Weapon { Key = "m870", Name = "M870", Text = "Pump gun. One good shot ends it.", Kind = Kind.Shotgun, Mode = Fire.Bolt, Damage = 14, Head = 1.4f, Limb = 0.9f, Rate = 1.15f, Pellets = 9, Magazine = 6, Spare = 30, Reload = 2.8f, Full = 8, Far = 0.2f, Hip = 3.6f, Aimed = 2.8f, Moving = 0.4f, Bloom = 0, Kick = 3.2f, Side = 0.5f, Walk = 0.98f, Zoom = 1.2f, Price = 600, Level = 2 },
            new Weapon { Key = "m1014", Name = "M1014", Text = "Shotgun without pumping. Seven quick blasts.", Kind = Kind.Shotgun, Mode = Fire.Single, Damage = 10, Head = 1.4f, Limb = 0.9f, Rate = 3.4f, Pellets = 8, Magazine = 7, Spare = 35, Reload = 3, Full = 8, Far = 0.2f, Hip = 4, Aimed = 3.2f, Moving = 0.4f, Bloom = 0.5f, Kick = 2.3f, Side = 0.5f, Walk = 0.96f, Zoom = 1.2f, Price = 1900, Level = 9 },
            new Weapon { Key = "spas", Name = "SPAS-12", Text = "Tight and brutal. Slow hands needed.", Kind = Kind.Shotgun, Mode = Fire.Single, Damage = 13, Head = 1.4f, Limb = 0.9f, Rate = 2, Pellets = 9, Magazine = 8, Spare = 32, Reload = 3.4f, Full = 10, Far = 0.2f, Hip = 3.2f, Aimed = 2.4f, Moving = 0.5f, Bloom = 0.6f, Kick = 2.9f, Side = 0.5f, Walk = 0.92f, Zoom = 1.2f, Price = 3000, Level = 17 },
            // long range
            new Weapon { Key = "awm", Name = "AWM", Text = "One bullet to the chest is enough. Take your time.", Kind = Kind.Sniper, Mode = Fire.Bolt, Damage = 125, Head = 2, Limb = 0.76f, Rate = 0.72f, Magazine = 5, Spare = 25, Reload = 3.3f, Draw = 0.8f, Full = 200, Hip = 6, Aimed = 0.02f, Moving = 4, Bloom = 0, Kick = 3.4f, Side = 0.3f, Walk = 0.86f, Zoom = 5, Scope = true, Price = 1500, Level = 5 },
            new Weapon { Key = "svd", Name = "Dragunov", Text = "Two quick bullets instead of one.", Kind = Kind.Sniper, Mode = Fire.Single, Damage = 58, Head = 2.2f, Rate = 3.2f, Magazine = 10, Spare = 40, Reload = 2.8f, Draw = 0.7f, Full = 120, Hip = 5, Aimed = 0.06f, Moving = 3, Bloom = 0.5f, Kick = 1.9f, Side = 0.4f, Walk = 0.9f, Zoom = 4, Scope = true, Price = 2800, Level = 15 },
            // heavy
            new Weapon { Key = "m249", Name = "M249", Text = "A hundred bullets. Lie down with it.", Kind = Kind.Gunner, Damage = 22, Head = 2.2f, Rate = 12.4f, Magazine = 100, Spare = 200, Reload = 5, Draw = 0.9f, Full = 34, Hip = 3.6f, Aimed = 0.9f, Moving = 2.4f, Bloom = 0.2f, Kick = 0.52f, Side = 0.3f, Walk = 0.82f, Price = 2500, Level = 13 },
            new Weapon { Key = "minigun", Name = "Gatling", Text = "A storm of lead. You will be slow.", Kind = Kind.Gunner, Damage = 15, Head = 2, Rate = 22, Magazine = 200, Spare = 200, Reload = 6, Draw = 1.2f, Full = 26, Hip = 3.4f, Aimed = 2.2f, Moving = 1.4f, Bloom = 0.06f, Kick = 0.2f, Side = 0.24f, Walk = 0.7f, Zoom = 1.15f, Price = 5000, Level = 25 },
            // pistols
            new Weapon { Key = "m9", Name = "M9", Text = "Reliable helper when the rifle is empty.", Kind = Kind.Pistol, Mode = Fire.Single, Damage = 24, Head = 2.4f, Rate = 6.4f, Magazine = 15, Spare = 60, Reload = 1.5f, Draw = 0.3f, Full = 16, Far = 0.5f, Hip = 1.6f, Aimed = 0.6f, Moving = 0.7f, Bloom = 0.7f, Kick = 1, Side = 0.3f, Walk = 1.08f },
            new Weapon { Key = "p226", Name = "P226", Text = "Stronger bullets, fewer of them.", Kind = Kind.Pistol, Mode = Fire.Single, Damage = 31, Head = 2.4f, Rate = 5, Magazine = 12, Spare = 48, Reload = 1.6f, Draw = 0.3f, Full = 20, Far = 0.5f, Hip = 1.6f, Aimed = 0.5f, Moving = 0.7f, Bloom = 0.8f, Kick = 1.2f, Side = 0.3f, Walk = 1.08f, Price = 500, Level = 2 },
            new Weapon { Key = "eagle", Name = "Eagle .50", Text = "The hand cannon. Two hits, done.", Kind = Kind.Pistol, Mode = Fire.Single, Damage = 52, Head = 2.4f, Rate = 2.8f, Magazine = 7, Spare = 35, Reload = 2, Draw = 0.4f, Full = 24, Far = 0.5f, Hip = 2.2f, Aimed = 0.5f, Moving = 1.2f, Bloom = 1.8f, Kick = 3, Side = 0.5f, Walk = 1.04f, Price = 1400, Level = 7 },
            new Weapon { Key = "glock", Name = "G18", Text = "A pistol that thinks it is an SMG.", Kind = Kind.Pistol, Damage = 15, Head = 2.2f, Rate = 17, Magazine = 20, Spare = 100, Reload = 1.6f, Draw = 0.3f, Full = 11, Far = 0.4f, Hip = 2.4f, Aimed = 1.2f, Moving = 0.7f, Bloom = 0.4f, Kick = 0.7f, Side = 0.4f, Walk = 1.08f, Price = 1600, Level = 10 },
            new Weapon { Key = "revolver", Name = "Python", Text = "Six heavy arguments.", Kind = Kind.Pistol, Mode = Fire.Single, Damage = 62, Head = 2.2f, Rate = 2, Magazine = 6, Spare = 30, Reload = 2.6f, Draw = 0.4f, Full = 30, Far = 0.5f, Hip = 2, Aimed = 0.3f, Moving = 1.2f, Bloom = 2, Kick = 3.4f, Side = 0.5f, Walk = 1.04f, Price = 2000, Level = 16 },
            // blades: Full is the reach
            new Weapon { Key = "knife", Name = "Combat Knife", Text = "Run faster with it. From behind it always kills.", Kind = Kind.Knife, Mode = Fire.Single, Damage = 55, Head = 1.4f, Limb = 1, Rate = 2, Draw = 0.25f, Full = 1.9f, Walk = 1.16f },
            new Weapon { Key = "karambit", Name = "Karambit", Text = "Quick cuts.", Kind = Kind.Knife, Mode = Fire.Single, Damage = 45, Head = 1.4f, Limb = 1, Rate = 2.7f, Draw = 0.2f, Full = 1.8f, Walk = 1.17f, Price = 1800, Level = 6 },
            new Weapon { Key = "machete", Name = "Machete", Text = "Longer reach.", Kind = Kind.Knife, Mode = Fire.Single, Damage = 60, Head = 1.4f, Limb = 1, Rate = 1.7f, Draw = 0.3f, Full = 2.3f, Walk = 1.13f, Price = 1200, Level = 4 },
            new Weapon { Key = "axe", Name = "Axe", Text = "Slow, but nobody asks twice.", Kind = Kind.Knife, Mode = Fire.Single, Damage = 90, Head = 1.4f, Limb = 1, Rate = 1.15f, Draw = 0.35f, Full = 2.1f, Walk = 1.1f, Price = 2600, Level = 18 },
            // thrown
            new Weapon { Key = "frag", Name = "Frag Grenade", Text = "Explodes after two and a half seconds.", Kind = Kind.Throw, Damage = 130, Magazine = 2, Full = 6 },
            new Weapon { Key = "flash", Name = "Flashbang", Text = "Blinds everybody who looks at it.", Kind = Kind.Throw, Damage = 0, Magazine = 2, Full = 16, Price = 400, Level = 2 },
            new Weapon { Key = "smoke", Name = "Smoke Grenade", Text = "A wall of smoke for twelve seconds.", Kind = Kind.Throw, Damage = 0, Magazine = 2, Full = 4.2f, Price = 400, Level = 3 },
            new Weapon { Key = "molotov", Name = "Molotov", Text = "Fire on the ground. Nobody passes.", Kind = Kind.Throw, Damage = 22, Magazine = 1, Full = 3.2f, Price = 900, Level = 6 },
        };

        // First the numbers, then everything that looks them up.
        static Weapons() { for (int i = 0; i < All.Length; i++) All[i].Id = i; Starter = new[] { IdOf("ak47"), IdOf("m9"), IdOf("knife"), IdOf("frag") }; }
        public static Weapon Get(int id) { return id >= 0 && id < All.Length ? All[id] : null; }
        public static Weapon Get(string key) { foreach (Weapon w in All) if (w.Key == key) return w; return null; }
        public static int IdOf(string key) { Weapon w = Get(key); return w != null ? w.Id : -1; }
        public static readonly int[] Starter;
        public static bool Fits(int id, int slot) { Weapon w = Get(id); return w != null && w.Slot == slot; }
    }

    // ---------------- soldiers and their skills ----------------

    public enum Skill { Shield, Scan, Strike, Heal, Rush, Cloak, Plates, Mine, Supply }

    public class SkillDef { public Skill Id; public string Name, Text, Icon; public float Wait, Time; }

    // Saved numbers: only add new soldiers at the end. The first four stand where the four old classes stood.
    public class Man { public int Id; public string Key, Name, Text; public Skill Skill; public int Price, Level; }

    public static class Men
    {
        public static readonly SkillDef[] Skills =
        {
            new SkillDef { Id = Skill.Shield, Name = "Riot Shield", Text = "Places a shield that stops 400 damage.", Icon = "shield", Wait = 26, Time = 14 },
            new SkillDef { Id = Skill.Scan, Name = "Scan", Text = "Your team sees all enemies within 35 m, even behind walls.", Icon = "scan", Wait = 30, Time = 5 },
            new SkillDef { Id = Skill.Strike, Name = "Air Strike", Text = "Six bombs fall where you aim after two seconds.", Icon = "strike", Wait = 45, Time = 2.2f },
            new SkillDef { Id = Skill.Heal, Name = "Med Station", Text = "Heals everybody of your team close to it.", Icon = "heal", Wait = 30, Time = 10 },
            new SkillDef { Id = Skill.Rush, Name = "Adrenaline", Text = "Faster legs, faster hands, steadier gun.", Icon = "speed", Wait = 26, Time = 7 },
            new SkillDef { Id = Skill.Cloak, Name = "Cloak", Text = "Nearly invisible until you shoot.", Icon = "ghost", Wait = 30, Time = 6 },
            new SkillDef { Id = Skill.Plates, Name = "Heavy Plates", Text = "Puts on 75 armour at once.", Icon = "vest", Wait = 28, Time = 0.1f },
            new SkillDef { Id = Skill.Mine, Name = "Mine", Text = "Explodes when an enemy comes near. Two at a time.", Icon = "bomb", Wait = 20, Time = 90 },
            new SkillDef { Id = Skill.Supply, Name = "Supply Drop", Text = "Ammunition and a grenade for everybody around you.", Icon = "ammo", Wait = 26, Time = 0.1f },
        };

        public static readonly Man[] All =
        {
            new Man { Key = "swat", Name = "Viper", Text = "Special unit. Opens every door.", Skill = Skill.Shield, Price = 1200, Level = 4 },
            new Man { Key = "scout", Name = "Hawk", Text = "Finds everybody before they find him.", Skill = Skill.Scan },
            new Man { Key = "commando", Name = "Red", Text = "Paratrooper with friends in the sky.", Skill = Skill.Strike, Price = 2400, Level = 10 },
            new Man { Key = "medic", Name = "Doc", Text = "Nobody is left behind.", Skill = Skill.Heal },
            new Man { Key = "ranger", Name = "Ranger", Text = "Always the first at the front.", Skill = Skill.Rush },
            new Man { Key = "agent", Name = "Shade", Text = "You never saw him.", Skill = Skill.Cloak, Price = 1800, Level = 7 },
            new Man { Key = "riot", Name = "Bastion", Text = "A wall on two legs.", Skill = Skill.Plates, Price = 3000, Level = 14 },
            new Man { Key = "rebel", Name = "Ghost", Text = "Knows every street and every trap.", Skill = Skill.Mine, Price = 1500, Level = 6 },
            new Man { Key = "valkyrie", Name = "Valkyrie", Text = "Always has a magazine for you.", Skill = Skill.Supply },
            new Man { Key = "nurse", Name = "Angel", Text = "Field doctor under fire.", Skill = Skill.Heal, Price = 1000, Level = 3 },
            new Man { Key = "guard", Name = "Raven", Text = "Watches from the shadows.", Skill = Skill.Scan, Price = 1600, Level = 8 },
        };
        static Men() { for (int i = 0; i < All.Length; i++) All[i].Id = i; }
        public static Man Get(int id) { return id >= 0 && id < All.Length ? All[id] : null; }
        public static SkillDef Of(int man) { return Skills[(int)All[man].Skill]; }
        public const int Starter = 4;
    }
}

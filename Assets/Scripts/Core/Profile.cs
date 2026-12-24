using System;

namespace RuneTrap.Core
{
    // EDIT Shop below to change items and prices.
    public class Weapon
    {
        public string Name;
        public int Price, Damage;       // Damage = bonus in percent
        public string[] Show;           // parts of the character file that are visible
        public Weapon(string name, int price, int damage, params string[] show) { Name = name; Price = price; Damage = damage; Show = show; }
    }

    public class Armour
    {
        public string Name;
        public int Price, Health;       // Health = bonus in percent
        public Armour(string name, int price, int health) { Name = name; Price = price; Health = health; }
    }

    public class Outfit                 // looks only, never power
    {
        public string Name;
        public int Price;
        public uint Tint;
        public Outfit(string name, int price, uint tint) { Name = name; Price = price; Tint = tint; }
    }

    public static class Shop
    {
        public static readonly Weapon[][] Weapons =
        {
            new[] { new Weapon("Iron Sword", 0, 0, "1H_Sword", "Rectangle_Shield"), new Weapon("Spiked Guard", 300, 10, "1H_Sword", "Spike_Shield"), new Weapon("Greatsword", 900, 22, "2H_Sword") },
            new[] { new Weapon("Hand Crossbow", 0, 0, "1H_Crossbow"), new Weapon("Bow and Blade", 300, 10, "1H_Crossbow", "Knife_Offhand"), new Weapon("Heavy Crossbow", 900, 22, "2H_Crossbow") },
            new[] { new Weapon("Apprentice Wand", 0, 0, "1H_Wand"), new Weapon("Wand and Tome", 300, 10, "1H_Wand", "Spellbook_open"), new Weapon("Ember Staff", 900, 22, "2H_Staff") },
            new[] { new Weapon("Bone Axe", 0, 0, "1H_Axe"), new Weapon("Axe and Shield", 300, 10, "1H_Axe", "Barbarian_Round_Shield"), new Weapon("Great Axe", 900, 22, "2H_Axe") },
        };

        public static readonly Armour[] Armours = { new Armour("Cloth", 0, 0), new Armour("Leather", 250, 10), new Armour("Steel", 800, 22) };

        public static readonly Outfit[] Outfits =
        {
            new Outfit("Classic", 0, 0xFFFFFF), new Outfit("Crimson", 200, 0xFFB0A8), new Outfit("Frost", 350, 0xB5DEFF),
            new Outfit("Shadow", 500, 0x8E8EA0), new Outfit("Golden", 1200, 0xFFE08A),
        };
    }

    public enum ShopKind { Weapon, Armour, Outfit }

    // Everything the player owns. No Unity here, so it can be tested and later moved to a server.
    public class Profile
    {
        public readonly Progress[] Heroes = { new Progress(), new Progress(), new Progress(), new Progress() };
        public int Vocation { get; private set; } = -1;
        public int BuildMask;
        public readonly int[] Stars = new int[24];
        public bool Choose(ClassId id) {
            if (Vocation != -1 || (uint)id >= 4) return false;
            Vocation = (int)id;
            return true;
        }
        public bool Open(int n) {
            if (n < 0 || n >= Stars.Length) return false;
            if (Stars[n] != 0 || n == 0) return true;
            int slot = n % 6;
            return Stars[n - (slot == 3 || slot == 5 ? 2 : 1)] != 0;
        }
        public int Next {
            get {
                for (int n = 0; n < Stars.Length; n++)
                    if (n%6 != 2 && n%6 != 4 && Stars[n] == 0 && Open(n)) return n;
                return 23;
            }
        }
        public int StarCount {
            get { int sum = 0; foreach (int v in Stars) sum += Count(v); return sum; }
        }
        public static int Count(int v) { return (v&1) + ((v>>1)&1) + ((v>>2)&1); }
        public int Gold, MissionsDone, Trophies, HuntBest, PvpWins, PvpLosses;
        readonly int[,] owned = new int[4, 3];      // bit list per class and shop row; bit 0 is free
        readonly int[,] worn = new int[4, 3];

        public bool Owns(ClassId c, ShopKind k, int i) { return i == 0 || (owned[(int)c, (int)k] & (1 << i)) != 0; }
        public int Worn(ClassId c, ShopKind k) { return worn[(int)c, (int)k]; }

        public static int Price(ClassId c, ShopKind k, int i)
        {
            return k == ShopKind.Weapon ? Shop.Weapons[(int)c][i].Price : k == ShopKind.Armour ? Shop.Armours[i].Price : Shop.Outfits[i].Price;
        }

        // Wears the item if owned, otherwise buys it when there is enough gold.
        public bool BuyOrWear(ClassId c, ShopKind k, int i)
        {
            if ((int)c != Vocation) return false;
            if (!Owns(c, k, i))
            {
                int price = Price(c, k, i);
                if (Gold < price) return false;
                Gold -= price;
                owned[(int)c, (int)k] |= 1 << i;
            }
            worn[(int)c, (int)k] = i;
            return true;
        }

        public int TrophyCount { get { int n = 0; for (int i = 0; i < 4; i++) if ((Trophies & (1 << i)) != 0) n++; return n; } }

        // Gear + 3% for every boss trophy. Used in missions and boss hunt only.
        public Power PowerOf(ClassId c)
        {
            float t = 3 * TrophyCount;
            return new Power(1 + (Shop.Armours[Worn(c, ShopKind.Armour)].Health + t) / 100f,
                             1 + (Shop.Weapons[(int)c][Worn(c, ShopKind.Weapon)].Damage + t) / 100f);
        }

        // Records a mission result and returns the gold earned.
        public int FinishMission(int index, bool won, int objectives)
        {
            Mission m = Missions.All[index];
            if (!Open(index)) return 0;
            bool first = Stars[index] == 0;
            int before = StarCount;
            if (won) Stars[index] |= 1 | (objectives & 6);
            int gold = won ? (first ? m.Gold : m.Gold / 2) : 8;
            gold += 100 * (StarCount / 12 - before / 12);
            Gold += gold;
            if (won && m.Boss >= 0) Trophies |= 1 << m.Boss;
            return gold;
        }

        public void Load(Func<string, int, int> get)
        {
            int id = get("rt.hero", -1);
            Vocation = id >= 0 && id < 4 ? id : -1;
            BuildMask = get("rt.skills", 0) & 7;
            Gold = get("gold", 0); MissionsDone = get("missions", 0); Trophies = get("trophies", 0); HuntBest = get("hunt", 0);
            if (get("rt.map", 0) == 0) {
                for (int i = 0; i < Math.Min(12, MissionsDone); i++)
                {
                    int n = (i/3)*6;
                    Stars[n] = 1;
                    if (i%3 >= 1) Stars[n+1] = Stars[n+3] = 1;
                    if (i%3 == 2) Stars[n+5] = 1;
                }
            } else for (int n = 0; n < Stars.Length; n++) Stars[n] = get("rt.star."+n,0)&7;
            PvpWins = get("pvpw", 0); PvpLosses = get("pvpl", 0);
            for (int c = 0; c < 4; c++)
            {
                string k = "c" + c + ".";
                Progress p = Heroes[c];
                p.Level = get(k + "level", 1); p.Xp = get(k + "xp", 0);
                p.WeaponSkill = get(k + "ws", Progress.StartSkill); p.WeaponTries = get(k + "wt", 0);
                p.MagicSkill = get(k + "ms", Progress.StartSkill); p.MagicTries = get(k + "mt", 0);
                for (int i = 0; i < 3; i++) { owned[c, i] = get(k + "own" + i, 0); worn[c, i] = get(k + "worn" + i, 0); }
            }
        }

        public void Save(Action<string, int> set)
        {
            for (int n = 0; n < Stars.Length; n++) set("rt.star."+n, Stars[n]);
            set("rt.map",1); set("rt.hero",Vocation); set("rt.skills",BuildMask);
            set("gold", Gold); set("missions", MissionsDone); set("trophies", Trophies); set("hunt", HuntBest);
            set("pvpw", PvpWins); set("pvpl", PvpLosses);
            for (int c = 0; c < 4; c++)
            {
                string k = "c" + c + ".";
                Progress p = Heroes[c];
                set(k + "level", p.Level); set(k + "xp", p.Xp);
                set(k + "ws", p.WeaponSkill); set(k + "wt", p.WeaponTries);
                set(k + "ms", p.MagicSkill); set(k + "mt", p.MagicTries);
                for (int i = 0; i < 3; i++) { set(k + "own" + i, owned[c, i]); set(k + "worn" + i, worn[c, i]); }
            }
        }
    }
}

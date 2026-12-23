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
        public int FinishMission(int index, bool won)
        {
            Mission m = Missions.All[index];
            bool first = index >= MissionsDone;
            int gold = won ? (first ? m.Gold : m.Gold / 2) : 8;
            Gold += gold;
            if (won && first) MissionsDone = index + 1;
            if (won && m.Boss >= 0) Trophies |= 1 << m.Boss;
            return gold;
        }

        public void Load(Func<string, int, int> get)
        {
            Gold = get("gold", 0); MissionsDone = get("missions", 0); Trophies = get("trophies", 0); HuntBest = get("hunt", 0);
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

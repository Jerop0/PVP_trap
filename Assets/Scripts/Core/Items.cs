// EDIT THIS FILE to change equipment, cosmetics and prices.
using System;
using System.Collections.Generic;

namespace RuneTrap.Core
{
    public enum ItemSlot { Weapon, Helmet, Armor, Boots, Ring, Amulet, Relic }
    public enum Rarity { Common, Uncommon, Rare, Epic, Legendary, Mythic }

    public class ItemDef
    {
        public int Id, Class = -1, Level, Price;      // Class -1 = everybody
        public ItemSlot Slot;
        public Rarity Rarity;
        public string Name;
        public string[] Show = { };         // weapon parts of the character model that are visible
        public Power Base;

        public Power Stats(int plus)
        {
            float k = 1 + 0.08f * plus;
            Power b = Base;
            return new Power(1 + (b.Health - 1) * k, 1 + (b.Damage - 1) * k + (Slot == ItemSlot.Weapon ? 0.01f * plus : 0))
            { Armor = b.Armor * k, Speed = b.Speed * k, Crit = b.Crit * k, CritDamage = b.CritDamage * k, Cooldown = b.Cooldown * k, Healing = b.Healing * k, Resist = b.Resist * k, Haste = b.Haste * k };
        }
    }

    // One owned item, stored as a single number.
    public struct Item
    {
        public int Def, Plus;
        public Item(int def, int plus) { Def = def; Plus = plus; }
        public ItemDef Info { get { return Items.All[Def]; } }
        public Power Stats { get { return Info.Stats(Plus); } }
        public int Pack() { return Def | (Plus << 8); }
        public static bool TryUnpack(int v, out Item i)
        {
            i = new Item(v & 255, (v >> 8) & 15);
            return v >= 0 && v < 4096 && i.Def < Items.All.Length && i.Plus <= Items.MaxPlus;
        }
        // One number to compare items at a glance.
        public int Score
        {
            get
            {
                Power p = Stats;
                return (int)Math.Round(((p.Health - 1) + (p.Damage - 1) + p.Armor * 1.4f + p.Speed * 1.5f + p.Crit * 0.8f + p.CritDamage * 0.3f + p.Cooldown + p.Healing * 0.6f + p.Resist * 0.5f + p.Haste) * 1000) + 10 * ((int)Info.Rarity + 1);
            }
        }
    }

    public static class Items
    {
        public const int MaxPlus = 10, Tiers = 6, Slots = 7;
        static readonly int[] Levels = { 1, 5, 10, 20, 35, 50 }, Prices = { 0, 300, 900, 2400, 6000, 15000 };
        static readonly float[] Main = { 0, 0.10f, 0.22f, 0.32f, 0.44f, 0.58f };

        static readonly string[][] WeaponNames =
        {
            new[] { "Iron Sword", "Spiked Guard", "Greatsword", "Warden's Oath", "Twin Bells", "Dawnbreaker" },
            new[] { "Hand Crossbow", "Bow and Blade", "Heavy Crossbow", "Night Talon", "Falcon's Eye", "Last Light" },
            new[] { "Apprentice Wand", "Wand and Tome", "Ember Staff", "Cinder Grimoire", "Sunspire", "Heart of Ash" },
            new[] { "Bone Axe", "Axe and Shield", "Great Axe", "Storm Cleavers", "Elder Totem Axe", "Voice of Winter" },
        };
        static readonly string[][][] Looks =
        {
            new[] { new[] { "1H_Sword", "Rectangle_Shield" }, new[] { "1H_Sword", "Spike_Shield" }, new[] { "2H_Sword" }, new[] { "1H_Sword", "Badge_Shield" }, new[] { "1H_Sword", "1H_Sword_Offhand" }, new[] { "2H_Sword" } },
            new[] { new[] { "1H_Crossbow" }, new[] { "1H_Crossbow", "Knife_Offhand" }, new[] { "2H_Crossbow" }, new[] { "1H_Crossbow", "Knife_Offhand" }, new[] { "2H_Crossbow" }, new[] { "2H_Crossbow" } },
            new[] { new[] { "1H_Wand" }, new[] { "1H_Wand", "Spellbook_open" }, new[] { "2H_Staff" }, new[] { "1H_Wand", "Spellbook" }, new[] { "2H_Staff" }, new[] { "2H_Staff", "Spellbook_open" } },
            new[] { new[] { "1H_Axe" }, new[] { "1H_Axe", "Barbarian_Round_Shield" }, new[] { "2H_Axe" }, new[] { "1H_Axe", "1H_Axe_Offhand" }, new[] { "2H_Axe" }, new[] { "2H_Axe" } },
        };
        static readonly string[][] Names =
        {
            null,
            new[] { "Cloth Hood", "Leather Cap", "Steel Helm", "Runed Helm", "Crown of Embers", "Bell Keeper's Crown" },
            new[] { "Cloth", "Leather", "Steel", "Runed Plate", "Frostguard", "Mantle of Dawn" },
            new[] { "Worn Boots", "Road Boots", "Swift Boots", "Ash Walkers", "Windsteps", "Boots of the Fifth Bell" },
            new[] { "Copper Ring", "Silver Ring", "Hunter's Ring", "Ring of Embers", "Ring of Storms", "Regent's Signet" },
            new[] { "Bone Amulet", "Rune Amulet", "Amulet of Focus", "Amulet of Tides", "Amulet of the Seal", "Mara's Amulet" },
            new[] { "Cracked Bell", "Grave Lantern", "Ember Core", "Frozen Tear", "Rot Seed", "Fifth Bell Shard" },
        };

        // Weapons first (class * 6 + tier), then the other slots (24 + (slot - 1) * 6 + tier).
        public static readonly ItemDef[] All = Build();
        public static int IdOf(ItemSlot slot, int tier, ClassId c) { return slot == ItemSlot.Weapon ? (int)c * Tiers + tier : 24 + ((int)slot - 1) * Tiers + tier; }

        static ItemDef[] Build()
        {
            var l = new List<ItemDef>();
            for (int c = 0; c < 4; c++)
                for (int t = 0; t < Tiers; t++)
                    l.Add(new ItemDef { Id = l.Count, Class = c, Slot = ItemSlot.Weapon, Rarity = (Rarity)t, Name = WeaponNames[c][t], Show = Looks[c][t], Level = Levels[t], Price = Prices[t], Base = new Power(1, 1 + Main[t]) });
            for (int s = 1; s < Slots; s++)
                for (int t = 0; t < Tiers; t++)
                {
                    float m = Main[t], u = 0.012f + m * 0.18f;
                    Power p = Power.None;
                    switch ((ItemSlot)s)
                    {
                        case ItemSlot.Helmet: p.Health = 1 + m * 0.35f; p.Resist = u; break;
                        case ItemSlot.Armor: p.Health = 1 + m; break;
                        case ItemSlot.Boots: p.Speed = u * 0.8f; break;
                        case ItemSlot.Ring: p.Crit = u; break;
                        case ItemSlot.Amulet: p.Cooldown = u; p.Healing = u; break;
                        case ItemSlot.Relic: p.Damage = 1 + m * 0.2f; p.CritDamage = u * 2; break;
                    }
                    l.Add(new ItemDef { Id = l.Count, Slot = (ItemSlot)s, Rarity = (Rarity)t, Name = Names[s][t], Level = Levels[t], Price = (int)(Prices[t] * ((ItemSlot)s == ItemSlot.Armor ? 0.88f : 0.6f)), Base = p });
                }
            return l.ToArray();
        }

        public static bool Fits(ItemDef d, ClassId c, int level) { return (d.Class < 0 || d.Class == (int)c) && level >= d.Level; }

        public static int UpgradeGold(Item i) { return 40 * ((int)i.Info.Rarity + 1) * (i.Plus + 1); }
        public static int UpgradeIron(Item i) { return ((int)i.Info.Rarity + 1) * (i.Plus + 2) / 2; }
        public static int SalvageIron(Item i) { return ((int)i.Info.Rarity + 1) * 2 + i.Plus * ((int)i.Info.Rarity + 1) / 2; }
        public static int CraftIron(ItemDef d) { int t = (int)d.Rarity; return 6 + 7 * t * t; }
        public static int CraftGold(ItemDef d) { return d.Price / 3; }

        public static readonly uint[] RarityColor = { 0xB5C2D4, 0x49C891, 0x658CFF, 0xB678FF, 0xF5C66A, 0xFF6A5A };
    }

    public enum CosmeticKind { Outfit, Wings, Aura, Frame, Victory, Spells, Title, Gun }

    // Looks only. Nothing here ever changes damage, health, hit sizes or attack warnings.
    public class Cosmetic
    {
        public int Id, Gold, Runes;         // both 0 = free or earned
        public CosmeticKind Kind;
        public string Name, Earn = "";
        public uint Tint = 0xFFFFFF;
        public int Style;
    }

    public static class Cosmetics
    {
        static Cosmetic C(int id, CosmeticKind kind, string name, int gold, int runes, uint tint, int style = 0, string earn = "")
        { return new Cosmetic { Id = id, Kind = kind, Name = name, Gold = gold, Runes = runes, Tint = tint, Style = style, Earn = earn }; }

        // The number is saved and used by the server: never change or reuse one.
        public static readonly Cosmetic[] All =
        {
            C(0, CosmeticKind.Outfit, "Classic", 0, 0, 0xFFFFFF), C(1, CosmeticKind.Outfit, "Crimson", 200, 0, 0xFFB0A8), C(2, CosmeticKind.Outfit, "Frost", 350, 0, 0xB5DEFF),
            C(3, CosmeticKind.Outfit, "Shadow", 500, 0, 0x8E8EA0), C(4, CosmeticKind.Outfit, "Golden", 1200, 0, 0xFFE08A),
            C(5, CosmeticKind.Outfit, "Verdant", 0, 180, 0xA8E8A0), C(6, CosmeticKind.Outfit, "Void", 0, 320, 0xC8A0FF), C(7, CosmeticKind.Outfit, "Bell Keeper", 0, 0, 0xFFF0C0, 0, "Finish the campaign"),
            C(20, CosmeticKind.Wings, "No wings", 0, 0, 0), C(21, CosmeticKind.Wings, "Spirit Wings", 0, 450, 0x70F0D8, 1), C(22, CosmeticKind.Wings, "Ember Wings", 0, 450, 0xFF8030, 2), C(23, CosmeticKind.Wings, "Raven Wings", 6000, 0, 0x50506A, 3),
            C(30, CosmeticKind.Aura, "No aura", 0, 0, 0), C(31, CosmeticKind.Aura, "Rune Circle", 2500, 0, 0x70B0FF, 1), C(32, CosmeticKind.Aura, "Drifting Embers", 0, 260, 0xFF9040, 2), C(33, CosmeticKind.Aura, "Bell Light", 0, 0, 0xF5C66A, 3, "Season pass"),
            C(40, CosmeticKind.Frame, "Bronze Frame", 0, 0, 0xB08050), C(41, CosmeticKind.Frame, "Silver Frame", 800, 0, 0xC8D4E4), C(42, CosmeticKind.Frame, "Gold Frame", 0, 120, 0xF5C66A), C(43, CosmeticKind.Frame, "Season Frame", 0, 0, 0xB678FF, 0, "Season pass"),
            C(50, CosmeticKind.Victory, "Cheer", 0, 0, 0xF5C66A), C(51, CosmeticKind.Victory, "Fireworks", 1500, 0, 0xFF8060, 1), C(52, CosmeticKind.Victory, "Bell Tower", 0, 220, 0xF5E0A0, 2),
            C(60, CosmeticKind.Spells, "Natural", 0, 0, 0xFFFFFF), C(61, CosmeticKind.Spells, "Moonlight", 0, 300, 0xA0C0FF, 1), C(62, CosmeticKind.Spells, "Rose", 0, 300, 0xFF90C0, 2),
            C(70, CosmeticKind.Title, "Apprentice", 0, 0, 0xB5C2D4), C(71, CosmeticKind.Title, "Seal Bearer", 0, 0, 0xF5C66A, 0, "Finish the campaign"), C(72, CosmeticKind.Title, "Boss Breaker", 0, 0, 0xEF625F, 0, "Beat 25 bosses"),
            C(73, CosmeticKind.Title, "Duelist", 0, 0, 0x658CFF, 0, "Win 25 duels"), C(74, CosmeticKind.Title, "Defender of the Bell", 0, 0, 0xB678FF, 0, "Season reward"),
            C(75, CosmeticKind.Title, "Trap Setter", 0, 0, 0xFFB65A, 0, "Spring 250 rune traps"), C(76, CosmeticKind.Title, "Warlord", 0, 0, 0xFF7A70, 0, "Win 100 battles"),
            C(80, CosmeticKind.Gun, "Rune Steel", 0, 0, 0xFFFFFF), C(81, CosmeticKind.Gun, "Obsidian", 900, 0, 0x4A4658, 1), C(82, CosmeticKind.Gun, "Copperwork", 1800, 0, 0xD98A52, 1),
            C(83, CosmeticKind.Gun, "Frostbite", 0, 200, 0x9ADCFF, 2), C(84, CosmeticKind.Gun, "Sunfire", 0, 260, 0xFFA040, 2), C(85, CosmeticKind.Gun, "Gravelight", 0, 260, 0x8AE8A0, 2),
            C(86, CosmeticKind.Gun, "Gilded", 0, 0, 0xF5C66A, 1, "Own every gun"),
        };

        public static Cosmetic Get(int id) { foreach (Cosmetic c in All) if (c.Id == id) return c; return null; }
        public static Cosmetic Default(CosmeticKind k) { foreach (Cosmetic c in All) if (c.Kind == k) return c; return null; }
    }
}

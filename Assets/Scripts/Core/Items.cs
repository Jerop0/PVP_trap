using System;
using System.Collections.Generic;

namespace RuneTrap.Core
{
    // EDIT THIS FILE to change outfits, weapon skins, dances and titles. They change the look and nothing else.
    // Frame and old numbers below 100 belonged to the first versions of the game and are not used any more.
    public enum CosmeticKind { Outfit, Skin, Dance, Title }
    public enum Rarity { Common, Uncommon, Rare, Epic, Legendary }

    public class Cosmetic
    {
        public int Id, Gold, Runes;             // both 0 = free or earned
        public CosmeticKind Kind;
        public string Name, Earn = "";
        public Rarity Rarity;
        public uint A, B, C;                    // dark, middle and light colour of the paint
        public int Style;                       // 0 = as made, 1 = cloth or matt paint, 2 = metal, 3 = crystal, 4 = glowing lines
        public float Scale = 1;                 // size of the pattern
        public bool Free { get { return Gold == 0 && Runes == 0 && Earn == ""; } }
    }

    public static class Cosmetics
    {
        static Cosmetic C(int id, CosmeticKind kind, string name, Rarity rarity, int gold, int runes, uint a = 0, uint b = 0, uint c = 0, int style = 0, float scale = 1, string earn = "")
        { return new Cosmetic { Id = id, Kind = kind, Name = name, Rarity = rarity, Gold = gold, Runes = runes, A = a, B = b, C = c, Style = style, Scale = scale, Earn = earn }; }

        const CosmeticKind O = CosmeticKind.Outfit, S = CosmeticKind.Skin, D = CosmeticKind.Dance, T = CosmeticKind.Title;

        // The number is saved and used by the server: never change or reuse one.
        public static readonly Cosmetic[] All =
        {
            C(100, O, "Standard Issue", Rarity.Common, 0, 0), C(101, O, "Desert", Rarity.Uncommon, 400, 0, 0x5A4630, 0x9A7B50, 0xCDB98A, 1), C(102, O, "Woodland", Rarity.Uncommon, 400, 0, 0x1E2618, 0x46552E, 0x7D7A4C, 1),
            C(103, O, "Arctic", Rarity.Rare, 900, 0, 0x5E6B78, 0xAEBAC4, 0xE8EEF2, 1), C(104, O, "Night", Rarity.Rare, 900, 0, 0x0B0D11, 0x1D2229, 0x3A424D, 1), C(105, O, "Blue Tiger", Rarity.Rare, 1400, 0, 0x101B33, 0x2F4F82, 0x9DB6D6, 1),
            C(106, O, "Crimson", Rarity.Epic, 0, 240, 0x240507, 0x7A1016, 0xC9433A, 1), C(107, O, "Golden Guard", Rarity.Legendary, 0, 480, 0x3A2606, 0xA9781C, 0xF2CF6A, 2), C(108, O, "Jungle Ghost", Rarity.Epic, 0, 240, 0x0F1A12, 0x2E5A3A, 0x86B874, 1),
            C(109, O, "Veteran", Rarity.Epic, 0, 0, 0x23201C, 0x5C5146, 0xA79A86, 1, 1, "Season pass"),
            C(120, S, "Factory", Rarity.Common, 0, 0), C(121, S, "Desert Camo", Rarity.Uncommon, 300, 0, 0x5A4630, 0x9A7B50, 0xCDB98A, 1, 1.2f), C(122, S, "Woodland Camo", Rarity.Uncommon, 300, 0, 0x1E2618, 0x46552E, 0x7D7A4C, 1, 1.2f),
            C(123, S, "Silver", Rarity.Rare, 1200, 0, 0x6A6E74, 0xB4B9C0, 0xF0F3F6, 2), C(124, S, "Gold", Rarity.Epic, 6000, 0, 0x6B4308, 0xD19A22, 0xFFE58A, 2), C(125, S, "Blue Crystal", Rarity.Epic, 0, 200, 0x0E3E78, 0x2F86D8, 0xBFE8FF, 3),
            C(126, S, "Red Tiger", Rarity.Rare, 1500, 0, 0x16090A, 0x8E1A1A, 0xE0583C, 1, 0.8f), C(127, S, "Spring", Rarity.Rare, 0, 120, 0x8A2E55, 0xE08FB4, 0xFFE3EE, 1, 0.7f), C(128, S, "Violet Storm", Rarity.Epic, 0, 260, 0x0D0A18, 0x3A2468, 0xB061FF, 4), C(129, S, "Phoenix", Rarity.Legendary, 0, 420, 0x120C05, 0xB97A12, 0xFFD24A, 4, 0.8f),
            C(130, S, "Night Ops", Rarity.Uncommon, 600, 0, 0x08090B, 0x17191D, 0x30353C, 1), C(131, S, "Champion", Rarity.Legendary, 0, 0, 0x0A1420, 0x1E6E8E, 0x8CF2FF, 4, 1, "Win 100 matches"),
            C(140, D, "Cheer", Rarity.Common, 0, 0, 0, 0, 0, 0), C(141, D, "Wave", Rarity.Common, 0, 0, 0, 0, 0, 1), C(142, D, "Applause", Rarity.Uncommon, 500, 0, 0, 0, 0, 2), C(143, D, "Groove", Rarity.Rare, 1500, 0, 0, 0, 0, 3), C(144, D, "Shuffle", Rarity.Epic, 0, 150, 0, 0, 0, 4), C(145, D, "Fist Pump", Rarity.Rare, 1200, 0, 0, 0, 0, 5),
            C(150, T, "Recruit", Rarity.Common, 0, 0), C(151, T, "Sharpshooter", Rarity.Rare, 0, 0, earn: "250 headshots"), C(152, T, "Blade", Rarity.Rare, 0, 0, earn: "50 knife kills"), C(153, T, "Demolition", Rarity.Rare, 0, 0, earn: "50 grenade kills"),
            C(154, T, "Veteran", Rarity.Epic, 0, 0, earn: "500 kills"), C(155, T, "Warlord", Rarity.Legendary, 0, 0, earn: "Win 100 matches"), C(156, T, "Survivor", Rarity.Epic, 0, 0, earn: "10 kills in one life"), C(157, T, "Season Hero", Rarity.Legendary, 0, 0, earn: "Season reward"),
        };

        public static Cosmetic Get(int id) { foreach (Cosmetic c in All) if (c.Id == id) return c; return null; }
        public static Cosmetic Default(CosmeticKind k) { foreach (Cosmetic c in All) if (c.Kind == k) return c; return null; }
        public static int Fix(int id, CosmeticKind k) { Cosmetic c = Get(id); return c != null && c.Kind == k ? id : Default(k).Id; }
        public static readonly string[] Dances = { "cheer", "wave", "clap", "dance", "dance2", "cheer2" };
        public static readonly uint[] RarityColor = { 0x9AA6B2, 0x57C27A, 0x4C97FF, 0xB06CFF, 0xFFB43A };
        public static readonly string[] RarityNames = { "Common", "Uncommon", "Rare", "Epic", "Legendary" };
    }
}

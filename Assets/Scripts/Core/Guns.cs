// EDIT THIS FILE to change guns: damage, speed, magazine, range, price.
using System;

namespace RuneTrap.Core
{
    // Rail = one shot through everybody in line. Lob = flies over walls and explodes. Arc = lightning that finds its target. Blade = no ammo.
    public enum GunKind { Bullet, Pellets, Rail, Lob, Arc, Blade }

    public class GunDef
    {
        public int Id, Level, Price;            // level and price for missions; in the arena every gun is open
        public string Name, Text;
        public GunKind Kind;
        public bool Side;                       // second slot: light weapons
        public float Damage, Rate, Range;       // damage of one bullet at level 1, shots per second, metres
        public int Magazine, Pellets = 1, Burst = 1;
        public float Reload, Speed = 34;        // seconds, metres per second
        public float Spread, Bloom;             // radians: at rest, and what holding the trigger adds
        public float Falloff = 0.65f;           // damage left at full range
        public float Walk = 0.85f;              // walking speed while firing
        public float Hold = 1;                  // walking speed while carried
        public float Radius, Spin, Knock, Size = 0.1f;
        public float Swap = 0.35f;

        public float Dps { get { return Damage * Pellets * Rate * Burst; } }
        // 0..1, for the bars in the arsenal
        public float ShowPower { get { return Math.Min(1, Damage * Pellets * Burst / 46f * 0.55f + Dps / 58f * 0.45f); } }
        public float ShowRate { get { return Math.Min(1, 0.12f + Rate * Burst / 14f); } }
        public float ShowRange { get { return Math.Min(1, Range / 20f); } }
        public float ShowHandling { get { return Math.Max(0.1f, Math.Min(1, (Walk * Hold - 0.55f) * 1.6f + (Reload > 0 ? 0.6f / Reload : 0.4f))); } }
    }

    public static class Guns
    {
        public const int Warden = 0, Wasp = 1, Thunderjaw = 2, Trine = 3, Longwatch = 4, Stormcoil = 5, Bellbreaker = 6, Cinderlob = 7, Sidewinder = 8, Judge = 9, Blade = 10;

        // The number is saved and sent over the network: only add at the end.
        public static readonly GunDef[] All =
        {
            new GunDef { Name = "Warden", Text = "Steady rune rifle. Good at every distance.", Kind = GunKind.Bullet, Damage = 5.7f, Rate = 8.5f, Range = 12.5f, Magazine = 28, Reload = 1.7f, Spread = 0.035f, Bloom = 0.1f, Level = 1 },
            new GunDef { Name = "Wasp", Text = "Light and very fast. Best up close and on the move.", Kind = GunKind.Bullet, Damage = 4.2f, Rate = 13f, Range = 9.5f, Magazine = 34, Reload = 1.35f, Spread = 0.07f, Bloom = 0.14f, Falloff = 0.5f, Walk = 0.95f, Hold = 1.04f, Level = 2, Price = 300 },
            new GunDef { Name = "Thunderjaw", Text = "Seven pellets at once. Deadly at arm's length.", Kind = GunKind.Pellets, Damage = 6.9f, Pellets = 7, Rate = 1.2f, Range = 7.6f, Magazine = 5, Reload = 2f, Speed = 28, Spread = 0.2f, Falloff = 0.4f, Knock = 1.1f, Walk = 0.9f, Level = 3, Price = 400 },
            new GunDef { Name = "Trine", Text = "Three-shot bursts that stay tight at long range.", Kind = GunKind.Bullet, Damage = 5.9f, Burst = 3, Rate = 2.35f, Range = 13.5f, Magazine = 24, Reload = 1.7f, Speed = 38, Spread = 0.018f, Bloom = 0.05f, Falloff = 0.8f, Level = 5, Price = 700 },
            new GunDef { Name = "Longwatch", Text = "One heavy bolt through everybody in line. Slow, so make it count.", Kind = GunKind.Rail, Damage = 36, Rate = 0.8f, Range = 18, Magazine = 4, Reload = 2.3f, Speed = 62, Spread = 0.005f, Falloff = 1, Walk = 0.55f, Hold = 0.95f, Swap = 0.5f, Size = 0.13f, Level = 7, Price = 1000 },
            new GunDef { Name = "Stormcoil", Text = "Lightning that finds the enemy in front of you and jumps to a second one.", Kind = GunKind.Arc, Damage = 4.7f, Rate = 9f, Range = 8f, Magazine = 50, Reload = 2f, Falloff = 1, Walk = 0.88f, Level = 9, Price = 1300 },
            new GunDef { Name = "Bellbreaker", Text = "Huge magazine, slow start. Holds a whole street.", Kind = GunKind.Bullet, Damage = 5.3f, Rate = 11.5f, Range = 11.5f, Magazine = 75, Reload = 3.3f, Spread = 0.06f, Bloom = 0.08f, Spin = 0.55f, Walk = 0.6f, Hold = 0.93f, Swap = 0.5f, Level = 11, Price = 1600 },
            new GunDef { Name = "Cinderlob", Text = "Throws fire over walls. Watch the circle on the ground.", Kind = GunKind.Lob, Damage = 31, Rate = 0.95f, Range = 11.5f, Magazine = 3, Reload = 2.5f, Speed = 15, Radius = 1.9f, Falloff = 1, Walk = 0.8f, Hold = 0.97f, Level = 13, Price = 2000 },
            new GunDef { Name = "Sidewinder", Text = "Quick rune pistol. Faster to draw than any reload.", Kind = GunKind.Bullet, Side = true, Damage = 7.4f, Rate = 4.8f, Range = 10f, Magazine = 12, Reload = 1.05f, Spread = 0.03f, Bloom = 0.07f, Walk = 1, Hold = 1.04f, Swap = 0.2f, Level = 1 },
            new GunDef { Name = "Judge", Text = "Six heavy rounds. Slow, but nobody ignores them.", Kind = GunKind.Bullet, Side = true, Damage = 20, Rate = 1.9f, Range = 11.5f, Magazine = 6, Reload = 1.6f, Speed = 40, Spread = 0.015f, Bloom = 0.09f, Falloff = 0.8f, Walk = 0.95f, Swap = 0.25f, Size = 0.13f, Level = 4, Price = 450 },
            new GunDef { Name = "Runeblade", Text = "The old weapon of your vocation. No ammo, quick feet, and a leap at close enemies.", Kind = GunKind.Blade, Side = true, Damage = 22, Rate = 1.8f, Range = 2.4f, Falloff = 1, Walk = 1, Hold = 1.12f, Swap = 0.2f, Level = 1 },
        };

        static Guns() { for (int i = 0; i < All.Length; i++) All[i].Id = i; }

        public static GunDef Get(int id) { return id >= 0 && id < All.Length ? All[id] : All[0]; }
        public static bool Legal(int gun, int side) { return gun >= 0 && gun < All.Length && !All[gun].Side && side >= 0 && side < All.Length && All[side].Side; }

        // Smithing makes a gun stronger in missions and boss hunt. The arena never uses it.
        public const int MaxRank = 10;
        public static float RankPower(int rank) { return 1 + 0.04f * rank; }
        public static int RankGold(int rank) { return 70 * (rank + 1); }
        public static int RankIron(int rank) { return 2 + rank * 2; }
    }
}

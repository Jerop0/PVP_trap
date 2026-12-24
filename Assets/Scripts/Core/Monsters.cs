// EDIT THIS FILE to change monsters and bosses: health, speed, spells, reactions and rewards.
using System.Collections.Generic;

namespace RuneTrap.Core
{
    public static class Monsters
    {
        static ClassInfo Make(string name, Brain brain, string model, float size, uint tint, float hp, float speed, float damage, float range, float delay, bool shot, float botRange, params Ability[] abilities)
        {
            return new ClassInfo
            {
                Name = name, Role = "Monster", Monster = true, Brain = brain, Model = model, Texture = "Skeleton_tex", Tint = tint,
                Height = 1.75f * size, Body = 0.45f * size, Hp = hp, HpPerLevel = hp * 0.075f, Mana = 100, ManaPerLevel = 3, ManaRegen = 9,
                Speed = speed, AttackDamage = damage, AttackRange = range, AttackDelay = delay, AttackIsShot = shot, BotRange = botRange, Abilities = abilities
            };
        }

        static Ability A(string name, Effect e, float cooldown, float power, float range, float windup = 0.45f) { return new Ability(name, e, 12, cooldown, power, range) { Windup = windup }; }

        // ---- spells the monsters share ----
        static Ability Charge(float cd, float power, float range) { return new Ability("Charge", Effect.Charge, 12, cd, power, range) { Windup = 0.7f, Speed = 14, Status = Status.Stun, StatusTime = 0.4f }; }
        static Ability Whirl(float cd, float power, float range) { return new Ability("Whirl", Effect.Whirl, 12, cd, power, range) { Windup = 0.6f, Radius = range, Aim = AimKind.Self }; }
        static Ability Guard(float cd, float block) { return new Ability("Shield Stance", Effect.ShieldUp, 12, cd, block, 0) { Time = 2.5f, Aim = AimKind.Self }; }
        static Ability Snare(float cd, float power) { return new Ability("Snare", Effect.Snare, 12, cd, power, 0) { Radius = 0.9f, Time = 9, Aim = AimKind.Self }; }
        static Ability Fireball(float cd, float power) { return new Ability("Fireball", Effect.Fireball, 12, cd, power, 9) { Windup = 0.5f, Speed = 8.5f, Radius = 1.05f, School = School.Fire, Magic = true }; }
        static Ability Frost(float cd, float power, int count = 1) { return new Ability("Frost Bolt", Effect.FrostBolt, 12, cd, power, 9) { Windup = 0.45f, Speed = 9.5f, Count = count, School = School.Frost, Magic = true, Status = Status.Slow, StatusTime = 1.8f, StatusPower = 0.4f }; }
        static Ability Gust(float cd, float power) { return new Ability("Gust", Effect.Gust, 12, cd, power, 4) { Windup = 0.4f, School = School.Storm, Magic = true }; }
        static Ability Sigil(float cd, float power) { return new Ability("Fire Sigil", Effect.Meteor, 14, cd, power, 9) { Windup = 0.4f, Radius = 1.7f, Time = 1.1f, School = School.Fire, Magic = true, Aim = AimKind.Point }; }
        static Ability Blink(float cd) { return new Ability("Teleport", Effect.Teleport, 10, cd, 0, 6) { Windup = 0.35f, Aim = AimKind.Self }; }
        static Ability Ambush(float cd, float power) { return new Ability("Ambush", Effect.Ambush, 14, cd, power, 8) { Windup = 0.75f, Radius = 1.1f, School = School.Nature, Status = Status.Poison, StatusTime = 4, StatusPower = 4 }; }
        static Ability Slam(float cd, float power, float range) { return new Ability("Hammer Slam", Effect.Slam, 12, cd, power, range) { Windup = 0.25f, Aim = AimKind.Self, Radius = range }; }
        static Ability Mend(float cd, float power) { return new Ability("Mend", Effect.MendAlly, 16, cd, power, 9) { Windup = 1f, School = School.Nature, Magic = true, Aim = AimKind.Self }; }
        static Ability Call(string name, Effect e, ClassInfo unit, int count, float cd, float health, float life = 0) { return new Ability(name, e, 16, cd, health, 2.4f) { Windup = 1f, Unit = unit, Count = count, Time = life, Aim = AimKind.Self }; }

        // ---- things that are not alive ----
        static ClassInfo Thing(string name, Brain brain, string prop, float size, uint tint, float hp)
        {
            ClassInfo c = Make(name, brain, "", size, tint, hp, 0, 0, 0, 1, false, 0);
            c.Prop = prop; c.Fixed = true; c.Role = "Object"; c.Xp = 4; c.Gold = 2;
            return c;
        }
        public static readonly ClassInfo Totem = Thing("Spirit Totem", Brain.Totem, "totem", 0.8f, 0x4FE0C0, 26);
        public static readonly ClassInfo Crystal = Thing("Ward Crystal", Brain.Crystal, "crystal", 1.5f, 0x7FD0FF, 420);
        public static readonly ClassInfo Cart = Thing("Water Cart", Brain.Crystal, "cart", 1.3f, 0xC89058, 380);
        public static readonly ClassInfo Root = Thing("Healing Root", Brain.Root, "root", 1.1f, 0x7FBF4F, 34);

        public static readonly ClassInfo Refugee = MakeRefugee();
        static ClassInfo MakeRefugee()
        {
            ClassInfo c = Make("Survivor", Brain.Walker, "Hunter", 0.95f, 0xE8D0B0, 260, 1.7f, 0, 0, 1, false, 0);
            c.Texture = "Hunter_tex"; c.Role = "Ally";
            return c;
        }

        // ---- Old Crypt ----
        public static readonly ClassInfo Bonewalker = Make("Bonewalker", Brain.Tank, "Skeleton_Minion", 1f, 0xFFFFFF, 175, 4.2f, 12, 1.9f, 1.1f, false, 1.3f,
            Charge(9, 8, 6), Whirl(6, 12, 2.4f), Guard(14, 0.4f), Slam(11, 13, 2.3f));

        public static readonly ClassInfo Stalker = Make("Grave Stalker", Brain.Assassin, "Skeleton_Rogue", 1f, 0xFFFFFF, 150, 5.1f, 12, 1.9f, 0.9f, false, 1.3f,
            Snare(8, 10), Ambush(8, 9), Charge(6, 9, 7), Whirl(6, 12, 2.4f));

        public static readonly ClassInfo BoneMage = Make("Bone Mage", Brain.Mage, "Skeleton_Mage", 1f, 0xFFFFFF, 135, 4.4f, 8, 6.2f, 1.1f, true, 5.5f,
            Fireball(4, 18), Frost(7, 10), Gust(9, 8), Sigil(8, 20), Blink(12), Guard(15, 0.35f));

        public static readonly ClassInfo Rattler = Make("Rattler", Brain.Melee, "Skeleton_Minion", 0.8f, 0xD8E0F0, 62, 4.5f, 7, 1.7f, 1.2f, false, 1.1f, Whirl(9, 8, 1.9f));
        public static readonly ClassInfo BoneArcher = Make("Bone Archer", Brain.Ranged, "Skeleton_Rogue", 0.95f, 0xE8D8B0, 78, 4.4f, 8, 7.4f, 1.5f, true, 6f,
            new Ability("Triple Shot", Effect.TripleShot, 12, 7, 6, 8) { Windup = 0.6f, Speed = 11, Count = 3 });

        // ---- Ember Halls ----
        public static readonly ClassInfo CinderHound = Make("Cinder Stalker", Brain.Assassin, "Skeleton_Rogue", 0.9f, 0xFF9060, 84, 5.4f, 8, 1.8f, 0.9f, false, 1.2f,
            new Ability("Cinder Step", Effect.CinderStep, 12, 7, 5, 4) { Windup = 0.45f, Speed = 13, Radius = 0.8f, Time = 2.2f, School = School.Fire, Magic = true });
        public static readonly ClassInfo ForgeGuard = Make("Forge Guard", Brain.Tank, "Skeleton_Warrior", 1.15f, 0xFFB080, 210, 3.6f, 13, 2f, 1.3f, false, 1.5f,
            Slam(8, 17, 2.6f), Guard(12, 0.5f), new Ability("Flame Fan", Effect.FlameFan, 12, 7, 13, 3.4f) { Windup = 0.7f, Radius = 0.6f, School = School.Fire, Magic = true, Status = Status.Burn, StatusTime = 3, StatusPower = 3 });
        public static readonly ClassInfo AshAcolyte = Make("Ash Acolyte", Brain.Healer, "Skeleton_Mage", 0.95f, 0xFFC0A0, 88, 4.3f, 6, 6f, 1.4f, true, 6f, Mend(6, 24), Fireball(6, 13));

        // ---- Frozen Gate ----
        public static readonly ClassInfo IceWarden = Make("Ice Warden", Brain.Tank, "Skeleton_Warrior", 1.15f, 0x9FD8FF, 215, 3.6f, 13, 2f, 1.3f, false, 1.5f,
            new Ability("Ice Spikes", Effect.IceSpikes, 12, 7, 13, 7) { Windup = 0.5f, Count = 5, Radius = 0.9f, School = School.Frost, Magic = true, Status = Status.Slow, StatusTime = 1.5f, StatusPower = 0.35f }, Guard(12, 0.5f), Charge(9, 10, 7));
        public static readonly ClassInfo FrostSinger = Make("Frost Singer", Brain.Mage, "Skeleton_Mage", 1f, 0xA8E0FF, 112, 4.4f, 7, 6.4f, 1.2f, true, 5.8f,
            Frost(4, 9, 3), new Ability("Ice Spikes", Effect.IceSpikes, 12, 8, 11, 7) { Windup = 0.5f, Count = 5, Radius = 0.9f, School = School.Frost, Magic = true }, Blink(11));

        // ---- Rot Throne ----
        public static readonly ClassInfo RotLing = Make("Rotling", Brain.Melee, "Skeleton_Minion", 0.75f, 0xA8E080, 58, 4.9f, 6, 1.6f, 1.1f, false, 1.1f, Ambush(9, 5));
        public static readonly ClassInfo SporeWitch = Make("Spore Witch", Brain.Summoner, "Skeleton_Mage", 1.05f, 0x9FE070, 128, 4.1f, 7, 6f, 1.3f, true, 5.8f,
            new Ability("Poison Pool", Effect.PoisonPool, 12, 5.5f, 9, 9) { Windup = 0.5f, Radius = 1.5f, Time = 6, School = School.Nature, Magic = true, Status = Status.Poison, StatusTime = 2, StatusPower = 3 },
            Call("Call Rotlings", Effect.Summon, RotLing, 2, 13, 0.8f), Gust(10, 8));

        // ---- Fallen Capital ----
        public static readonly ClassInfo HollowKnight = Make("Hollow Knight", Brain.Tank, "Skeleton_Warrior", 1.2f, 0xC8A0FF, 225, 4f, 14, 2.1f, 1.2f, false, 1.5f,
            Charge(7, 12, 8), Slam(8, 17, 2.7f), Guard(12, 0.5f), new Ability("Shockwave", Effect.Shockwave, 12, 11, 12, 7) { Windup = 0.7f, Time = 1.5f, Aim = AimKind.Self });
        public static readonly ClassInfo VoidCaller = Make("Void Caller", Brain.Summoner, "Skeleton_Mage", 1.1f, 0xB890FF, 140, 4.2f, 9, 6.4f, 1.2f, true, 6f,
            new Ability("Void Lance", Effect.VoidLance, 12, 6, 18, 11) { Windup = 0.4f, Radius = 0.7f, Time = 0.8f, School = School.Storm, Magic = true }, Call("Call Rattlers", Effect.Summon, Rattler, 2, 13, 0.8f), Blink(12));

        public static readonly ClassInfo Portal = MakePortal();
        static ClassInfo MakePortal()
        {
            ClassInfo c = Thing("Invasion Portal", Brain.Portal, "portal", 1.6f, 0xB060FF, 240);
            c.Abilities = new[] { Call("Open", Effect.Summon, Rattler, 1, 7, 0.75f) };
            c.Xp = 12; c.Gold = 6;
            return c;
        }

        // Stronger versions with one more trick. Elite missions and later waves use them.
        static ClassInfo Elite(ClassInfo c, string name, uint tint, params Ability[] extra)
        {
            var kit = new List<Ability>(c.Abilities);
            kit.InsertRange(0, extra);
            ClassInfo e = Make(name, c.Brain, c.Model, c.Height / 1.75f * 1.2f, tint, c.Hp * 1.55f, c.Speed * 1.03f, c.AttackDamage * 1.15f, c.AttackRange + 0.2f, c.AttackDelay, c.AttackIsShot, c.BotRange, kit.ToArray());
            e.Elite = true; e.Reaction = 0.2f; e.Xp = 24; e.Gold = 14; e.Armor = 0.08f;
            return e;
        }
        public static readonly ClassInfo GraveCaptain = Elite(Bonewalker, "Grave Captain", 0xFFE0A0, new Ability("Shockwave", Effect.Shockwave, 12, 9, 13, 6.5f) { Windup = 0.7f, Time = 1.5f, Aim = AimKind.Self });
        public static readonly ClassInfo FlameWarden = Elite(ForgeGuard, "Flame Warden", 0xFF7040, new Ability("Burning Ground", Effect.BurnGround, 12, 6, 11, 9) { Windup = 0.4f, Radius = 1.5f, Time = 5, School = School.Fire, Magic = true });
        public static readonly ClassInfo MirrorMage = Elite(FrostSinger, "Mirror Mage", 0x80C8FF, Sigil(7, 18));
        public static readonly ClassInfo OrchardTyrant = Elite(SporeWitch, "Orchard Tyrant", 0x80D050, Call("Healing Roots", Effect.HealingRoots, Root, 1, 16, 1, 12));
        public static readonly ClassInfo VoidMarshal = Elite(HollowKnight, "Void Marshal", 0xA070FF, new Ability("Void Lance", Effect.VoidLance, 12, 7, 18, 11) { Windup = 0.4f, Radius = 0.8f, Time = 0.8f, School = School.Storm, Magic = true });

        public static readonly ClassInfo IceClone = Make("Ice Clone", Brain.Assassin, "Skeleton_Rogue", 1.25f, 0xBFEFFF, 40, 4.6f, 5, 2f, 1.3f, false, 1.4f, Frost(5, 7));

        static ClassInfo Boss(ClassInfo c, string prop, float fire, float frost, int[][] phases)
        {
            c.Boss = true; c.Role = "Boss"; c.Brain = Brain.Boss; c.Prop = prop; c.Phases = phases; c.Reaction = 0.25f; c.Xp = 60; c.Gold = 40;
            c.Resist[(int)School.Fire] = fire; c.Resist[(int)School.Frost] = frost;
            return c;
        }

        // Bosses. Every heavy hit draws its shape on the ground first. The number is used for trophies: never reorder.
        public static readonly ClassInfo[] Bosses =
        {
            Boss(Make("Gravelord", Brain.Boss, "Skeleton_Warrior", 1.6f, 0xFFFFFF, 460, 3.7f, 11, 2.4f, 1.3f, false, 1.7f,
                Slam(6, 24, 3.1f),
                Charge(9, 15, 9),
                Guard(14, 0.4f),
                new Ability("Shockwave", Effect.Shockwave, 12, 8, 17, 9) { Windup = 0.8f, Time = 1.9f, Aim = AimKind.Self },
                new Ability("Falling Rocks", Effect.RockFall, 12, 9, 15, 9) { Windup = 0.6f, Count = 5, Radius = 1.4f, Aim = AimKind.Self }),
                "hammer", 0, 0, new[] { new[] { 0, 1 }, new[] { 0, 3, 1, 2 }, new[] { 2, 3, 0, 4, 1 } }),

            Boss(Make("Ash Sorcerer", Brain.Boss, "Skeleton_Mage", 1.5f, 0xFF8A66, 400, 4.0f, 7, 6.6f, 1.2f, true, 5.5f,
                new Ability("Meteor Rain", Effect.MeteorRain, 12, 9, 20, 9) { Windup = 0.7f, School = School.Fire, Magic = true, Radius = 1.5f, Aim = AimKind.Self },
                Fireball(4.5f, 17),
                Gust(9, 9),
                new Ability("Fire Tornado", Effect.FireTornado, 12, 11, 26, 3) { Windup = 0.7f, Radius = 1.1f, Time = 6, School = School.Fire, Magic = true },
                new Ability("Burning Ground", Effect.BurnGround, 12, 6, 13, 9) { Windup = 0.4f, Radius = 1.6f, Time = 5, School = School.Fire, Magic = true, Aim = AimKind.Self },
                Blink(10),
                new Ability("Wall of Ash", Effect.FireBarrier, 12, 15, 0, 0) { Windup = 0.5f, Time = 4, School = School.Fire, Aim = AimKind.Self },
                new Ability("Rotating Flames", Effect.FlameSectors, 12, 17, 24, 9) { Windup = 0.9f, Time = 7, School = School.Fire, Magic = true, Aim = AimKind.Self }),
                "staff", 0.4f, -0.15f, new[] { new[] { 1, 4, 5 }, new[] { 0, 3, 1, 6, 5 }, new[] { 7, 1, 0, 4, 5 } }),

            Boss(Make("Frost Stalker", Brain.Boss, "Skeleton_Rogue", 1.45f, 0x7FC8FF, 360, 4.6f, 8, 2.3f, 1.1f, false, 1.6f,
                Frost(5, 10, 3),
                Charge(8, 13, 9),
                new Ability("Snare Field", Effect.SnareField, 12, 10, 12, 0) { Windup = 0.6f, Radius = 0.9f, Time = 9, Aim = AimKind.Self },
                new Ability("Ice Spikes", Effect.IceSpikes, 12, 7, 16, 9) { Windup = 0.6f, Count = 6, Radius = 1f, School = School.Frost, Magic = true, Status = Status.Slow, StatusTime = 1.5f, StatusPower = 0.35f },
                new Ability("Shattering Ice", Effect.IceBurst, 12, 13, 19, 0) { Windup = 0.8f, Count = 6, Radius = 1.8f, School = School.Frost, Magic = true, Aim = AimKind.Self },
                Call("Ice Clones", Effect.IceClones, IceClone, 2, 20, 1, 14)),
                "daggers", -0.15f, 0.4f, new[] { new[] { 0, 1, 3 }, new[] { 2, 3, 1, 5 }, new[] { 4, 0, 5, 1, 3 } }),

            Boss(Make("Rot King", Brain.Boss, "Skeleton_Minion", 1.9f, 0x9BE07A, 500, 4.4f, 9, 2.5f, 1.3f, false, 1.9f,
                Slam(8, 19, 2.9f),
                Charge(9, 12, 8),
                new Ability("Regrow", Effect.Heal, 12, 18, 7, 0) { Windup = 2.4f, School = School.Nature, Magic = true, Aim = AimKind.Self },
                new Ability("Poison Pool", Effect.PoisonPool, 12, 4.5f, 11, 9) { Windup = 0.5f, Radius = 1.6f, Time = 11, School = School.Nature, Magic = true, Status = Status.Poison, StatusTime = 2, StatusPower = 3, Aim = AimKind.Self },
                Call("Call Rotlings", Effect.Summon, RotLing, 2, 16, 0.7f),
                Call("Healing Roots", Effect.HealingRoots, Root, 2, 19, 1, 12),
                new Ability("Toxic Burst", Effect.ToxicBurst, 12, 9, 20, 0) { Windup = 0.7f, School = School.Nature, Magic = true, Aim = AimKind.Self }),
                "crown", -0.15f, 0, new[] { new[] { 0, 3, 1 }, new[] { 3, 4, 0, 5, 1 }, new[] { 3, 6, 2, 0, 5 } }),

            Boss(Make("The Hollow Regent", Brain.Boss, "Skeleton_Warrior", 1.95f, 0xC09CFF, 640, 4.1f, 11, 2.6f, 1.2f, false, 1.9f,
                Slam(7, 21, 3.2f),
                new Ability("Meteor Rain", Effect.MeteorRain, 12, 10, 18, 9) { Windup = 0.7f, School = School.Fire, Magic = true, Radius = 1.5f, Aim = AimKind.Self },
                new Ability("Ice Spikes", Effect.IceSpikes, 12, 8, 16, 9) { Windup = 0.6f, Count = 6, Radius = 1f, School = School.Frost, Magic = true, Status = Status.Slow, StatusTime = 1.5f, StatusPower = 0.35f },
                new Ability("Poison Pool", Effect.PoisonPool, 12, 6, 11, 9) { Windup = 0.5f, Radius = 1.6f, Time = 9, School = School.Nature, Magic = true, Status = Status.Poison, StatusTime = 2, StatusPower = 3, Aim = AimKind.Self },
                Call("Open Portal", Effect.Portal, Portal, 1, 22, 0.45f, 26),
                new Ability("Break the Floor", Effect.BreakFloor, 12, 12, 26, 0) { Windup = 0.9f, Radius = 2.3f, Time = 600, School = School.Storm, Magic = true, Aim = AimKind.Self },
                new Ability("Void Lance", Effect.VoidLance, 12, 6, 22, 13) { Windup = 0.5f, Radius = 0.9f, Time = 0.9f, School = School.Storm, Magic = true },
                new Ability("Shockwave", Effect.Shockwave, 12, 9, 17, 10) { Windup = 0.8f, Time = 2f, Aim = AimKind.Self },
                new Ability("Rotating Flames", Effect.FlameSectors, 12, 20, 22, 9) { Windup = 0.9f, Time = 6, School = School.Fire, Magic = true, Aim = AimKind.Self }),
                "regent", 0.1f, 0.1f, new[] { new[] { 0, 6, 1, 2 }, new[] { 4, 7, 3, 5, 6 }, new[] { 8, 5, 7, 1, 6, 4 } }),
        };
    }

    // Every kind of fighter with a fixed number, so the network can name it. Add new ones at the end.
    public static class Units
    {
        public static readonly ClassInfo[] All = Build();
        public static ClassInfo Totem { get { return Monsters.Totem; } }

        static ClassInfo[] Build()
        {
            var l = new List<ClassInfo>(Classes.All);
            l.AddRange(new[]
            {
                Monsters.Totem, Monsters.Crystal, Monsters.Cart, Monsters.Root, Monsters.Bonewalker, Monsters.Stalker, Monsters.BoneMage, Monsters.Rattler, Monsters.BoneArcher,
                Monsters.CinderHound, Monsters.ForgeGuard, Monsters.AshAcolyte, Monsters.IceWarden, Monsters.FrostSinger, Monsters.RotLing, Monsters.SporeWitch,
                Monsters.HollowKnight, Monsters.VoidCaller, Monsters.Portal, Monsters.GraveCaptain, Monsters.FlameWarden, Monsters.MirrorMage, Monsters.OrchardTyrant,
                Monsters.VoidMarshal, Monsters.IceClone
            });
            l.AddRange(Monsters.Bosses);
            l.Add(Monsters.Refugee);
            for (int i = 0; i < l.Count; i++) l[i].Uid = i;
            return l.ToArray();
        }

        public static ClassInfo Get(int uid) { return uid >= 0 && uid < All.Length ? All[uid] : null; }
    }
}

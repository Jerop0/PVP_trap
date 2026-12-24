// EDIT THIS FILE to change monsters, bosses, missions and rewards.
namespace RuneTrap.Core
{
    // Multipliers from gear and trophies. Equal duels always use Power.None.
    public struct Power
    {
        public float Health, Damage;
        public Power(float health, float damage) { Health = health; Damage = damage; }
        public static Power None { get { return new Power(1, 1); } }
    }

    public static class Monsters
    {
        static ClassInfo Make(string name, string model, float size, uint tint, float hp, float speed, float damage, float range, float delay, bool shot, float botRange, params Ability[] abilities)
        {
            return new ClassInfo
            {
                Name = name, Role = "Monster", Monster = true, Model = model, Texture = "Skeleton_tex", Tint = tint,
                Height = 1.75f * size, Body = 0.45f * size, Hp = hp, HpPerLevel = hp * 0.075f, Mana = 100, ManaPerLevel = 3, ManaRegen = 9,
                Speed = speed, AttackDamage = damage, AttackRange = range, AttackDelay = delay, AttackIsShot = shot, BotRange = botRange, Abilities = abilities
            };
        }

        static Ability A(string name, Effect e, float cooldown, float power, float range) { return new Ability(name, e, 15, cooldown, power, range); }

        public static readonly ClassInfo Bonewalker = Make("Bonewalker", "Skeleton_Minion", 1f, 0xFFFFFF, 175, 4.2f, 12, 1.9f, 1.1f, false, 1.3f,
            A("Charge", Effect.Charge, 9, 8, 6), A("Whirl", Effect.Whirl, 6, 12, 2.4f), A("Shield", Effect.ShieldUp, 14, 0.4f, 0));

        public static readonly ClassInfo Stalker = Make("Grave Stalker", "Skeleton_Rogue", 1f, 0xFFFFFF, 150, 5.1f, 12, 1.9f, 0.9f, false, 1.3f,
            A("Snare", Effect.Snare, 8, 10, 0), A("Charge", Effect.Charge, 6, 9, 7), A("Whirl", Effect.Whirl, 6, 12, 2.4f));

        public static readonly ClassInfo BoneMage = Make("Bone Mage", "Skeleton_Mage", 1f, 0xFFFFFF, 135, 4.4f, 8, 6.2f, 1.1f, true, 5.5f,
            A("Fireball", Effect.Fireball, 4, 18, 9), A("Frost Bolt", Effect.FrostBolt, 7, 10, 8.5f), A("Gust", Effect.Gust, 9, 8, 4));

        // Bosses. Watch the orange circles: every heavy hit gives a warning first.
        public static readonly ClassInfo[] Bosses =
        {
            Make("Gravelord", "Skeleton_Warrior", 1.6f, 0xFFFFFF, 230, 3.7f, 11, 2.4f, 1.3f, false, 1.7f,
                A("Slam", Effect.Slam, 6, 24, 3.1f), A("Charge", Effect.Charge, 9, 12, 8), A("Shield", Effect.ShieldUp, 14, 0.4f, 0)),
            Make("Ash Sorcerer", "Skeleton_Mage", 1.5f, 0xFF8A66, 200, 4.0f, 7, 6.6f, 1.2f, true, 5.5f,
                A("Meteor Rain", Effect.MeteorRain, 9, 20, 9), A("Fireball", Effect.Fireball, 4.5f, 17, 9), A("Gust", Effect.Gust, 8, 12, 4)),
            Make("Frost Stalker", "Skeleton_Rogue", 1.45f, 0x7FC8FF, 175, 4.6f, 8, 2.3f, 1.1f, false, 1.6f,
                A("Frost Bolt", Effect.FrostBolt, 6, 10, 8.5f), A("Charge", Effect.Charge, 8, 9, 8), A("Snare Field", Effect.SnareField, 10, 12, 0)),
            Make("Rot King", "Skeleton_Minion", 1.9f, 0x9BE07A, 255, 4.8f, 7.5f, 2.5f, 1.3f, false, 1.9f,
                A("Slam", Effect.Slam, 9, 15, 2.9f), A("Charge", Effect.Charge, 6, 10, 8), A("Heal", Effect.Heal, 16, 18, 0)),
        };
    }

    public class Mission
    {
        public string Name, Story;
        public ClassInfo Enemy;
        public int Level, Gold, Xp;
        public Power Power;
        public float BotSkill;
        public int Boss = -1;       // number in Monsters.Bosses, or -1
    }

    public static class Missions
    {
        public const float RingDelay = 40;      // missions last longer than duels
        public static readonly string[] Chapters = { "Old Crypt", "Ember Halls", "Frozen Gate", "Rot Throne" };
        public static readonly Mission[] All = Build();

        static Mission[] Build()
        {
            ClassInfo b = Monsters.Bonewalker, s = Monsters.Stalker, m = Monsters.BoneMage;
            var foes = new[] { b,b,s,s,m,b, m,s,b,b,m,m, s,b,m,m,s,s, b,m,s,s,b,b };
            string[] names = {
                "First Footsteps","Light the Ward","Lost Courier","The Silent Road","Grave Goods","Gravelord",
                "Coal Bridge","Falling Ash","Save the Forge","Furnace Runes","Last Water Cart","Ash Sorcerer",
                "White Road","Under the Ice","Missing Scout","Mirror Crossing","Unbroken Ice","Frost Stalker",
                "Withered Fields","Black Orchard","Medicine Run","The Living Roots","Last Lantern","Rot King" };
            string[] scenes = {
                "Four dead cities rang at dawn. Stop the first soldier before it reaches the capital.",
                "The bell keeper left a ward here. Draw the enemy onto it, then sidestep.",
                "Recover the courier's satchel from a grave robber.",
                "Clear a path for the refugees. Watch the ground for snares.",
                "The crypt mage carries Mara's hammer. Take it back.",
                "Break the siege of the capital gate. Evade the great hammer.",
                "A column of ash rises beyond the river. Cross before the bridge falls.",
                "Outrun the ambush in the burning market.",
                "Drive the dead out of the last working forge.",
                "Trap the invader on the forge rune to relight the fires.",
                "Protect the last water supply from the Bone Mage.",
                "Survive the rain of fire. The broken seal was forged from inside the city.",
                "Follow Mara's tracks through the white pass.",
                "Something moves beneath the frozen lake. Avoid its charge.",
                "Find the scout stranded at the watchtower.",
                "Cross the ice as the mage fractures the river.",
                "The scout saw Mara enter the breach willingly. Follow her.",
                "Dodge the ice hunter's ambush to recover the third seal.",
                "The dead march through the grain fields. Hold the road.",
                "Cut through the orchard before the roots take hold.",
                "Recover medicine for the wounded bell keepers.",
                "The roots feed the throne. Use the ward to burn them away.",
                "Light the last lantern. Mara is keeping the fifth bell silent alone.",
                "Claim the final seal. Then descend beneath the capital." };
            var all = new Mission[24];
            for (int i = 0; i < all.Length; i++)
            {
                int chapter = i / 6, level = 1 + chapter * 3 + (i % 6) / 2;
                bool boss = i % 6 == 5;
                all[i] = new Mission {
                    Name = names[i], Story = scenes[i], Enemy = boss ? Monsters.Bosses[chapter] : foes[i],
                    Boss = boss ? chapter : -1, Level = level, BotSkill = 0.21f + 0.05f * level,
                    Power = new Power(0.96f + 0.04f * level, 0.77f + 0.035f * level),
                    Gold = (28 + 12 * level) * (boss ? 2 : 1), Xp = 31 + 14 * level + (boss ? 40 : 0)
                };
            }
            return all;
        }

        // Boss hunt: a random boss, a little stronger every time you win.
        public static Mission Hunt(int kills, int heroLevel, int bossIndex)
        {
            return new Mission
            {
                Name = Monsters.Bosses[bossIndex].Name, Enemy = Monsters.Bosses[bossIndex], Boss = bossIndex,
                Level = heroLevel + kills, BotSkill = System.Math.Min(1f, 0.35f + 0.08f * kills),
                Power = new Power(0.62f + 0.09f * kills, 0.72f + 0.07f * kills),
                Gold = 40 + 25 * kills, Xp = 40 + 15 * kills,
            };
        }
    }
}

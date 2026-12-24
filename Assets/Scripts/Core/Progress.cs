using System;

namespace RuneTrap.Core
{
    // Level gives health and mana. Skills rise by USING them, not by spending points.
    public class Progress
    {
        public const int MaxLevel = 100, StartSkill = 10, MaxSkill = 60;
        public int Level = 1, Xp;
        public int WeaponSkill = StartSkill, WeaponTries;
        public int MagicSkill = StartSkill, MagicTries;

        public int XpForNext { get { return 60 + 40 * (Level - 1); } }
        public static int TriesForNext(int skill) { return (int)(20 * Math.Pow(1.12, skill - StartSkill)); }

        public int AddXp(int amount)
        {
            int gained = 0;
            Xp += amount;
            while (Level < MaxLevel && Xp >= XpForNext) { Xp -= XpForNext; Level++; gained++; }
            if (Level >= MaxLevel) Xp = 0;
            return gained;
        }

        public void Train(int weaponHits, int spellCasts)
        {
            Train(ref WeaponSkill, ref WeaponTries, weaponHits);
            Train(ref MagicSkill, ref MagicTries, spellCasts);
        }

        static void Train(ref int skill, ref int tries, int amount)
        {
            tries += amount;
            while (skill < MaxSkill && tries >= TriesForNext(skill)) { tries -= TriesForNext(skill); skill++; }
        }

        // What a bot (or an equalised online match) uses at a given level.
        public static Progress Typical(int level)
        {
            int s = Math.Min(MaxSkill, StartSkill + level / 2);
            return new Progress { Level = level, WeaponSkill = s, MagicSkill = s };
        }
    }
}

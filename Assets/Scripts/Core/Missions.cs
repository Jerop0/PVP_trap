// EDIT THIS FILE to change missions, objectives, stars and rewards.
using System;
using System.Collections.Generic;

namespace RuneTrap.Core
{
    public enum Objective { Eliminate, Survive, Protect, Escort, Portals, Collect, Capture, Timed, Escape, Elite, Boss, Seals }

    public enum GoalKind { UnderTime, HealthAbove, AllyAbove, NoSnare, Interrupts, TakenBelow, HitsBelow, Kills }

    public struct Goal
    {
        public GoalKind Kind;
        public float Value;
        public Goal(GoalKind kind, float value) { Kind = kind; Value = value; }

        public string Text
        {
            get
            {
                switch (Kind)
                {
                    case GoalKind.UnderTime: return "Win within " + Value.ToString("0") + " seconds";
                    case GoalKind.HealthAbove: return "Finish with at least " + (Value * 100).ToString("0") + "% health";
                    case GoalKind.AllyAbove: return "Keep your ally above " + (Value * 100).ToString("0") + "% health";
                    case GoalKind.NoSnare: return "Never step into a snare";
                    case GoalKind.Interrupts: return "Interrupt " + Value.ToString("0") + (Value > 1 ? " casts" : " cast");
                    case GoalKind.TakenBelow: return "Lose less than " + (Value * 100).ToString("0") + "% of your health in total";
                    case GoalKind.HitsBelow: return "Get hit fewer than " + Value.ToString("0") + " times";
                    default: return "Defeat " + Value.ToString("0") + " enemies";
                }
            }
        }
    }

    public class Wave
    {
        public ClassInfo[] Units;
        public Wave(params ClassInfo[] units) { Units = units; }
    }

    public class Mission
    {
        public string Name, Story;
        public Objective Objective;
        public ArenaDef Arena = Arenas.Court;
        public Wave[] Waves = { };
        public int Loops = 1;               // how often the waves come
        public ClassInfo Enemy;             // the one shown on the map
        public int Level, Gold, Xp, Iron, Dust, Threads;
        public Power Power = Power.None;
        public float BotSkill, Limit;       // Limit: seconds to survive or seconds allowed
        public int Count;                   // runes, fragments, portals or gates
        public int Boss = -1;               // number in Monsters.Bosses, or -1
        public bool Side;                   // optional branch
        public Goal Second, Third;
        public ClassInfo Ally;

        public string Task
        {
            get
            {
                switch (Objective)
                {
                    case Objective.Survive: return "Survive for " + Limit.ToString("0") + " seconds";
                    case Objective.Protect: return "Protect the " + Ally.Name.ToLowerInvariant();
                    case Objective.Escort: return "Lead the " + Ally.Name.ToLowerInvariant() + " to the gate";
                    case Objective.Portals: return "Destroy " + Count + " portals";
                    case Objective.Collect: return "Collect " + Count + " rune fragments";
                    case Objective.Capture: return "Stand on " + Count + " runes to light them";
                    case Objective.Timed: return "Defeat everyone in " + Limit.ToString("0") + " seconds";
                    case Objective.Escape: return "Reach " + Count + " gates before the way closes";
                    case Objective.Elite: return "Defeat the " + Enemy.Name;
                    case Objective.Boss: return "Defeat " + Enemy.Name;
                    case Objective.Seals: return "Light four seals and defeat " + Enemy.Name;
                    default: return "Defeat every enemy";
                }
            }
        }
    }

    public static class Missions
    {
        public const int PerChapter = 6, StarsPerMission = 3;
        // Guns hit far harder than the old weapons, so everything that stands in front of one is tougher.
        // Counted once for missions, trials and hunts. Small enemies also come in pairs.
        public const float Tough = 1.55f, EliteTough = 3.4f, BossTough = 6.2f, PortalTough = 1.5f, AllyTough = 2.8f;
        public static readonly string[] Chapters = { "Old Crypt", "Ember Halls", "Frozen Gate", "Rot Throne", "The Fallen Capital" };
        static readonly Goal Snare = new Goal(GoalKind.NoSnare, 0);
        static readonly List<Mission> list = new List<Mission>();
        public static readonly Mission[] All = Build();

        static Goal Fast(float s) { return new Goal(GoalKind.UnderTime, s); }
        static Goal Hp(float f) { return new Goal(GoalKind.HealthAbove, f); }
        static Goal Ally(float f) { return new Goal(GoalKind.AllyAbove, f); }
        static Goal Hits(int n) { return new Goal(GoalKind.HitsBelow, n * 2); }
        static Goal Kill(int n) { return new Goal(GoalKind.Kills, n); }
        static Goal Stop(int n) { return new Goal(GoalKind.Interrupts, n); }
        static Goal Taken(float f) { return new Goal(GoalKind.TakenBelow, f); }

        static Wave W(params ClassInfo[] u) { return new Wave(u); }

        static Mission Add(string name, Objective o, ArenaDef arena, Goal second, Goal third, float limit, int count, ClassInfo ally, string story, params Wave[] waves)
        {
            int i = list.Count, chapter = i / PerChapter, slot = i % PerChapter, level = 1 + chapter * 3 + slot / 2;
            bool boss = slot == 5;
            int units = 0;
            foreach (Wave w in waves) units = Math.Max(units, w.Units.Length);
            // Groups hit softer than a single enemy, so a crowd is a challenge and not a wall.
            // Portals call helpers next to the waves, so those fights are always against a crowd.
            float group = units >= 3 || o == Objective.Portals ? 0.62f : units == 2 ? 0.78f : 1;
            var m = new Mission
            {
                Name = name, Objective = o, Arena = arena, Second = second, Third = third, Limit = limit, Count = count, Ally = ally, Story = story, Waves = waves,
                Enemy = waves[waves.Length - 1].Units[0], Level = level, BotSkill = Math.Min(0.95f, 0.2f + 0.05f * level), Boss = boss ? chapter : -1, Side = slot == 2 || slot == 4,
                Power = new Power((0.92f + 0.03f * level) * (boss ? 0.92f : 1), (0.72f + 0.025f * level) * group * (boss ? 0.85f : 1)),
                Gold = (28 + 12 * level) * (boss ? 2 : 1), Xp = 31 + 14 * level + (boss ? 40 : 0),
                Loops = i > 0 && waves.Length < 4 && o == Objective.Eliminate ? 2 : 1,
                Iron = 2 + chapter + (boss ? 6 : 0), Dust = 1 + chapter / 2 + (boss ? 4 : 0), Threads = boss ? 5 : slot == 2 || slot == 4 ? 2 : 0
            };
            if (boss) m.Enemy = Monsters.Bosses[chapter];
            list.Add(m);
            return m;
        }

        static Mission[] Build()
        {
            ClassInfo walker = Monsters.Bonewalker, stalker = Monsters.Stalker, mage = Monsters.BoneMage, rat = Monsters.Rattler, archer = Monsters.BoneArcher;
            ClassInfo hound = Monsters.CinderHound, forge = Monsters.ForgeGuard, ash = Monsters.AshAcolyte, warden = Monsters.IceWarden, singer = Monsters.FrostSinger;
            ClassInfo rot = Monsters.RotLing, spore = Monsters.SporeWitch, knight = Monsters.HollowKnight, caller = Monsters.VoidCaller;
            ArenaDef[] a = Arenas.All;

            // Chapter 1: Old Crypt
            Add("First Footsteps", Objective.Eliminate, a[1], Fast(60), Hp(0.5f), 0, 0, null, "Four dead cities rang at dawn. Stop the first soldiers before they reach the capital.", W(rat), W(walker));
            Add("Light the Ward", Objective.Capture, a[2], Fast(80), Hits(12), 0, 2, null, "The bell keeper left wards here. Stand on them until they burn, and mind the dead.", W(rat), W(rat, rat), W(walker));
            Add("Lost Courier", Objective.Collect, a[1], Snare, Hp(0.6f), 0, 5, null, "Recover the pages of the courier's letter from a grave robber's hideout.", W(stalker), W(rat, rat));
            Add("The Silent Road", Objective.Escort, a[1], Ally(0.6f), Fast(80), 0, 0, Monsters.Refugee, "Lead a survivor out of the graveyard. Stay close, or they stop walking.", W(rat), W(archer), W(stalker));
            Add("Grave Goods", Objective.Elite, a[2], Fast(75), Hits(14), 0, 0, null, "A captain of the dead carries Mara's hammer. Take it back.", W(rat, rat), W(Monsters.GraveCaptain));
            Add("Gravelord", Objective.Boss, a[1], Fast(120), Taken(1f), 0, 0, null, "Break the siege of the capital gate. Lure the great hammer into stone.", W(Monsters.Bosses[0]));

            // Chapter 2: Ember Halls
            Add("Coal Bridge", Objective.Escape, a[3], Fast(45), Hp(0.6f), 75, 4, null, "A column of ash rises beyond the river. Cross before the bridge falls.", W(hound), W(hound, rat), W(forge));
            Add("Falling Ash", Objective.Survive, a[4], Kill(8), Hp(0.4f), 60, 0, null, "Outlast the ambush in the burning market.", W(hound), W(hound, archer), W(ash, hound), W(forge));
            Add("Save the Forge", Objective.Protect, a[4], Ally(0.6f), Fast(100), 0, 0, Monsters.Crystal, "Drive the dead out of the last working forge before its heart goes cold.", W(rat, hound), W(archer, hound), W(forge));
            Add("Furnace Runes", Objective.Capture, a[3], Fast(90), Hits(16), 0, 3, null, "Wake the forge runes to relight the fires.", W(hound), W(ash, rat), W(forge));
            Add("Last Water Cart", Objective.Protect, a[3], Ally(0.7f), Stop(1), 0, 0, Monsters.Cart, "Protect the last water supply from the ash acolytes.", W(hound, rat), W(ash, forge), W(mage));
            Add("Ash Sorcerer", Objective.Boss, a[4], Fast(130), Taken(1f), 0, 0, null, "Survive the rain of fire. The broken seal was forged from inside the city.", W(Monsters.Bosses[1]));

            // Chapter 3: Frozen Gate
            Add("White Road", Objective.Timed, a[5], Fast(60), Hp(0.5f), 100, 0, null, "Follow Mara's tracks through the white pass before the snow hides them.", W(archer, rat), W(warden), W(singer));
            Add("Under the Ice", Objective.Portals, a[5], Fast(80), Hits(18), 0, 2, null, "Something opens beneath the frozen lake. Close it.", W(rat), W(archer));
            Add("Missing Scout", Objective.Escort, a[6], Ally(0.5f), Hp(0.5f), 0, 0, Monsters.Refugee, "Bring home the scout stranded at the watchtower.", W(stalker), W(singer), W(archer, archer));
            Add("Mirror Crossing", Objective.Elite, a[5], Fast(80), Stop(1), 0, 0, null, "Cross the ice as the mirror mage fractures the river.", W(rat, rat), W(Monsters.MirrorMage));
            Add("Unbroken Ice", Objective.Survive, a[6], Kill(9), Taken(1.3f), 70, 0, null, "The scout saw Mara enter the breach willingly. Hold the pass and learn why.", W(stalker), W(singer, rat), W(warden), W(archer, rat, rat));
            Add("Frost Stalker", Objective.Boss, a[5], Fast(130), Snare, 0, 0, null, "Dodge the ice hunter's ambush to recover the third seal.", W(Monsters.Bosses[2]));

            // Chapter 4: Rot Throne
            Add("Withered Fields", Objective.Eliminate, a[7], Fast(75), Hp(0.5f), 0, 0, null, "The dead march through the grain fields. Hold the road.", W(rot, rot), W(spore), W(rot, rot, walker));
            Add("Black Orchard", Objective.Elite, a[7], Fast(90), Hits(18), 0, 0, null, "Cut through the orchard before the roots take hold.", W(rot, rot), W(Monsters.OrchardTyrant));
            Add("Medicine Run", Objective.Collect, a[8], Fast(60), Hp(0.6f), 0, 7, null, "Recover medicine for the wounded bell keepers.", W(rot, rot), W(stalker), W(spore));
            Add("The Living Roots", Objective.Portals, a[8], Fast(90), Taken(0.9f), 0, 3, null, "The roots feed the throne. Tear them out of the ground.", W(rot), W(spore));
            Add("Last Lantern", Objective.Protect, a[7], Ally(0.6f), Hp(0.5f), 0, 0, Monsters.Crystal, "Keep the last lantern lit. Mara is holding the fifth bell silent alone.", W(rot, rot), W(spore, rot), W(walker, stalker));
            Add("Rot King", Objective.Boss, a[8], Stop(1), Fast(140), 0, 0, null, "Claim the final seal. Break the roots, or the king will never fall.", W(Monsters.Bosses[3]));

            // Final chapter: The Fallen Capital
            Add("The Broken Kingdom", Objective.Escape, a[9], Fast(50), Hp(0.6f), 80, 5, null, "The capital burns. Reach the inner gate through the broken streets.", W(rat, hound), W(knight), W(stalker, archer));
            Add("The Last Defense", Objective.Protect, a[9], Ally(0.5f), Kill(8), 0, 0, Monsters.Crystal, "Everyone you saved stands behind one ward crystal. Do not let it break.", W(rat, rat, archer), W(knight), W(caller, rat), W(warden, singer));
            Add("The Invasion", Objective.Portals, a[9], Fast(110), Hp(0.4f), 0, 4, null, "Portals open in the market square. Close all of them.", W(rat), W(knight), W(caller));
            Add("The Four Seals", Objective.Capture, a[10], Fast(110), Hits(22), 0, 4, null, "Carry the fragments of the broken seal to their places.", W(knight), W(caller, rat), W(forge, singer), W(spore, rot));
            Add("The Bell Below", Objective.Elite, a[10], Fast(100), Stop(1), 0, 0, null, "Mara stands before the fifth bell, and something wears her voice.", W(caller, rat), W(Monsters.VoidMarshal));
            Add("The Hollow Regent", Objective.Seals, a[10], Fast(210), Taken(1.4f), 0, 4, null, "Four strikes, four seals. Then ring the restored bell yourself.", W(Monsters.Bosses[4]));
            return list.ToArray();
        }

        // Boss hunt: a random boss, a little stronger every time you win.
        public static Mission Hunt(int kills, int heroLevel, int bossIndex)
        {
            ClassInfo b = Monsters.Bosses[bossIndex];
            return new Mission
            {
                Name = b.Name, Story = "", Objective = Objective.Boss, Enemy = b, Boss = bossIndex, Arena = Arenas.Of((Region)(bossIndex + 1), kills), Waves = new[] { new Wave(b) },
                Level = heroLevel + kills, BotSkill = Math.Min(1f, 0.35f + 0.08f * kills),
                Power = new Power(0.42f + 0.06f * kills, 0.6f + 0.06f * kills),
                Gold = 40 + 25 * kills, Xp = 40 + 15 * kills, Iron = 2 + kills / 2, Dust = 1 + kills / 3,
                Second = Fast(90), Third = Hp(0.5f)
            };
        }
    }

    // A place on the ground that matters: a rune to light, a fragment, a gate.
    public class Marker
    {
        public V2 Pos;
        public float Radius, Progress;      // 1 = done
        public byte Look;                   // 0 rune, 1 fragment, 2 gate, 3 seal
        public bool Done { get { return Progress >= 1; } }
    }

    // Runs one mission: waves, objectives, winning and losing. The phone and the server use the same code.
    public class Encounter
    {
        public readonly Mission Mission;
        public readonly Duel Duel;
        public readonly List<Marker> Markers = new List<Marker>();
        public int WaveIndex, Kills, HitsTaken, Gate;
        public float Clock;
        public bool Won { get { return Duel.Over && Duel.Winner == 0; } }
        public Fighter Hero { get { return Duel.Fighters[0]; } }
        public Fighter Ally, Boss;
        readonly Dictionary<int, Bot> bots = new Dictionary<int, Bot>();
        readonly int seed;
        float waveWait = 0.5f;
        int spawned, lootXp, lootGold;

        public int LootXp { get { return lootXp; } }
        public int LootGold { get { return lootGold; } }
        public int WaveCount { get { return Mission.Waves.Length * Mission.Loops; } }

        public Encounter(Mission m, Build hero, uint seed, float health = 0)
        {
            Mission = m;
            this.seed = (int)(seed & 0xFFFFFF);
            bool single = m.Objective == Objective.Boss;
            Duel = new Duel(hero, null, m.Arena, single ? 150 : Duel.NoRing, seed) { AutoEnd = false };
            Hero.Pos = Duel.Free(new V2(0, -m.Arena.Radius * 0.62f), Hero.Body);
            if (health > 0) Hero.Hp = Math.Min(health, Hero.MaxHp);
            float r = m.Arena.Radius;
            switch (m.Objective)
            {
                case Objective.Protect:
                    Ally = Duel.AddUnit(m.Ally, m.Level, new Power(Missions.AllyTough, 1), 0, new V2(0, -1));
                    break;
                case Objective.Escort:
                    Ally = Duel.AddUnit(m.Ally, m.Level, new Power(Missions.AllyTough, 1), 0, new V2(1.2f, -r * 0.7f));
                    Mark(new V2(0, r * 0.8f), 1.4f, 2);
                    break;
                case Objective.Portals:
                    for (int i = 0; i < m.Count; i++)
                        Duel.AddUnit(Monsters.Portal, m.Level, new Power(0.5f * Missions.PortalTough, m.Power.Damage), 1, new V2(0, r * 0.68f).Turn((i - (m.Count - 1) / 2f) * 1.15f));
                    break;
                case Objective.Collect:
                    for (int i = 0; i < m.Count; i++) Mark(new V2(0, r * (0.45f + 0.35f * Duel.Roll())).Turn(i * 6.283f / m.Count + Duel.Roll() * 0.5f), 0.9f, 1);
                    break;
                case Objective.Capture:
                    for (int i = 0; i < m.Count; i++) Mark(new V2(0, r * 0.58f).Turn(0.5f + i * 6.283f / m.Count), 1.5f, 0);
                    break;
                case Objective.Escape:
                    NextGate();
                    break;
                case Objective.Seals:
                    for (int i = 0; i < 4; i++) Mark(new V2(0, r * 0.62f).Turn(0.785f + i * 1.571f), 1.4f, 3);
                    break;
            }
            if (m.Objective == Objective.Boss || m.Objective == Objective.Seals) NextWave();
        }


        void Mark(V2 p, float radius, byte look) { Markers.Add(new Marker { Pos = Duel.Free(p, look == 1 ? 0.5f : 0.9f), Radius = radius, Look = look }); }

        void NextGate()
        {
            Markers.Clear();
            Mark(new V2(0, Mission.Arena.Radius * 0.78f).Turn(Gate * 2.3f + 0.3f), 1.3f, 2);
        }

        void NextWave()
        {
            if (Mission.Waves.Length == 0) return;
            bool endless = Mission.Objective == Objective.Survive || Mission.Objective == Objective.Collect || Mission.Objective == Objective.Capture || Mission.Objective == Objective.Escape || Mission.Objective == Objective.Portals;
            if (WaveIndex >= WaveCount && !endless) return;
            Wave w = Mission.Waves[WaveIndex % Mission.Waves.Length];
            WaveIndex++;
            var units = new List<ClassInfo>(w.Units);
            foreach (ClassInfo c in w.Units) if (c.Hp < 100 && c.Brain != Brain.Healer && units.Count < 4 && Mission.Objective != Objective.Portals) units.Add(c);
            for (int i = 0; i < units.Count; i++)
            {
                ClassInfo c = units[i];
                // Appear on the far side of the hero, never on top of him.
                V2 away = Hero.Pos.Len < 1 ? new V2(0, 1) : Hero.Pos.Norm * -1f;
                V2 at = c.Boss ? new V2(0, 4) : away.Turn((i - (units.Count - 1) / 2f) * 0.5f + (Duel.Roll() - 0.5f) * 0.5f) * (Mission.Arena.Radius * 0.78f);
                Power p = Mission.Power;
                p.Health *= c.Boss ? Missions.BossTough : c.Elite ? Missions.EliteTough : Missions.Tough;
                Fighter f = Duel.AddUnit(c, Mission.Level, p, 1, at);
                f.Facing = (Hero.Pos - f.Pos).Norm;
                if (c.Boss) Boss = f;
                spawned++;
            }
        }

        int Enemies()
        {
            int n = 0;
            foreach (Fighter f in Duel.Fighters) if (f.Team == 1 && f.Alive && f.Master < 0 && !f.Class.Fixed) n++;
            return n;
        }

        int Portals() { int n = 0; foreach (Fighter f in Duel.Fighters) if (f.Team == 1 && f.Alive && f.Class.Brain == Brain.Portal && f.Master < 0) n++; return n; }

        public void Step(Command hero)
        {
            if (Duel.Over) return;
            Hero.Input = hero;
            for (int i = 1; i < Duel.Fighters.Count; i++)
            {
                Fighter f = Duel.Fighters[i];
                if (!f.Alive) continue;
                if (f == Ally) { f.Input = Walk(f); continue; }
                Bot b;
                if (!bots.TryGetValue(f.Index, out b)) bots[f.Index] = b = new Bot(Mission.BotSkill, seed + f.Index * 7919);
                f.Input = b.Think(Duel, f);
            }
            Duel.Step();
            Clock += Duel.Tick;
            for (int i = 0; i < Duel.Events.Count; i++)
            {
                DuelEvent e = Duel.Events[i];
                if (e.Type == EventType.Hit && e.Fighter == 0) HitsTaken++;
                if (e.Type != EventType.Death) continue;
                Fighter f = Duel.Find(e.Fighter);
                if (f == null || f.Team == 0 || f.Life < 0) continue;       // vanished helpers give nothing
                Kills++;
                lootXp += f.Class.Xp;
                lootGold += f.Class.Gold;
                // The rune of a fallen enemy closes some of the hero's wounds.
                if (!f.Class.Fixed && Hero.Alive) Duel.Restore(Hero, f.Class.Boss ? 0.5f : f.Class.Elite ? 0.2f : f.Class.Hp < 100 ? 0.05f : 0.1f);
                bots.Remove(f.Index);
            }
            Objectives();
        }

        Nav nav;
        Command Walk(Fighter f)
        {
            if (Mission.Objective != Objective.Escort || Markers.Count == 0) return new Command();
            // The survivor walks only while you are near and nobody blocks the way.
            Fighter foe = Duel.Enemy(f);
            bool danger = foe != null && foe.Alive && (foe.Pos - f.Pos).Len < 2.6f, near = (Hero.Pos - f.Pos).Len < 5.5f;
            if (danger || !near) return new Command();
            if (nav == null) nav = new Nav(Duel.Arena);
            V2 dir = nav.Toward(f.Pos, Markers[0].Pos), gap = Hero.Pos - f.Pos;
            // A hero who stands in the way is walked around, never waited for.
            if (gap.Len < 1.3f && V2.Dot(gap.Norm, dir) > 0.5f) dir = (dir + dir.Side * (V2.Dot(gap, dir.Side) > 0 ? -1f : 1f)).Norm;
            return new Command { Move = dir };
        }

        void Objectives()
        {
            Mission m = Mission;
            if (!Hero.Alive) { Duel.Finish(1); return; }
            if (Ally != null && !Ally.Alive) { Duel.Finish(1); return; }

            int foes = Enemies();
            bool boss = m.Objective == Objective.Boss || m.Objective == Objective.Seals;
            if (!boss)
            {
                bool portals = m.Objective == Objective.Portals;            // the portals send enemies too
                int most = m.Objective == Objective.Survive ? 3 : portals ? 1 : 2;
                waveWait -= Duel.Tick;
                bool onKill = m.Objective == Objective.Eliminate || m.Objective == Objective.Elite || m.Objective == Objective.Timed || m.Objective == Objective.Protect;
                if (onKill ? foes == 0 && waveWait <= 0 : foes < most && waveWait <= 0 && (!portals || Duel.Crowd(1) <= Duel.PortalCrowd))
                {
                    bool more = !onKill || WaveIndex < WaveCount;
                    if (!more) { Duel.Finish(0); return; }
                    NextWave();
                    waveWait = onKill ? 1.2f : portals ? 13f : 7f;
                }
                if (onKill && foes > 0) waveWait = 1.2f;
            }

            switch (m.Objective)
            {
                case Objective.Survive:
                    if (Clock >= m.Limit) Duel.Finish(0);
                    break;
                case Objective.Timed:
                    if (Clock >= m.Limit) Duel.Finish(1);
                    break;
                case Objective.Portals:
                    if (Portals() == 0) Duel.Finish(0);
                    break;
                case Objective.Escort:
                    if ((Ally.Pos - Markers[0].Pos).Len < Markers[0].Radius) Duel.Finish(0);
                    break;
                case Objective.Collect:
                    foreach (Marker k in Markers) if (!k.Done && (k.Pos - Hero.Pos).Len < k.Radius) k.Progress = 1;
                    if (DoneMarkers() == Markers.Count) Duel.Finish(0);
                    break;
                case Objective.Capture:
                    Charge(5.5f);
                    if (DoneMarkers() == Markers.Count) Duel.Finish(0);
                    break;
                case Objective.Escape:
                    if (Clock >= m.Limit) { Duel.Finish(1); break; }
                    if ((Markers[0].Pos - Hero.Pos).Len >= Markers[0].Radius) break;
                    if (++Gate >= m.Count) Duel.Finish(0); else NextGate();
                    break;
                case Objective.Boss:
                    if (Boss != null && !Boss.Alive) Duel.Finish(0);
                    break;
                case Objective.Seals:
                    // Two seals wake in the second phase and two in the third. Until they burn, the regent is almost untouchable.
                    int open = Boss.Phase >= 3 ? 4 : Boss.Phase == 2 ? 2 : 0;
                    Charge(2.5f, open);
                    if (DoneMarkers() < open) { Boss.Time[(int)Status.Fortress] = 0.3f; Boss.Mag[(int)Status.Fortress] = 0.85f; }
                    if (!Boss.Alive) Duel.Finish(0);
                    break;
            }
        }

        public int DoneMarkers() { int n = 0; foreach (Marker k in Markers) if (k.Done) n++; return n; }

        // Seals that can be lit now (the final fight opens them in pairs).
        public bool Open(int marker) { return Mission.Objective != Objective.Seals || (Boss != null && marker < (Boss.Phase >= 3 ? 4 : Boss.Phase == 2 ? 2 : 0)); }

        void Charge(float seconds, int open = 99)
        {
            for (int i = 0; i < Markers.Count && i < open; i++)
            {
                Marker k = Markers[i];
                if (k.Done || (k.Pos - Hero.Pos).Len > k.Radius) continue;
                k.Progress = Math.Min(1, k.Progress + Duel.Tick / seconds);
            }
        }

        public bool Reached(Goal g)
        {
            switch (g.Kind)
            {
                case GoalKind.UnderTime: return Clock <= g.Value;
                case GoalKind.HealthAbove: return Hero.Hp >= Hero.MaxHp * g.Value;
                case GoalKind.AllyAbove: return Ally != null && Ally.Hp >= Ally.MaxHp * g.Value;
                case GoalKind.NoSnare: return Hero.SnaresHit == 0;
                case GoalKind.Interrupts: return Hero.Interrupts >= g.Value;
                case GoalKind.TakenBelow: return Hero.Taken < Hero.MaxHp * g.Value;
                case GoalKind.HitsBelow: return HitsTaken < g.Value;
                default: return Kills >= g.Value;
            }
        }

        // Bits: 1 = won, 2 = second star, 4 = third star.
        public int Stars() { return !Won ? 0 : 1 | (Reached(Mission.Second) ? 2 : 0) | (Reached(Mission.Third) ? 4 : 0); }

        // Short line for the screen.
        public string StatusLine()
        {
            switch (Mission.Objective)
            {
                case Objective.Survive: return "Hold on: " + Math.Max(0, Math.Ceiling(Mission.Limit - Clock)) + "s";
                case Objective.Timed: return "Time left: " + Math.Max(0, Math.Ceiling(Mission.Limit - Clock)) + "s   Wave " + Math.Min(WaveIndex, WaveCount) + " / " + WaveCount;
                case Objective.Portals: return "Portals left: " + Portals();
                case Objective.Collect: return "Fragments " + DoneMarkers() + " / " + Markers.Count;
                case Objective.Capture: return "Runes lit " + DoneMarkers() + " / " + Markers.Count;
                case Objective.Escape: return "Gate " + (Gate + 1) + " / " + Mission.Count + "   " + Math.Max(0, Math.Ceiling(Mission.Limit - Clock)) + "s";
                case Objective.Escort: return "Stay close and clear the way";
                case Objective.Seals: return Boss != null && Boss.Has(Status.Fortress) && DoneMarkers() < 4 ? "Stand on the glowing seals!" : "Seals lit " + DoneMarkers() + " / 4";
                case Objective.Boss: return "Phase " + (Boss != null ? Boss.Phase : 1) + " / 3";
                default: return "Wave " + Math.Min(Math.Max(1, WaveIndex), WaveCount) + " / " + WaveCount;
            }
        }
    }
}

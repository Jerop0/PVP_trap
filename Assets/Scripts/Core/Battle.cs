// EDIT THIS FILE to change the battle modes: team sizes, goals, times and coming back.
using System;
using System.Collections.Generic;

namespace RuneTrap.Core
{
    public enum Rule { Rounds, Control, Takedown, Conquest, Showdown, Raid }

    public class ModeDef
    {
        public int Id, Size, Teams = 2, Goal, Lives;
        public string Key, Name, Short, Text;
        public Rule Rule;
        public float Time, Respawn = 4, RingDelay = Duel.NoRing, RingPace = 1, Health = 1;
        public ArenaDef[] Maps;
        public bool Ladder = true;          // has a rating
        public int Seats { get { return Size * Teams; } }
        public bool TwoSides { get { return Teams == 2; } }
    }

    public static class Modes
    {
        // The number and the key are saved: only add at the end.
        public static readonly ModeDef[] All =
        {
            new ModeDef { Key = "duel", Name = "Duel", Short = "1v1", Text = "One against one. Win three rounds. The ring closes, so nobody can hide.", Rule = Rule.Rounds, Size = 1, Goal = 3, Time = 90, RingDelay = 0, RingPace = 1.1f, Maps = Maps.Duel },
            new ModeDef { Key = "squad", Name = "Rune Control", Short = "3v3", Text = "Stand on the rune in the middle. The team that holds it scores.", Rule = Rule.Control, Size = 3, Goal = 75, Time = 240, Maps = Maps.Squad },
            new ModeDef { Key = "team", Name = "Team Battle", Short = "5v5", Text = "Every takedown is a point. First team to 35 wins.", Rule = Rule.Takedown, Size = 5, Goal = 35, Time = 240, Maps = Maps.Team },
            new ModeDef { Key = "war", Name = "Bell War", Short = "10v10", Text = "Three bell towers. Every tower you hold scores, every takedown helps.", Rule = Rule.Conquest, Size = 10, Goal = 400, Time = 360, Respawn = 5, Maps = Maps.War },
            new ModeDef { Key = "showdown", Name = "Showdown", Short = "8 alone", Text = "Eight heroes, no friends, one life. The last one standing wins.", Rule = Rule.Showdown, Size = 1, Teams = 8, Goal = 1, Time = 240, Health = 1.6f, RingDelay = 20, RingPace = 0.55f, Maps = Maps.Alone },
            new ModeDef { Key = "raid", Name = "Boss Raid", Short = "4 together", Text = "Four heroes against one boss. Attack from two sides to close the rune trap.", Rule = Rule.Raid, Size = 4, Teams = 1, Goal = 1, Time = 300, Lives = 6, Respawn = 6, Maps = Maps.Raid, Ladder = false },
        };
        static Modes() { for (int i = 0; i < All.Length; i++) All[i].Id = i; }

        public static ModeDef Get(string key) { foreach (ModeDef m in All) if (m.Key == key) return m; return null; }
        public static ModeDef Get(int id) { return id >= 0 && id < All.Length ? All[id] : null; }
    }

    // One place in a battle: a real player or a bot.
    public class Recruit
    {
        public PlayerInfo Info;
        public int Team;
        public bool Bot;
        public float Skill = 0.5f;
        public Build Build { get { return Core.Build.Fair(Info.Class, Info.Loadout); } }

        static readonly string[] Names =
        {
            "Aldric", "Brisa", "Corvin", "Dagny", "Eskil", "Fenna", "Garrick", "Hilde", "Isarn", "Jorun", "Kestrel", "Liska", "Morrow", "Nessa", "Osric", "Petra", "Quill", "Runa", "Soren", "Tamsin",
            "Ulric", "Vesna", "Wren", "Ysolt", "Zorah", "Bram", "Calla", "Doran", "Edda", "Falk", "Greta", "Hakon", "Inga", "Joss", "Katla", "Leif", "Mira", "Njal", "Odette", "Perrin"
        };

        // A computer player with a sensible kit for its vocation.
        public static Recruit Random(System.Random rng, int team, float skill, ICollection<string> taken = null, int vocation = -1)
        {
            var c = (ClassId)(vocation >= 0 ? vocation : rng.Next(4));
            string name;
            do name = Names[rng.Next(Names.Length)]; while (taken != null && taken.Contains(name) && taken.Count < Names.Length);
            if (taken != null) taken.Add(name);
            int[][] likes =
            {
                new[] { Guns.Thunderjaw, Guns.Bellbreaker, Guns.Stormcoil, Guns.Warden },
                new[] { Guns.Longwatch, Guns.Trine, Guns.Warden, Guns.Wasp },
                new[] { Guns.Cinderlob, Guns.Warden, Guns.Trine, Guns.Wasp },
                new[] { Guns.Stormcoil, Guns.Wasp, Guns.Warden, Guns.Trine },
            };
            int[] sides = { Guns.Sidewinder, Guns.Judge, Guns.Blade };
            int a = rng.Next(6), b = (a + 1 + rng.Next(5)) % 6, d;
            do d = rng.Next(6); while (d == a || d == b);
            var l = new Loadout { A = a, B = b, C = d, Passive = rng.Next(3), Gun = likes[(int)c][rng.Next(4)], Side = sides[rng.Next(3)] };
            return new Recruit
            {
                Bot = true, Skill = skill, Team = team,
                Info = new PlayerInfo { Class = c, Weapon = rng.Next(5), Outfit = rng.Next(5), Wings = 20, Aura = 30, Spells = 60, Title = 70, Skin = rng.Next(5) == 0 ? 80 + rng.Next(6) : 80, Level = NetConfig.DuelLevel, Loadout = l, Name = name }
            };
        }
    }

    // A place to hold. Value runs from -1 (team 1) to 1 (team 0).
    public class Post
    {
        public V2 Pos;
        public float Radius = 3, Value;
        public int Owner = -1;
        public bool Fought;                 // both teams stand on it
    }

    public class Pack
    {
        public V2 Pos;
        public float Back;                  // seconds until it returns, 0 = ready
    }

    // What the screen needs to know. A local battle fills it directly, an online one receives it.
    public class BattleInfo
    {
        public enum Stage { Ready, Play, Pause, Over }
        public ModeDef Mode;
        public ArenaDef Map;
        public Stage State = Stage.Ready;
        public float Wait = 3, Clock;       // until the next stage, and until the end
        public int Round = 1, Lives;
        public float[] Score;
        public readonly List<Post> Posts = new List<Post>();
        public readonly List<Pack> Packs = new List<Pack>();
        public float BackIn;                // own hero: seconds until it returns, 0 = alive or never
        public int Left;                    // heroes still standing (showdown)
        public string[] Names = { };        // by fighter number

        public BattleInfo(ModeDef mode, ArenaDef map)
        {
            Mode = mode;
            Map = map;
            Clock = mode.Time;
            Lives = mode.Lives;
            Score = new float[Math.Max(2, mode.Teams)];
            foreach (V2 p in map.Posts) if (mode.Rule == Rule.Control || mode.Rule == Rule.Conquest) Posts.Add(new Post { Pos = p, Radius = mode.Rule == Rule.Control ? 3.4f : 3 });
            if (mode.Rule != Rule.Rounds) foreach (V2 p in map.Packs) Packs.Add(new Pack { Pos = p });
        }
        public string NameOf(int fighter) { return fighter >= 0 && fighter < Names.Length ? Names[fighter] : ""; }
    }

    // Runs one battle. The phone, the Wi-Fi host and the server use the same code.
    public class Battle
    {
        public readonly ModeDef Mode;
        public readonly ArenaDef Map;
        public readonly Duel Duel;
        public readonly BattleInfo Info;
        public readonly IList<Recruit> Roster;
        public readonly Nav Nav;
        public Fighter Boss;
        public int Winner = -1;                         // team, -1 = nobody
        public readonly int[] Place;                    // showdown: 1 = last one standing
        readonly float[] back;
        readonly Dictionary<int, Soldier> soldiers = new Dictionary<int, Soldier>();
        readonly Dictionary<int, Bot> monsters = new Dictionary<int, Bot>();
        readonly int seed;
        int helped;

        public bool Over { get { return Info.State == BattleInfo.Stage.Over; } }

        public Battle(ModeDef mode, ArenaDef map, IList<Recruit> roster, uint seed)
        {
            Mode = mode; Map = map; Roster = roster;
            this.seed = (int)(seed & 0xFFFFFF);
            Info = new BattleInfo(mode, map) { Names = new string[roster.Count] };
            Duel = new Duel(null, null, map, mode.RingDelay, seed) { AutoEnd = false, RingPace = mode.RingPace, Regen = mode.Rule == Rule.Rounds ? 0 : 0.09f };
            Nav = new Nav(map);
            back = new float[roster.Count];
            Place = new int[roster.Count];
            for (int i = 0; i < roster.Count; i++)
            {
                Recruit r = roster[i];
                Build kit = r.Build;
                kit.Gear.Health = mode.Health;
                Fighter f = Duel.AddHero(kit, r.Team, new V2(0, 0));
                f.Progress = Progress.Typical(NetConfig.DuelLevel);
                Info.Names[i] = r.Info.Name;
                if (r.Bot) soldiers[f.Index] = new Soldier(r.Skill, this.seed + i * 7919);
            }
            PlaceAll();
            if (mode.Rule == Rule.Raid)
            {
                ClassInfo boss = Monsters.Bosses[Math.Max(0, Array.IndexOf(Maps.Raid, map))];
                Boss = Duel.AddUnit(boss, NetConfig.DuelLevel, new Power(RaidHealth * (0.35f + 0.1625f * roster.Count), 1.3f), 1, new V2(0, 5));
            }
            Info.Left = roster.Count;
            Info.Wait = 3;
        }

        // Tuned with bots: a raid of four takes about two minutes.
        public const float RaidHealth = 21f;

        // Somebody left: a bot takes over the place, and gives it back when they return.
        public void Hand(int index, bool toBot)
        {
            if (index < 0 || index >= Roster.Count) return;
            if (toBot && !soldiers.ContainsKey(index)) soldiers[index] = new Soldier(0.45f, seed + index * 31 + 5);
            else if (!toBot && !Roster[index].Bot) soldiers.Remove(index);
        }

        // ---------------- places ----------------

        V2 Start(int index, int team, int number)
        {
            if (Mode.Rule == Rule.Showdown)
            {
                var all = new List<V2>(Map.Spawns[0]);
                all.AddRange(Map.Spawns[1]);
                all.Sort((a, b) => Math.Atan2(a.X, a.Z).CompareTo(Math.Atan2(b.X, b.Z)));
                return all[(int)((index + (seed & 7)) % Mode.Teams * all.Count / (float)Mode.Teams)];
            }
            if (Map.Spawns.Length == 0) return new V2(0, team == 0 ? -7 : 7);
            V2[] s = Map.Spawns[Math.Min(team, Map.Spawns.Length - 1)];
            return s[number % s.Length];
        }

        void PlaceAll()
        {
            var count = new int[Mode.Teams + 1];
            foreach (Fighter f in Duel.Fighters)
            {
                if (!f.Armed) continue;
                V2 at = Start(f.Index, f.Team, count[f.Team]++), look = Mode.TwoSides ? new V2(0, f.Team == 0 ? 1 : -1) : Mode.Rule == Rule.Raid ? new V2(0, 1) : at.Norm * -1f;
                Duel.Revive(f, at, look, 0);
                back[f.Index] = 0;
                if (soldiers.ContainsKey(f.Index)) soldiers[f.Index].Reset();
            }
        }

        // The own place that is farthest from trouble. In a Bell War also a tower that the team holds.
        V2 Return(Fighter f)
        {
            var all = new List<V2>(Map.Spawns[Math.Min(f.Team, Map.Spawns.Length - 1)]);
            if (Mode.Rule == Rule.Conquest)
                foreach (Post p in Info.Posts) if (p.Owner == f.Team && !p.Fought) all.Add(p.Pos + new V2(0, f.Team == 0 ? -2.5f : 2.5f));
            V2 best = all[0];
            float bestScore = float.MinValue;
            foreach (V2 p in all)
            {
                float danger = 99;
                foreach (Fighter e in Duel.Fighters) if (e.Alive && e.Team != f.Team) danger = Math.Min(danger, (e.Pos - p).Len);
                float crowd = 0;
                foreach (Fighter e in Duel.Fighters) if (e.Alive && e.Team == f.Team && (e.Pos - p).Len < 1.2f) crowd += 4;
                float s = Math.Min(danger, 16) - crowd + (Mode.Rule == Rule.Conquest ? p.Z * (f.Team == 0 ? 0.12f : -0.12f) : 0) + Duel.Roll();
                if (s > bestScore) { bestScore = s; best = p; }
            }
            return best;
        }

        // ---------------- one tick ----------------

        // Real players have already put their commands into Fighter.Input.
        public void Step()
        {
            if (Over) return;
            bool play = Info.State == BattleInfo.Stage.Play;
            foreach (Fighter f in Duel.Fighters)
            {
                if (!play) { f.Input = new Command { Look = f.Armed ? f.Input.Look : new V2(0, 0) }; continue; }
                if (!f.Alive) continue;
                Soldier s;
                Bot b;
                if (soldiers.TryGetValue(f.Index, out s)) f.Input = s.Think(this, f);
                else if (f.Class.Monster && !f.Class.Fixed)
                {
                    if (!monsters.TryGetValue(f.Index, out b)) monsters[f.Index] = b = new Bot(0.75f, seed + f.Index * 131);
                    f.Input = b.Think(Duel, f);
                }
            }
            if (play) Duel.Step(); else { Duel.Events.Clear(); Info.Wait -= Duel.Tick; }

            if (play)
            {
                Info.Clock = Math.Max(0, Info.Clock - Duel.Tick);
                Credits();
                ComeBack();
                Places();
                Judge();
            }
            else if (Info.Wait <= 0)
            {
                if (Info.State == BattleInfo.Stage.Ready) { Info.State = BattleInfo.Stage.Play; Duel.RingStart = Duel.Time; }
                else NextRound();
            }
        }

        void Credits()
        {
            for (int i = 0; i < Duel.Events.Count; i++)
            {
                DuelEvent e = Duel.Events[i];
                if (e.Type == EventType.Phase && Mode.Rule == Rule.Raid) Reinforce((int)e.Amount);
                if (e.Type != EventType.Death || e.Fighter >= Roster.Count) continue;
                Fighter dead = Duel.Find(e.Fighter), by = e.By >= 0 ? Duel.Find(e.By) : null;
                if (dead == null || !dead.Armed) continue;
                if (by != null && by.Team != dead.Team && (Mode.Rule == Rule.Takedown || Mode.Rule == Rule.Conquest)) Info.Score[by.Team]++;
                if (Mode.Rule == Rule.Showdown) { Info.Left = Math.Max(0, Info.Left - 1); Place[dead.Index] = Info.Left + 1; }
                if (Mode.Rule == Rule.Rounds || Mode.Rule == Rule.Showdown) continue;
                if (Mode.Rule == Rule.Raid && --Info.Lives < 0) { Info.Lives = 0; continue; }
                back[dead.Index] = Mode.Respawn;
            }
        }

        // The boss calls for help when it changes, so that four guns always have something to do.
        void Reinforce(int phase)
        {
            if (phase <= helped) return;
            helped = phase;
            for (int i = 0; i < 1 + Roster.Count; i++)
                Duel.AddUnit(i % 3 == 2 ? Monsters.BoneArcher : Monsters.Rattler, NetConfig.DuelLevel, new Power(0.9f, 0.7f), 1, new V2(0, 11).Turn((i - Roster.Count / 2f) * 0.6f));
        }

        void ComeBack()
        {
            for (int i = 0; i < back.Length; i++)
            {
                if (back[i] <= 0 || (back[i] -= Duel.Tick) > 0) continue;
                back[i] = 0;
                Fighter f = Duel.Find(i);
                if (f == null) continue;
                V2 at = Return(f);
                float ultimate = f.Cooldowns[Fighter.UltimateSlot];
                Duel.Revive(f, at, Mode.Rule == Rule.Raid ? at.Norm * -1f : new V2(0, f.Team == 0 ? 1 : -1), 1.6f);
                for (int k = 0; k < 3; k++) f.Cooldowns[k] = 0;
                f.Cooldowns[Fighter.UltimateSlot] = ultimate;
                if (soldiers.ContainsKey(i)) soldiers[i].Reset();
            }
        }

        public float BackIn(int fighter) { return fighter >= 0 && fighter < back.Length ? back[fighter] : 0; }

        void Places()
        {
            foreach (Pack p in Info.Packs)
            {
                if (p.Back > 0) { p.Back = Math.Max(0, p.Back - Duel.Tick); continue; }
                foreach (Fighter f in Duel.Fighters)
                {
                    if (!f.Armed || !f.Alive || f.Hp >= f.MaxHp * 0.98f || (f.Pos - p.Pos).Len > 1) continue;
                    p.Back = 16;
                    Duel.Tell(EventType.Pickup, f, 0, p.Pos);
                    Duel.Restore(f, 0.4f);
                    break;
                }
            }
            foreach (Post p in Info.Posts)
            {
                int a = 0, b = 0;
                foreach (Fighter f in Duel.Fighters)
                {
                    if (!f.Armed || !f.Alive || (f.Pos - p.Pos).Len > p.Radius) continue;
                    if (f.Team == 0) a++; else b++;
                    f.Holding += Duel.Tick;
                }
                p.Fought = a > 0 && b > 0;
                if (!p.Fought && a + b > 0)
                {
                    float speed = (0.28f + 0.09f * Math.Min(4, a + b)) * Duel.Tick * (a > 0 ? 1 : -1);
                    p.Value = Math.Max(-1, Math.Min(1, p.Value + speed));
                    int before = p.Owner;
                    if (p.Value >= 1) p.Owner = 0; else if (p.Value <= -1) p.Owner = 1; else if (p.Owner == 0 && p.Value <= 0 || p.Owner == 1 && p.Value >= 0) p.Owner = -1;
                    if (p.Owner != before && p.Owner >= 0) Duel.Events.Add(new DuelEvent { Type = EventType.Capture, Fighter = p.Owner, By = Info.Posts.IndexOf(p), Pos = p.Pos });
                }
                if (p.Owner >= 0 && !p.Fought) Info.Score[p.Owner] += Duel.Tick * (Mode.Rule == Rule.Control ? 1 : 0.62f);
            }
        }

        // ---------------- winning ----------------

        void Judge()
        {
            switch (Mode.Rule)
            {
                case Rule.Rounds:
                    bool a = Standing(0), b = Standing(1);
                    if (a && b && Info.Clock > 0) return;
                    int w = a == b ? (a ? (Share(0) >= Share(1) ? 0 : 1) : -1) : a ? 0 : 1;
                    if (w >= 0) Info.Score[w]++;
                    Info.State = BattleInfo.Stage.Pause;
                    Info.Wait = 2.2f;
                    if (w >= 0 && Info.Score[w] >= Mode.Goal) End(w);
                    return;
                case Rule.Showdown:
                    if (Info.Left > 1 && Info.Clock > 0) return;
                    Fighter last = null;
                    foreach (Fighter f in Duel.Fighters) if (f.Armed && f.Alive && (last == null || f.Hp / f.MaxHp > last.Hp / last.MaxHp)) last = f;
                    foreach (Fighter f in Duel.Fighters) if (f.Armed && f.Alive) Place[f.Index] = f == last ? 1 : 2;
                    End(last != null ? last.Team : -1);
                    return;
                case Rule.Raid:
                    if (!Boss.Alive) { End(0); return; }
                    bool anybody = Standing(0);
                    for (int i = 0; i < back.Length; i++) anybody |= back[i] > 0;
                    if (!anybody || Info.Clock <= 0) End(1);
                    return;
                default:
                    if (Info.Score[0] < Mode.Goal && Info.Score[1] < Mode.Goal && Info.Clock > 0) return;
                    int x = (int)Info.Score[0], y = (int)Info.Score[1];
                    End(x == y ? -1 : x > y ? 0 : 1);
                    return;
            }
        }

        bool Standing(int team) { foreach (Fighter f in Duel.Fighters) if (f.Armed && f.Team == team && f.Alive) return true; return false; }
        float Share(int team) { float s = 0; foreach (Fighter f in Duel.Fighters) if (f.Armed && f.Team == team) s += f.Hp / f.MaxHp; return s; }

        void NextRound()
        {
            Info.Round++;
            Info.State = BattleInfo.Stage.Ready;
            Info.Wait = 1.8f;
            Info.Clock = Mode.Time;
            Duel.Sweep();
            foreach (Fighter f in Duel.Fighters)
            {
                for (int i = 0; i < f.Cooldowns.Length; i++) f.Cooldowns[i] = 0;
                f.Cooldowns[Fighter.UltimateSlot] = f.Class.Ultimate.Cooldown * (Info.Round >= 3 ? 0.1f : 0.35f);
            }
            PlaceAll();
        }

        public void End(int winner)
        {
            if (Over) return;
            Winner = winner;
            Info.State = BattleInfo.Stage.Over;
            Info.Wait = 0;
            Duel.Finish(winner);
        }

        // One number for the scoreboard and for the best player of the match.
        public static int Points(Fighter f) { return f.Kills * 100 + f.Assists * 50 + f.Traps * 40 + (int)(f.Holding * 8) + (int)(f.Dealt * 0.1f) + (int)(f.Healed * 0.05f); }

        public int Best(int team = -1)
        {
            int best = -1, most = -1;
            foreach (Fighter f in Duel.Fighters) if (f.Armed && (team < 0 || f.Team == team) && Points(f) > most) { most = Points(f); best = f.Index; }
            return best;
        }
    }
}

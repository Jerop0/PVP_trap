using System;
using System.Collections.Generic;

namespace RuneTrap.Core
{
    // EDIT THIS FILE to change the online modes. Numbers are saved and sent: only add new modes at the end.
    public enum Rule { Rounds, Deathmatch, Control, Bomb, Solo }

    public class ModeDef
    {
        public int Id;
        public string Key, Short, Name, Text, Icon;
        public Rule Rule;
        public int Size, Teams = 2;
        public float Goal, Seconds, Respawn = 4;
        public int[] Maps;
        public bool Ladder = true;
        public int Seats { get { return Size * Teams; } }
        public bool TwoSides { get { return Teams == 2; } }
        public bool Rounds { get { return Rule == Rule.Rounds || Rule == Rule.Bomb; } }
    }

    public static class Modes
    {
        public static readonly ModeDef[] All =
        {
            new ModeDef { Key = "duel", Short = "1v1", Name = "Duel", Text = "One against one. Win five rounds.", Icon = "duel", Rule = Rule.Rounds, Size = 1, Goal = 5, Seconds = 75, Maps = new[] { 3, 1 } },
            new ModeDef { Key = "squad", Short = "3v3", Name = "Control", Text = "Hold the place in the middle.", Icon = "flag", Rule = Rule.Control, Size = 3, Goal = 100, Seconds = 300, Maps = new[] { 3, 0, 1 } },
            new ModeDef { Key = "team", Short = "5v5", Name = "Team Deathmatch", Text = "First team to 40 kills.", Icon = "team", Rule = Rule.Deathmatch, Size = 5, Goal = 40, Seconds = 420, Maps = new[] { 1, 0, 5, 4 } },
            new ModeDef { Key = "war", Short = "10v10", Name = "Domination", Text = "Three places. Hold more than they do.", Icon = "strike", Rule = Rule.Control, Size = 10, Goal = 350, Seconds = 540, Respawn = 5, Maps = new[] { 2, 4, 5 } },
            new ModeDef { Key = "showdown", Short = "SOLO", Name = "Free for All", Text = "Eight players, no friends. First to 20 kills.", Icon = "crown", Rule = Rule.Solo, Size = 1, Teams = 8, Goal = 20, Seconds = 360, Respawn = 3, Maps = new[] { 1, 3, 0, 5 } },
            new ModeDef { Key = "bomb", Short = "5v5", Name = "Bomb", Text = "Plant it or defuse it. One life per round.", Icon = "bomb", Rule = Rule.Bomb, Size = 5, Goal = 5, Seconds = 105, Maps = new[] { 0, 5, 1 } },
        };
        static Modes() { for (int i = 0; i < All.Length; i++) All[i].Id = i; }
        public static ModeDef Get(string key) { foreach (ModeDef m in All) if (m.Key == key) return m; return null; }
        public static ModeDef Get(int id) { return id >= 0 && id < All.Length ? All[id] : null; }
    }

    public class Post { public V3 Pos; public float Radius = 3.6f, Value; public int Owner = -1; public bool Fought; }      // Value: -1 team 1 ... 1 team 0

    // What everybody may know about the match.
    public class MatchInfo
    {
        public enum Stage : byte { Ready, Play, Pause, Over }
        public readonly ModeDef Mode;
        public readonly MapDef Map;
        public Stage State = Stage.Ready;
        public float Clock, Wait = 5;
        public int Round = 1, Winner = -1, RoundWinner = -1;
        public readonly float[] Score = new float[2];
        public readonly List<Post> Posts = new List<Post>();
        // the bomb
        public int Attackers;               // the team that carries it this round
        public bool Planted;
        public V3 BombPos;
        public float Fuse, Work;            // seconds until it explodes, how far somebody is with planting or defusing
        public int Worker = -1;
        public MatchInfo(ModeDef mode, MapDef map)
        {
            Mode = mode; Map = map; Clock = mode.Seconds;
            if (mode.Rule == Rule.Control) for (int i = 0; i < map.Posts.Length && (mode.Size > 3 || i == 0); i++) Posts.Add(new Post { Pos = map.Posts[i] });
        }
    }

    // One match. Only real players: free places stay free, and somebody who comes later can take one.
    public class Match
    {
        public readonly ModeDef Mode;
        public readonly MapDef Map;
        public readonly Fight Fight;
        public readonly MatchInfo Info;
        public readonly List<PlayerInfo> Roster = new List<PlayerInfo>();
        public bool Over { get { return Info.State == MatchInfo.Stage.Over; } }
        public int Winner { get { return Info.Winner; } }
        public const float PlantTime = 3, DefuseTime = 5, FuseTime = 35;
        readonly Random rng;
        float alone;
        public float Played;

        public Match(ModeDef mode, int map, int seed)
        {
            Mode = mode; Map = Maps.Get(map); rng = new Random(seed);
            Fight = new Fight(Map) { Solo = mode.Rule == Rule.Solo, Frozen = true };
            Info = new MatchInfo(mode, Map);
            Fight.Killed = Fell;
        }

        // ---------------- who is in ----------------

        public int People(int team) { int n = 0; foreach (Soldier s in Fight.Soldiers) if (!s.Gone && s.Team == team) n++; return n; }
        public int Present { get { int n = 0; foreach (Soldier s in Fight.Soldiers) if (!s.Gone) n++; return n; } }
        // The team that needs somebody, or -1 when everything is full.
        public int FreeTeam()
        {
            if (Mode.Rule == Rule.Solo) return Present < Mode.Seats ? 0 : -1;
            int a = People(0), b = People(1);
            return a >= Mode.Size && b >= Mode.Size ? -1 : a <= b && a < Mode.Size ? 0 : b < Mode.Size ? 1 : 0;
        }
        // Late players may still come while there is something left to decide.
        public bool Open { get { return !Over && FreeTeam() >= 0 && !(Mode.Rule == Rule.Rounds) && Math.Max(Info.Score[0], Info.Score[1]) < Mode.Goal * 0.65f && (Mode.Rounds || Info.Clock > Mode.Seconds * 0.3f); } }

        public int Join(PlayerInfo p, int team)
        {
            int i = Fight.Soldiers.FindIndex(s => s.Gone);
            Soldier n = new Soldier { Team = Mode.Rule == Rule.Solo ? 0 : team };
            if (i < 0) { i = Fight.Soldiers.Count; Fight.Soldiers.Add(n); Roster.Add(p); } else { Fight.Soldiers[i] = n; Roster[i] = p; }
            n.Index = i;
            if (Mode.Rule == Rule.Solo) n.Team = i;
            n.Arm(p);
            if (Mode.Rounds && Info.State == MatchInfo.Stage.Play) { n.Hp = 0; n.Back = 1e6f; } else Spawn(n);
            return i;
        }

        public void Leave(int i)
        {
            Soldier s = Fight.Find(i);
            if (s == null || s.Gone) return;
            s.Gone = true; s.Hp = 0; s.Input = s.Second = new Command();
            Fight.Deploys.RemoveAll(d => d.Owner == i);
        }

        // ---------------- coming to life ----------------

        int Side(int team) { return Mode.Rule == Rule.Bomb ? (team == Info.Attackers ? 0 : 1) : team; }

        void Spawn(Soldier s)
        {
            V3[] places = Mode.Rule == Rule.Solo ? Map.Spawns[2] : Map.Spawns[Side(s.Team)];
            float best = -1e9f; V3 at = places[0];
            foreach (bool all in new[] { false, true })
            {
                foreach (V3 p in all ? Map.Spawns[2] : places)
                {
                    float foe = 60, friend = 60;
                    foreach (Soldier o in Fight.Soldiers) if (o != s && o.Alive) { float d = (o.Pos - p).Len; if (Fight.Foes(s, o)) foe = Math.Min(foe, d); else friend = Math.Min(friend, d); }
                    float good = Math.Min(foe, 45) + (friend < 1.3f ? -40 : 0) + (float)rng.NextDouble() * 6 + (all ? -8 : 0);
                    if (good > best) { best = good; at = p; }
                }
                // Enemies stand at the own base: look for a place anywhere.
                if (best > 14 || Mode.Rounds || Mode.Rule == Rule.Solo) break;
            }
            s.Fresh(at, Mode.Rule == Rule.Solo ? (float)Math.Atan2(-at.X, -at.Z) : at.Z < 0 ? 0 : Num.Pi);
            s.SkillWait = Men.Of(s.Man.Id).Wait * 0.5f;
            s.Back = 0;
            Fight.Events.Add(new Event { Type = What.Spawn, Who = s.Index, By = -1, Pos = at });
        }

        void Fell(Soldier v, Soldier by, int weapon)
        {
            v.Back = Mode.Rounds ? 1e6f : Mode.Respawn;
            if (by == null || by == v || Info.State != MatchInfo.Stage.Play) return;
            if (Mode.Rule == Rule.Deathmatch) Info.Score[by.Team]++;
            if (Mode.Rule == Rule.Solo) Info.Score[0] = Math.Max(Info.Score[0], by.Kills);
        }

        // Before a round everybody may look around and change the weapon.
        public static Command Still(Command c) { c.X = c.Z = 0; c.Fire = c.Jump = c.Throw = c.Melee = c.Skill = c.Heal = c.Use = false; return c; }

        // ---------------- one tick ----------------

        public void Step()
        {
            if (Over) { Fight.Events.Clear(); return; }
            Played += Fight.Tick;
            bool still = Info.State == MatchInfo.Stage.Ready;
            Fight.Frozen = Info.State != MatchInfo.Stage.Play;
            foreach (Soldier s in Fight.Soldiers)
                if (still) { s.Input = Still(s.Input); s.Second = Still(s.Second); if (s.Alive) s.Safe = Math.Max(s.Safe, 1); }
            Fight.Step();
            Info.Wait = Math.Max(0, Info.Wait - Fight.Tick);
            switch (Info.State)
            {
                case MatchInfo.Stage.Ready: if (Info.Wait <= 0) Info.State = MatchInfo.Stage.Play; break;
                case MatchInfo.Stage.Pause: if (Info.Wait <= 0) NextRound(); break;
                case MatchInfo.Stage.Play: Play(); break;
            }
            // Nobody left on the other side: a short moment for somebody to come, then it is over. In a duel nobody can come.
            bool lonely = Mode.TwoSides ? People(0) == 0 || People(1) == 0 : Present < 2;
            alone = lonely ? alone + Fight.Tick : 0;
            if (alone > (Mode.Rule == Rule.Rounds ? 1 : 10)) End(Mode.TwoSides ? People(0) > 0 ? 0 : People(1) > 0 ? 1 : -1 : Best());
        }

        void Play()
        {
            Info.Clock -= Fight.Tick;
            if (!Mode.Rounds)
                foreach (Soldier s in Fight.Soldiers) if (!s.Gone && !s.Alive && (s.Back -= Fight.Tick) <= 0) Spawn(s);
            if (Mode.Rule == Rule.Control) Hold();
            else if (Mode.Rule == Rule.Rounds) Rounds();
            else if (Mode.Rule == Rule.Bomb) Bomb();
            if (Over || Info.State != MatchInfo.Stage.Play) return;

            if (!Mode.Rounds)
            {
                if (Info.Score[0] >= Mode.Goal || Info.Score[1] >= Mode.Goal || Info.Clock <= 0) End(Best());
            }
        }

        int Best()
        {
            if (Mode.TwoSides) return Info.Score[0] > Info.Score[1] ? 0 : Info.Score[1] > Info.Score[0] ? 1 : -1;
            int best = -1; bool two = false;
            foreach (Soldier s in Fight.Soldiers) if (!s.Gone) { if (best < 0 || s.Kills > Fight.Soldiers[best].Kills) { best = s.Index; two = false; } else if (s.Kills == Fight.Soldiers[best].Kills) two = true; }
            return two ? -1 : best;
        }

        public void End(int winner)
        {
            if (Over) return;
            Info.Winner = winner; Info.State = MatchInfo.Stage.Over; Fight.Frozen = true;
        }

        int Alive(int team) { int n = 0; foreach (Soldier s in Fight.Soldiers) if (s.Alive && s.Team == team) n++; return n; }

        void RoundOver(int winner)
        {
            Info.RoundWinner = winner;
            if (winner >= 0) Info.Score[winner]++;
            if (winner >= 0 && Info.Score[winner] >= Mode.Goal || Info.Round >= Mode.Goal * 2 + 3) { End(Best()); return; }
            Info.State = MatchInfo.Stage.Pause; Info.Wait = 4;
        }

        void NextRound()
        {
            Info.Round++;
            if (Mode.Rule == Rule.Bomb && Info.Round == (int)Mode.Goal) Info.Attackers = 1 - Info.Attackers;        // both sides carry the bomb once
            Info.Clock = Mode.Seconds; Info.Planted = false; Info.Work = Info.Fuse = 0; Info.Worker = -1; Info.RoundWinner = -1;
            Fight.Flying.Clear(); Fight.Zones.Clear(); Fight.Deploys.Clear();
            foreach (PickState p in Fight.Picks) p.Back = 0;
            foreach (Soldier s in Fight.Soldiers) if (!s.Gone) Spawn(s);
            Info.State = MatchInfo.Stage.Ready; Info.Wait = 3.5f;
        }

        void Rounds()
        {
            int a = Alive(0), b = Alive(1);
            if (a > 0 && b > 0 && Info.Clock > 0) return;
            if (a > 0 && b > 0) { float x = 0, y = 0; foreach (Soldier s in Fight.Soldiers) if (s.Alive) { if (s.Team == 0) x += s.Hp + s.Armour; else y += s.Hp + s.Armour; } RoundOver(Math.Abs(x - y) < 1 ? -1 : x > y ? 0 : 1); }
            else RoundOver(a > 0 ? 0 : b > 0 ? 1 : -1);
        }

        void Bomb()
        {
            int att = Info.Attackers, def = 1 - att;
            // one pair of hands at a time
            Soldier w = Fight.Find(Info.Worker);
            Func<Soldier, bool> can = s => s.Alive && s.Input.Use && s.Ground && s.Vel.Flat.Len < 1.2f && (!Info.Planted ? s.Team == att && SiteAt(s.Pos) >= 0 : s.Team == def && (s.Pos - Info.BombPos).Len < 1.9f);
            if (w == null || !can(w)) { Info.Worker = -1; Info.Work = 0; foreach (Soldier s in Fight.Soldiers) if (can(s)) { Info.Worker = s.Index; w = s; break; } }
            if (Info.Worker >= 0)
            {
                Info.Work += Fight.Tick / (Info.Planted ? DefuseTime : PlantTime);
                if (Info.Work >= 1)
                {
                    Info.Work = 0; Info.Worker = -1;
                    if (!Info.Planted) { Info.Planted = true; Info.Fuse = FuseTime; Info.BombPos = w.Pos; w.Plants++; w.Points += 150; Fight.Events.Add(new Event { Type = What.Plant, Who = w.Index, By = -1, Pos = w.Pos }); }
                    else { w.Defuses++; w.Points += 200; Fight.Events.Add(new Event { Type = What.Defuse, Who = w.Index, By = -1, Pos = w.Pos }); RoundOver(def); return; }
                }
            }
            if (Info.Planted)
            {
                Info.Fuse -= Fight.Tick;
                if (Info.Fuse <= 0)
                {
                    Fight.Events.Add(new Event { Type = What.Blast, Who = -1, By = -1, Kind = -4, Amount = 14, Pos = Info.BombPos });
                    foreach (Soldier s in Fight.Soldiers) if (s.Alive && (s.Pos - Info.BombPos).Len < 14) Fight.Hurt(s, null, 220 * (1 - (s.Pos - Info.BombPos).Len / 14), Part.Chest, -4, s.Pos + new V3(0, 1, 0), 0, 1);
                    RoundOver(att); return;
                }
                if (Alive(def) == 0) RoundOver(att);
            }
            else if (Alive(att) == 0) RoundOver(def);
            else if (Alive(def) == 0) RoundOver(att);
            else if (Info.Clock <= 0) RoundOver(def);
        }
        public int SiteAt(V3 p) { for (int i = 0; i < Map.Sites.Length; i++) if ((Map.Sites[i] - p).Flat.Len < 3.4f && Math.Abs(Map.Sites[i].Y - p.Y) < 1.5f) return i; return -1; }

        void Hold()
        {
            for (int n = 0; n < Info.Posts.Count; n++)
            {
                Post p = Info.Posts[n];
                int a = 0, b = 0;
                foreach (Soldier s in Fight.Soldiers) if (s.Alive && (s.Pos - p.Pos).Flat.Len < p.Radius && Math.Abs(s.Pos.Y - p.Pos.Y) < 2.4f) { if (s.Team == 0) a++; else b++; }
                p.Fought = a > 0 && b > 0;
                if (!p.Fought && a + b > 0)
                {
                    float before = p.Value, want = a > 0 ? 1 : -1;
                    p.Value = Num.Toward(p.Value, want, Fight.Tick / 4.5f * (1 + 0.5f * (Math.Min(3, a + b) - 1)));
                    int owner = p.Value >= 1 ? 0 : p.Value <= -1 ? 1 : p.Owner >= 0 && Math.Sign(p.Value) != (p.Owner == 0 ? 1 : -1) ? -1 : p.Owner;
                    if (owner != p.Owner)
                    {
                        p.Owner = owner;
                        if (owner >= 0)
                        {
                            Fight.Events.Add(new Event { Type = What.Capture, Who = owner, By = n, Pos = p.Pos });
                            foreach (Soldier s in Fight.Soldiers) if (s.Alive && s.Team == owner && (s.Pos - p.Pos).Flat.Len < p.Radius) { s.Captures++; s.Points += 75; }
                        }
                    }
                }
                if (p.Owner >= 0) Info.Score[p.Owner] += Fight.Tick * (Info.Posts.Count == 1 ? 1 : 0.8f);
            }
        }
    }
}

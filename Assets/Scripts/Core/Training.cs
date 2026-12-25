using System;
using System.Collections.Generic;

namespace RuneTrap.Core
{
    // EDIT THIS FILE to change the training ground: standing and moving targets, and three drills against the clock.
    // Targets have the same body as players, so every shot shows what it would do. They never shoot back.
    public class Drill { public string Name, Text, Icon; public float Seconds; }

    public class Training
    {
        public static readonly Drill[] Drills =
        {
            new Drill { Name = "Quick Aim", Text = "Targets pop up. Hit as many as you can in 45 seconds. Heads count double.", Icon = "target", Seconds = 45 },
            new Drill { Name = "Sniper", Text = "Far targets walk by. 60 seconds, one good shot each.", Icon = "scope", Seconds = 60 },
            new Drill { Name = "Obstacle Run", Text = "Jump, crouch and crawl to the end of the course. Be fast.", Icon = "speed", Seconds = 60 },
        };

        class Target { public Soldier S; public V3 Home, Way; public float Phase, Down, Speed; public bool Pop; }

        public readonly Fight Fight;
        public Soldier Me { get { return Fight.Soldiers[0]; } }
        public int Drill = -1, Points, Hits, Shots, Heads;
        public float Left;
        public bool Finished;               // set for one tick when a drill ends
        // the last hits, to show what the weapon does
        public float LastDamage, LastWay, Total; float totalUntil;
        public Part LastPart;
        readonly List<Target> targets = new List<Target>();
        readonly Random rng = new Random(5);
        static readonly V3 Goal = new V3(17, 0, 24);

        public Training(PlayerInfo p)
        {
            Fight = new Fight(Maps.Get(Maps.Training)) { Endless = true };
            var me = new Soldier { Index = 0, Team = 0 };
            me.Arm(p); Fight.Soldiers.Add(me);
            foreach (float z in new[] { -24f, -14f, 2f, 20f }) Add(new V3(z == -24 ? -6.6f : z == -14 ? -2.2f : z == 2 ? 2.2f : 6.6f, 0, z), 0, 0);
            Add(new V3(-8.6f, 0, -10), 5, 1.6f); Add(new V3(4, 0, 12), 6, 2.4f); Add(new V3(0, 0, 36), 8, 1.8f); Add(new V3(-7, 0, 30), 0, 1);
            Reset();
        }

        void Add(V3 at, float way, float low)
        {
            var s = new Soldier { Index = Fight.Soldiers.Count, Team = 1 };
            PlayerInfo p = PlayerInfo.Plain("Target", (Fight.Soldiers.Count * 3) % Men.All.Length); p.Outfit = 106;
            s.Arm(p); Fight.Soldiers.Add(s);
            targets.Add(new Target { S = s, Home = at, Way = new V3(way, 0, 0), Speed = way > 0 ? low : 0, Phase = Fight.Soldiers.Count });
        }

        public void Reset()
        {
            Drill = -1; Points = Hits = Shots = Heads = 0; Finished = false; Fight.Flying.Clear(); Fight.Zones.Clear(); Fight.Deploys.Clear();
            Me.Fresh(new V3(0, 0, -36.5f), 0); Me.Safe = 0;
            foreach (Target t in targets) { t.Down = 0; t.Pop = false; Stand(t); }
        }
        void Stand(Target t) { t.S.Fresh(t.Home, Num.Pi); t.S.Safe = 0; }

        public void Start(int drill)
        {
            Reset();
            Drill = drill; Left = Drills[drill].Seconds;
            if (drill == 2) Me.Fresh(new V3(17, 0, -34), 0);
            else foreach (Target t in targets) { t.S.Hp = 0; t.Down = drill == 0 ? (float)rng.NextDouble() * 2 : (float)rng.NextDouble() * 1.5f; }
            Me.Safe = 0;
        }

        public void Step(Command c)
        {
            Finished = false;
            Me.Input = c;
            Fight.Step();
            foreach (Event e in Fight.Events)
            {
                if (e.Type == What.Shoot && e.Who == 0) Shots++;
                if (e.Type != What.Hit || e.By != 0) continue;
                Hits++; if (e.Kind == (int)Part.Head) Heads++;
                LastDamage = e.Amount; LastPart = (Part)e.Kind; LastWay = (e.Pos - Me.Pos).Len;
                Total = Fight.Time < totalUntil ? Total + e.Amount : e.Amount; totalUntil = Fight.Time + 1.2f;
                if (Drill == 0) Points += e.Kind == (int)Part.Head ? 20 : 10;
                if (Drill == 1) Points += e.Kind == (int)Part.Head ? 60 : 25;
            }
            foreach (Target t in targets) Move(t);
            // Nobody loses here.
            Me.Hp = Math.Max(Me.Hp, 1);
            if (Fight.Time - Me.LastHurt > 2 && Me.Hp < Fight.Health) Me.Hp = Math.Min(Fight.Health, Me.Hp + 40 * Fight.Tick);
            if (Drill < 0) return;
            Left -= Fight.Tick;
            bool there = Drill == 2 && (Me.Pos - Goal).Flat.Len < 3;
            if (there) Points = (int)(Left * 20) + 100;
            if (Left <= 0 || there) { Left = Math.Max(0, Left); Finished = true; }
        }

        void Move(Target t)
        {
            Soldier s = t.S;
            if (!s.Alive)
            {
                t.Down += Fight.Tick;
                bool up = Drill == 0 ? t.Down > 1.6f && Up() < 3 : Drill == 1 ? t.Down > 2 && t.Home.Z > -12 : Drill == 2 ? false : t.Down > 2.5f;
                if (up)
                {
                    if (Drill == 0) { V3 p = new V3((float)rng.NextDouble() * 18 - 9, 0, -24 + (float)rng.NextDouble() * 34); s.Fresh(p, Num.Pi); s.Low = rng.Next(3) == 0 ? 1 : 0; s.Safe = 0; s.Hp = 40; }
                    else { Stand(t); if (Drill == 1) s.Hp = 60; }
                    t.Down = 0;
                }
                return;
            }
            if (Drill == 0) return;
            float speed = Drill == 1 ? Math.Max(1.6f, t.Speed) : t.Speed;
            if (speed <= 0) return;
            float w = Drill == 1 ? Math.Max(5, t.Way.X) : t.Way.X, was = s.Pos.X;
            t.Phase += speed * Fight.Tick / Math.Max(1, w);
            float x = Num.Clamp(t.Home.X + (float)Math.Sin(t.Phase) * w, -10, 10);
            s.Pos = new V3(x, 0, t.Home.Z); s.Vel = new V3((x - was) / Fight.Tick, 0, 0);
        }
        int Up() { int n = 0; foreach (Target t in targets) if (t.S.Alive) n++; return n; }
    }
}

using System;
using System.Collections.Generic;

namespace RuneTrap.Core
{
    // What a player wants in one tick.
    public struct Command
    {
        public float X, Z;              // walking: right and ahead, -1 to 1
        public float Yaw, Pitch;        // where the view points
        public float Seen;              // the moment of the fight that the player saw, for exact hits
        public byte Stance;             // 0 stand, 1 kneel, 2 lie down
        public byte Slot;               // 1 to 3 takes that weapon, 0 keeps it
        public bool Fire, Aim, Jump, Sprint, Reload, Throw, Melee, Skill, Heal, Use;
    }

    public enum What : byte { Shoot, Hit, Kill, Reload, Swap, Slash, Throw, Blast, Skill, Heal, Pick, Spawn, Jump, Land, Flash, Plant, Defuse, Capture, Clink, Break }

    // Something to see or hear. Who: the one it happens to or who does it.
    public struct Event
    {
        public What Type;
        public int Who, By, Kind;
        public float Amount, A, B;      // A and B: direction of a shot, or whatever the event needs
        public V3 Pos;
    }

    public class Soldier
    {
        public int Index, Team;
        public Man Man = Men.All[Men.Starter];
        public string Name = "";
        public V3 Pos, Vel;
        public float Yaw, Pitch, Low;
        public int Stance;
        public bool Ground = true;
        public float Hp, Armour;
        public bool Alive { get { return Hp > 0; } }
        public bool Gone;                                       // left the match, the place is free

        public readonly int[] Arms = { Weapons.Starter[0], Weapons.Starter[1], Weapons.Starter[2], Weapons.Starter[3] };
        public readonly int[] Ammo = new int[2], Spare = new int[2];
        public int Held, Nades, Medkits, Shots, BurstLeft;
        public float Next, Reloading, ReloadTotal = 1, Swapping, Heat, Aiming, Cut, Throwing, Healing;
        public bool Latch;                                      // the trigger must be let go first
        public Weapon Gun { get { return Weapons.All[Arms[Held]]; } }

        public float SkillWait, SkillTime, Rush, Cloak, Marked, Safe, Blind, Strong, Quick, Hop;
        public Command Input, Second;                           // what the player wants now
        public int Runs = 1;                                    // commands in this tick: 0 when the line is late, 2 when it catches up

        public int Kills, Deaths, Assists, HeadKills, KnifeKills, NadeKills, SniperKills, PistolKills, Captures, Plants, Defuses, Streak, BestStreak, Points;
        public float Dealt, LastShot = -9, LastHurt = -9, Back;
        public readonly Dictionary<int, float> HurtBy = new Dictionary<int, float>();
        public readonly Pose[] Past = new Pose[40];
        public int PastAt;

        public float Phase;                                     // 0..1: which foot is in front
        public float Way { get { return Vel.Flat.Len < 0.1f ? 0 : (float)Math.Atan2(Vel.X, Vel.Z) - Yaw; } }
        public Pose Now(float time) { return new Pose { Time = time, Pos = Pos, Yaw = Yaw, Pitch = Pitch, Low = Low, Alive = Alive, Air = !Ground, Speed = Vel.Flat.Len, Way = Way, Phase = Phase }; }

        public void Arm(PlayerInfo p)
        {
            Name = p.Name; Man = Men.All[p.Man];
            for (int i = 0; i < 4; i++) Arms[i] = p.Arms[i];
        }

        // Full health, full magazines, standing.
        public void Fresh(V3 at, float yaw)
        {
            Pos = at; Vel = new V3(0, 0, 0); Yaw = yaw; Pitch = Low = 0; Stance = 0; Ground = true;
            Hp = Fight.Health; Armour = 0; Medkits = 1; Nades = Weapons.All[Arms[3]].Magazine; Held = 0;
            for (int i = 0; i < 2; i++) { Ammo[i] = Weapons.All[Arms[i]].Magazine; Spare[i] = Weapons.All[Arms[i]].Spare; }
            Next = Reloading = Swapping = Heat = Aiming = Cut = Throwing = Healing = SkillTime = Rush = Cloak = Marked = Blind = Strong = Quick = Hop = 0;
            BurstLeft = 0; Latch = true; Safe = 2; Streak = 0; HurtBy.Clear();
        }
    }

    public class Flying { public int Id, Kind, Owner, Team; public V3 Pos, Vel; public float Fuse; public bool Rest; }
    public enum ZoneKind : byte { Smoke, Burn, Strike }
    public class Zone { public int Id, Owner, Team, Kind2; public ZoneKind Kind; public V3 Pos, Dir; public float Radius, Time, Total; }
    public enum DeployKind : byte { Shield, Station, Mine }
    public class Deploy { public int Id, Owner, Team; public DeployKind Kind; public V3 Pos; public float Yaw, Hp, Life; }
    public class PickState { public Boost Kind; public V3 Pos; public float Back; }

    // What a bullet met first.
    public struct Struck { public float T; public V3 Pos, Normal; public int Who, Deploy; public Part Part; public Stuff Stuff; public bool Any; }

    // The rules of the fight, 30 times per second. The same code runs on the server and on the phone.
    public class Fight
    {
        public const float Tick = 1 / 30f, Health = 100, Radius = 0.33f, Gravity = 14.5f, JumpSpeed = 5.35f, Step1 = 0.42f, Side = 0.52f;       // Side: how far right of the head the view and the bullets start
        public readonly MapDef Map;
        public readonly World World;
        public readonly List<Soldier> Soldiers = new List<Soldier>();
        public readonly List<Flying> Flying = new List<Flying>();
        public readonly List<Zone> Zones = new List<Zone>();
        public readonly List<Deploy> Deploys = new List<Deploy>();
        public readonly List<Event> Events = new List<Event>();
        public readonly List<PickState> Picks = new List<PickState>();
        public float Time;
        public bool Replica;            // a phone that shows a fight decided by the server
        public bool Solo;               // everybody against everybody
        public bool Frozen;             // between rounds: walking yes, hurting no
        public bool Endless;            // training: ammunition and skills come back at once
        int nextId = 1;

        public Fight(MapDef map) { Map = map; World = map.World; foreach (Pick p in map.Picks) Picks.Add(new PickState { Kind = p.Kind, Pos = p.Pos }); }

        public Soldier Find(int i) { return i >= 0 && i < Soldiers.Count ? Soldiers[i] : null; }
        public bool Foes(Soldier a, Soldier b) { return a != b && (Solo || a.Team != b.Team); }
        bool Foes(Soldier a, int owner, int team) { return a.Index != owner && (Solo || a.Team != team); }
        void Say(What t, int who, int by = -1, int kind = 0, float amount = 0, V3 pos = default(V3), float a = 0, float b = 0) { Events.Add(new Event { Type = t, Who = who, By = by, Kind = kind, Amount = amount, Pos = pos, A = a, B = b }); }

        // ---------------- one tick ----------------

        public void Step()
        {
            Events.Clear();
            Time += Tick;
            for (int i = 0; i < Soldiers.Count; i++)
            {
                Soldier s = Soldiers[i];
                if (s.Alive && s.Runs > 0) Drive(s, s.Input);
                if (s.Alive && s.Runs > 1) Drive(s, s.Second);
            }
            Fly();
            Areas();
            Things();
            TakePicks();
            foreach (Soldier o in Soldiers) { o.PastAt = (o.PastAt + 1) % o.Past.Length; o.Past[o.PastAt] = o.Now(Time); }
        }

        // One soldier, one tick: also used by the phone to show the own soldier without waiting.
        public void Drive(Soldier s, Command c)
        {
            s.Yaw = c.Yaw; s.Pitch = Num.Clamp(c.Pitch, -1.45f, 1.45f);
            Walk(s, c);
            Hands(s, c);
        }

        // ---------------- legs ----------------

        public static float SpeedOf(Soldier s, Command c)
        {
            bool sprint = Sprinting(s, c);
            float v = s.Low <= 1 ? Num.Lerp(4.9f, 2.5f, s.Low) : Num.Lerp(2.5f, 1.05f, s.Low - 1);
            if (sprint) v = 6.7f;
            else { v *= Num.Lerp(1, 0.62f, s.Aiming); if (c.Z < -0.1f) v *= 0.86f; }
            v *= s.Gun.Walk;
            if (s.Quick > 0) v *= 1.25f;
            if (s.Rush > 0) v *= 1.22f;
            if (s.Healing > 0) v *= 0.55f;
            return v;
        }
        public static bool Sprinting(Soldier s, Command c) { return c.Sprint && c.Z > 0.55f && s.Low < 0.3f && s.Aiming < 0.4f && !c.Fire && s.Healing <= 0; }

        public void Walk(Soldier s, Command c)
        {
            const float dt = Tick;
            // up and down
            float want = Math.Min((int)c.Stance, 2);
            if (want < s.Low)
            {
                float roof = World.RoofAt(s.Pos.X, s.Pos.Z, s.Pos.Y + Body.Height(s.Low) - 0.12f) - s.Pos.Y;
                if (roof < 1.9f) while (want < s.Low && Body.Height(want) > roof - 0.02f) want = Math.Min(s.Low, want + 0.1f);
            }
            s.Stance = c.Stance;
            s.Low = Num.Toward(s.Low, want, dt * (s.Low > 1 || want > 1 ? 2.8f : 5));

            float yaw = s.Yaw, x = Num.Clamp(c.X, -1, 1), z = Num.Clamp(c.Z, -1, 1), l = (float)Math.Sqrt(x * x + z * z);
            if (l > 1) { x /= l; z /= l; }
            V3 wish = new V3(x, 0, z).Turn(yaw) * SpeedOf(s, c), v = s.Vel.Flat, d = wish - v;
            float most = (s.Ground ? 46 : 11) * dt, dl = d.Len;
            v = dl <= most ? wish : v + d * (most / dl);
            s.Hop = Math.Max(0, s.Hop - dt);
            float up = s.Vel.Y;
            if (c.Jump && s.Ground && s.Low < 0.6f && s.Hop <= 0) { up = JumpSpeed; s.Ground = false; s.Hop = 0.3f; Say(What.Jump, s.Index, -1, 0, 0, s.Pos); }

            float px = s.Pos.X + v.X * dt, pz = s.Pos.Z + v.Z * dt, py = s.Pos.Y, tall = Body.Height(s.Low), step = s.Ground ? Step1 : 0.38f, ox = px, oz = pz;
            World.PushOut(ref px, ref pz, py + step, py + tall, Radius);
            foreach (Deploy b in Deploys) if (b.Kind == DeployKind.Shield && Math.Abs(b.Pos.Y - py) < 1.5f) PushFrom(b, ref px, ref pz);
            // do not press against a wall: the speed into it is gone
            V3 real = new V3(px - s.Pos.X, 0, pz - s.Pos.Z) * (1 / dt);
            if (Math.Abs(px - ox) + Math.Abs(pz - oz) > 1e-5f && real.Len < v.Len) v = real;

            float floor = World.FloorAt(px, pz, py + step);
            if (s.Ground) { if (floor >= py - 0.45f) { py = floor; up = 0; } else s.Ground = false; }
            if (!s.Ground)
            {
                up -= Gravity * dt;
                py += up * dt;
                if (up > 0) { float roof = World.RoofAt(px, pz, s.Pos.Y + tall * 0.6f); if (py + tall > roof) { py = roof - tall; up = 0; } }
                if (up <= 0 && py <= floor)
                {
                    py = floor; s.Ground = true;
                    Say(What.Land, s.Index, -1, 0, -up, new V3(px, py, pz));
                    if (!Replica && up < -10) Hurt(s, null, (-up - 10) * 14, Part.Leg, -1, new V3(px, py + 0.2f, pz), 0, 0);
                    up = 0;
                }
            }
            float gone = new V3(px - s.Pos.X, 0, pz - s.Pos.Z).Len;
            s.Pos = new V3(px, py, pz);
            s.Vel = new V3(v.X, up, v.Z);
            s.Phase = Body.Step(s.Phase, gone, gone / dt, s.Way);
        }

        static void PushFrom(Deploy b, ref float x, ref float z)
        {
            V3 r = V3.Right(b.Yaw), f = V3.Dir(b.Yaw, 0), to = new V3(x - b.Pos.X, 0, z - b.Pos.Z);
            float a = V3.Dot(to, r), o = V3.Dot(to, f), wide = 0.55f + Radius, deep = 0.05f + Radius;
            if (Math.Abs(a) >= wide || Math.Abs(o) >= deep) return;
            float push = (o >= 0 ? deep : -deep) - o;
            x += f.X * push; z += f.Z * push;
        }

        // ---------------- hands ----------------

        // How far a bullet may miss, in degrees.
        public static float SpreadOf(Soldier s)
        {
            Weapon w = s.Gun;
            float a = Num.Lerp(w.Hip, w.Aimed, s.Aiming), low = s.Low <= 1 ? Num.Lerp(1, 0.72f, s.Low) : Num.Lerp(0.72f, 0.5f, s.Low - 1);
            a = a * low + w.Moving * Num.Clamp01(s.Vel.Flat.Len / 4.9f) * Num.Lerp(1, 0.55f, s.Aiming) + s.Heat * low;
            if (!s.Ground) a += 3.5f;
            if (s.Rush > 0) a *= 0.8f;
            return a;
        }

        public void Hands(Soldier s, Command c)
        {
            const float dt = Tick;
            Weapon w = s.Gun;
            s.Next = Math.Max(s.Next - dt, -dt); s.Swapping = Math.Max(0, s.Swapping - dt); s.Cut = Math.Max(0, s.Cut - dt); s.Throwing = Math.Max(0, s.Throwing - dt);
            s.Heat = Math.Max(0, s.Heat - dt * (w.Mode == Fire.Auto || w.Mode == Fire.Burst ? 5.5f : 4) * (1 + s.Heat * 0.25f));
            s.SkillWait = Math.Max(0, s.SkillWait - dt); s.SkillTime = Math.Max(0, s.SkillTime - dt); s.Rush = Math.Max(0, s.Rush - dt); s.Cloak = Math.Max(0, s.Cloak - dt); s.Marked = Math.Max(0, s.Marked - dt);
            s.Safe = Math.Max(0, s.Safe - dt); s.Blind = Math.Max(0, s.Blind - dt); s.Strong = Math.Max(0, s.Strong - dt); s.Quick = Math.Max(0, s.Quick - dt);
            if (!c.Fire) s.Latch = false;

            if (c.Slot >= 1 && c.Slot <= 3 && c.Slot - 1 != s.Held && s.Throwing <= 0)
            {
                s.Held = c.Slot - 1; w = s.Gun; s.Swapping = w.Draw * (s.Rush > 0 ? 0.6f : 1); s.Reloading = 0; s.BurstLeft = 0; s.Heat = 0; s.Next = 0; s.Latch = true;
                Say(What.Swap, s.Index, -1, w.Id);
            }
            bool busy = s.Swapping > 0 || s.Reloading > 0 || s.Throwing > 0 || s.Healing > 0 || s.Cut > 0;
            s.Aiming = Num.Toward(s.Aiming, c.Aim && !busy && s.Held < 2 && !Sprinting(s, c) ? 1 : 0, dt * (w.Scope ? 3.6f : 5.5f));

            if (s.Reloading > 0)
            {
                s.Reloading -= dt;
                if (s.Reloading <= 0) { int n = Math.Min(w.Magazine - s.Ammo[s.Held], s.Spare[s.Held]); s.Ammo[s.Held] += n; if (!Endless) s.Spare[s.Held] -= n; s.Reloading = 0; }
            }
            if (s.Healing > 0)
            {
                s.Healing -= dt;
                if (s.Healing <= 0) { s.Healing = 0; if (!Endless) s.Medkits--; if (!Replica) { s.Hp = Math.Min(Health, s.Hp + 65); Say(What.Heal, s.Index, s.Index, 0, 65, s.Pos); } }
            }
            if (c.Heal && !busy && s.Medkits > 0 && (s.Hp < Health || Endless)) { s.Healing = 2.4f; return; }
            if (c.Skill && s.SkillWait <= 0) UseSkill(s, c);
            if (c.Throw && s.Nades > 0 && s.Throwing <= 0 && s.Healing <= 0)
            {
                s.Throwing = 0.55f; s.Reloading = 0; s.BurstLeft = 0; if (!Endless) s.Nades--; s.Safe = 0; s.Cloak = 0;
                Say(What.Throw, s.Index, -1, s.Arms[3], 0, s.Pos);
                if (!Replica) Launch(s, c);
                return;
            }
            if (c.Melee && s.Cut <= 0 && s.Throwing <= 0 && s.Healing <= 0) { Slash(s, Weapons.All[s.Arms[2]], c, 0.55f); return; }
            if (s.Swapping > 0 || s.Throwing > 0 || s.Healing > 0 || s.Cut > 0) return;

            if (s.Held == 2) { if (c.Fire && s.Next <= 0) Slash(s, w, c, 1 / w.Rate); return; }
            if (c.Reload && s.Reloading <= 0) Reload(s);
            if (s.Reloading > 0) { if (c.Fire && s.Ammo[s.Held] > 0 && w.Kind == Kind.Shotgun && !s.Latch) s.Reloading = 0; else return; }
            bool pull = w.Mode == Fire.Auto ? c.Fire : w.Mode == Fire.Burst ? s.BurstLeft > 0 || c.Fire && !s.Latch : c.Fire && !s.Latch;
            if (!pull || s.Next > 0) return;
            if (s.Ammo[s.Held] <= 0) { s.BurstLeft = 0; s.Latch = true; Reload(s); return; }
            if (w.Mode == Fire.Burst && s.BurstLeft <= 0) s.BurstLeft = w.Burst;
            Shoot(s, w, c);
            s.Next += 1 / w.Rate;
            s.Latch = true;
            if (w.Mode == Fire.Burst && --s.BurstLeft <= 0) { s.Next += 0.28f; s.BurstLeft = 0; }
            if (s.Ammo[s.Held] <= 0) s.BurstLeft = 0;
        }

        public void Reload(Soldier s)
        {
            Weapon w = s.Gun;
            if (s.Held > 1 || s.Ammo[s.Held] >= w.Magazine || s.Spare[s.Held] <= 0 || s.Reloading > 0) return;
            s.Reloading = s.ReloadTotal = w.Reload * (s.Rush > 0 ? 0.6f : 1);
            Say(What.Reload, s.Index, -1, w.Id, s.Reloading, s.Pos);
        }

        // ---------------- shooting ----------------

        // The point at the right shoulder where the view and every bullet begin. A wall on the right pushes it in, so nobody shoots through corners.
        public V3 Shoulder(Soldier s, float yaw) { return Shoulder(s.Pos, s.Low, yaw); }
        public V3 Shoulder(V3 pos, float low, float yaw)
        {
            V3 eye = pos + new V3(0, Body.Eye(low) + 0.06f, 0), r = V3.Right(yaw);
            float side = low > 1 ? Num.Lerp(Side, 0.34f, low - 1) : Side;
            RayHit h = World.Ray(eye, r, side + 0.15f);
            return eye + r * (h.Any ? Math.Max(0, h.T - 0.15f) : side);
        }

        // The directions of all bullets of one shot. Phone and server get the same ones.
        public static V3 Bullet(int who, int shot, int pellet, float yaw, float pitch, float spread)
        {
            uint h = Num.Mix((uint)(who * 7919 + shot), (uint)(pellet * 31 + 7));
            float r = (float)Math.Sqrt(Num.Unit(h)) * spread * Num.Pi / 180, a = Num.Unit(Num.Mix(h, 77)) * 2 * Num.Pi;
            V3 d = V3.Dir(yaw, pitch), side = V3.Right(yaw), up = V3.Cross(d, side);
            return (d + side * ((float)Math.Cos(a) * r) + up * ((float)Math.Sin(a) * r)).Norm;
        }

        void Shoot(Soldier s, Weapon w, Command c)
        {
            float spread = SpreadOf(s);
            V3 from = Shoulder(s, s.Yaw);
            s.Shots++; if (!Endless || s.Ammo[s.Held] > 1) s.Ammo[s.Held]--; s.Heat = Math.Min(5, s.Heat + w.Bloom); s.LastShot = Time; s.Safe = 0; s.Cloak = 0;
            Say(What.Shoot, s.Index, s.Shots, w.Id, spread, from, s.Yaw, s.Pitch);
            if (Replica) return;
            var hurt = new Dictionary<int, Struck>(); var sum = new Dictionary<int, float>();
            for (int p = 0; p < w.Pellets; p++)
            {
                V3 d = Bullet(s.Index, s.Shots, p, s.Yaw, s.Pitch, spread);
                Struck k = Trace(s, from, d, 220, c.Seen);
                if (k.Deploy >= 0) { Break(k.Deploy, w.Damage * w.Share(k.T), s); continue; }
                if (k.Who < 0) continue;
                float n = w.Damage * w.Share(k.T) * (k.Part == Part.Head ? w.Head : k.Part == Part.Stomach ? 1.05f : k.Part == Part.Leg ? w.Limb : 1), old;
                sum.TryGetValue(k.Who, out old); sum[k.Who] = old + n;
                if (!hurt.ContainsKey(k.Who) || k.Part == Part.Head) hurt[k.Who] = k;
            }
            foreach (KeyValuePair<int, Struck> h in hurt) Hurt(Soldiers[h.Key], s, sum[h.Key], h.Value.Part, w.Id, h.Value.Pos, s.Yaw, s.Pitch);
        }

        // Follows a bullet through the world as the shooter saw it at that moment.
        public Struck Trace(Soldier by, V3 from, V3 dir, float most, float seen)
        {
            RayHit wall = World.Ray(from, dir, most);
            var k = new Struck { T = wall.T, Who = -1, Deploy = -1, Any = wall.Any, Normal = wall.Normal, Stuff = wall.Stuff };
            foreach (Deploy b in Deploys)
            {
                if (b.Kind != DeployKind.Shield) continue;
                V3 n; float t = Plate(b, from, dir, out n);
                if (t >= 0 && t < k.T) { k.T = t; k.Deploy = b.Id; k.Any = true; k.Normal = n; k.Stuff = Stuff.Metal; }
            }
            foreach (Soldier v in Soldiers)
            {
                if (!v.Alive || by != null && !Foes(by, v)) continue;
                Part part; float t = Body.Hit(Replica ? v.Now(Time) : PoseAt(v, seen), from, dir, k.T, out part);
                if (t >= 0 && t < k.T) { k.T = t; k.Who = v.Index; k.Part = part; k.Deploy = -1; k.Any = true; k.Stuff = Stuff.Body; k.Normal = dir * -1; }
            }
            k.Pos = from + dir * k.T;
            return k;
        }

        static float Plate(Deploy b, V3 o, V3 d, out V3 normal)
        {
            V3 r = V3.Right(b.Yaw), f = V3.Dir(b.Yaw, 0), m = o - b.Pos;
            float od = V3.Dot(m, f), dd = V3.Dot(d, f);
            normal = f * (od >= 0 ? 1 : -1);
            if (Math.Abs(dd) < 1e-5f) return -1;
            float t = -od / dd;
            if (t < 0) return -1;
            V3 p = m + d * t;
            return Math.Abs(V3.Dot(p, r)) < 0.55f && p.Y > 0 && p.Y < 1.34f ? t : -1;
        }

        // Where somebody stood at an earlier moment, at most half a second ago.
        public Pose PoseAt(Soldier s, float time)
        {
            if (time <= 0 || time >= Time - 0.001f) return s.Now(Time);
            time = Math.Max(time, Time - 0.5f);
            int n = s.Past.Length;
            for (int i = 0; i < n - 1; i++)
            {
                Pose b = s.Past[(s.PastAt - i + n) % n], a = s.Past[(s.PastAt - i - 1 + n) % n];
                if (a.Time > time || a.Time == 0) { if (a.Time == 0) return b.Time == 0 ? s.Now(Time) : b; continue; }
                if (!a.Alive || !b.Alive || (a.Pos - b.Pos).Len2 > 4) return b;
                float t = b.Time - a.Time < 1e-5f ? 1 : Num.Clamp01((time - a.Time) / (b.Time - a.Time));
                return new Pose { Time = time, Alive = true, Pos = V3.Lerp(a.Pos, b.Pos, t), Yaw = Num.LerpAngle(a.Yaw, b.Yaw, t), Pitch = Num.Lerp(a.Pitch, b.Pitch, t), Low = Num.Lerp(a.Low, b.Low, t), Air = b.Air, Speed = Num.Lerp(a.Speed, b.Speed, t), Way = Num.LerpAngle(a.Way, b.Way, t), Phase = Num.LerpTurn(a.Phase, b.Phase, t) };
            }
            return s.Now(Time);
        }

        void Slash(Soldier s, Weapon w, Command c, float wait)
        {
            s.Cut = Math.Min(wait, 0.5f); s.Next = wait; s.Safe = 0; s.Cloak = 0; s.Reloading = 0; s.BurstLeft = 0; s.LastShot = Time - 1;
            Say(What.Slash, s.Index, -1, w.Id, 0, s.Pos, s.Yaw, s.Pitch);
            if (Replica) return;
            V3 eye = s.Pos + new V3(0, Body.Eye(s.Low) - 0.12f, 0);
            Struck best = new Struck { Who = -1, Deploy = -1, T = 99 };
            foreach (float turn in new[] { 0, 0.16f, -0.16f, 0.34f, -0.34f, 0.5f, -0.5f })
            {
                Struck k = Trace(s, eye, V3.Dir(s.Yaw + turn, s.Pitch * 0.8f - Math.Abs(turn) * 0.2f), w.Full + 0.35f, c.Seen);
                if (k.Who >= 0 && k.T + Math.Abs(turn) < best.T) { best = k; best.T = k.T + Math.Abs(turn); }
                else if (best.Who < 0 && k.Deploy >= 0) best = k;
            }
            if (best.Who < 0) { if (best.Deploy >= 0) Break(best.Deploy, w.Damage, s); return; }
            Soldier v = Soldiers[best.Who];
            bool behind = V3.Dot(V3.Dir(v.Yaw, 0), V3.Dir(s.Yaw, 0)) > 0.45f;
            Hurt(v, s, behind ? 250 : w.Damage * (best.Part == Part.Head ? w.Head : 1), best.Part, w.Id, best.Pos, s.Yaw, s.Pitch);
        }

        // ---------------- hurting and healing ----------------

        public Action<Soldier, Soldier, int> Killed;           // victim, by, weapon

        public void Hurt(Soldier v, Soldier by, float amount, Part part, int weapon, V3 pos, float yaw, float pitch)
        {
            if (!v.Alive || v.Safe > 0 || Frozen || Replica || amount <= 0) return;
            if (by != null && by != v && by.Strong > 0) amount *= 1.3f;
            float soak = Math.Min(v.Armour, amount * (part == Part.Head ? 0.25f : 0.5f));
            v.Armour -= soak;
            float real = Math.Min(v.Hp, amount - soak);
            v.Hp -= real; v.LastHurt = Time;
            if (v.Hp < 0.5f) v.Hp = 0;
            if (by != null && by != v) { by.Dealt += real + soak; float old; v.HurtBy.TryGetValue(by.Index, out old); v.HurtBy[by.Index] = old + real + soak; }
            Say(What.Hit, v.Index, by != null ? by.Index : -1, (int)part, real + soak, pos, yaw, pitch);
            if (!v.Alive) Die(v, by, weapon, part, pos, yaw, pitch);
        }

        void Die(Soldier v, Soldier by, int weapon, Part part, V3 pos, float yaw, float pitch)
        {
            v.Deaths++; v.Streak = 0; v.Vel = new V3(0, 0, 0);
            if (by != null && by != v)
            {
                by.Kills++; by.Points += 100; by.Streak++; by.BestStreak = Math.Max(by.BestStreak, by.Streak);
                Weapon w = Weapons.Get(weapon);
                if (part == Part.Head && w != null && w.Kind != Kind.Throw) { by.HeadKills++; by.Points += 25; }
                if (w == null || w.Kind == Kind.Throw) by.NadeKills++;
                else if (w.Kind == Kind.Knife) by.KnifeKills++;
                else if (w.Kind == Kind.Sniper) by.SniperKills++;
                else if (w.Kind == Kind.Pistol) by.PistolKills++;
            }
            foreach (KeyValuePair<int, float> h in v.HurtBy) if ((by == null || h.Key != by.Index) && h.Value >= 25 && h.Key < Soldiers.Count) { Soldiers[h.Key].Assists++; Soldiers[h.Key].Points += 40; }
            v.HurtBy.Clear();
            Say(What.Kill, v.Index, by != null ? by.Index : -1, weapon, part == Part.Head ? 1 : 0, pos, yaw, pitch);
            if (Killed != null) Killed(v, by, weapon);
        }

        // Damage falls with the way. Whoever stands behind a wall is safe.
        void Explode(V3 at, float radius, float damage, int owner, int team, int weapon)
        {
            Say(What.Blast, owner, -1, weapon, radius, at);
            Soldier by = Find(owner);
            foreach (Soldier v in Soldiers)
            {
                if (!v.Alive || v.Index != owner && !Foes(v, owner, team)) continue;
                V3 chest = v.Pos + new V3(0, Body.Height(v.Low) * 0.6f, 0), from = at + new V3(0, 0.25f, 0);
                float d = Math.Max(0, (chest - at).Len - 0.4f);
                if (d >= radius || !World.Clear(from, chest) && !World.Clear(from, v.Pos + new V3(0, Body.Eye(v.Low), 0))) continue;
                V3 way = chest - at;
                Hurt(v, by, damage * (float)Math.Pow(1 - d / radius, 0.7f) * (v.Index == owner ? 0.5f : 1), Part.Chest, weapon, chest, (float)Math.Atan2(way.X, way.Z), 0.5f);
            }
            for (int i = Deploys.Count - 1; i >= 0; i--) if ((Deploys[i].Pos - at).Len < radius && Foes(Deploys[i], owner, team)) Break(Deploys[i].Id, damage, by);
        }
        bool Foes(Deploy d, int owner, int team) { return d.Owner != owner && (Solo || d.Team != team); }

        void Break(int id, float amount, Soldier by)
        {
            Deploy d = Deploys.Find(x => x.Id == id);
            if (d == null || Replica) return;
            d.Hp -= amount;
            if (d.Hp > 0) return;
            Say(What.Break, d.Owner, by != null ? by.Index : -1, (int)d.Kind, 0, d.Pos);
            Deploys.Remove(d);
        }

        // ---------------- thrown things ----------------

        public static V3 ThrowSpeed(float yaw, float pitch) { return V3.Dir(yaw, Math.Min(1.4f, pitch + 0.14f)) * 15.5f + new V3(0, 1.6f, 0); }

        void Launch(Soldier s, Command c)
        {
            V3 from = Shoulder(s, s.Yaw);
            Weapon w = Weapons.All[s.Arms[3]];
            Flying.Add(new Flying { Id = nextId++, Kind = w.Id, Owner = s.Index, Team = s.Team, Pos = from, Vel = ThrowSpeed(s.Yaw, s.Pitch) + s.Vel * 0.4f, Fuse = w.Key == "frag" ? 2.5f : w.Key == "flash" ? 1.7f : w.Key == "smoke" ? 1.9f : 6 });
        }

        // Also used by the phone to draw the way of a throw.
        public bool Bounce(Flying f, float dt)
        {
            f.Vel.Y -= Gravity * dt;
            V3 way = f.Vel * dt; float l = way.Len;
            if (l < 1e-5f) return false;
            RayHit h = World.Ray(f.Pos, way * (1 / l), l + 0.06f);
            if (!h.Any) { f.Pos += way; return false; }
            f.Pos = f.Pos + way * (1 / l) * Math.Max(0, h.T - 0.06f);
            float n = V3.Dot(f.Vel, h.Normal);
            f.Vel = (f.Vel - h.Normal * n) * 0.72f - h.Normal * (n * 0.42f);
            if (h.Normal.Y > 0.7f && f.Vel.Len < 1.1f) { f.Rest = true; f.Vel = new V3(0, 0, 0); }
            return true;
        }

        void Fly()
        {
            for (int i = Flying.Count - 1; i >= 0; i--)
            {
                Flying f = Flying[i];
                Weapon w = Weapons.All[f.Kind];
                bool hit = !f.Rest && Bounce(f, Tick);
                if (Replica) continue;
                f.Fuse -= Tick;
                if (hit && w.Key != "molotov" && !f.Rest) Say(What.Clink, f.Owner, -1, f.Kind, 0, f.Pos);
                if (f.Fuse > 0 && !(hit && w.Key == "molotov")) continue;
                Flying.RemoveAt(i);
                if (w.Key == "frag") Explode(f.Pos, w.Full, w.Damage, f.Owner, f.Team, f.Kind);
                else if (w.Key == "flash") Dazzle(f);
                else if (w.Key == "smoke") { Say(What.Blast, f.Owner, -1, f.Kind, w.Full, f.Pos); Zones.Add(new Zone { Id = nextId++, Kind = ZoneKind.Smoke, Owner = f.Owner, Team = f.Team, Pos = Ground(f.Pos), Radius = w.Full, Time = 13, Total = 13 }); }
                else { Say(What.Blast, f.Owner, -1, f.Kind, w.Full, f.Pos); Zones.Add(new Zone { Id = nextId++, Kind = ZoneKind.Burn, Kind2 = f.Kind, Owner = f.Owner, Team = f.Team, Pos = Ground(f.Pos), Radius = w.Full, Time = 6.5f, Total = 6.5f }); }
            }
        }
        V3 Ground(V3 p) { return new V3(p.X, World.FloorAt(p.X, p.Z, p.Y + 0.3f), p.Z); }

        void Dazzle(Flying f)
        {
            Weapon w = Weapons.All[f.Kind];
            Say(What.Blast, f.Owner, -1, f.Kind, w.Full, f.Pos);
            foreach (Soldier v in Soldiers)
            {
                if (!v.Alive || v.Index != f.Owner && !Foes(v, f.Owner, f.Team)) continue;
                V3 eye = v.Pos + new V3(0, Body.Eye(v.Low), 0), to = f.Pos - eye;
                float d = to.Len, look = V3.Dot(to.Norm, V3.Dir(v.Yaw, v.Pitch));
                if (d > w.Full || !World.Clear(eye, f.Pos + new V3(0, 0.1f, 0))) continue;
                float time = (look > 0.3f ? 3.4f : look > -0.2f ? 1.6f : 0.6f) * (1.15f - d / w.Full * 0.6f);
                v.Blind = Math.Max(v.Blind, time);
                Say(What.Flash, v.Index, f.Owner, 0, time, eye);
            }
        }

        // ---------------- fire, smoke, strikes, stations, mines ----------------

        void Areas()
        {
            for (int i = Zones.Count - 1; i >= 0; i--)
            {
                Zone z = Zones[i];
                float before = z.Time;
                z.Time -= Tick;
                if (!Replica && z.Kind == ZoneKind.Burn)
                    foreach (Soldier v in Soldiers)
                        if (v.Alive && (v.Index == z.Owner || Foes(v, z.Owner, z.Team)) && (v.Pos - z.Pos).Flat.Len < z.Radius && Math.Abs(v.Pos.Y - z.Pos.Y) < 1 && (int)(before * 3) != (int)(z.Time * 3))
                            Hurt(v, Find(z.Owner), Weapons.All[z.Kind2].Damage / 3 * (v.Index == z.Owner ? 0.5f : 1), Part.Leg, z.Kind2, v.Pos + new V3(0, 0.4f, 0), 0, 1);
                if (!Replica && z.Kind == ZoneKind.Strike)
                    for (int b = 0; b < 6; b++)
                    {
                        float at = 1.5f - b * 0.22f;
                        if (before > at && z.Time <= at) { V3 p = z.Pos + z.Dir * ((b - 2.5f) * 2.6f); p.Y = World.FloorAt(p.X, p.Z, 50); Explode(p, 4.2f, 95, z.Owner, z.Team, -2); }
                    }
                if (z.Time <= 0) Zones.RemoveAt(i);
            }
        }

        void Things()
        {
            for (int i = Deploys.Count - 1; i >= 0; i--)
            {
                Deploy d = Deploys[i];
                d.Life -= Tick;
                if (Replica) continue;
                if (d.Kind == DeployKind.Station)
                {
                    foreach (Soldier v in Soldiers)
                        if (v.Alive && v.Hp < Health && (v.Index == d.Owner || !Solo && v.Team == d.Team) && (v.Pos - d.Pos).Len < 5.5f) v.Hp = Math.Min(Health, v.Hp + 11 * Tick);
                }
                else if (d.Kind == DeployKind.Mine)
                {
                    bool boom = false;
                    if (d.Life < Men.Skills[(int)Skill.Mine].Time - 1) foreach (Soldier v in Soldiers) if (v.Alive && v.Safe <= 0 && Foes(v, d.Owner, d.Team) && (v.Pos - d.Pos).Len < 1.7f) boom = true;
                    if (boom) { Deploys.RemoveAt(i); Explode(d.Pos + new V3(0, 0.1f, 0), 4, 105, d.Owner, d.Team, -3); i = Math.Min(i, Deploys.Count); continue; }
                }
                if (d.Life <= 0) Deploys.Remove(d);
            }
        }

        void UseSkill(Soldier s, Command c)
        {
            SkillDef k = Men.Of(s.Man.Id);
            V3 ahead = V3.Dir(s.Yaw, 0);
            if (k.Id == Skill.Shield)
            {
                V3 p = s.Pos + ahead * 1.05f;
                p.Y = World.FloorAt(p.X, p.Z, s.Pos.Y + 0.5f);
                if (Math.Abs(p.Y - s.Pos.Y) > 0.6f || !World.Clear(s.Pos + new V3(0, 0.8f, 0), s.Pos + new V3(0, 0.8f, 0) + ahead * 1.05f)) return;       // no room
                if (!Replica) Deploys.Add(new Deploy { Id = nextId++, Kind = DeployKind.Shield, Owner = s.Index, Team = s.Team, Pos = p, Yaw = s.Yaw, Hp = 400, Life = k.Time });
            }
            else if (k.Id == Skill.Heal) { if (!Replica) Deploys.Add(new Deploy { Id = nextId++, Kind = DeployKind.Station, Owner = s.Index, Team = s.Team, Pos = s.Pos, Yaw = s.Yaw, Hp = 120, Life = k.Time }); }
            else if (k.Id == Skill.Mine)
            {
                if (!Replica)
                {
                    List<Deploy> mine = Deploys.FindAll(d => d.Kind == DeployKind.Mine && d.Owner == s.Index);
                    if (mine.Count >= 2) Deploys.Remove(mine[0]);
                    Deploys.Add(new Deploy { Id = nextId++, Kind = DeployKind.Mine, Owner = s.Index, Team = s.Team, Pos = s.Pos, Yaw = s.Yaw, Hp = 20, Life = k.Time });
                }
            }
            else if (k.Id == Skill.Scan) { if (!Replica) foreach (Soldier v in Soldiers) if (v.Alive && Foes(s, v) && (v.Pos - s.Pos).Len < 35) v.Marked = Math.Max(v.Marked, k.Time); }
            else if (k.Id == Skill.Strike)
            {
                V3 from = Shoulder(s, s.Yaw), d = V3.Dir(s.Yaw, s.Pitch);
                RayHit h = World.Ray(from, d, 60);
                V3 at = from + d * h.T; at.Y = 0;
                if (!Replica) Zones.Add(new Zone { Id = nextId++, Kind = ZoneKind.Strike, Owner = s.Index, Team = s.Team, Pos = at, Dir = ahead, Radius = 4.2f, Time = 3.7f, Total = 3.7f });
            }
            else if (k.Id == Skill.Rush) s.Rush = k.Time;
            else if (k.Id == Skill.Cloak) s.Cloak = k.Time;
            else if (k.Id == Skill.Plates) { if (!Replica) s.Armour = Math.Min(125, s.Armour + 75); }
            else if (k.Id == Skill.Supply && !Replica)
                foreach (Soldier v in Soldiers)
                    if (v.Alive && (v == s || !Solo && v.Team == s.Team) && (v.Pos - s.Pos).Len < 8) { Refill(v); v.Nades = Math.Max(v.Nades, Math.Min(v.Nades + 1, Weapons.All[v.Arms[3]].Magazine)); Say(What.Pick, v.Index, s.Index, (int)Boost.Ammo, 0, v.Pos); }
            s.SkillWait = Endless ? 3 : k.Wait; s.SkillTime = k.Time;
            Say(What.Skill, s.Index, -1, (int)k.Id, 0, s.Pos, s.Yaw, s.Pitch);
        }
        static void Refill(Soldier v) { for (int i = 0; i < 2; i++) v.Spare[i] = Weapons.All[v.Arms[i]].Spare; }

        // ---------------- boosts lying on the map ----------------

        void TakePicks()
        {
            foreach (PickState p in Picks)
            {
                if (p.Back > 0) { p.Back -= Tick; continue; }
                if (Replica) continue;
                foreach (Soldier s in Soldiers)
                {
                    if (!s.Alive || (s.Pos - p.Pos).Flat.Len > 1.05f || Math.Abs(s.Pos.Y - p.Pos.Y) > 1) continue;
                    if (p.Kind == Boost.Health && s.Hp >= Health || p.Kind == Boost.Armour && s.Armour >= 50) continue;
                    if (p.Kind == Boost.Health) s.Hp = Math.Min(Health, s.Hp + 60);
                    else if (p.Kind == Boost.Armour) s.Armour = Math.Max(s.Armour, 50);
                    else if (p.Kind == Boost.Ammo) { Refill(s); s.Nades = Weapons.All[s.Arms[3]].Magazine; s.Medkits = Math.Max(1, s.Medkits); }
                    else if (p.Kind == Boost.Damage) s.Strong = 10;
                    else s.Quick = 10;
                    p.Back = Endless ? 4 : p.Kind == Boost.Damage ? 45 : 20;
                    Say(What.Pick, s.Index, -1, (int)p.Kind, 0, p.Pos);
                    break;
                }
            }
        }
    }
}

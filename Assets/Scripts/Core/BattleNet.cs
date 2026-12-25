using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace RuneTrap.Core
{
    // Turns a fight into small messages and back. Everybody sees themselves as Fighters[0] of team 0, at the bottom of the screen.
    // Bullets are sent once, when they start: the phone lets them fly by the same rules.
    public class Codec
    {
        static Codec() { if (Units.All.Length > 255) throw new InvalidOperationException("Too many units for one byte"); }      // also gives every unit its number

        // ---------------- writing (server or Wi-Fi host) ----------------

        readonly Duel duel;
        readonly List<DuelEvent> events = new List<DuelEvent>();
        readonly List<Shot> fresh = new List<Shot>();
        int lastShot, beat;
        bool stats = true;

        public Codec(Duel d) { duel = d; }

        // Call after every tick: collects what happened until the next message.
        public void AfterTick()
        {
            foreach (DuelEvent e in duel.Events)
            {
                if (e.Type == EventType.Status || events.Count >= 120) continue;
                events.Add(e);
                if (e.Type == EventType.Death || e.Type == EventType.Trap || e.Type == EventType.Respawn) stats = true;
            }
            int most = lastShot;
            foreach (Shot s in duel.Shots) if (s.Id > lastShot) { fresh.Add(s); most = Math.Max(most, s.Id); }
            lastShot = most;
        }

        // Call when all viewers have their message.
        public void Sent() { events.Clear(); fresh.Clear(); stats = ++beat % 15 == 0; }

        static bool Unseen(Fighter f, int team) { return f.Hidden && f.Team != team; }

        // One message for a whole team. The own hero is added with Self().
        public byte[] Write(int team, Encounter mission, Battle battle)
        {
            Duel d = duel;
            var s = new MemoryStream(1024);
            var w = new BinaryWriter(s);
            w.Write(d.Time); w.Write((ushort)Math.Min(65535, d.Radius * 100));
            w.Write((byte)((d.Over ? 1 : 0) | (mission != null ? 2 : 0) | (battle != null ? 4 : 0) | (stats ? 8 : 0)));
            w.Write((sbyte)d.Winner);

            int count = Math.Min(60, d.Fighters.Count);
            w.Write((byte)count);
            for (int n = 0; n < count; n++) Put(w, d.Fighters[n], Unseen(d.Fighters[n], team));

            int shots = Math.Min(120, fresh.Count);
            w.Write((byte)shots);
            for (int i = 0; i < shots; i++)
            {
                Shot x = fresh[i];
                w.Write((ushort)x.Id); w.Write((ushort)x.Owner);
                w.Write((byte)(x.Gun != null ? x.Gun.Id : 128 + (int)x.Effect));
                Put(w, x.Pos); w.Write(Angle16(x.Vel)); w.Write((byte)Math.Min(255, x.Vel.Len * 4)); w.Write((byte)Math.Max(0, Math.Min(255, x.Life * 50)));
            }

            int zones = Math.Min(90, d.Zones.Count);
            w.Write((byte)zones);
            for (int i = 0; i < zones; i++)
            {
                Zone z = d.Zones[i];
                w.Write((ushort)z.Id); w.Write((ushort)z.Owner); w.Write((byte)(z.Team | (int)z.Kind << 4)); w.Write((byte)z.Effect); Put(w, z.Pos); Put(w, z.Dir);
                w.Write((ushort)(z.Radius * 100)); w.Write((ushort)(z.Length * 100)); w.Write((ushort)Math.Max(0, Math.Min(65535, z.Time * 100))); w.Write((ushort)Math.Min(65535, z.Total * 100)); w.Write((byte)Math.Min(255, z.Arm * 50));
            }

            int from = s.Position > 0 ? (int)s.Position : 0, told = 0;
            w.Write((byte)0);
            foreach (DuelEvent e in events)
            {
                Fighter f = e.Type == EventType.Capture ? null : d.Find(e.Fighter);
                if (told >= 110 || f != null && Unseen(f, team) && (e.Type == EventType.Swap || e.Type == EventType.Reload)) continue;
                w.Write((byte)e.Type); w.Write((ushort)e.Fighter); w.Write((ushort)(e.By < 0 ? 65535 : e.By)); w.Write((byte)e.Effect); w.Write((short)Math.Max(-32000, Math.Min(32000, e.Amount * 10))); Put(w, e.Pos);
                told++;
            }
            long end = s.Position;
            s.Position = from; w.Write((byte)told); s.Position = end;

            if (mission != null)
            {
                w.Write(mission.StatusLine()); w.Write(mission.Clock);
                w.Write((byte)mission.Markers.Count);
                for (int i = 0; i < mission.Markers.Count; i++) { Marker k = mission.Markers[i]; Put(w, k.Pos); w.Write(k.Radius); w.Write((byte)(k.Progress * 200)); w.Write(k.Look); w.Write(mission.Open(i)); }
            }
            if (battle != null) Put(w, battle);
            return s.ToArray();
        }

        static void Put(BinaryWriter w, Fighter f, bool unseen)
        {
            bool casting = f.CastSlot >= 0;
            w.Write((ushort)f.Index); w.Write((byte)f.Class.Uid); w.Write((byte)f.Team);
            w.Write((byte)((f.Moving ? 1 : 0) | (f.DashTime > 0 ? 2 : 0) | (f.Hidden ? 4 : 0) | (f.Trigger > 0 ? 8 : 0) | (f.Reloading > 0 ? 16 : 0) | (casting ? 32 : 0) | (f.Master >= 0 ? 64 : 0) | (f.MarkTime > 0 ? 128 : 0)));
            w.Write((byte)((f.Phase & 3) | (f.TrapCd > 0 ? 4 : 0) | (f.Held << 3) | Math.Min(15, f.Progress.Level / 8) << 4));
            Put(w, unseen ? new V2(0, 0) : f.Pos);
            w.Write((byte)(Angle16(f.Facing) >> 8));
            w.Write((ushort)Math.Min(65535, Math.Ceiling(f.Hp))); w.Write((ushort)Math.Min(65535, Math.Ceiling(f.MaxHp)));
            if (casting) { w.Write((byte)f.CastSlot); w.Write((byte)Math.Min(255, f.CastTime * 50)); w.Write((byte)Math.Min(255, f.CastTotal * 50)); Put(w, f.CastAim); }
            if (f.Master >= 0) w.Write((ushort)f.Master);
            if (f.MarkTime > 0) { w.Write((byte)(Angle16(f.MarkSide) >> 8)); w.Write((byte)Math.Min(255, f.MarkTime * 100)); }
            ushort mask = 0;
            for (int i = 0; i < Fighter.Statuses; i++) if (f.Time[i] > 0) mask |= (ushort)(1 << i);
            w.Write(mask);
            for (int i = 0; i < Fighter.Statuses; i++) if (f.Time[i] > 0) w.Write((byte)Math.Min(255, Math.Ceiling(f.Time[i] * 20)));
            if (f.Time[(int)Status.Slow] > 0) w.Write((byte)(f.Mag[(int)Status.Slow] * 200));
        }

        void Put(BinaryWriter w, Battle b)
        {
            BattleInfo n = b.Info;
            w.Write((byte)n.State); w.Write((ushort)(Math.Max(0, n.Wait) * 100)); w.Write((ushort)(Math.Max(0, n.Clock) * 10)); w.Write((byte)n.Round); w.Write((byte)n.Lives); w.Write((byte)n.Left);
            w.Write((byte)n.Score.Length);
            foreach (float v in n.Score) w.Write((ushort)Math.Min(65535, v * 10));
            w.Write((byte)n.Posts.Count);
            foreach (Post p in n.Posts) { w.Write((sbyte)Math.Round(p.Value * 100)); w.Write((sbyte)p.Owner); w.Write(p.Fought); }
            int ready = 0;
            for (int i = 0; i < n.Packs.Count && i < 16; i++) if (n.Packs[i].Back <= 0) ready |= 1 << i;
            w.Write((ushort)ready);
            if (!stats) return;
            w.Write((byte)b.Roster.Count);
            for (int i = 0; i < b.Roster.Count; i++)
            {
                Fighter f = duel.Find(i);
                w.Write((byte)Math.Min(255, f.Kills)); w.Write((byte)Math.Min(255, f.Deaths)); w.Write((byte)Math.Min(255, f.Assists)); w.Write((byte)Math.Min(255, f.Traps)); w.Write((ushort)Math.Min(65535, Battle.Points(f)));
            }
        }

        // The exact state of one player's own hero, so that the phone can calculate ahead.
        public static byte[] Self(Fighter f, ushort number, float backIn)
        {
            var s = new MemoryStream(80);
            var w = new BinaryWriter(s);
            w.Write(number); w.Write((ushort)(Math.Max(0, backIn) * 100));
            w.Write(f.Pos.X); w.Write(f.Pos.Z); w.Write(f.Vel.X); w.Write(f.Vel.Z); w.Write(f.DashTime); w.Write(f.DashVel.X); w.Write(f.DashVel.Z);
            w.Write((ushort)f.Mana); w.Write((ushort)f.MaxMana);
            for (int i = 0; i < 5; i++) w.Write((ushort)(Math.Min(600, f.Cooldowns[i]) * 100));
            w.Write((byte)f.Held); w.Write((byte)f.Ammo[0]); w.Write((byte)f.Ammo[1]); w.Write((ushort)(f.Reloading * 1000)); w.Write((ushort)f.Rounds); w.Write((ushort)f.WeaponHits); w.Write((ushort)f.SpellCasts);
            return s.ToArray();
        }

        // ---------------- small numbers ----------------

        static void Put(BinaryWriter w, V2 v) { w.Write((short)Math.Round(Math.Max(-320, Math.Min(320, v.X)) * 100)); w.Write((short)Math.Round(Math.Max(-320, Math.Min(320, v.Z)) * 100)); }
        static ushort Angle16(V2 v) { return (ushort)((int)Math.Round(Math.Atan2(v.X, v.Z) / (Math.PI * 2) * 65536) & 0xFFFF); }
        public static V2 Direction(int angle16) { double a = angle16 / 65536.0 * Math.PI * 2; return new V2((float)Math.Sin(a), (float)Math.Cos(a)); }
    }

    // One fight on a server or on the phone that hosts a Wi-Fi room: takes commands, runs the rules, tells everybody.
    public class BattleHost
    {
        public class Seat
        {
            public int Index;
            public IChannel Link;
            public readonly InputQueue Input = new InputQueue();
            public float Away;          // seconds without a connection
            public bool GaveUp;
            public PlayerInfo Info;
        }

        public readonly Battle Battle;
        public readonly List<Seat> Seats = new List<Seat>();
        readonly Codec codec;
        readonly int map;
        int ticks;
        public const int Every = 2;                 // a message every second tick, 15 per second

        public BattleHost(ModeDef mode, int map, IList<Recruit> roster, uint seed)
        {
            this.map = map;
            Battle = new Battle(mode, mode.Maps[map], roster, seed);
            codec = new Codec(Battle.Duel);
        }

        public Seat Join(int index, IChannel link)
        {
            var s = new Seat { Index = index, Link = link, Info = Battle.Roster[index].Info };
            Seats.Add(s);
            return s;
        }

        bool Flip(Seat s) { return Battle.Mode.TwoSides && Battle.Roster[s.Index].Team == 1; }

        public void SendStart(Seat s) { s.Link.Send(Msg.Start, StartMessage(s.Index)); }

        public byte[] StartMessage(int seat)
        {
            var m = new MemoryStream();
            var w = new BinaryWriter(m);
            w.Write((byte)4); w.Write((byte)Battle.Mode.Id); w.Write((byte)map); w.Write((byte)seat); w.Write((byte)Battle.Roster.Count);
            foreach (Recruit r in Battle.Roster) { w.Write(r.Info.Write()); w.Write((byte)r.Team); w.Write(r.Bot); }
            return m.ToArray();
        }

        // local: the command of the player who holds this phone (always seat 0), or null on a server.
        public void Step(Command? local)
        {
            foreach (Seat s in Seats)
            {
                byte[] m;
                while (s.Link.Read(out m))
                {
                    if (m[0] == (byte)Msg.Surrender) { s.GaveUp = true; continue; }
                    if (m[0] != (byte)Msg.Command) continue;
                    try
                    {
                        ushort number;
                        Command c = CommandCodec.Read(new BinaryReader(new MemoryStream(m, 1, m.Length - 1)), Flip(s), out number);
                        s.Input.Put(number, c);
                    }
                    catch (Exception e) when (e is IOException || e is InvalidDataException) { s.Link.Close(); }
                }
                bool gone = s.Link.Closed || s.GaveUp;
                if (gone && s.Away == 0) { s.Input.Clear(); Battle.Hand(s.Index, true); }       // a bot keeps the place warm
                else if (!gone && s.Away > 0) Battle.Hand(s.Index, false);
                s.Away = gone ? s.Away + Duel.Tick : 0;
                Fighter f = Battle.Duel.Find(s.Index);
                if (!gone && f != null) f.Input = s.Input.Take(Battle.Duel, f);
            }
            if (local.HasValue) Battle.Duel.Find(0).Input = local.Value;
            Battle.Step();
            codec.AfterTick();
            if (++ticks % Every == 0 || Battle.Over) Tell();
        }

        void Tell()
        {
            var made = new Dictionary<int, byte[]>();
            foreach (Seat s in Seats)
            {
                if (s.Link.Closed) continue;
                int team = Battle.Roster[s.Index].Team;
                byte[] all;
                if (!made.TryGetValue(team, out all)) made[team] = all = codec.Write(team, null, Battle);
                byte[] own = Codec.Self(Battle.Duel.Find(s.Index), s.Input.Number, Battle.BackIn(s.Index));
                var m = new byte[own.Length + all.Length];
                Buffer.BlockCopy(own, 0, m, 0, own.Length);
                Buffer.BlockCopy(all, 0, m, own.Length, all.Length);
                s.Link.Send(Msg.Snapshot, m);
            }
            codec.Sent();
        }

        // Spreads real players over the teams and fills the rest with bots of the same strength on both sides.
        public static List<Recruit> Fill(ModeDef mode, IList<PlayerInfo> people, float skill, int seed, IList<int> teams = null)
        {
            var rng = new Random(seed);
            var names = new HashSet<string>();
            var all = new List<Recruit>();
            var count = new int[mode.Teams];
            for (int i = 0; i < people.Count; i++)
            {
                int team = teams != null ? teams[i] : i % mode.Teams;
                all.Add(new Recruit { Info = people[i], Team = team });
                names.Add(people[i].Name ?? "");
                count[team]++;
            }
            for (int t = 0; t < mode.Teams; t++) for (; count[t] < mode.Size; count[t]++) all.Add(Recruit.Random(rng, t, Math.Max(0.05f, Math.Min(1, skill + ((float)rng.NextDouble() - 0.5f) * 0.16f)), names));
            return all;
        }
    }

    // One solo fight on the server, sent with the same messages.
    public class SoloFeed
    {
        readonly Codec codec;
        readonly Encounter mission;
        int ticks;
        public SoloFeed(Encounter e) { mission = e; codec = new Codec(e.Duel); }
        // wait: seconds until the fight begins.
        public byte[] AfterTick(ushort number, float wait = 0)
        {
            codec.AfterTick();
            if (++ticks % BattleHost.Every != 0 && !mission.Duel.Over) return null;
            byte[] own = Codec.Self(mission.Hero, number, wait), all = codec.Write(0, mission, null), m = new byte[own.Length + all.Length];
            Buffer.BlockCopy(own, 0, m, 0, own.Length);
            Buffer.BlockCopy(all, 0, m, own.Length, all.Length);
            codec.Sent();
            return m;
        }
    }

    // The other end: a phone that shows a fight decided somewhere else. The own hero reacts at once, everybody else is shown a moment late but smooth.
    public class Guest
    {
        struct Pose { public float Time; public V2 Pos, Facing; }
        struct Sent { public ushort Number; public Command Command; public int Held, A, B; public bool Loading; }

        public readonly Duel Duel;
        public readonly BattleInfo Battle;          // null in missions
        public readonly FieldInfo Field = new FieldInfo();
        public readonly PlayerInfo[] Roster;        // the own hero first
        public readonly bool[] Bots;
        public readonly int[] Points = new int[64];
        public float Hold;                          // missions: seconds until the fight begins
        readonly int me, team;
        readonly bool flip;
        readonly Dictionary<int, List<Pose>> tracks = new Dictionary<int, List<Pose>>();
        readonly List<Sent> pending = new List<Sent>();
        readonly List<DuelEvent> heard = new List<DuelEvent>();
        ushort number;
        float latest = -1, clock = -1;
        bool first = true;
        const float Delay = 0.1f;

        // A mission: only the own hero.
        public Guest(Build hero, ArenaDef arena)
        {
            Duel = new Duel(hero, null, arena, Core.Duel.NoRing) { Replica = true };
            Roster = new PlayerInfo[1];
            Bots = new bool[1];
        }

        // A battle, from the start message (after its first byte).
        public Guest(BinaryReader r)
        {
            ModeDef mode = Modes.Get(r.ReadByte());
            int map = r.ReadByte();
            me = r.ReadByte();
            int count = r.ReadByte();
            if (mode == null || map >= mode.Maps.Length || me >= count || count > 40) throw new InvalidDataException();
            var infos = new PlayerInfo[count]; var teams = new int[count]; var bots = new bool[count];
            for (int i = 0; i < count; i++) { infos[i] = PlayerInfo.Read(r); teams[i] = r.ReadByte(); bots[i] = r.ReadBoolean(); }
            team = teams[me];
            flip = mode.TwoSides && team == 1;
            Roster = new PlayerInfo[count];
            Bots = new bool[count];
            Battle = new BattleInfo(mode, mode.Maps[map]) { Names = new string[count] };
            Duel = new Duel(null, null, mode.Maps[map], Core.Duel.NoRing) { Replica = true };
            for (int i = 0; i < count; i++) { Roster[Who(i)] = infos[i]; Bots[Who(i)] = bots[i]; Battle.Names[Who(i)] = infos[i].Name; }
            for (int i = 0; i < count; i++)
            {
                Build b = Build.Fair(Roster[i].Class, Roster[i].Loadout);
                b.Gear.Health = mode.Health;
                Duel.AddHero(b, Team(teams[Who(i)]), new V2(0, 0));
            }
        }

        int Who(int i) { return i == me ? 0 : i == 0 ? me : i; }
        int Team(int t) { return t == team ? 0 : t == 0 ? team : t; }

        // ---------------- every message ----------------

        public void Snapshot(BinaryReader r)
        {
            float k = flip ? -1 : 1;
            Fighter self = Duel.Fighters[0];
            // own hero
            ushort seen = r.ReadUInt16();
            float back = r.ReadUInt16() / 100f;
            var pos = new V2(Num(r) * k, Num(r) * k); var vel = new V2(Num(r) * k, Num(r) * k);
            float dash = Num(r); var dashVel = new V2(Num(r) * k, Num(r) * k);
            self.Mana = r.ReadUInt16(); self.MaxMana = Math.Max(1, (int)r.ReadUInt16());
            var cool = new float[5];
            for (int i = 0; i < 5; i++) cool[i] = r.ReadUInt16() / 100f;
            int held = Math.Min(1, (int)r.ReadByte()), a = r.ReadByte(), b = r.ReadByte();
            float loading = r.ReadUInt16() / 1000f;
            int rounds = r.ReadUInt16();
            self.WeaponHits = r.ReadUInt16(); self.SpellCasts = r.ReadUInt16();

            float time = Num(r);
            Duel.Radius = r.ReadUInt16() / 100f;
            int bits = r.ReadByte(), winner = r.ReadSByte();
            Duel.Over = (bits & 1) != 0;
            Duel.Winner = winner < 0 ? -1 : Team(winner);
            latest = time;
            if (clock < 0 || Math.Abs(clock - (time - Delay)) > 0.6f) { clock = time - Delay; Duel.Time = time; }
            bool alive = self.Alive;

            Fighters(r, k, time);
            Shots(r, k);
            Zones(r, k);
            for (int n = r.ReadByte(); n > 0; n--)
            {
                var e = new DuelEvent { Type = (EventType)r.ReadByte() };
                int who = r.ReadUInt16(), by = r.ReadUInt16();
                e.Fighter = e.Type == EventType.Capture ? Team(who) : Who(who);
                e.By = by == 65535 ? -1 : e.Type == EventType.Capture ? (flip && Battle != null ? Battle.Posts.Count - 1 - by : by) : Who(by);
                e.Effect = (Effect)r.ReadByte(); e.Amount = r.ReadInt16() / 10f; e.Pos = Get(r, k);
                // What the own gun does was already shown when the button was pressed.
                if (e.Fighter == 0 && (e.Type == EventType.Shoot || e.Type == EventType.Swap || e.Type == EventType.Reload || e.Type == EventType.Swing || e.Type == EventType.Arc && by == 65535)) continue;
                heard.Add(e);
            }
            if ((bits & 2) != 0) Mission(r, k);
            if ((bits & 4) != 0) ReadBattle(r, (bits & 8) != 0);
            if (Battle != null) Battle.BackIn = back; else Hold = back;

            // The server's word about the own hero, then once more everything it has not seen yet.
            Sent known = new Sent();
            bool news = false;
            while (pending.Count > 0 && (short)(pending[0].Number - seen) <= 0) { known = pending[0]; news = true; pending.RemoveAt(0); }
            bool dodging = false;
            foreach (Sent s in pending) dodging |= s.Command.Cast == Fighter.DodgeSlot + 1;
            for (int i = 0; i < 5; i++) if (i != Fighter.DodgeSlot || !dodging) self.Cooldowns[i] = cool[i];
            // The gun already shows what was pressed. It is only corrected when phone and server really disagree.
            if (first || !alive || news && (known.Held != held || Math.Abs(known.A - a) > 1 || Math.Abs(known.B - b) > 1 || known.Loading != loading > 0))
            {
                self.Held = held; self.Ammo[0] = a; self.Ammo[1] = b; self.Reloading = loading; self.Rounds = rounds;
                if (loading > 0) self.ReloadTotal = Math.Max(loading, self.Gun.Reload);
            }
            V2 was = self.Pos;
            self.Pos = pos; self.Vel = vel; self.DashTime = dash; self.DashVel = dashVel;
            if (self.Alive && self.CastSlot < 0) foreach (Sent s in pending) Duel.Predict(self, s.Command, true);
            // Small errors melt away, large ones are corrected at once.
            V2 off = was - self.Pos;
            if (off.Len < 1.6f && alive && !first) self.Pos = self.Pos + off * 0.75f;
            first = false;
        }

        void Fighters(BinaryReader r, float k, float time)
        {
            var seen = new HashSet<int>();
            for (int n = r.ReadByte(); n > 0; n--)
            {
                int index = Who(r.ReadUInt16());
                ClassInfo c = Units.Get(r.ReadByte());
                int side = Team(r.ReadByte()), bits = r.ReadByte(), more = r.ReadByte();
                if (c == null || !seen.Add(index)) throw new InvalidDataException();
                Fighter f = Duel.Find(index);
                if (f == null) { f = new Fighter { Index = index, Class = c, Kit = c.Abilities, Cooldowns = new float[c.Abilities.Length], Pos = new V2(999, 0) }; Duel.Fighters.Add(f); }
                else if (f.Class != c) throw new InvalidDataException();
                f.Team = side;
                f.Phase = more & 3; f.TrapCd = (more & 4) != 0 ? 1 : 0;
                if (index != 0) { f.Held = (more >> 3) & 1; f.Trigger = (bits & 8) != 0 ? 0.15f : 0; f.Reloading = (bits & 16) != 0 ? 0.2f : 0; }
                if (f.Progress == null) f.Progress = Progress.Typical(Math.Max(1, (more >> 4) * 8));
                bool hidden = (bits & 4) != 0, unseen = hidden && side != 0;
                V2 pos = Get(r, k), facing = Codec.Direction(r.ReadByte() << 8) * k;
                float hp = r.ReadUInt16();
                f.MaxHp = Math.Max(1, (int)r.ReadUInt16());
                if (f.Hp <= 0 && hp > 0) tracks.Remove(index);          // came back somewhere else
                f.Hp = hp;
                f.Hidden = hidden;
                if ((bits & 32) != 0) { f.CastSlot = r.ReadByte(); f.CastTime = r.ReadByte() / 50f; f.CastTotal = r.ReadByte() / 50f; f.CastAim = Get(r, k); if (f.CastSlot >= f.Kit.Length) throw new InvalidDataException(); } else f.CastSlot = -1;
                f.Master = (bits & 64) != 0 ? Who(r.ReadUInt16()) : -1;
                if ((bits & 128) != 0) { f.MarkSide = Codec.Direction(r.ReadByte() << 8) * k; f.MarkTime = r.ReadByte() / 100f; } else f.MarkTime = 0;
                int mask = r.ReadUInt16();
                for (int i = 0; i < Fighter.Statuses; i++) f.Time[i] = (mask & (1 << i)) != 0 ? r.ReadByte() / 20f : 0;
                if (f.Time[(int)Status.Slow] > 0) f.Mag[(int)Status.Slow] = r.ReadByte() / 200f;
                if (index == 0) continue;
                f.Moving = (bits & 1) != 0;
                f.DashTime = (bits & 2) != 0 ? 0.1f : 0;
                if (unseen) { tracks.Remove(index); continue; }
                List<Pose> t;
                if (!tracks.TryGetValue(index, out t)) { tracks[index] = t = new List<Pose>(); f.Pos = pos; f.Facing = facing; }
                t.Add(new Pose { Time = time, Pos = pos, Facing = facing });
                if (t.Count > 12) t.RemoveAt(0);
            }
            Duel.Fighters.RemoveAll(f => !seen.Contains(f.Index) && f.Index != 0);
            Duel.Fighters.Sort((x, y) => x.Index.CompareTo(y.Index));
        }

        void Shots(BinaryReader r, float k)
        {
            for (int n = r.ReadByte(); n > 0; n--)
            {
                int id = r.ReadUInt16(), owner = Who(r.ReadUInt16()), kind = r.ReadByte();
                V2 pos = Get(r, k), dir = Codec.Direction(r.ReadUInt16()) * k;
                float speed = r.ReadByte() / 4f, life = r.ReadByte() / 50f;
                GunDef g = kind < 128 ? Guns.Get(kind) : null;
                if (owner == 0 && g != null) continue;          // own bullets are already flying
                Duel.AddGhost(id + 1, owner, g, g != null ? Effect.None : (Effect)(kind - 128), pos, dir * (g != null ? g.Speed : speed), life, g != null ? g.Range / g.Speed : life);
            }
        }

        void Zones(BinaryReader r, float k)
        {
            Duel.Zones.Clear();
            for (int n = r.ReadByte(); n > 0; n--)
            {
                int id = r.ReadUInt16(), owner = Who(r.ReadUInt16()), mix = r.ReadByte();
                var z = new Zone { Id = id + 1, Owner = owner, Kind = (ZoneKind)(mix >> 4), Effect = (Effect)r.ReadByte(), Pos = Get(r, k), Dir = Get(r, k), Radius = r.ReadUInt16() / 100f, Length = r.ReadUInt16() / 100f, Time = r.ReadUInt16() / 100f, Total = r.ReadUInt16() / 100f, Arm = r.ReadByte() / 50f };
                z.Team = Team(mix & 15);
                Duel.Zones.Add(z);
            }
        }

        void Mission(BinaryReader r, float k)
        {
            Field.Line = r.ReadString(); Field.Clock = Num(r);
            Field.Markers.Clear();
            Field.Open = 0;
            int marks = r.ReadByte();
            for (int i = 0; i < marks; i++)
            {
                Field.Markers.Add(new Marker { Pos = Get(r, k), Radius = Num(r), Progress = r.ReadByte() / 200f, Look = r.ReadByte() });
                if (r.ReadBoolean()) Field.Open |= 1 << i;
            }
        }

        void ReadBattle(BinaryReader r, bool stats)
        {
            BattleInfo n = Battle;
            n.State = (BattleInfo.Stage)r.ReadByte(); n.Wait = r.ReadUInt16() / 100f; n.Clock = r.ReadUInt16() / 10f; n.Round = r.ReadByte(); n.Lives = r.ReadByte(); n.Left = r.ReadByte();
            int scores = r.ReadByte();
            for (int i = 0; i < scores; i++) { float v = r.ReadUInt16() / 10f; if (Team(i) < n.Score.Length) n.Score[Team(i)] = v; }
            int posts = r.ReadByte();
            for (int i = 0; i < posts; i++)
            {
                float v = r.ReadSByte() / 100f; int owner = r.ReadSByte(); bool fought = r.ReadBoolean();
                Post p = n.Posts[flip ? posts - 1 - i : i];
                p.Value = v * (flip ? -1 : 1); p.Owner = owner < 0 ? -1 : Team(owner); p.Fought = fought;
            }
            int ready = r.ReadUInt16();
            // Packs lie mirrored on the map: look for the one at the turned place.
            for (int i = 0; i < n.Packs.Count; i++) n.Packs[flip ? Turned(i) : i].Back = (ready & (1 << i)) != 0 ? 0 : 1;
            if (!stats) return;
            int count = r.ReadByte();
            for (int i = 0; i < count; i++)
            {
                Fighter f = Duel.Find(Who(i));
                int kills = r.ReadByte(), deaths = r.ReadByte(), assists = r.ReadByte(), traps = r.ReadByte(), points = r.ReadUInt16();
                if (f == null) continue;
                f.Kills = kills; f.Deaths = deaths; f.Assists = assists; f.Traps = traps;
                if (Who(i) < Points.Length) Points[Who(i)] = points;
            }
        }

        int Turned(int i)
        {
            V2 p = Battle.Map.Packs[i] * -1f;
            for (int k = 0; k < Battle.Packs.Count; k++) if ((Battle.Packs[k].Pos - p).Len < 0.1f) return k;
            return i;
        }

        // ---------------- every tick of the phone ----------------

        // Moves everything one tick ahead and returns the message for the server.
        public byte[] Tick(Command c)
        {
            Duel.Events.Clear();
            Fighter self = Duel.Fighters[0];
            bool play = Battle == null ? Hold <= 0 : Battle.State == BattleInfo.Stage.Play;
            Hold = Math.Max(0, Hold - Core.Duel.Tick);
            if (!play) c = new Command { Look = c.Look };
            number++;
            if (play)
            {
                if (self.CastSlot >= 0) { Command w = c; w.Cast = 0; w.Fire = false; Duel.Predict(self, w, false); } else Duel.Predict(self, c, false);
            }
            pending.Add(new Sent { Number = number, Command = c, Held = self.Held, A = self.Ammo[0], B = self.Ammo[1], Loading = self.Reloading > 0 });
            if (pending.Count > 45) pending.RemoveAt(0);

            clock += Core.Duel.Tick;
            float want = latest - Delay;
            clock += Math.Max(-0.01f, Math.Min(0.01f, (want - clock) * 0.15f));
            foreach (Fighter f in Duel.Fighters)
            {
                List<Pose> t;
                if (f.Index == 0 || !tracks.TryGetValue(f.Index, out t) || t.Count == 0) continue;
                V2 before = f.Pos;
                Show(f, t);
                f.Vel = (f.Pos - before) * (1 / Core.Duel.Tick);
                if (f.Vel.Len > 25) f.Vel = new V2(0, 0);
                if (f.CastSlot >= 0) f.CastTime = Math.Max(0, f.CastTime - Core.Duel.Tick);
                f.MarkTime = Math.Max(0, f.MarkTime - Core.Duel.Tick);
            }
            Duel.Ghost();
            Duel.Events.AddRange(heard);
            heard.Clear();
            return CommandCodec.Write(c, number);
        }

        void Show(Fighter f, List<Pose> t)
        {
            int i = t.Count - 1;
            while (i > 0 && t[i - 1].Time > clock) i--;
            Pose b = t[i], a = i > 0 ? t[i - 1] : b;
            float s = b.Time - a.Time < 1e-4f ? 1 : Math.Max(0, Math.Min(1, (clock - a.Time) / (b.Time - a.Time)));
            f.Pos = (b.Pos - a.Pos).Len > 3 ? b.Pos : a.Pos + (b.Pos - a.Pos) * s;
            V2 look = a.Facing + (b.Facing - a.Facing) * s;
            if (look.Len > 0.05f) f.Facing = f.Look = look.Norm;
        }

        static V2 Get(BinaryReader r, float k) { return new V2(r.ReadInt16() * k / 100f, r.ReadInt16() * k / 100f); }
        static float Num(BinaryReader r)
        {
            float f = r.ReadSingle();
            if (float.IsNaN(f) || Math.Abs(f) > 1000000) throw new InvalidDataException();
            return f;
        }
    }

    // A room on the same Wi-Fi: one phone hosts, up to nineteen friends join, bots take the empty places.
    public class LanRoom
    {
        public class Visitor { public Link Link; public PlayerInfo Info; public bool Known; public string Problem = ""; }

        public readonly List<Visitor> Visitors = new List<Visitor>();
        public readonly PlayerInfo Host;
        public ModeDef Mode = Modes.All[1];
        public string Problem = "";
        readonly TcpListener listener;
        readonly System.Collections.Concurrent.ConcurrentQueue<TcpClient> knocking = new System.Collections.Concurrent.ConcurrentQueue<TcpClient>();
        volatile bool closed;
        string told = "";

        public LanRoom(PlayerInfo host, int port)
        {
            Host = host;
            listener = new TcpListener(IPAddress.Any, port);
            listener.Server.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            try { listener.Start(20); } catch (SocketException) { Problem = "This phone cannot open a room right now."; closed = true; return; }
            new Thread(() =>
            {
                try { while (!closed) knocking.Enqueue(listener.AcceptTcpClient()); }
                catch (Exception) { }           // closing the room ends the waiting
            }) { IsBackground = true }.Start();
        }

        public int People { get { int n = 1; foreach (Visitor v in Visitors) if (v.Known) n++; return n; } }

        // Call every frame while the room is open.
        public void Poll()
        {
            TcpClient c;
            while (knocking.TryDequeue(out c))
            {
                if (Visitors.Count >= 19) { c.Close(); continue; }
                Visitors.Add(new Visitor { Link = Link.Accepted(c) });
            }
            for (int i = Visitors.Count - 1; i >= 0; i--)
            {
                Visitor v = Visitors[i];
                byte[] m;
                while (!v.Known && v.Link.Read(out m))
                {
                    if (m[0] != (byte)Msg.Info) continue;
                    try { v.Info = PlayerInfo.Read(new BinaryReader(new MemoryStream(m, 1, m.Length - 1))); v.Known = true; told = ""; }
                    catch (VersionException) { v.Link.Send(Msg.Notice, System.Text.Encoding.UTF8.GetBytes("old")); v.Link.Close(); }
                    catch (Exception e) when (e is IOException || e is InvalidDataException) { v.Link.Close(); }
                }
                if (v.Link.Closed) { Visitors.RemoveAt(i); told = ""; }
            }
            string now = Mode.Id + "|" + string.Join("|", Names());
            if (now == told) return;
            told = now;
            byte[] text = System.Text.Encoding.UTF8.GetBytes(now);
            foreach (Visitor v in Visitors) if (v.Known) v.Link.Send(Msg.Lobby, text);
        }

        public List<string> Names()
        {
            var l = new List<string> { Host.Name };
            foreach (Visitor v in Visitors) if (v.Known) l.Add(v.Info.Name);
            return l;
        }

        // The host phone keeps seat 0. Friends go to alternating teams, so four friends play two against two.
        public BattleHost Start(float skill, uint seed)
        {
            var people = new List<PlayerInfo> { Host };
            var links = new List<Link>();
            foreach (Visitor v in Visitors) if (v.Known && people.Count < Mode.Seats) { people.Add(v.Info); links.Add(v.Link); }
            List<Recruit> roster = BattleHost.Fill(Mode, people, skill, (int)(seed & 0xFFFFFF));
            var host = new BattleHost(Mode, (int)(seed % (uint)Mode.Maps.Length), roster, seed);
            for (int i = 0; i < links.Count; i++) { links[i].Clear(); host.SendStart(host.Join(i + 1, links[i])); }
            return host;
        }

        // Back to the room after a battle: everybody who is still connected stays.
        public void Again() { told = ""; }

        public void Close()
        {
            closed = true;
            try { listener.Stop(); } catch (SocketException) { }
            foreach (Visitor v in Visitors) v.Link.Close();
            Visitors.Clear();
        }
    }
}

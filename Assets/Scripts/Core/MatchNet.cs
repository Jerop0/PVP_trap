using System;
using System.Collections.Generic;
using System.IO;

namespace RuneTrap.Core
{
    static class Pack
    {
        public static void Put(BinaryWriter w, V3 v) { w.Write(Short(v.X)); w.Write(Short(v.Y)); w.Write(Short(v.Z)); }
        public static V3 Get(BinaryReader r) { return new V3(r.ReadInt16() / 100f, r.ReadInt16() / 100f, r.ReadInt16() / 100f); }
        public static short Short(float v) { return (short)Math.Round(Num.Clamp(v * 100, -32000, 32000)); }
        public static ushort Time(float v, float k = 100) { return (ushort)Math.Round(Num.Clamp(v * k, 0, 65535)); }
        public static byte Byte(float v) { return (byte)Math.Round(Num.Clamp(v, 0, 255)); }
        public static float Num1(BinaryReader r) { float f = r.ReadSingle(); if (float.IsNaN(f) || Math.Abs(f) > 1e6f) throw new InvalidDataException(); return f; }
    }

    // One match on the server: takes commands, runs the rules, tells everybody.
    public class MatchHost
    {
        public class Seat
        {
            public int Index;
            public IChannel Link;
            public readonly InputQueue Input = new InputQueue();
            public float Away;          // seconds without a connection
            public bool GaveUp, Out;    // Out: the place is free again
            public PlayerInfo Info;
        }

        public readonly Match Match;
        public readonly List<Seat> Seats = new List<Seat>();
        readonly List<Event> events = new List<Event>();
        int ticks, beat;
        bool stats = true;
        public int Every { get { return Match.Mode.Seats > 12 ? 2 : 1; } }       // 30 messages per second, 15 in the biggest matches

        public MatchHost(ModeDef mode, int map, int seed) { Match = new Match(mode, map, seed); }

        public Seat Join(PlayerInfo p, int team, IChannel link)
        {
            var s = new Seat { Index = Match.Join(p, team), Link = link, Info = p };
            Seats.RemoveAll(o => o.Index == s.Index);
            Seats.Add(s);
            return s;
        }

        // Everybody gets the start or, for those already inside, the new list.
        public void SendStart(Seat s) { s.Link.Send(Msg.Start, StartMessage(s.Index)); }
        public void SendRoster(Seat except) { byte[] m = null; foreach (Seat s in Seats) if (s != except && !s.Out && !s.Link.Closed) s.Link.Send(Msg.Roster, m ?? (m = People())); }

        public byte[] StartMessage(int seat)
        {
            var m = new MemoryStream(); var w = new BinaryWriter(m);
            w.Write((byte)Match.Mode.Id); w.Write((byte)Match.Map.Id); w.Write((byte)seat); w.Write((byte)Every); w.Write(People());
            return m.ToArray();
        }
        byte[] People()
        {
            var m = new MemoryStream(); var w = new BinaryWriter(m);
            w.Write((byte)Match.Roster.Count);
            for (int i = 0; i < Match.Roster.Count; i++) { Soldier s = Match.Fight.Soldiers[i]; w.Write((byte)s.Team); w.Write(s.Gone); w.Write(Match.Roster[i].Write()); }
            return m.ToArray();
        }

        public void Leave(Seat s) { if (s.Out) return; s.Out = true; Match.Leave(s.Index); SendRoster(s); }

        public void Step()
        {
            foreach (Seat s in Seats)
            {
                if (s.Out) continue;
                byte[] m;
                while (s.Link.Read(out m))
                {
                    if (m[0] == (byte)Msg.Surrender) { s.GaveUp = true; continue; }
                    if (m[0] != (byte)Msg.Command) continue;
                    try { ushort number; Command c = CommandCodec.Read(new BinaryReader(new MemoryStream(m, 1, m.Length - 1)), out number); s.Input.Put(number, c); }
                    catch (Exception e) when (e is IOException || e is InvalidDataException) { s.Link.Close(); }
                }
                // Without a connection the soldier just stands there. Nobody plays for them.
                bool gone = s.Link.Closed || s.GaveUp;
                if (gone && s.Away == 0) s.Input.Clear();
                s.Away = gone ? s.Away + Fight.Tick : 0;
                Soldier me = Match.Fight.Soldiers[s.Index]; me.Runs = s.Input.Take(out me.Input, out me.Second);
            }
            Match.Step();
            foreach (Event e in Match.Fight.Events) { if (events.Count < 150) events.Add(e); if (e.Type == What.Kill || e.Type == What.Capture || e.Type == What.Spawn) stats = true; }
            if (++ticks % Every == 0 || Match.Over) Tell();
        }

        void Tell()
        {
            byte[] all = Common();
            foreach (Seat s in Seats)
            {
                if (s.Out || s.Link.Closed) continue;
                byte[] own = Self(Match.Fight.Soldiers[s.Index], s.Input.Number), m = new byte[own.Length + all.Length];
                Buffer.BlockCopy(own, 0, m, 0, own.Length); Buffer.BlockCopy(all, 0, m, own.Length, all.Length);
                s.Link.Send(Msg.Snapshot, m);
            }
            events.Clear(); stats = ++beat % 20 == 0;
        }

        // The exact state of the own soldier, so that the phone can calculate ahead.
        public static byte[] Self(Soldier s, ushort number)
        {
            var m = new MemoryStream(96); var w = new BinaryWriter(m);
            w.Write(number); w.Write(s.Pos.X); w.Write(s.Pos.Y); w.Write(s.Pos.Z); w.Write(s.Vel.X); w.Write(s.Vel.Y); w.Write(s.Vel.Z); w.Write(s.Low); w.Write(s.Hop);
            w.Write((byte)((s.Ground ? 1 : 0) | (s.Latch ? 2 : 0) | s.Held << 2)); w.Write((byte)s.BurstLeft);
            w.Write((byte)s.Ammo[0]); w.Write((byte)s.Ammo[1]); w.Write((ushort)s.Spare[0]); w.Write((ushort)s.Spare[1]); w.Write((byte)s.Nades); w.Write((byte)s.Medkits); w.Write((ushort)s.Shots);
            w.Write(s.Next); w.Write(s.Heat); w.Write(s.Aiming); w.Write(s.Reloading); w.Write(s.Swapping); w.Write(s.Cut); w.Write(s.Throwing); w.Write(s.Healing);
            w.Write(s.SkillWait); w.Write(Pack.Time(s.SkillTime)); w.Write(Pack.Time(s.Rush)); w.Write(Pack.Time(s.Cloak)); w.Write(Pack.Time(s.Strong)); w.Write(Pack.Time(s.Quick)); w.Write(Pack.Time(s.Blind)); w.Write(Pack.Time(Math.Min(s.Back, 600)));
            return m.ToArray();
        }

        byte[] Common()
        {
            Fight f = Match.Fight; MatchInfo n = Match.Info;
            var m = new MemoryStream(1024); var w = new BinaryWriter(m);
            w.Write(f.Time); w.Write(stats);
            // soldiers
            w.Write((byte)f.Soldiers.Count);
            foreach (Soldier s in f.Soldiers)
            {
                int b = (s.Alive ? 1 : 0) | (s.Gone ? 2 : 0) | (s.Ground ? 4 : 0) | (s.Aiming > 0.5f ? 8 : 0) | (s.Reloading > 0 ? 16 : 0) | (s.Healing > 0 ? 32 : 0) | (s.Marked > 0 ? 64 : 0) | (s.Cloak > 0 ? 128 : 0) | (s.Safe > 0 ? 256 : 0) | (s.Strong > 0 ? 512 : 0) | (s.Quick > 0 ? 1024 : 0) | (s.Rush > 0 ? 2048 : 0) | s.Held << 12;
                w.Write((ushort)b); Pack.Put(w, s.Pos); w.Write(CommandCodec.Angle(s.Yaw)); w.Write((sbyte)Math.Round(Num.Clamp(s.Pitch, -1.5f, 1.5f) * 80)); w.Write(Pack.Byte(s.Low * 100)); w.Write(Pack.Byte((float)Math.Ceiling(s.Hp))); w.Write(Pack.Byte(s.Armour)); w.Write((byte)(s.Phase * 255.99f));
                if (stats) { w.Write((byte)Math.Min(255, s.Kills)); w.Write((byte)Math.Min(255, s.Deaths)); w.Write((byte)Math.Min(255, s.Assists)); w.Write((ushort)Math.Min(65535, s.Points)); }
            }
            w.Write((byte)Math.Min(40, f.Flying.Count));
            for (int i = 0; i < f.Flying.Count && i < 40; i++) { Flying x = f.Flying[i]; w.Write((ushort)x.Id); w.Write((byte)x.Kind); w.Write((byte)x.Owner); w.Write(x.Rest); Pack.Put(w, x.Pos); Pack.Put(w, x.Vel); }
            w.Write((byte)Math.Min(60, f.Zones.Count));
            for (int i = 0; i < f.Zones.Count && i < 60; i++) { Zone z = f.Zones[i]; w.Write((ushort)z.Id); w.Write((byte)z.Kind); w.Write((byte)z.Owner); w.Write((byte)z.Team); Pack.Put(w, z.Pos); Pack.Put(w, z.Dir); w.Write(Pack.Byte(z.Radius * 10)); w.Write(Pack.Time(z.Time)); w.Write(Pack.Time(z.Total)); }
            w.Write((byte)Math.Min(60, f.Deploys.Count));
            for (int i = 0; i < f.Deploys.Count && i < 60; i++) { Deploy d = f.Deploys[i]; w.Write((ushort)d.Id); w.Write((byte)d.Kind); w.Write((byte)d.Owner); w.Write((byte)d.Team); Pack.Put(w, d.Pos); w.Write(CommandCodec.Angle(d.Yaw)); w.Write((ushort)Math.Max(0, d.Hp)); w.Write(Pack.Time(d.Life)); }
            uint ready = 0; for (int i = 0; i < f.Picks.Count && i < 32; i++) if (f.Picks[i].Back <= 0) ready |= 1u << i;
            w.Write(ready);
            // what happened
            w.Write((byte)Math.Min(150, events.Count));
            for (int i = 0; i < events.Count && i < 150; i++)
            {
                Event e = events[i];
                w.Write((byte)e.Type); w.Write((byte)(e.Who < 0 ? 255 : e.Who)); w.Write((ushort)(e.By < 0 ? 65535 : e.By & 0x7FFF)); w.Write((sbyte)e.Kind); w.Write(Pack.Short(e.Amount)); w.Write(CommandCodec.Angle(e.A)); w.Write((short)Math.Round(Num.Clamp(e.B, -1.6f, 1.6f) * 20000)); Pack.Put(w, e.Pos);
            }
            // the match
            w.Write((byte)n.State); w.Write(Pack.Time(n.Clock, 50)); w.Write(Pack.Time(n.Wait)); w.Write((byte)n.Round); w.Write((sbyte)n.Winner); w.Write((sbyte)n.RoundWinner); w.Write(Pack.Time(n.Score[0], 10)); w.Write(Pack.Time(n.Score[1], 10));
            if (n.Mode.Rule == Rule.Bomb) { w.Write((byte)n.Attackers); w.Write(n.Planted); Pack.Put(w, n.BombPos); w.Write(Pack.Time(n.Fuse)); w.Write(Pack.Byte(n.Work * 250)); w.Write((sbyte)n.Worker); }
            foreach (Post p in n.Posts) { w.Write((sbyte)Math.Round(p.Value * 100)); w.Write((sbyte)p.Owner); w.Write(p.Fought); }
            return m.ToArray();
        }
    }

    // The phone's side: the own soldier reacts at once, everybody else is shown a moment later but smooth.
    public class Guest
    {
        struct Sent { public ushort Number; public Command Command; public V3 Pos; public int Key; }

        public readonly Fight Fight;
        public readonly MatchInfo Info;
        public readonly int Me;
        public readonly List<PlayerInfo> Roster = new List<PlayerInfo>();
        public bool NewRoster;
        public float Clock = -1;            // the moment at which the others are shown
        public V3 Slip;                     // a corrected mistake that melts away
        readonly float delay;
        readonly List<List<Pose>> tracks = new List<List<Pose>>();
        readonly List<Sent> pending = new List<Sent>();
        Sent agreed;                        // the last command the server has confirmed, and where it led
        readonly List<Event> heard = new List<Event>();
        ushort number;
        float latest = -1;
        bool first = true;
        public int Wrong { get; private set; }      // how often the phone had to be corrected

        // From the start message.
        public Guest(BinaryReader r)
        {
            ModeDef mode = Modes.Get(r.ReadByte()); MapDef map = Maps.Get(r.ReadByte());
            Me = r.ReadByte(); int every = Math.Max(1, (int)r.ReadByte());
            if (mode == null || map == null) throw new InvalidDataException();
            Info = new MatchInfo(mode, map);
            Fight = new Fight(map) { Replica = true, Solo = mode.Rule == Rule.Solo };
            delay = every * Fight.Tick * 1.6f + 0.035f;
            People(r);
            if (Me >= Fight.Soldiers.Count) throw new InvalidDataException();
        }

        public void People(BinaryReader r)
        {
            int n = r.ReadByte();
            if (n > 40) throw new InvalidDataException();
            for (int i = 0; i < n; i++)
            {
                int team = r.ReadByte(); bool gone = r.ReadBoolean(); PlayerInfo p = PlayerInfo.Read(r);
                if (i >= Fight.Soldiers.Count) { Fight.Soldiers.Add(new Soldier { Index = i }); Roster.Add(p); tracks.Add(new List<Pose>()); }
                Soldier s = Fight.Soldiers[i];
                if (Roster[i].Name != p.Name || s.Gone && !gone) tracks[i].Clear();
                Roster[i] = p; s.Team = team; s.Gone = gone; s.Arm(p);
            }
            NewRoster = true;
        }

        public Soldier Self { get { return Fight.Soldiers[Me]; } }
        static int Key(Soldier s) { return s.Held | s.Ammo[0] << 2 | s.Ammo[1] << 10 | s.Nades << 18 | s.Medkits << 21 | (s.SkillWait > 0 ? 1 << 23 : 0) | (s.Reloading > 0 ? 1 << 24 : 0) | (s.Swapping > 0 ? 1 << 25 : 0) | (s.Healing > 0 ? 1 << 26 : 0) | (s.Throwing > 0 ? 1 << 27 : 0); }

        // ---------------- every message ----------------

        public void Snapshot(BinaryReader r)
        {
            Soldier me = Self;
            bool lived = me.Alive;
            var now = new Soldier();
            ushort seen = r.ReadUInt16();
            now.Pos = new V3(Pack.Num1(r), Pack.Num1(r), Pack.Num1(r)); now.Vel = new V3(Pack.Num1(r), Pack.Num1(r), Pack.Num1(r)); now.Low = Pack.Num1(r); now.Hop = Pack.Num1(r);
            int bits = r.ReadByte(); now.Ground = (bits & 1) != 0; now.Latch = (bits & 2) != 0; now.Held = Math.Min(2, bits >> 2); now.BurstLeft = r.ReadByte();
            now.Ammo[0] = r.ReadByte(); now.Ammo[1] = r.ReadByte(); now.Spare[0] = r.ReadUInt16(); now.Spare[1] = r.ReadUInt16(); now.Nades = r.ReadByte(); now.Medkits = r.ReadByte(); now.Shots = r.ReadUInt16();
            now.Next = Pack.Num1(r); now.Heat = Pack.Num1(r); now.Aiming = Pack.Num1(r); now.Reloading = Pack.Num1(r); now.Swapping = Pack.Num1(r); now.Cut = Pack.Num1(r); now.Throwing = Pack.Num1(r); now.Healing = Pack.Num1(r); now.SkillWait = Pack.Num1(r);
            now.SkillTime = r.ReadUInt16() / 100f; now.Rush = r.ReadUInt16() / 100f; now.Cloak = r.ReadUInt16() / 100f; now.Strong = r.ReadUInt16() / 100f; now.Quick = r.ReadUInt16() / 100f; now.Blind = r.ReadUInt16() / 100f; me.Back = r.ReadUInt16() / 100f;

            float time = Pack.Num1(r); bool stats = r.ReadBoolean();
            latest = time;
            if (Clock < 0 || Math.Abs(Clock - (time - delay)) > 0.5f) Clock = time - delay;
            Fight.Time = time;
            Everybody(r, time, stats);
            Things(r);
            uint ready = r.ReadUInt32();
            for (int i = 0; i < Fight.Picks.Count && i < 32; i++) Fight.Picks[i].Back = (ready & (1u << i)) != 0 ? 0 : 1;
            for (int n = r.ReadByte(); n > 0; n--)
            {
                var e = new Event { Type = (What)r.ReadByte(), Who = r.ReadByte(), By = r.ReadUInt16(), Kind = r.ReadSByte(), Amount = r.ReadInt16() / 100f, A = CommandCodec.Angle(r.ReadUInt16()), B = r.ReadInt16() / 20000f, Pos = Pack.Get(r) };
                if (e.Who == 255) e.Who = -1; if (e.By == 65535) e.By = -1;
                // What the own hands do was already shown when the button was pressed.
                if (e.Who == Me && (e.Type == What.Shoot || e.Type == What.Swap || e.Type == What.Reload || e.Type == What.Slash || e.Type == What.Jump || e.Type == What.Land || e.Type == What.Throw || e.Type == What.Skill)) continue;
                heard.Add(e);
            }
            State(r);

            // The server's word about the own soldier. Only when the phone was wrong, it starts again from there.
            var known = new Sent(); bool found = false;
            while (pending.Count > 0 && (short)(pending[0].Number - seen) <= 0) { known = pending[0]; found = known.Number == seen; pending.RemoveAt(0); }
            // While a command is late the server confirms the last one again.
            if (found) agreed = known; else if (!first && agreed.Number == seen) { known = agreed; found = true; }
            me.Strong = now.Strong; me.Quick = now.Quick; me.Blind = Math.Abs(me.Blind - now.Blind) > 0.3f ? now.Blind : me.Blind;
            bool right = found && !first && lived == me.Alive && (known.Pos - now.Pos).Len2 < 0.0025f && known.Key == Key(now);
            if (right || !me.Alive && !first && !lived) return;
            if (!first && lived && me.Alive) Wrong++;
            V3 was = me.Pos + Slip;
            me.Pos = now.Pos; me.Vel = now.Vel; me.Low = now.Low; me.Hop = now.Hop; me.Ground = now.Ground; me.Latch = now.Latch; me.BurstLeft = now.BurstLeft; me.Held = now.Held; me.Shots = now.Shots; me.Nades = now.Nades; me.Medkits = now.Medkits;
            for (int i = 0; i < 2; i++) { me.Ammo[i] = now.Ammo[i]; me.Spare[i] = now.Spare[i]; }
            me.Next = now.Next; me.Heat = now.Heat; me.Aiming = now.Aiming; me.Reloading = now.Reloading; me.Swapping = now.Swapping; me.Cut = now.Cut; me.Throwing = now.Throwing; me.Healing = now.Healing; me.SkillWait = now.SkillWait; me.SkillTime = now.SkillTime; me.Rush = now.Rush; me.Cloak = now.Cloak;
            if (me.Reloading > 0) me.ReloadTotal = Math.Max(me.Reloading, me.Gun.Reload);
            if (me.Alive)
            {
                int n = Fight.Events.Count;
                for (int i = 0; i < pending.Count; i++) { Fight.Drive(me, pending[i].Command); Sent s = pending[i]; s.Pos = me.Pos; s.Key = Key(me); pending[i] = s; }
                Fight.Events.RemoveRange(n, Fight.Events.Count - n);
            }
            agreed = new Sent { Number = seen, Pos = now.Pos, Key = Key(now) };
            Slip = was - me.Pos;
            if (first || !lived || Slip.Len > 1.5f) Slip = new V3(0, 0, 0);
            first = false;
        }

        void Everybody(BinaryReader r, float time, bool stats)
        {
            int n = r.ReadByte();
            for (int i = 0; i < n; i++)
            {
                int b = r.ReadUInt16(); V3 pos = Pack.Get(r); float yaw = CommandCodec.Angle(r.ReadUInt16()), pitch = r.ReadSByte() / 80f, low = r.ReadByte() / 100f; int hp = r.ReadByte(), armour = r.ReadByte(); float phase = r.ReadByte() / 256f;
                int k = 0, d = 0, a = 0, points = 0;
                if (stats) { k = r.ReadByte(); d = r.ReadByte(); a = r.ReadByte(); points = r.ReadUInt16(); }
                Soldier s = Fight.Find(i);
                if (s == null) continue;                // the list with this player is still on its way
                if (stats) { s.Kills = k; s.Deaths = d; s.Assists = a; s.Points = points; }
                bool alive = (b & 1) != 0;
                if (!s.Alive && alive) tracks[i].Clear();
                s.Hp = alive ? Math.Max(1, hp) : 0; s.Armour = armour; s.Gone = (b & 2) != 0; s.Marked = (b & 64) != 0 ? 0.3f : 0; s.Safe = (b & 256) != 0 ? 0.3f : 0;
                if (i == Me) { if (!alive) { s.Pos = pos; pending.Clear(); } continue; }
                s.Ground = (b & 4) != 0; s.Aiming = (b & 8) != 0 ? 1 : 0; s.Reloading = (b & 16) != 0 ? 0.3f : 0; s.Healing = (b & 32) != 0 ? 0.3f : 0; s.Cloak = (b & 128) != 0 ? 0.3f : 0; s.Strong = (b & 512) != 0 ? 0.3f : 0; s.Quick = (b & 1024) != 0 ? 0.3f : 0; s.Rush = (b & 2048) != 0 ? 0.3f : 0; s.Held = Math.Min(2, b >> 12 & 3);
                List<Pose> t = tracks[i];
                if (t.Count == 0) { s.Pos = pos; s.Yaw = yaw; s.Pitch = pitch; s.Low = low; }
                t.Add(new Pose { Time = time, Pos = pos, Yaw = yaw, Pitch = pitch, Low = low, Alive = alive, Phase = phase });
                if (t.Count > 24) t.RemoveAt(0);
            }
        }

        void Things(BinaryReader r)
        {
            int n = r.ReadByte(); var fly = new List<Flying>();
            for (; n > 0; n--)
            {
                int id = r.ReadUInt16(); var f = new Flying { Id = id, Kind = r.ReadByte(), Owner = r.ReadByte(), Rest = r.ReadBoolean(), Pos = Pack.Get(r), Vel = Pack.Get(r), Fuse = 9 };
                Flying old = Fight.Flying.Find(x => x.Id == id);
                if (old != null) { old.Vel = f.Vel; old.Rest = f.Rest; old.Pos = (old.Pos - f.Pos).Len > 1.5f ? f.Pos : V3.Lerp(old.Pos, f.Pos, 0.35f); f = old; }
                fly.Add(f);
            }
            Fight.Flying.Clear(); Fight.Flying.AddRange(fly);
            Fight.Zones.Clear();
            for (n = r.ReadByte(); n > 0; n--) Fight.Zones.Add(new Zone { Id = r.ReadUInt16(), Kind = (ZoneKind)r.ReadByte(), Owner = r.ReadByte(), Team = r.ReadByte(), Pos = Pack.Get(r), Dir = Pack.Get(r), Radius = r.ReadByte() / 10f, Time = r.ReadUInt16() / 100f, Total = r.ReadUInt16() / 100f });
            Fight.Deploys.Clear();
            for (n = r.ReadByte(); n > 0; n--) Fight.Deploys.Add(new Deploy { Id = r.ReadUInt16(), Kind = (DeployKind)r.ReadByte(), Owner = r.ReadByte(), Team = r.ReadByte(), Pos = Pack.Get(r), Yaw = CommandCodec.Angle(r.ReadUInt16()), Hp = r.ReadUInt16(), Life = r.ReadUInt16() / 100f });
        }

        void State(BinaryReader r)
        {
            MatchInfo n = Info;
            n.State = (MatchInfo.Stage)r.ReadByte(); n.Clock = r.ReadUInt16() / 50f; n.Wait = r.ReadUInt16() / 100f; n.Round = r.ReadByte(); n.Winner = r.ReadSByte(); n.RoundWinner = r.ReadSByte(); n.Score[0] = r.ReadUInt16() / 10f; n.Score[1] = r.ReadUInt16() / 10f;
            if (n.Mode.Rule == Rule.Bomb) { n.Attackers = r.ReadByte(); n.Planted = r.ReadBoolean(); n.BombPos = Pack.Get(r); n.Fuse = r.ReadUInt16() / 100f; n.Work = r.ReadByte() / 250f; n.Worker = r.ReadSByte(); }
            foreach (Post p in n.Posts) { p.Value = r.ReadSByte() / 100f; p.Owner = r.ReadSByte(); p.Fought = r.ReadBoolean(); }
        }

        // ---------------- every tick of the phone ----------------

        // Moves everything one tick ahead and returns the message for the server.
        public byte[] Tick(Command c)
        {
            Fight.Events.Clear();
            Soldier me = Self;
            if (Info.State == MatchInfo.Stage.Ready || Info.State == MatchInfo.Stage.Over) c = Match.Still(c);
            c.Seen = Clock;
            c = CommandCodec.Rounded(c);
            number++;
            if (me.Alive) Fight.Drive(me, c); else { me.Yaw = c.Yaw; me.Pitch = c.Pitch; }
            pending.Add(new Sent { Number = number, Command = c, Pos = me.Pos, Key = Key(me) });
            if (pending.Count > 60) pending.RemoveAt(0);
            Slip = Slip * 0.86f;

            Clock += Fight.Tick;
            float want = latest - delay;
            Clock += Num.Clamp((want - Clock) * 0.12f, -0.012f, 0.012f);
            for (int i = 0; i < Fight.Soldiers.Count; i++)
            {
                if (i == Me || tracks[i].Count == 0) continue;
                Soldier s = Fight.Soldiers[i]; V3 before = s.Pos;
                Show(s, tracks[i]);
                s.Vel = (s.Pos - before) * (1 / Fight.Tick);
                if (s.Vel.Len > 20) s.Vel = new V3(0, 0, 0);
            }
            foreach (Flying f in Fight.Flying) if (!f.Rest) Fight.Bounce(f, Fight.Tick);
            foreach (Zone z in Fight.Zones) z.Time = Math.Max(0, z.Time - Fight.Tick);
            Fight.Events.AddRange(heard);
            heard.Clear();
            return CommandCodec.Write(c, number);
        }

        void Show(Soldier s, List<Pose> t)
        {
            int i = t.Count - 1;
            while (i > 0 && t[i - 1].Time > Clock) i--;
            Pose b = t[i], a = i > 0 ? t[i - 1] : b;
            float k = b.Time - a.Time < 1e-4f ? 1 : Num.Clamp01((Clock - a.Time) / (b.Time - a.Time));
            if ((b.Pos - a.Pos).Len2 > 9) k = 1;
            s.Pos = V3.Lerp(a.Pos, b.Pos, k); s.Yaw = Num.LerpAngle(a.Yaw, b.Yaw, k); s.Pitch = Num.Lerp(a.Pitch, b.Pitch, k); s.Low = Num.Lerp(a.Low, b.Low, k); s.Phase = Num.LerpTurn(a.Phase, b.Phase, k);
        }
    }
}

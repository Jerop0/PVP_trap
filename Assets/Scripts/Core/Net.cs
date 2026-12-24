using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace RuneTrap.Core
{
    // EDIT Server to turn on online play. Example: "play.mygame.com" or your VPS address.
    // Run server/relay.js there first. Empty = only same-Wi-Fi PvP.
    public static class NetConfig
    {
        public const string Server = "";              // casual relay (server/relay.js)
        public const int ServerPort = 7777, WifiPort = 7778;
        public const byte Version = 2;          // raise this when the rules change, so old apps do not meet new ones
        public const int DuelLevel = 10;        // everybody fights at this level, without gear power
    }

    public enum Msg : byte
    {
        Hello = 1, Match = 2, Info = 3, Snapshot = 4, Command = 5, Ping = 6,
        // only used with the ranked server:
        Queue = 7, Found = 8, Accept = 9, Start = 10, Result = 11, Surrender = 12, Pong = 13, Notice = 14
    }

    public interface IChannel
    {
        bool Closed { get; }
        void Send(Msg type, byte[] data, bool droppable = false);
        bool Read(out byte[] message);      // type byte first, then the data
        void Close();
    }

    // One connection to the other player. Messages are: 2 bytes length, 1 byte type, data.
    public class Link : IChannel
    {
        public enum Status { Connecting, Waiting, Ready, Closed }

        const int MaxMessage = 16000, SilenceLimit = 8000;
        readonly ConcurrentQueue<byte[]> inbox = new ConcurrentQueue<byte[]>();
        readonly BlockingCollection<byte[]> outbox = new BlockingCollection<byte[]>();
        readonly object gate = new object();
        TcpClient client;
        TcpListener listener;
        volatile Status status = Status.Connecting;
        volatile bool stopped;

        public Status State { get { return status; } }
        public bool Closed { get { return status == Status.Closed; } }
        public bool IsHost { get; private set; }

        public static Link Online(string server, int port)
        {
            var l = new Link();
            l.Start(() => { l.Connect(server, port); l.status = Status.Waiting; l.Send(Msg.Hello, new[] { NetConfig.Version }); });
            return l;
        }

        public static Link WifiHost(int port)
        {
            var l = new Link { IsHost = true };
            l.Start(() =>
            {
                var t = new TcpListener(IPAddress.Any, port);
                t.Server.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                lock (l.gate) { if (l.stopped) return; l.listener = t; t.Start(1); }
                l.status = Status.Waiting;
                TcpClient c = t.AcceptTcpClient();
                l.Use(c);
                t.Stop();
                l.status = Status.Ready;
            });
            return l;
        }

        public static Link WifiJoin(string address, int port)
        {
            var l = new Link();
            l.Start(() => { l.Connect(address, port); l.status = Status.Ready; });
            return l;
        }

        void Connect(string address, int port)
        {
            var c = new TcpClient(AddressFamily.InterNetwork);
            lock (gate) client = c;
            if (!c.ConnectAsync(address, port).Wait(SilenceLimit)) throw new TimeoutException();
            Use(c);
        }

        void Use(TcpClient c)
        {
            c.NoDelay = true;
            c.ReceiveTimeout = c.SendTimeout = SilenceLimit;
            lock (gate) client = c;
            if (stopped) c.Close();
        }

        void Start(Action open)
        {
            new Thread(() =>
            {
                try
                {
                    open();
                    if (stopped) return;
                    new Thread(SendLoop) { IsBackground = true }.Start();
                    ReceiveLoop();
                }
                catch (Exception) { }       // any network problem simply closes the link
                finally { Shut(); }
            }) { IsBackground = true }.Start();
        }

        void ReceiveLoop()
        {
            var r = new BinaryReader(client.GetStream());
            while (!stopped)
            {
                int length = r.ReadUInt16();
                if (length < 1 || length > MaxMessage) return;
                byte[] m = r.ReadBytes(length);
                if (m.Length < length) return;
                if (m[0] == (byte)Msg.Ping) continue;
                if (m[0] == (byte)Msg.Match)
                {
                    if (status != Status.Waiting || length < 2) return;
                    IsHost = m[1] == 0;
                    status = Status.Ready;
                    continue;
                }
                if (inbox.Count > 300) return;
                inbox.Enqueue(m);
            }
        }

        void SendLoop()
        {
            try
            {
                NetworkStream s = client.GetStream();
                while (true)
                {
                    byte[] m;
                    if (!outbox.TryTake(out m, 2000)) m = outbox.IsCompleted ? null : new byte[] { 1, 0, (byte)Msg.Ping };
                    if (m == null) break;
                    s.Write(m, 0, m.Length);
                }
            }
            catch (Exception) { }
            Shut();
        }

        // Droppable messages are skipped while the connection is slow, so the game catches up.
        public void Send(Msg type, byte[] data, bool droppable = false)
        {
            if (stopped || outbox.IsAddingCompleted || (droppable && outbox.Count > 4)) return;
            var m = new byte[data.Length + 3];
            m[0] = (byte)(data.Length + 1);
            m[1] = (byte)((data.Length + 1) >> 8);
            m[2] = (byte)type;
            Buffer.BlockCopy(data, 0, m, 3, data.Length);
            try { outbox.Add(m); } catch (InvalidOperationException) { }
        }

        public bool Read(out byte[] message) { return inbox.TryDequeue(out message); }

        // Sends what is still waiting, then closes.
        public void Close()
        {
            if (status == Status.Ready) { try { outbox.CompleteAdding(); } catch (ObjectDisposedException) { } }
            else Shut();
        }

        void Shut()
        {
            lock (gate)
            {
                stopped = true;
                status = Status.Closed;
                try { if (listener != null) listener.Stop(); } catch (Exception) { }
                try { if (client != null) client.Close(); } catch (Exception) { }
            }
        }

        // This phone's address on the Wi-Fi. No data is sent; it only asks which network would be used.
        public static string MyAddress()
        {
            try
            {
                using (var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
                {
                    s.Connect("192.0.2.1", 9);
                    return ((IPEndPoint)s.LocalEndPoint).Address.ToString();
                }
            }
            catch (Exception) { return ""; }
        }

        // The join code is the last number of the address. A full address works too.
        public static string AddressFromCode(string code, string mine)
        {
            IPAddress full;
            if (code.Split('.').Length == 4) return IPAddress.TryParse(code, out full) ? code : null;
            int last, dot = mine.LastIndexOf('.');
            return dot > 0 && int.TryParse(code, out last) && last > 0 && last < 255 ? mine.Substring(0, dot + 1) + last : null;
        }
    }

    // How the other player looks and which spells they brought. Checked on arrival.
    public struct PlayerInfo
    {
        public ClassId Class;
        public int Weapon, Outfit, Wings, Aura, Spells, Title, Level;      // looks only
        public Loadout Loadout;
        public string Name;

        public byte[] Write()
        {
            var s = new MemoryStream();
            var w = new BinaryWriter(s);
            w.Write(NetConfig.Version);
            w.Write((byte)Class); w.Write((byte)Weapon); w.Write((byte)Outfit); w.Write((byte)Wings); w.Write((byte)Aura); w.Write((byte)Spells); w.Write((byte)Title); w.Write((byte)Level);
            w.Write((byte)Loadout.A); w.Write((byte)Loadout.B); w.Write((byte)Loadout.C); w.Write((sbyte)Loadout.Passive);
            string n = Name ?? "";
            w.Write(n.Length > 20 ? n.Substring(0, 20) : n);
            return s.ToArray();
        }

        public static PlayerInfo Read(BinaryReader r)
        {
            if (r.ReadByte() != NetConfig.Version) throw new VersionException();
            int c = r.ReadByte();
            if (c >= Classes.All.Length) throw new InvalidDataException();
            var p = new PlayerInfo { Class = (ClassId)c, Weapon = r.ReadByte(), Outfit = r.ReadByte(), Wings = r.ReadByte(), Aura = r.ReadByte(), Spells = r.ReadByte(), Title = r.ReadByte(), Level = r.ReadByte() };
            p.Loadout = new Loadout { A = r.ReadByte(), B = r.ReadByte(), C = r.ReadByte(), Passive = r.ReadSByte() };
            p.Name = r.ReadString();
            bool ok = p.Weapon < Items.Tiers && Is(p.Outfit, CosmeticKind.Outfit) && Is(p.Wings, CosmeticKind.Wings) && Is(p.Aura, CosmeticKind.Aura) && Is(p.Spells, CosmeticKind.Spells) && Is(p.Title, CosmeticKind.Title);
            // An illegal loadout never reaches the fight.
            if (!ok || p.Name.Length > 20 || !p.Loadout.Legal(Classes.Get(p.Class), NetConfig.DuelLevel)) throw new InvalidDataException();
            return p;
        }

        static bool Is(int id, CosmeticKind k) { Cosmetic c = Cosmetics.Get(id); return c != null && c.Kind == k; }
    }

    public class VersionException : Exception { }

    public static class CommandCodec
    {
        public static byte[] Write(Command c)
        {
            var s = new MemoryStream();
            var w = new BinaryWriter(s);
            w.Write(Pack(c.Move.X)); w.Write(Pack(c.Move.Z));
            w.Write((byte)(c.Cast | (c.HasAim ? 128 : 0)));
            if (c.HasAim) { w.Write(Far(c.Aim.X)); w.Write(Far(c.Aim.Z)); }
            return s.ToArray();
        }

        // flip: the sender sees the arena turned around.
        public static Command Read(BinaryReader r, bool flip)
        {
            float k = flip ? -1 : 1;
            var c = new Command { Move = new V2(r.ReadSByte() * k / 100f, r.ReadSByte() * k / 100f) };
            if (c.Move.Len > 1) c.Move = c.Move.Norm;       // nobody walks faster than the rules allow
            int b = r.ReadByte();
            c.Cast = b & 127;
            if (c.Cast > 5) throw new InvalidDataException();
            if ((b & 128) != 0) { c.HasAim = true; c.Aim = new V2(r.ReadInt16() * k / 100f, r.ReadInt16() * k / 100f); }
            return c;
        }

        static sbyte Pack(float f) { return (sbyte)Math.Round(Math.Max(-1f, Math.Min(1f, f)) * 100); }
        static short Far(float f) { return (short)Math.Round(Math.Max(-300f, Math.Min(300f, f)) * 100); }
    }

    // Keeps a pressed button alive for a moment, so one lost or early message does not lose the spell.
    public class CommandBuffer
    {
        Command last, cast;
        float left;
        public void Put(Command c)
        {
            last = c;
            if (c.Cast > 0) { cast = c; left = 0.3f; }
        }
        public Command Take(Duel d, Fighter f)
        {
            Command c = last;
            c.Cast = 0;
            left -= Duel.Tick;
            if (cast.Cast > 0 && left > 0 && d.Ready(f, cast.Cast - 1)) { c.Cast = cast.Cast; c.HasAim = cast.HasAim; c.Aim = cast.Aim; cast.Cast = 0; }
            if (left <= 0) cast.Cast = 0;
            return c;
        }
        public void Clear() { last = new Command(); cast = new Command(); left = 0; }
    }

    // What the screen shows about a mission. Filled from a local Encounter or from the server.
    public class FieldInfo
    {
        public string Line = "";
        public float Clock;
        public int Open = -1;       // bits: which markers can be used now
        public readonly List<Marker> Markers = new List<Marker>();

        public void From(Encounter e)
        {
            Line = e.StatusLine();
            Clock = e.Clock;
            Markers.Clear();
            Markers.AddRange(e.Markers);
            Open = 0;
            for (int i = 0; i < e.Markers.Count; i++) if (e.Open(i)) Open |= 1 << i;
        }
    }

    // A fight between two phones. The host runs the rules; the guest sends buttons and shows what the host reports.
    // On each phone the local player is Fighters[0] and stands at the bottom of the screen.
    public class NetMatch
    {
        public readonly Link Link;
        public readonly PlayerInfo Mine;
        public PlayerInfo Foe;
        public Duel Duel;
        public bool HasFoe { get; private set; }
        public bool WrongVersion { get; private set; }
        bool sentInfo;
        readonly CommandBuffer foeInput = new CommandBuffer();

        public NetMatch(Link link, PlayerInfo mine) { Link = link; Mine = mine; }

        // Call every frame. onTick runs once for every new moment of the fight (guest only).
        public void Poll(Action onTick)
        {
            if (Link.State == Link.Status.Ready && !sentInfo)
            {
                sentInfo = true;
                Link.Send(Msg.Info, Mine.Write());
            }
            byte[] m;
            while (Link.Read(out m))
            {
                try
                {
                    var r = new BinaryReader(new MemoryStream(m, 1, m.Length - 1));
                    if (m[0] == (byte)Msg.Info && !HasFoe) ReadInfo(r);
                    else if (m[0] == (byte)Msg.Command && Link.IsHost && HasFoe) foeInput.Put(CommandCodec.Read(r, true));
                    else if (m[0] == (byte)Msg.Snapshot && !Link.IsHost && HasFoe && !Duel.Over) { Codec.Read(Duel, r, true, null); onTick(); }
                }
                catch (VersionException) { WrongVersion = true; Link.Close(); return; }
                catch (Exception) { Link.Close(); return; }     // broken data: leave the match
            }
        }

        void ReadInfo(BinaryReader r)
        {
            Foe = PlayerInfo.Read(r);
            Duel = new Duel(Build.Fair(Mine.Class, Mine.Loadout), Build.Fair(Foe.Class, Foe.Loadout), Arenas.Court, 0);
            HasFoe = true;
        }

        // Call 30 times per second while fighting. onTick runs when the host moved the fight forward.
        public void Tick(Command mine, Action onTick)
        {
            if (Duel == null || Duel.Over) return;
            if (!Link.IsHost)
            {
                Link.Send(Msg.Command, CommandCodec.Write(mine), mine.Cast == 0);
                return;
            }
            Duel.Step(mine, foeInput.Take(Duel, Duel.Fighters[1]));
            Link.Send(Msg.Snapshot, Codec.Write(Duel, null), !Duel.Over);
            onTick();
        }
    }

    // Turns a fight into bytes and back. With flip the reader becomes Fighters[0] and sees the arena turned around.
    public static class Codec
    {
        static Codec() { if (Units.All.Length > 255) throw new InvalidOperationException("Too many units for one byte"); }    // also gives every unit its number

        public static byte[] Write(Duel d, Encounter mission)
        {
            var s = new MemoryStream();
            var w = new BinaryWriter(s);
            w.Write(d.Time); w.Write(d.Radius); w.Write(d.Over); w.Write((sbyte)d.Winner);
            int count = Math.Min(40, d.Fighters.Count);
            w.Write((byte)count);
            for (int n = 0; n < count; n++)
            {
                Fighter f = d.Fighters[n];
                w.Write((ushort)f.Index); w.Write((byte)f.Class.Uid); w.Write((byte)f.Team); w.Write((byte)f.Progress.Level); w.Write((short)f.Master);
                Put(w, f.Pos); Put(w, f.Facing);
                w.Write(f.Hp); w.Write(f.MaxHp); w.Write((ushort)f.Mana); w.Write((ushort)f.MaxMana);
                w.Write((byte)f.Phase); w.Write((sbyte)f.CastSlot); w.Write((byte)Math.Min(255, f.CastTime * 50)); w.Write((byte)Math.Min(255, f.CastTotal * 50));
                Put(w, f.CastSlot >= 0 ? f.CastAim : new V2(0, 0));
                w.Write((byte)((f.Moving ? 1 : 0) | (f.DashTime > 0 ? 2 : 0)));
                ushort mask = 0;
                for (int i = 0; i < Fighter.Statuses; i++) if (f.Time[i] > 0) mask |= (ushort)(1 << i);
                w.Write(mask);
                for (int i = 0; i < Fighter.Statuses; i++) if (f.Time[i] > 0) w.Write((byte)Math.Min(255, Math.Ceiling(f.Time[i] * 20)));
                // Only heroes show their cooldowns.
                if (!f.Class.Monster)
                {
                    for (int i = 0; i < 5; i++) w.Write(f.Cooldowns[i]);
                    w.Write((ushort)f.WeaponHits); w.Write((ushort)f.SpellCasts);
                }
            }
            int shots = Math.Min(80, d.Shots.Count), zones = Math.Min(90, d.Zones.Count), events = Math.Min(90, d.Events.Count);
            w.Write((byte)shots);
            for (int i = 0; i < shots; i++) { Shot x = d.Shots[i]; w.Write(x.Id); w.Write((ushort)x.Owner); w.Write((byte)x.Effect); Put(w, x.Pos); Put(w, x.Vel); }
            w.Write((byte)zones);
            for (int i = 0; i < zones; i++)
            {
                Zone z = d.Zones[i];
                w.Write(z.Id); w.Write((ushort)z.Owner); w.Write((byte)z.Team); w.Write((byte)z.Kind); w.Write((byte)z.Effect); Put(w, z.Pos); Put(w, z.Dir);
                w.Write(z.Radius); w.Write(z.Length); w.Write(z.Time); w.Write(z.Total); w.Write(z.Arm);
            }
            w.Write((byte)events);
            for (int i = 0; i < events; i++) { DuelEvent e = d.Events[i]; w.Write((byte)e.Type); w.Write((ushort)e.Fighter); w.Write((byte)e.Effect); w.Write(e.Amount); Put(w, e.Pos); }

            w.Write(mission != null);
            if (mission != null)
            {
                w.Write(mission.StatusLine()); w.Write(mission.Clock);
                w.Write((byte)mission.Markers.Count);
                for (int i = 0; i < mission.Markers.Count; i++) { Marker k = mission.Markers[i]; Put(w, k.Pos); w.Write(k.Radius); w.Write((byte)(k.Progress * 200)); w.Write(k.Look); w.Write(mission.Open(i)); }
            }
            return s.ToArray();
        }

        public static void Read(Duel d, BinaryReader r, bool flip, FieldInfo info)
        {
            float k = flip ? -1 : 1;
            d.Time = Num(r); d.Radius = Num(r); d.Over = r.ReadBoolean();
            int winner = r.ReadSByte();
            d.Winner = winner < 0 ? -1 : Side(winner, flip);
            int count = r.ReadByte();
            var seen = new HashSet<int>();
            for (int n = 0; n < count; n++)
            {
                int index = Who(r.ReadUInt16(), flip);
                ClassInfo c = Units.Get(r.ReadByte());
                int team = Side(r.ReadByte(), flip), level = r.ReadByte(), master = r.ReadInt16();
                if (c == null || !seen.Add(index)) throw new InvalidDataException();
                Fighter f = d.Find(index);
                if (f == null)
                {
                    f = new Fighter { Index = index, Class = c, Kit = c.Abilities, Cooldowns = new float[c.Abilities.Length] };
                    d.Fighters.Add(f);
                }
                else if (f.Class != c) throw new InvalidDataException();
                f.Team = team;
                f.Master = master < 0 ? -1 : Who(master, flip);
                if (f.Progress == null || f.Progress.Level != level) f.Progress = Progress.Typical(level);
                f.Pos = Get(r, k); f.Facing = Get(r, k);
                f.Hp = Num(r); f.MaxHp = Math.Max(1, Num(r)); f.Mana = r.ReadUInt16(); f.MaxMana = Math.Max(1, (int)r.ReadUInt16());
                f.Phase = r.ReadByte(); f.CastSlot = r.ReadSByte(); f.CastTime = r.ReadByte() / 50f; f.CastTotal = r.ReadByte() / 50f; f.CastAim = Get(r, k);
                if (f.CastSlot >= f.Kit.Length) throw new InvalidDataException();
                int bits = r.ReadByte();
                f.Moving = (bits & 1) != 0; f.DashTime = (bits & 2) != 0 ? 0.1f : 0;
                int mask = r.ReadUInt16();
                for (int i = 0; i < Fighter.Statuses; i++) f.Time[i] = (mask & (1 << i)) != 0 ? r.ReadByte() / 20f : 0;
                if (c.Monster) continue;
                for (int i = 0; i < 5; i++) f.Cooldowns[i] = Num(r);
                f.WeaponHits = r.ReadUInt16(); f.SpellCasts = r.ReadUInt16();
            }
            d.Fighters.RemoveAll(f => !seen.Contains(f.Index));
            d.Fighters.Sort((a, b) => a.Index.CompareTo(b.Index));
            if (d.Fighters.Count == 0 || d.Fighters[0].Index != 0) throw new InvalidDataException();

            d.Shots.Clear();
            for (int n = r.ReadByte(); n > 0; n--)
                d.Shots.Add(new Shot { Id = r.ReadInt32(), Owner = Who(r.ReadUInt16(), flip), Effect = (Effect)r.ReadByte(), Pos = Get(r, k), Vel = Get(r, k) });
            d.Zones.Clear();
            for (int n = r.ReadByte(); n > 0; n--)
                d.Zones.Add(new Zone
                {
                    Id = r.ReadInt32(), Owner = Who(r.ReadUInt16(), flip), Team = Side(r.ReadByte(), flip), Kind = (ZoneKind)r.ReadByte(), Effect = (Effect)r.ReadByte(), Pos = Get(r, k), Dir = Get(r, k),
                    Radius = Num(r), Length = Num(r), Time = Num(r), Total = Num(r), Arm = Num(r)
                });
            d.Events.Clear();
            for (int n = r.ReadByte(); n > 0; n--)
                d.Events.Add(new DuelEvent { Type = (EventType)r.ReadByte(), Fighter = Who(r.ReadUInt16(), flip), Effect = (Effect)r.ReadByte(), Amount = Num(r), Pos = Get(r, k) });

            if (!r.ReadBoolean()) return;
            if (info == null) info = new FieldInfo();
            info.Line = r.ReadString(); info.Clock = Num(r);
            info.Markers.Clear();
            info.Open = 0;
            int marks = r.ReadByte();
            for (int i = 0; i < marks; i++)
            {
                info.Markers.Add(new Marker { Pos = Get(r, k), Radius = Num(r), Progress = r.ReadByte() / 200f, Look = r.ReadByte() });
                if (r.ReadBoolean()) info.Open |= 1 << i;
            }
        }

        static void Put(BinaryWriter w, V2 v) { w.Write(v.X); w.Write(v.Z); }
        static V2 Get(BinaryReader r, float k) { float x = Num(r), z = Num(r); return new V2(x * k, z * k); }
        static int Who(int i, bool flip) { return flip && i < 2 ? 1 - i : i; }
        static int Side(int i, bool flip) { if (i != 0 && i != 1) throw new InvalidDataException(); return flip ? 1 - i : i; }
        static float Num(BinaryReader r)
        {
            float f = r.ReadSingle();
            if (float.IsNaN(f) || Math.Abs(f) > 1000000) throw new InvalidDataException();
            return f;
        }
    }
}

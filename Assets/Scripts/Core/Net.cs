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
        public const byte Version = 3;          // raise this when the rules change, so old apps do not meet new ones
        public const int DuelLevel = 10;        // everybody fights at this level, without gear power
    }

    public enum Msg : byte
    {
        Hello = 1, Match = 2, Info = 3, Snapshot = 4, Command = 5, Ping = 6,
        // only used with the ranked server:
        Queue = 7,         // how the search for players goes
        Accept = 9,        // the host of a room starts the battle
        Start = 10, Result = 11, Surrender = 12, Pong = 13, Notice = 14,
        Lobby = 15         // who is in the room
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

        // One guest of a room for many players.
        public static Link Accepted(TcpClient c)
        {
            var l = new Link { IsHost = true };
            l.Start(() => { l.Use(c); l.status = Status.Ready; });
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
        public void Clear() { byte[] m; while (inbox.TryDequeue(out m)) { } }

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
        public int Weapon, Outfit, Wings, Aura, Spells, Title, Level, Skin;      // looks only
        public Loadout Loadout;
        public string Name;

        public byte[] Write()
        {
            var s = new MemoryStream();
            var w = new BinaryWriter(s);
            w.Write(NetConfig.Version);
            w.Write((byte)Class); w.Write((byte)Weapon); w.Write((byte)Outfit); w.Write((byte)Wings); w.Write((byte)Aura); w.Write((byte)Spells); w.Write((byte)Title); w.Write((byte)Level); w.Write((byte)Skin);
            w.Write((byte)Loadout.A); w.Write((byte)Loadout.B); w.Write((byte)Loadout.C); w.Write((sbyte)Loadout.Passive); w.Write((byte)Loadout.Gun); w.Write((byte)Loadout.Side);
            string n = Name ?? "";
            w.Write(n.Length > 20 ? n.Substring(0, 20) : n);
            return s.ToArray();
        }

        public static PlayerInfo Read(BinaryReader r)
        {
            if (r.ReadByte() != NetConfig.Version) throw new VersionException();
            int c = r.ReadByte();
            if (c >= Classes.All.Length) throw new InvalidDataException();
            var p = new PlayerInfo { Class = (ClassId)c, Weapon = r.ReadByte(), Outfit = r.ReadByte(), Wings = r.ReadByte(), Aura = r.ReadByte(), Spells = r.ReadByte(), Title = r.ReadByte(), Level = r.ReadByte(), Skin = r.ReadByte() };
            p.Loadout = new Loadout { A = r.ReadByte(), B = r.ReadByte(), C = r.ReadByte(), Passive = r.ReadSByte(), Gun = r.ReadByte(), Side = r.ReadByte() };
            p.Name = r.ReadString();
            bool ok = p.Weapon < Items.Tiers && Is(p.Outfit, CosmeticKind.Outfit) && Is(p.Wings, CosmeticKind.Wings) && Is(p.Aura, CosmeticKind.Aura) && Is(p.Spells, CosmeticKind.Spells) && Is(p.Title, CosmeticKind.Title) && Is(p.Skin, CosmeticKind.Gun);
            // An illegal loadout never reaches the fight.
            if (!ok || p.Name.Length > 20 || !p.Loadout.Legal(Classes.Get(p.Class), NetConfig.DuelLevel)) throw new InvalidDataException();
            return p;
        }

        static bool Is(int id, CosmeticKind k) { Cosmetic c = Cosmetics.Get(id); return c != null && c.Kind == k; }
    }

    public class VersionException : Exception { }

    public static class CommandCodec
    {
        // Bits: 0-2 button, 3 own aim, 4 fire, 5 reload, 6 swap, 7 gun direction
        public static byte[] Write(Command c, ushort number = 0)
        {
            var s = new MemoryStream();
            var w = new BinaryWriter(s);
            bool look = c.Look.Len > 0.05f;
            w.Write(number);
            w.Write((byte)(c.Cast | (c.HasAim ? 8 : 0) | (c.Fire ? 16 : 0) | (c.Reload ? 32 : 0) | (c.Swap ? 64 : 0) | (look ? 128 : 0)));
            w.Write(Pack(c.Move.X)); w.Write(Pack(c.Move.Z));
            if (look) { w.Write(Far(c.Look.X)); w.Write(Far(c.Look.Z)); }
            if (c.HasAim) { w.Write(Far(c.Aim.X)); w.Write(Far(c.Aim.Z)); }
            return s.ToArray();
        }

        // flip: the sender sees the map turned around.
        public static Command Read(BinaryReader r, bool flip, out ushort number)
        {
            float k = flip ? -1 : 1;
            number = r.ReadUInt16();
            int b = r.ReadByte();
            var c = new Command { Move = new V2(r.ReadSByte() * k / 100f, r.ReadSByte() * k / 100f), Cast = b & 7, HasAim = (b & 8) != 0, Fire = (b & 16) != 0, Reload = (b & 32) != 0, Swap = (b & 64) != 0 };
            if (c.Move.Len > 1) c.Move = c.Move.Norm;       // nobody walks faster than the rules allow
            if (c.Cast > 5) throw new InvalidDataException();
            if ((b & 128) != 0) c.Look = new V2(r.ReadInt16() * k / 100f, r.ReadInt16() * k / 100f);
            if (c.HasAim) c.Aim = new V2(r.ReadInt16() * k / 100f, r.ReadInt16() * k / 100f);
            return c;
        }

        static sbyte Pack(float f) { return (sbyte)Math.Round(Math.Max(-1f, Math.Min(1f, f)) * 100); }
        static short Far(float f) { return (short)Math.Round(Math.Max(-300f, Math.Min(300f, f)) * 100); }
    }

    // The commands of one player, one per tick. Buttons are remembered for a moment, so a press that comes a little early still works.
    public class InputQueue
    {
        readonly Queue<KeyValuePair<ushort, Command>> waiting = new Queue<KeyValuePair<ushort, Command>>();
        Command last, cast;
        float left;
        public ushort Number { get; private set; }      // the last command that was used

        public void Put(ushort number, Command c)
        {
            waiting.Enqueue(new KeyValuePair<ushort, Command>(number, c));
            while (waiting.Count > 5) Use(waiting.Dequeue());       // too many at once: skip the walking, keep the buttons
        }

        void Use(KeyValuePair<ushort, Command> p)
        {
            Command before = last;
            last = p.Value;
            last.Reload |= before.Reload;
            last.Swap |= before.Swap;
            Number = p.Key;
            if (last.Cast > 0) { cast = last; left = 0.3f; }
        }

        public Command Take(Duel d, Fighter f)
        {
            if (waiting.Count > 0) Use(waiting.Dequeue());
            Command c = last;
            c.Cast = 0;
            c.HasAim = false;
            last.Reload = last.Swap = false;            // pressed once, used once
            left -= Duel.Tick;
            if (left <= 0) cast.Cast = 0;
            if (cast.Cast > 0 && d.Ready(f, cast.Cast - 1)) { c.Cast = cast.Cast; c.HasAim = cast.HasAim; c.Aim = cast.Aim; cast.Cast = 0; }
            return c;
        }
        public void Clear() { waiting.Clear(); last = cast = new Command(); left = 0; }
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
}

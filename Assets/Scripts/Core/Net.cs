using System;
using System.Collections.Concurrent;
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
        public const string Server = "";
        public const int ServerPort = 7777, WifiPort = 7778;
        public const byte Version = 1;          // raise this when the rules change, so old apps do not meet new ones
        public const int DuelLevel = 10;        // everybody fights at this level, without gear power
    }

    public enum Msg : byte { Hello = 1, Match = 2, Info = 3, Snapshot = 4, Command = 5, Ping = 6 }

    // One connection to the other player. Messages are: 2 bytes length, 1 byte type, data.
    public class Link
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

    public struct PlayerInfo
    {
        public ClassId Class;
        public int Weapon, Outfit;      // looks only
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
        bool sentInfo;
        Command foeCommand;
        float foeCastTime;

        public NetMatch(Link link, PlayerInfo mine) { Link = link; Mine = mine; }

        // Call every frame. onTick runs once for every new moment of the fight (guest only).
        public void Poll(Action onTick)
        {
            if (Link.State == Link.Status.Ready && !sentInfo)
            {
                sentInfo = true;
                Link.Send(Msg.Info, new[] { NetConfig.Version, (byte)Mine.Class, (byte)Mine.Weapon, (byte)Mine.Outfit });
            }
            byte[] m;
            while (Link.Read(out m))
            {
                try
                {
                    var r = new BinaryReader(new MemoryStream(m, 1, m.Length - 1));
                    if (m[0] == (byte)Msg.Info && !HasFoe) ReadInfo(r);
                    else if (m[0] == (byte)Msg.Command && Link.IsHost && HasFoe) ReadCommand(r);
                    else if (m[0] == (byte)Msg.Snapshot && !Link.IsHost && HasFoe && !Duel.Over) { Codec.Read(Duel, r); onTick(); }
                }
                catch (Exception) { Link.Close(); return; }     // broken data: leave the match
            }
        }

        void ReadInfo(BinaryReader r)
        {
            if (r.ReadByte() != NetConfig.Version) throw new InvalidDataException();
            int c = r.ReadByte(), w = r.ReadByte(), o = r.ReadByte();
            if (c >= Classes.All.Length || w >= Shop.Weapons[c].Length || o >= Shop.Outfits.Length) throw new InvalidDataException();
            Foe = new PlayerInfo { Class = (ClassId)c, Weapon = w, Outfit = o };
            Duel = new Duel(Mine.Class, Progress.Typical(NetConfig.DuelLevel), Foe.Class, Progress.Typical(NetConfig.DuelLevel));
            HasFoe = true;
        }

        void ReadCommand(BinaryReader r)
        {
            // The guest sees the arena turned around, so the direction is flipped.
            foeCommand.Move = new V2(-r.ReadSByte() / 100f, -r.ReadSByte() / 100f);
            int cast = r.ReadByte();
            if (cast >= 1 && cast <= 3) { foeCommand.Cast = cast; foeCastTime = 0.3f; }
        }

        // Call 30 times per second while fighting. onTick runs when the host moved the fight forward.
        public void Tick(Command mine, Action onTick)
        {
            if (Duel == null || Duel.Over) return;
            if (!Link.IsHost)
            {
                Link.Send(Msg.Command, new[] { (byte)Pack(mine.Move.X), (byte)Pack(mine.Move.Z), (byte)mine.Cast }, mine.Cast == 0);
                return;
            }
            Command c = foeCommand;
            if (c.Cast > 0 && Duel.Ready(Duel.Fighters[1], c.Cast - 1)) foeCommand.Cast = 0;
            else c.Cast = 0;
            foeCastTime -= Duel.Tick;
            if (foeCastTime <= 0) foeCommand.Cast = 0;
            Duel.Step(mine, c);
            Link.Send(Msg.Snapshot, Codec.Write(Duel), !Duel.Over);
            onTick();
        }

        static sbyte Pack(float f) { return (sbyte)Math.Round(Math.Max(-1f, Math.Min(1f, f)) * 100); }
    }

    // Turns a fight into bytes and back. Reading flips sides, so the guest is Fighters[0].
    public static class Codec
    {
        public static byte[] Write(Duel d)
        {
            var s = new MemoryStream();
            var w = new BinaryWriter(s);
            w.Write(d.Time); w.Write(d.Radius); w.Write(d.Over); w.Write((sbyte)d.Winner);
            foreach (Fighter f in d.Fighters)
            {
                Put(w, f.Pos); Put(w, f.Facing);
                w.Write(f.Hp); w.Write(f.Mana);
                w.Write(f.Cooldowns[0]); w.Write(f.Cooldowns[1]); w.Write(f.Cooldowns[2]);
                w.Write(f.Stun); w.Write(f.Root); w.Write(f.Slow); w.Write(f.Shield); w.Write(f.DashTime);
                w.Write(f.Moving); w.Write((ushort)f.WeaponHits); w.Write((ushort)f.SpellCasts);
            }
            w.Write((byte)d.Shots.Count);
            foreach (Shot x in d.Shots) { w.Write(x.Id); w.Write((byte)x.Owner); w.Write((byte)x.Effect); Put(w, x.Pos); Put(w, x.Vel); }
            w.Write((byte)d.Zones.Count);
            foreach (Zone z in d.Zones) { w.Write(z.Id); w.Write((byte)z.Owner); w.Write((byte)z.Kind); w.Write((byte)z.Effect); Put(w, z.Pos); w.Write(z.Radius); w.Write(z.Time); }
            w.Write((byte)d.Events.Count);
            foreach (DuelEvent e in d.Events) { w.Write((byte)e.Type); w.Write((byte)e.Fighter); w.Write((byte)e.Effect); w.Write(e.Amount); Put(w, e.Pos); }
            return s.ToArray();
        }

        public static void Read(Duel d, BinaryReader r)
        {
            d.Time = Num(r); d.Radius = Num(r); d.Over = r.ReadBoolean();
            int winner = r.ReadSByte();
            d.Winner = winner < 0 ? -1 : 1 - Side(winner);
            for (int i = 1; i >= 0; i--)
            {
                Fighter f = d.Fighters[i];
                f.Pos = Get(r); f.Facing = Get(r);
                f.Hp = Num(r); f.Mana = Num(r);
                for (int k = 0; k < 3; k++) f.Cooldowns[k] = Num(r);
                f.Stun = Num(r); f.Root = Num(r); f.Slow = Num(r); f.Shield = Num(r); f.DashTime = Num(r);
                f.Moving = r.ReadBoolean(); f.WeaponHits = r.ReadUInt16(); f.SpellCasts = r.ReadUInt16();
            }
            d.Shots.Clear();
            for (int n = r.ReadByte(); n > 0; n--)
                d.Shots.Add(new Shot { Id = r.ReadInt32(), Owner = 1 - Side(r.ReadByte()), Effect = (Effect)r.ReadByte(), Pos = Get(r), Vel = Get(r) });
            d.Zones.Clear();
            for (int n = r.ReadByte(); n > 0; n--)
                d.Zones.Add(new Zone { Id = r.ReadInt32(), Owner = 1 - Side(r.ReadByte()), Kind = (ZoneKind)r.ReadByte(), Effect = (Effect)r.ReadByte(), Pos = Get(r), Radius = Num(r), Time = Num(r) });
            d.Events.Clear();
            for (int n = r.ReadByte(); n > 0; n--)
                d.Events.Add(new DuelEvent { Type = (EventType)r.ReadByte(), Fighter = 1 - Side(r.ReadByte()), Effect = (Effect)r.ReadByte(), Amount = Num(r), Pos = Get(r) });
        }

        static void Put(BinaryWriter w, V2 v) { w.Write(v.X); w.Write(v.Z); }
        static V2 Get(BinaryReader r) { float x = Num(r), z = Num(r); return new V2(-x, -z); }
        static int Side(int i) { if (i != 0 && i != 1) throw new InvalidDataException(); return i; }
        static float Num(BinaryReader r)
        {
            float f = r.ReadSingle();
            if (float.IsNaN(f) || Math.Abs(f) > 100000) throw new InvalidDataException();
            return f;
        }
    }
}

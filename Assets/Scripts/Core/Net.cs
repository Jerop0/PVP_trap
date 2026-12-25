using System;
using System.Collections.Generic;
using System.IO;

namespace RuneTrap.Core
{
    public static class NetConfig
    {
        public const byte Version = 5;          // raise this when rules or messages change, so old apps do not meet new ones
    }

    public enum Msg : byte
    {
        Roster = 2,        // somebody came or went
        Info = 3, Snapshot = 4, Command = 5, Ping = 6,
        Queue = 7,         // how the search for players goes
        Accept = 9,        // the host of a private room starts
        Start = 10, Result = 11, Surrender = 12, Pong = 13, Notice = 14,
        Lobby = 15         // who is in the private room
    }

    public interface IChannel
    {
        bool Closed { get; }
        void Send(Msg type, byte[] data, bool droppable = false);
        bool Read(out byte[] message);      // type byte first, then the data
        void Close();
    }

    // How a player looks and what they carry. Checked on arrival.
    public struct PlayerInfo
    {
        public string Name;
        public int Man, Outfit, Title, Dance, Level;
        public int[] Arms, Skins;       // primary, secondary, melee, throw; the skins of the first three

        public static PlayerInfo Plain(string name, int man = Men.Starter) { return new PlayerInfo { Name = name, Man = man, Outfit = Cosmetics.Default(CosmeticKind.Outfit).Id, Title = Cosmetics.Default(CosmeticKind.Title).Id, Dance = Cosmetics.Default(CosmeticKind.Dance).Id, Level = 1, Arms = (int[])Weapons.Starter.Clone(), Skins = new[] { Cosmetics.Default(CosmeticKind.Skin).Id, Cosmetics.Default(CosmeticKind.Skin).Id, Cosmetics.Default(CosmeticKind.Skin).Id } }; }

        public byte[] Write()
        {
            var s = new MemoryStream();
            var w = new BinaryWriter(s);
            w.Write(NetConfig.Version); w.Write(Name ?? ""); w.Write((byte)Man); w.Write((byte)Outfit); w.Write((byte)Title); w.Write((byte)Dance); w.Write((byte)Math.Min(255, Level));
            for (int i = 0; i < 4; i++) w.Write((byte)Arms[i]);
            for (int i = 0; i < 3; i++) w.Write((byte)Skins[i]);
            return s.ToArray();
        }

        public static PlayerInfo Read(BinaryReader r)
        {
            if (r.ReadByte() != NetConfig.Version) throw new VersionException();
            var p = new PlayerInfo { Name = r.ReadString(), Man = r.ReadByte(), Outfit = r.ReadByte(), Title = r.ReadByte(), Dance = r.ReadByte(), Level = r.ReadByte(), Arms = new int[4], Skins = new int[3] };
            for (int i = 0; i < 4; i++) p.Arms[i] = r.ReadByte();
            for (int i = 0; i < 3; i++) p.Skins[i] = r.ReadByte();
            if (p.Name.Length > 24 || Men.Get(p.Man) == null) throw new InvalidDataException();
            for (int i = 0; i < 4; i++) if (!Weapons.Fits(p.Arms[i], i)) throw new InvalidDataException();
            p.Outfit = Cosmetics.Fix(p.Outfit, CosmeticKind.Outfit); p.Title = Cosmetics.Fix(p.Title, CosmeticKind.Title); p.Dance = Cosmetics.Fix(p.Dance, CosmeticKind.Dance);
            for (int i = 0; i < 3; i++) p.Skins[i] = Cosmetics.Fix(p.Skins[i], CosmeticKind.Skin);
            return p;
        }
    }

    public class VersionException : Exception { }

    public static class CommandCodec
    {
        public static byte[] Write(Command c, ushort number)
        {
            var s = new MemoryStream(18);
            var w = new BinaryWriter(s);
            w.Write(number); w.Write((sbyte)Math.Round(Num.Clamp(c.X, -1, 1) * 127)); w.Write((sbyte)Math.Round(Num.Clamp(c.Z, -1, 1) * 127)); w.Write(Angle(c.Yaw)); w.Write((short)Math.Round(Num.Clamp(c.Pitch, -1.5f, 1.5f) * 20000)); w.Write(c.Seen);
            int b = (c.Fire ? 1 : 0) | (c.Aim ? 2 : 0) | (c.Jump ? 4 : 0) | (c.Sprint ? 8 : 0) | (c.Reload ? 16 : 0) | (c.Throw ? 32 : 0) | (c.Melee ? 64 : 0) | (c.Skill ? 128 : 0) | (c.Heal ? 256 : 0) | (c.Use ? 512 : 0) | (c.Stance & 3) << 10 | (c.Slot & 3) << 12;
            w.Write((ushort)b);
            return s.ToArray();
        }

        public static Command Read(BinaryReader r, out ushort number)
        {
            number = r.ReadUInt16();
            var c = new Command { X = r.ReadSByte() / 127f, Z = r.ReadSByte() / 127f, Yaw = Angle(r.ReadUInt16()), Pitch = r.ReadInt16() / 20000f, Seen = r.ReadSingle() };
            if (float.IsNaN(c.Seen) || float.IsInfinity(c.Seen)) throw new InvalidDataException();
            int b = r.ReadUInt16();
            c.Fire = (b & 1) != 0; c.Aim = (b & 2) != 0; c.Jump = (b & 4) != 0; c.Sprint = (b & 8) != 0; c.Reload = (b & 16) != 0; c.Throw = (b & 32) != 0; c.Melee = (b & 64) != 0; c.Skill = (b & 128) != 0; c.Heal = (b & 256) != 0; c.Use = (b & 512) != 0; c.Stance = (byte)Math.Min(2, (b >> 10) & 3); c.Slot = (byte)((b >> 12) & 3);
            return c;
        }

        // The phone rounds its own command in the same way before it uses it, so both sides calculate with equal numbers.
        public static Command Rounded(Command c) { ushort n; return Read(new BinaryReader(new MemoryStream(Write(c, 0))), out n); }

        public static ushort Angle(float a) { return (ushort)((int)Math.Round(a / (Math.PI * 2) * 65536) & 0xFFFF); }
        public static float Angle(ushort a) { return Num.Wrap((float)(a / 65536.0 * Math.PI * 2)); }
    }

    // Commands of one phone, in order. The server runs exactly the commands the phone ran, so the phone's own picture is right.
    // When one is late the soldier waits for it, and later two run in one tick. Nobody gets more commands than time has passed.
    public class InputQueue
    {
        const int Most = 12, Patience = 10;
        readonly Queue<KeyValuePair<ushort, Command>> waiting = new Queue<KeyValuePair<ushort, Command>>();
        Command last, kept;
        int silent = 1000, owed;
        bool any;
        public ushort Number { get; private set; }

        public void Put(ushort number, Command c)
        {
            ushort newest = Number; foreach (KeyValuePair<ushort, Command> k in waiting) newest = k.Key;
            if (silent < 60 && (short)(number - newest) <= 0) return;       // old or doubled
            waiting.Enqueue(new KeyValuePair<ushort, Command>(number, c));
            while (waiting.Count > Most) { KeyValuePair<ushort, Command> k = waiting.Dequeue(); Number = k.Key; Keep(k.Value); }
        }
        // Short presses in a skipped command still count.
        void Keep(Command c) { kept.Jump |= c.Jump; kept.Throw |= c.Throw; kept.Melee |= c.Melee; kept.Skill |= c.Skill; kept.Heal |= c.Heal; kept.Reload |= c.Reload; if (c.Slot > 0) kept.Slot = c.Slot; any = true; }

        Command Next()
        {
            KeyValuePair<ushort, Command> k = waiting.Dequeue(); Number = k.Key; Command c = k.Value;
            if (any) { c.Jump |= kept.Jump; c.Throw |= kept.Throw; c.Melee |= kept.Melee; c.Skill |= kept.Skill; c.Heal |= kept.Heal; c.Reload |= kept.Reload; if (c.Slot == 0) c.Slot = kept.Slot; kept = new Command(); any = false; }
            return last = c;
        }

        // How many commands run in this tick: none, one or two.
        public int Take(out Command first, out Command second)
        {
            first = second = last;
            if (waiting.Count == 0)
            {
                if (++silent <= Patience) { owed = Math.Min(owed + 1, Most); return 0; }
                // The line is dead: the soldier stands still and falls down if he was in the air.
                first = new Command { Yaw = last.Yaw, Pitch = last.Pitch, Stance = last.Stance }; return 1;
            }
            silent = 0;
            first = Next();
            if (owed == 0 || waiting.Count < 2) return 1;
            owed--; second = Next();
            return 2;
        }

        public void Clear() { waiting.Clear(); last = new Command { Yaw = last.Yaw, Pitch = last.Pitch }; kept = new Command(); any = false; owed = 0; silent = 1000; }
    }
}

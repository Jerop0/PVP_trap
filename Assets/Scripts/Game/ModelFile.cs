using System;
using System.Collections.Generic;
using UnityEngine;

namespace RuneTrap
{
    // Reads the small model files made by tools/assets. Change both together.
    public static class ModelFile
    {
        public const int Bones = 22;
        public static readonly int[] Parent = { -1, 0, 1, 2, 3, 4, 3, 6, 7, 8, 3, 10, 11, 12, 0, 14, 15, 16, 0, 18, 19, 20 };
        public class Man { public Vector3[] Rest; public Mesh[] Near = new Mesh[2]; public Texture2D Skin; }
        public class Gun { public Mesh[] Near = new Mesh[2]; public Texture2D Skin; public Vector3 Muzzle, Fore, Mag, Sight; public float Butt; }
        // Speed: how fast the feet go. Offset: the moment when the left foot is in front, so that walking and running fit together.
        public class Move { public int Frames; public bool Loop; public float Speed, Length, Offset; public Vector3[] Hip; public Quaternion[] Turn; }

        static readonly Dictionary<string, Man> men = new Dictionary<string, Man>();
        static readonly Dictionary<string, Gun> guns = new Dictionary<string, Gun>();
        static Dictionary<string, Move> moves;

        class Reader
        {
            readonly byte[] d; public int At;
            public Reader(byte[] data) { d = data; }
            public int Int() { int v = BitConverter.ToInt32(d, At); At += 4; return v; }
            public float Float() { float v = BitConverter.ToSingle(d, At); At += 4; return v; }
            public Vector3 Point() { return new Vector3(Float(), Float(), Float()); }
            public ushort Short() { ushort v = BitConverter.ToUInt16(d, At); At += 2; return v; }
            public short Signed() { short v = BitConverter.ToInt16(d, At); At += 2; return v; }
            public byte Byte() { return d[At++]; }
            public sbyte Small() { return (sbyte)d[At++]; }
            public string Name(int n) { string s = System.Text.Encoding.ASCII.GetString(d, At, n).TrimEnd('\0'); At += n; return s; }
        }

        static Reader Open(string path)
        {
            var t = Resources.Load<TextAsset>(path);
            if (t == null) throw new InvalidOperationException("Missing file " + path);
            var r = new Reader(t.bytes);
            r.At = 4;
            return r;
        }

        static Mesh ReadMesh(Reader r, string name, Vector3[] rest)
        {
            int v = r.Int(), t = r.Int();
            Vector3 low = r.Point(), size = r.Point();
            var p = new Vector3[v]; var n = new Vector3[v]; var u = new Vector2[v];
            for (int i = 0; i < v; i++) p[i] = new Vector3(low.x + r.Short() / 65535f * size.x, low.y + r.Short() / 65535f * size.y, low.z + r.Short() / 65535f * size.z);
            for (int i = 0; i < v; i++) n[i] = new Vector3(r.Small() / 127f, r.Small() / 127f, r.Small() / 127f);
            for (int i = 0; i < v; i++) u[i] = new Vector2(r.Short() / 65535f, r.Short() / 65535f);
            var m = new Mesh { name = name };
            m.vertices = p; m.normals = n; m.uv = u;
            if (rest != null)
            {
                var w = new BoneWeight[v];
                for (int i = 0; i < v; i++) { w[i].boneIndex0 = r.Byte(); w[i].boneIndex1 = r.Byte(); w[i].boneIndex2 = r.Byte(); w[i].boneIndex3 = r.Byte(); }
                for (int i = 0; i < v; i++) { w[i].weight0 = r.Byte() / 255f; w[i].weight1 = r.Byte() / 255f; w[i].weight2 = r.Byte() / 255f; w[i].weight3 = r.Byte() / 255f; }
                m.boneWeights = w;
                var bind = new Matrix4x4[rest.Length];
                for (int i = 0; i < rest.Length; i++) bind[i] = Matrix4x4.TRS(-rest[i], Quaternion.identity, Vector3.one);
                m.bindposes = bind;
            }
            var tri = new int[t];
            // The files keep Blender's direction of the triangles; Unity needs the other one.
            for (int i = 0; i + 2 < t; i += 3) { tri[i] = r.Short(); tri[i + 2] = r.Short(); tri[i + 1] = r.Short(); }
            m.triangles = tri;
            m.RecalculateBounds();
            return m;
        }

        public static Man OfMan(string key)
        {
            Man m;
            if (men.TryGetValue(key, out m)) return m;
            Reader r = Open("Men/" + key);
            m = new Man();
            int bones = r.Int(), levels = r.Int();
            m.Rest = new Vector3[bones];
            for (int i = 0; i < bones; i++) m.Rest[i] = r.Point();
            for (int i = 0; i < levels; i++) m.Near[i] = ReadMesh(r, key + i, m.Rest);
            m.Skin = Look.Tex("Men/" + key + "_skin");
            return men[key] = m;
        }

        public static Gun OfGun(string key)
        {
            Gun g;
            if (guns.TryGetValue(key, out g)) return g;
            Reader r = Open("Weapons/" + key);
            g = new Gun();
            int levels = r.Int();
            Func<Vector3> point = () => { float ahead = r.Float(), up = r.Float(); return new Vector3(0, up, ahead); };
            g.Muzzle = point(); g.Fore = point(); g.Mag = point(); g.Sight = point(); g.Butt = r.Float();
            for (int i = 0; i < levels; i++) g.Near[i] = ReadMesh(r, key + i, null);
            g.Skin = Look.Tex("Weapons/" + key + "_skin");
            return guns[key] = g;
        }

        public static Move OfMove(string name)
        {
            if (moves == null)
            {
                moves = new Dictionary<string, Move>();
                Reader r = Open("Men/moves");
                int bones = r.Int(), count = r.Int();
                Vector3[] rest = OfMan("ranger").Rest;
                for (int c = 0; c < count; c++)
                {
                    string n = r.Name(12);
                    var m = new Move { Frames = r.Int(), Loop = r.Int() == 1, Speed = r.Float() };
                    m.Length = (m.Frames - 1) / 30f; m.Hip = new Vector3[m.Frames]; m.Turn = new Quaternion[m.Frames * bones];
                    for (int i = 0; i < m.Frames; i++) m.Hip[i] = new Vector3(r.Signed() / 8000f, r.Signed() / 8000f, r.Signed() / 8000f);
                    for (int i = 0; i < m.Turn.Length; i++) m.Turn[i] = new Quaternion(r.Signed() / 32767f, r.Signed() / 32767f, r.Signed() / 32767f, r.Signed() / 32767f).normalized;
                    if (m.Speed > 0)
                    {
                        float best = -9;
                        for (int f = 0; f < m.Frames; f++) { float d = Foot(m, rest, f, 14) - Foot(m, rest, f, 18); if (d > best) { best = d; m.Offset = f / (float)(m.Frames - 1); } }
                    }
                    moves[n] = m;
                }
            }
            return moves[name];
        }
        static float Foot(Move m, Vector3[] rest, int f, int thigh)
        {
            Quaternion hip = m.Turn[f * Bones], a = hip * m.Turn[f * Bones + thigh], b = a * m.Turn[f * Bones + thigh + 1];
            return (hip * (rest[thigh] - rest[0]) + a * (rest[thigh + 1] - rest[thigh]) + b * (rest[thigh + 2] - rest[thigh + 1])).z;
        }
    }
}

using System;

namespace RuneTrap.Core
{
    public enum Part : byte { Head, Chest, Stomach, Arm, Leg }

    // How somebody stood at one moment.
    public struct Pose
    {
        public float Time, Yaw, Pitch, Low;     // Low: 0 standing, 1 kneeling, 2 lying
        public V3 Pos;
        public bool Alive;
    }

    // The real shape of a soldier: head, chest, stomach, arms and legs. Only what touches these is a hit; there is no circle around anybody.
    // The phone draws the soldiers with the same joints, so the picture and the target are the same thing.
    public static class Body
    {
        public const int Head = 0, Neck = 1, Chest = 2, Belly = 3, Hip = 4, ShoulderR = 5, ElbowR = 6, HandR = 7, ShoulderL = 8, ElbowL = 9, HandL = 10, HipR = 11, KneeR = 12, FootR = 13, HipL = 14, KneeL = 15, FootL = 16, Count = 17;

        // right, up, forward
        static readonly V3[] Stand = { new V3(0, 1.69f, 0.07f), new V3(0, 1.50f, 0.03f), new V3(0, 1.33f, 0.01f), new V3(0, 1.10f, 0), new V3(0, 0.93f, 0), new V3(0.18f, 1.43f, 0), new V3(0.31f, 1.20f, 0.08f), new V3(0.13f, 1.31f, 0.27f), new V3(-0.18f, 1.43f, 0.03f), new V3(-0.20f, 1.21f, 0.24f), new V3(0.04f, 1.33f, 0.52f), new V3(0.09f, 0.90f, 0), new V3(0.13f, 0.50f, 0.03f), new V3(0.15f, 0.09f, -0.08f), new V3(-0.09f, 0.90f, 0), new V3(-0.12f, 0.50f, 0.08f), new V3(-0.14f, 0.09f, 0.10f) };
        static readonly V3[] Kneel = { new V3(0, 1.20f, 0.17f), new V3(0, 1.03f, 0.10f), new V3(0, 0.88f, 0.05f), new V3(0, 0.66f, 0), new V3(0, 0.50f, -0.04f), new V3(0.18f, 0.97f, 0.05f), new V3(0.29f, 0.74f, 0.15f), new V3(0.13f, 0.85f, 0.33f), new V3(-0.18f, 0.97f, 0.09f), new V3(-0.19f, 0.74f, 0.32f), new V3(0.04f, 0.87f, 0.58f), new V3(0.09f, 0.48f, -0.04f), new V3(0.17f, 0.10f, 0.06f), new V3(0.16f, 0.11f, -0.36f), new V3(-0.09f, 0.48f, -0.02f), new V3(-0.15f, 0.49f, 0.36f), new V3(-0.15f, 0.09f, 0.34f) };
        static readonly V3[] Lie = { new V3(0, 0.38f, 0.60f), new V3(0, 0.30f, 0.45f), new V3(0, 0.22f, 0.28f), new V3(0, 0.15f, 0.03f), new V3(0, 0.14f, -0.15f), new V3(0.18f, 0.26f, 0.38f), new V3(0.29f, 0.07f, 0.52f), new V3(0.12f, 0.24f, 0.70f), new V3(-0.18f, 0.26f, 0.40f), new V3(-0.21f, 0.07f, 0.70f), new V3(0.03f, 0.26f, 0.95f), new V3(0.09f, 0.14f, -0.17f), new V3(0.17f, 0.09f, -0.58f), new V3(0.24f, 0.08f, -0.98f), new V3(-0.09f, 0.14f, -0.17f), new V3(-0.17f, 0.09f, -0.58f), new V3(-0.24f, 0.08f, -0.98f) };

        public static float Height(float low) { return low <= 1 ? Num.Lerp(1.82f, 1.32f, low) : Num.Lerp(1.32f, 0.55f, low - 1); }
        public static float Eye(float low) { return low <= 1 ? Num.Lerp(1.68f, 1.19f, low) : Num.Lerp(1.19f, 0.42f, low - 1); }

        // All joints in the world.
        public static void Joints(Pose p, V3[] j)
        {
            float a = Math.Min(p.Low, 1), b = Math.Max(0, p.Low - 1), bend = p.Pitch * Num.Lerp(0.5f, 0.3f, b);
            float bs = (float)Math.Sin(bend), bc = (float)Math.Cos(bend), hs = (float)Math.Sin(p.Pitch - bend), hc = (float)Math.Cos(p.Pitch - bend), ys = (float)Math.Sin(p.Yaw), yc = (float)Math.Cos(p.Yaw);
            V3 pivot = Mix(Belly, a, b), chest = new V3(0, 0, 0);
            for (int i = 0; i < Count; i++)
            {
                V3 q = Mix(i, a, b);
                if (i <= Chest || i >= ShoulderR && i <= HandL)
                {
                    // the upper body leans back or forward, arms and gun turn the rest of the way
                    float y = q.Y - pivot.Y, z = q.Z - pivot.Z; q.Y = pivot.Y + y * bc + z * bs; q.Z = pivot.Z + z * bc - y * bs;
                    if (i == Chest) { V3 m = Mix(ShoulderR, a, b) - pivot; chest = new V3(0, pivot.Y + m.Y * bc + m.Z * bs, pivot.Z + m.Z * bc - m.Y * bs); }
                    if (i == ElbowR || i == HandR || i == ElbowL || i == HandL) { y = q.Y - chest.Y; z = q.Z - chest.Z; q.Y = chest.Y + y * hc + z * hs; q.Z = chest.Z + z * hc - y * hs; }
                }
                j[i] = new V3(p.Pos.X + q.X * yc + q.Z * ys, p.Pos.Y + q.Y, p.Pos.Z + q.Z * yc - q.X * ys);
            }
        }
        static V3 Mix(int i, float a, float b) { V3 v = V3.Lerp(Stand[i], Kneel[i], a); return b > 0 ? V3.Lerp(v, Lie[i], b) : v; }

        struct Bone { public int A, B; public float R; public Part Part; }
        static readonly Bone[] bones =
        {
            new Bone { A = Head, B = Neck, R = 0.118f, Part = Part.Head }, new Bone { A = Neck, B = Belly, R = 0.165f, Part = Part.Chest }, new Bone { A = ShoulderL, B = ShoulderR, R = 0.095f, Part = Part.Chest }, new Bone { A = Belly, B = Hip, R = 0.16f, Part = Part.Stomach },
            new Bone { A = ShoulderR, B = ElbowR, R = 0.06f, Part = Part.Arm }, new Bone { A = ElbowR, B = HandR, R = 0.055f, Part = Part.Arm }, new Bone { A = ShoulderL, B = ElbowL, R = 0.06f, Part = Part.Arm }, new Bone { A = ElbowL, B = HandL, R = 0.055f, Part = Part.Arm },
            new Bone { A = HipR, B = KneeR, R = 0.09f, Part = Part.Leg }, new Bone { A = KneeR, B = FootR, R = 0.07f, Part = Part.Leg }, new Bone { A = HipL, B = KneeL, R = 0.09f, Part = Part.Leg }, new Bone { A = KneeL, B = FootL, R = 0.07f, Part = Part.Leg },
        };

        [ThreadStatic] static V3[] room;

        // Does this bullet touch the body? Returns the way to the skin and the part, or a negative number.
        public static float Hit(Pose p, V3 from, V3 dir, float most, out Part part)
        {
            part = Part.Chest;
            // far away from the body: no need to look closer
            float reach = p.Low > 1 ? 1.35f : 1.1f;
            V3 mid = p.Pos + new V3(0, Height(p.Low) * 0.5f, 0), to = mid - from;
            float along = V3.Dot(to, dir);
            if (along < -reach || along > most + reach || (to - dir * along).Len2 > reach * reach) return -1;
            V3[] j = room ?? (room = new V3[Count]);
            Joints(p, j);
            float best = most; bool any = false;
            foreach (Bone b in bones)
            {
                float t = Capsule(from, dir, j[b.A], j[b.B], b.R);
                if (t < 0 || t >= best) continue;
                best = t; part = b.Part; any = true;
            }
            return any ? best : -1;
        }

        // Way of a ray to a thick line, or -1.
        static float Capsule(V3 o, V3 d, V3 a, V3 b, float r)
        {
            V3 ba = b - a, oa = o - a;
            float baba = V3.Dot(ba, ba), bard = V3.Dot(ba, d), baoa = V3.Dot(ba, oa), rdoa = V3.Dot(d, oa), oaoa = V3.Dot(oa, oa);
            float k2 = baba - bard * bard, k1 = baba * rdoa - baoa * bard, k0 = baba * oaoa - baoa * baoa - r * r * baba, h = k1 * k1 - k2 * k0;
            if (h >= 0 && k2 > 1e-6f)
            {
                float t = (-k1 - (float)Math.Sqrt(h)) / k2, y = baoa + t * bard;
                if (y > 0 && y < baba) return t > 0 ? t : -1;
                return Ball(o, d, y <= 0 ? a : b, r);
            }
            float s = Ball(o, d, a, r), e = Ball(o, d, b, r);
            return s < 0 ? e : e < 0 ? s : Math.Min(s, e);
        }
        static float Ball(V3 o, V3 d, V3 c, float r) { V3 m = o - c; float b = V3.Dot(m, d), q = V3.Dot(m, m) - r * r, h = b * b - q; if (h < 0) return -1; float t = -b - (float)Math.Sqrt(h); return t > 0 ? t : -1; }
    }
}

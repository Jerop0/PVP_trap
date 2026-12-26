using System;

namespace RuneTrap.Core
{
    public enum Part : byte { Head, Chest, Stomach, Arm, Leg }

    // How somebody stood at one moment.
    public struct Pose
    {
        public float Time, Yaw, Pitch, Low;     // Low: 0 standing, 1 kneeling, 2 lying
        public float Speed, Way, Phase;         // walking: how fast, to which side of the view, and which foot is in front (0..1)
        public V3 Pos;
        public bool Alive, Air;
    }

    // The real shape of a soldier: head, chest, stomach, arms and legs. Only what touches these is a hit; there is no circle around anybody.
    // The points were measured on the drawn soldier (see BodyTable), so the picture and the target are the same thing, also while walking.
    public static class Body
    {
        public const int Head = 0, Neck = 1, Chest = 2, Belly = 3, ShoulderR = 4, ElbowR = 5, HandR = 6, ShoulderL = 7, ElbowL = 8, HandL = 9, Hip = 10, HipR = 11, KneeR = 12, FootR = 13, ToeR = 14, HipL = 15, KneeL = 16, FootL = 17, ToeL = 18, Count = 19, Lower = 9;

        public static float Height(float low) { return low <= 1 ? Num.Lerp(1.82f, 1.32f, low) : Num.Lerp(1.32f, 0.55f, low - 1); }
        public static float Eye(float low) { return low <= 1 ? Num.Lerp(1.68f, 1.19f, low) : Num.Lerp(1.19f, 0.42f, low - 1); }

        // ---------------- walking ----------------

        // Which movements are mixed at this speed: k from set a to set b.
        static void Gait(float speed, out int a, out float k)
        {
            a = speed < BodyTable.Speeds[1] ? 0 : 1;
            k = Num.Clamp01((speed - BodyTable.Speeds[a]) / (BodyTable.Speeds[a + 1] - BodyTable.Speeds[a]));
        }
        // Metres for two steps.
        public static float Stride(float speed) { int a; float k; Gait(speed, out a, out k); return Num.Lerp(BodyTable.Strides[a], BodyTable.Strides[a + 1], k); }
        // way: direction of walking compared to the view. Somebody who walks backwards turns the legs the other way round and steps back.
        public static bool Backwards(float way) { return Math.Cos(way) < -0.3; }
        public static float Step(float phase, float metres, float speed, float way) { phase += (Backwards(way) ? -1 : 1) * metres / Stride(speed); return phase - (float)Math.Floor(phase); }

        static V3 At(short[] t, int i) { i *= 3; return new V3(t[i] * 0.001f, t[i + 1] * 0.001f, t[i + 2] * 0.001f); }
        static V3 Moving(int set, float phase, int n)
        {
            float f = phase * BodyTable.Phases; int a = (int)f % BodyTable.Phases, b = (a + 1) % BodyTable.Phases; f -= (int)f;
            return V3.Lerp(At(BodyTable.Moving, (set * BodyTable.Phases + a) * Lower + n), At(BodyTable.Moving, (set * BodyTable.Phases + b) * Lower + n), f);
        }

        // ---------------- all points in the world ----------------

        public static void Joints(Pose p, V3[] j)
        {
            float low = Num.Clamp(p.Low, 0, 2), deg = p.Pitch * 180 / Num.Pi; float[] steps = BodyTable.Pitches;
            int l = low >= 1 ? 1 : 0, c = 0; while (c < steps.Length - 2 && deg > steps[c + 1]) c++;
            float lf = low - l, cf = Num.Clamp01((deg - steps[c]) / (steps[c + 1] - steps[c]));
            int at = (l * steps.Length + c) * Count, up = steps.Length * Count;
            for (int i = 0; i < Count; i++) j[i] = V3.Lerp(V3.Lerp(At(BodyTable.Still, at + i), At(BodyTable.Still, at + Count + i), cf), V3.Lerp(At(BodyTable.Still, at + up + i), At(BodyTable.Still, at + up + Count + i), cf), lf);

            float move = p.Air ? 1 : Num.Clamp01(p.Speed / 1.4f);
            if (move > 0.02f)
            {
                // The legs turn to where the soldier walks, the rest keeps looking ahead. On the belly everything stays straight.
                float turn = p.Air ? 0 : Backwards(p.Way) ? p.Way - Num.Pi : p.Way; while (turn < -Num.Pi) turn += 2 * Num.Pi; while (turn > Num.Pi) turn -= 2 * Num.Pi;
                turn = Num.Clamp(turn, -1.536f, 1.536f) * (low > 1 ? 2 - low : 1); float sn = (float)Math.Sin(turn), cs = (float)Math.Cos(turn);
                int a; float k; Gait(p.Speed, out a, out k); V3 before = j[Hip];
                for (int n = 0; n < Lower; n++)
                {
                    V3 m = V3.Lerp(Moving(a, p.Phase, n), Moving(a + 1, p.Phase, n), k);
                    if (p.Air) m = At(BodyTable.Air, n);
                    else if (low > 0) { V3 kneel = Moving(3, p.Phase, n); m = low <= 1 ? V3.Lerp(m, kneel, low) : V3.Lerp(kneel, Moving(4, p.Phase, n), low - 1); }
                    m = new V3(m.X * cs + m.Z * sn, m.Y, m.Z * cs - m.X * sn);
                    j[Hip + n] = V3.Lerp(j[Hip + n], m, move);
                }
                V3 shift = j[Hip] - before; for (int i = 0; i < Hip; i++) j[i] += shift;
            }
            float ys = (float)Math.Sin(p.Yaw), yc = (float)Math.Cos(p.Yaw);
            for (int i = 0; i < Count; i++) { V3 q = j[i]; j[i] = new V3(p.Pos.X + q.X * yc + q.Z * ys, p.Pos.Y + q.Y, p.Pos.Z + q.Z * yc - q.X * ys); }
        }

        struct Bone { public int A, B; public float R; public Part Part; }
        static readonly Bone[] bones =
        {
            new Bone { A = Head, B = Head, R = 0.128f, Part = Part.Head }, new Bone { A = Head, B = Neck, R = 0.085f, Part = Part.Head }, new Bone { A = Neck, B = Belly, R = 0.165f, Part = Part.Chest }, new Bone { A = ShoulderL, B = ShoulderR, R = 0.095f, Part = Part.Chest }, new Bone { A = Belly, B = Hip, R = 0.16f, Part = Part.Stomach },
            new Bone { A = ShoulderR, B = ElbowR, R = 0.06f, Part = Part.Arm }, new Bone { A = ElbowR, B = HandR, R = 0.055f, Part = Part.Arm }, new Bone { A = ShoulderL, B = ElbowL, R = 0.06f, Part = Part.Arm }, new Bone { A = ElbowL, B = HandL, R = 0.055f, Part = Part.Arm },
            new Bone { A = HipR, B = KneeR, R = 0.09f, Part = Part.Leg }, new Bone { A = KneeR, B = FootR, R = 0.07f, Part = Part.Leg }, new Bone { A = FootR, B = ToeR, R = 0.055f, Part = Part.Leg }, new Bone { A = HipL, B = KneeL, R = 0.09f, Part = Part.Leg }, new Bone { A = KneeL, B = FootL, R = 0.07f, Part = Part.Leg }, new Bone { A = FootL, B = ToeL, R = 0.055f, Part = Part.Leg },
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

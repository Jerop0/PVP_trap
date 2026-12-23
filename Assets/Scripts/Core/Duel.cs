using System;
using System.Collections.Generic;

namespace RuneTrap.Core
{
    public struct V2
    {
        public float X, Z;
        public V2(float x, float z) { X = x; Z = z; }
        public float Len { get { return (float)Math.Sqrt(X * X + Z * Z); } }
        public V2 Norm { get { float l = Len; return l < 1e-5f ? new V2(0, 0) : new V2(X / l, Z / l); } }
        public V2 Side { get { return new V2(-Z, X); } }
        public static V2 operator +(V2 a, V2 b) { return new V2(a.X + b.X, a.Z + b.Z); }
        public static V2 operator -(V2 a, V2 b) { return new V2(a.X - b.X, a.Z - b.Z); }
        public static V2 operator *(V2 a, float f) { return new V2(a.X * f, a.Z * f); }
        public static float Dot(V2 a, V2 b) { return a.X * b.X + a.Z * b.Z; }
        public V2 Turn(float rad)
        {
            float c = (float)Math.Cos(rad), s = (float)Math.Sin(rad);
            return new V2(X * c - Z * s, X * s + Z * c);
        }
    }

    // Everything a player sends each tick. Online play only needs to send this.
    public struct Command
    {
        public V2 Move;     // length 0..1
        public int Cast;    // 0 = nothing, 1..3 = ability button
    }

    public enum EventType { Swing, Shoot, Cast, Hit, Heal, Blast, Snared, WallUp, Death }

    public struct DuelEvent
    {
        public EventType Type;
        public int Fighter;     // who it is about
        public float Amount;
        public V2 Pos;
        public Effect Effect;
    }

    public class Fighter
    {
        public int Index;
        public ClassInfo Class;
        public Progress Progress;
        public V2 Pos, Facing, DashVel;
        public float Hp, MaxHp, Mana, MaxMana;
        public float AttackCd, DashTime, Stun, Root, Slow, Shield;
        public float[] Cooldowns = new float[3];
        public bool ChargeHits;
        public bool Moving;
        public float DamageBonus = 1;       // from gear and trophies, missions only
        public float Body { get { return Class.Body; } }
        public int WeaponHits, SpellCasts;
        public bool Alive { get { return Hp > 0; } }
        public float WeaponPower { get { return LevelPower * (1 + 0.015f * (Progress.WeaponSkill - Progress.StartSkill)); } }
        public float MagicPower { get { return LevelPower * (1 + 0.015f * (Progress.MagicSkill - Progress.StartSkill)); } }
        float LevelPower { get { return (1 + 0.05f * (Progress.Level - 1)) * DamageBonus; } }
    }

    public class Shot
    {
        public int Id, Owner;
        public Effect Effect;   // None = normal attack
        public V2 Pos, Vel;
        public float Life, Damage;
    }

    public enum ZoneKind { Snare, Meteor, Wall }

    public class Zone
    {
        public int Id, Owner;
        public ZoneKind Kind;
        public Effect Effect;
        public V2 Pos;
        public float Radius, Time, Damage;
    }

    public class Duel
    {
        public const float Tick = 1f / 30f;
        public const float StartRadius = 11f, ShotRadius = 0.25f;
        const float ShrinkStart = 25f, ShrinkEnd = 75f, SmallRadius = 3f, CloseEnd = 95f;

        public readonly Fighter[] Fighters = new Fighter[2];
        public readonly List<Shot> Shots = new List<Shot>();
        public readonly List<Zone> Zones = new List<Zone>();
        public readonly List<Zone> Pillars = new List<Zone>();
        public readonly List<DuelEvent> Events = new List<DuelEvent>();
        public float Time;
        public float Radius = StartRadius;
        public bool Over;
        public int Winner = -1;      // -1 = draw
        int nextId = 1;

        readonly float ringDelay;

        // An equal duel: no gear, only class, level and skill.
        public Duel(ClassId a, Progress pa, ClassId b, Progress pb)
            : this(Classes.Get(a), pa, Power.None, Classes.Get(b), pb, Power.None, 0) { }

        public Duel(ClassInfo a, Progress pa, Power ga, ClassInfo b, Progress pb, Power gb, float ringDelay)
        {
            this.ringDelay = ringDelay;
            Fighters[0] = Make(0, a, pa, ga, new V2(0, -7));
            Fighters[1] = Make(1, b, pb, gb, new V2(0, 7));
            Fighters[0].Facing = new V2(0, 1);
            Fighters[1].Facing = new V2(0, -1);
            for (int i = 0; i < 4; i++)
            {
                V2 p = new V2(4.6f, 0).Turn((float)Math.PI * (0.25f + 0.5f * i));
                Pillars.Add(new Zone { Kind = ZoneKind.Wall, Pos = p, Radius = 0.55f, Owner = -1 });
            }
        }

        static Fighter Make(int index, ClassInfo c, Progress p, Power g, V2 pos)
        {
            var f = new Fighter { Index = index, Class = c, Progress = p, Pos = pos, DamageBonus = g.Damage };
            f.MaxHp = f.Hp = (c.Hp + c.HpPerLevel * (p.Level - 1)) * g.Health;
            f.MaxMana = f.Mana = c.Mana + c.ManaPerLevel * (p.Level - 1);
            f.AttackCd = 0.5f;
            return f;
        }

        public Fighter Enemy(Fighter f) { return Fighters[1 - f.Index]; }

        // Advance the whole match by one tick (1/30 s). Same commands in = same match out.
        public void Step(Command c0, Command c1)
        {
            Events.Clear();
            if (Over) return;
            Time += Tick;
            UpdateRing();
            StepFighter(Fighters[0], c0);
            StepFighter(Fighters[1], c1);
            Separate();
            StepShots();
            StepZones();
            CheckEnd();
        }

        public static float RingAt(float t)
        {
            if (t < ShrinkStart) return StartRadius;
            if (t < ShrinkEnd) return StartRadius + (SmallRadius - StartRadius) * (t - ShrinkStart) / (ShrinkEnd - ShrinkStart);
            return Math.Max(0, SmallRadius * (1 - (t - ShrinkEnd) / (CloseEnd - ShrinkEnd)));
        }

        void UpdateRing()
        {
            Radius = RingAt(Time - ringDelay);
            foreach (Fighter f in Fighters)
                if (f.Alive && f.Pos.Len > Radius)
                    f.Hp = Math.Max(0, f.Hp - f.MaxHp * 0.07f * Tick);
        }

        void StepFighter(Fighter f, Command c)
        {
            f.Moving = false;
            if (!f.Alive) return;
            ClassInfo k = f.Class;
            Fighter e = Enemy(f);

            f.Mana = Math.Min(f.MaxMana, f.Mana + k.ManaRegen * (1 + 0.04f * (f.Progress.Level - 1)) * Tick);
            f.AttackCd -= Tick;
            for (int i = 0; i < 3; i++) f.Cooldowns[i] = Math.Max(0, f.Cooldowns[i] - Tick);
            f.Stun = Math.Max(0, f.Stun - Tick);
            f.Root = Math.Max(0, f.Root - Tick);
            f.Slow = Math.Max(0, f.Slow - Tick);
            f.Shield = Math.Max(0, f.Shield - Tick);

            if (f.DashTime > 0)
            {
                f.DashTime -= Tick;
                Move(f, f.DashVel * Tick);
                if (f.ChargeHits && (e.Pos - f.Pos).Len < f.Body + e.Body + 0.35f)
                {
                    f.DashTime = 0;
                    f.ChargeHits = false;
                    Hurt(e, k.Abilities[0].Power * f.WeaponPower, e.Pos);
                    e.Stun = Math.Max(e.Stun, 0.6f);
                }
                if (f.DashTime <= 0) f.ChargeHits = false;
                return;
            }
            if (f.Stun > 0) return;

            float len = c.Move.Len;
            if (len > 0.1f)
            {
                V2 dir = c.Move * (1 / Math.Max(1, len));
                if (f.Root <= 0)
                {
                    float speed = k.Speed * (f.Slow > 0 ? 0.55f : 1f);
                    Move(f, dir * (speed * Tick));
                    f.Moving = true;
                }
                f.Facing = dir.Norm;
            }

            if (c.Cast >= 1 && c.Cast <= 3) TryCast(f, e, c.Cast - 1, c.Move);

            // Auto attack: like the classic feel, you walk and the weapon swings by itself.
            V2 to = e.Pos - f.Pos;
            if (f.AttackCd <= 0 && e.Alive && to.Len <= k.AttackRange && CanSee(f.Pos, e.Pos))
            {
                f.AttackCd = k.AttackDelay;
                f.Facing = to.Norm;
                float dmg = k.AttackDamage * f.WeaponPower;
                if (k.AttackIsShot)
                {
                    Shoot(f, Effect.None, to.Norm, 13f, k.AttackRange + 1.5f, dmg);
                    Emit(EventType.Shoot, f, 0, f.Pos, Effect.None);
                }
                else
                {
                    Emit(EventType.Swing, f, 0, f.Pos, Effect.None);
                    f.WeaponHits++;
                    Hurt(e, dmg, e.Pos);
                }
            }
        }

        public bool Ready(Fighter f, int slot)
        {
            return f.Alive && f.Stun <= 0 && f.DashTime <= 0 && f.Cooldowns[slot] <= 0 && f.Mana >= f.Class.Abilities[slot].Mana;
        }

        void TryCast(Fighter f, Fighter e, int slot, V2 move)
        {
            if (!Ready(f, slot)) return;
            Ability a = f.Class.Abilities[slot];
            if ((a.Effect == Effect.Charge || a.Effect == Effect.Roll) && f.Root > 0) return;
            V2 to = e.Pos - f.Pos;
            V2 aim = to.Len > 0.01f ? to.Norm : f.Facing;

            f.Mana -= a.Mana;
            f.Cooldowns[slot] = a.Cooldown;
            f.SpellCasts++;
            if (a.Effect != Effect.Roll) f.Facing = aim;
            Emit(EventType.Cast, f, 0, f.Pos, a.Effect);

            switch (a.Effect)
            {
                case Effect.Charge:
                    f.DashVel = aim * 17f;
                    f.DashTime = Math.Min(a.Range, to.Len) / 17f;
                    f.ChargeHits = true;
                    break;
                case Effect.Whirl:
                    if (to.Len <= a.Range) { f.WeaponHits++; Hurt(e, a.Power * f.WeaponPower, e.Pos); }
                    break;
                case Effect.ShieldUp:
                    f.Shield = 2.5f;
                    break;
                case Effect.TripleShot:
                    for (int i = -1; i <= 1; i++) Shoot(f, a.Effect, aim.Turn(i * 0.17f), 14f, a.Range, a.Power * f.WeaponPower);
                    break;
                case Effect.Roll:
                    V2 dir = move.Len > 0.1f ? move.Norm : aim * -1f;
                    f.Facing = dir;
                    f.DashVel = dir * 13f;
                    f.DashTime = a.Range / 13f;
                    f.ChargeHits = false;
                    break;
                case Effect.Snare:
                    AddZone(f, ZoneKind.Snare, f.Pos, 0.9f, 12f, a.Power * f.WeaponPower);
                    break;
                case Effect.Fireball:
                    Shoot(f, a.Effect, aim, 11f, a.Range, a.Power * f.MagicPower);
                    break;
                case Effect.Meteor:
                    V2 spot = to.Len <= a.Range ? e.Pos : f.Pos + aim * a.Range;
                    AddZone(f, ZoneKind.Meteor, spot, 1.9f, 0.9f, a.Power * f.MagicPower);
                    break;
                case Effect.Slam:
                    AddZone(f, ZoneKind.Meteor, f.Pos, a.Range, 0.9f, a.Power * f.WeaponPower, a.Effect);
                    f.Root = Math.Max(f.Root, 0.9f);
                    break;
                case Effect.MeteorRain:
                    for (int i = 0; i < 4; i++)
                    {
                        V2 off = i == 0 ? new V2(0, 0) : aim.Turn(i * 2.09f) * 2.7f;
                        AddZone(f, ZoneKind.Meteor, e.Pos + off, 1.5f, 1.0f + 0.25f * i, a.Power * f.MagicPower);
                    }
                    break;
                case Effect.SnareField:
                    for (int i = -1; i <= 1; i++) AddZone(f, ZoneKind.Snare, f.Pos + aim.Turn(i * 0.7f) * 2.2f, 0.9f, 9f, a.Power * f.WeaponPower);
                    break;
                case Effect.RuneWall:
                    V2 mid = f.Pos + aim * Math.Min(a.Range, Math.Max(1.2f, to.Len * 0.5f));
                    for (int i = -2; i <= 2; i++) AddZone(f, ZoneKind.Wall, mid + aim.Side * (i * 0.85f), 0.5f, a.Power, 0);
                    Emit(EventType.WallUp, f, 0, mid, a.Effect);
                    break;
                case Effect.Heal:
                    float heal = Math.Min(a.Power * f.MagicPower, f.MaxHp - f.Hp);
                    f.Hp += heal;
                    Emit(EventType.Heal, f, heal, f.Pos, a.Effect);
                    break;
                case Effect.FrostBolt:
                    Shoot(f, a.Effect, aim, 12f, a.Range, a.Power * f.MagicPower);
                    break;
                case Effect.Gust:
                    if (to.Len <= a.Range && CanSee(f.Pos, e.Pos))
                    {
                        Hurt(e, a.Power * f.MagicPower, e.Pos);
                        e.DashVel = aim * 15f;
                        e.DashTime = 0.27f;
                        e.ChargeHits = false;
                    }
                    break;
            }
        }

        void Shoot(Fighter f, Effect effect, V2 dir, float speed, float range, float damage)
        {
            Shots.Add(new Shot { Id = nextId++, Owner = f.Index, Effect = effect, Pos = f.Pos + dir * 0.5f, Vel = dir * speed, Life = range / speed, Damage = damage });
        }

        void AddZone(Fighter f, ZoneKind kind, V2 pos, float radius, float time, float damage, Effect effect = Effect.Meteor)
        {
            Zones.Add(new Zone { Id = nextId++, Owner = f.Index, Kind = kind, Effect = effect, Pos = pos, Radius = radius, Time = time, Damage = damage });
        }

        void StepShots()
        {
            for (int i = Shots.Count - 1; i >= 0; i--)
            {
                Shot s = Shots[i];
                s.Pos += s.Vel * Tick;
                s.Life -= Tick;
                Fighter owner = Fighters[s.Owner], e = Fighters[1 - s.Owner];
                bool hit = e.Alive && (e.Pos - s.Pos).Len < e.Body + ShotRadius;
                bool blocked = !hit && HitsSolid(s.Pos, ShotRadius * 0.6f);
                if (!hit && !blocked && s.Life > 0) continue;

                Shots.RemoveAt(i);
                if (s.Effect == Effect.Fireball)
                {
                    Emit(EventType.Blast, owner, 1.5f, s.Pos, s.Effect);
                    if ((e.Pos - s.Pos).Len < 1.05f + e.Body) Hurt(e, s.Damage, e.Pos);
                }
                else if (hit)
                {
                    if (s.Effect == Effect.None || s.Effect == Effect.TripleShot) owner.WeaponHits++;
                    Hurt(e, s.Damage, e.Pos);
                    if (s.Effect == Effect.FrostBolt) e.Slow = Math.Max(e.Slow, 2.2f);
                }
            }
        }

        void StepZones()
        {
            for (int i = Zones.Count - 1; i >= 0; i--)
            {
                Zone z = Zones[i];
                z.Time -= Tick;
                Fighter owner = Fighters[z.Owner], e = Fighters[1 - z.Owner];
                float d = (e.Pos - z.Pos).Len;
                if (z.Kind == ZoneKind.Snare && e.Alive && d < z.Radius)
                {
                    Hurt(e, z.Damage, e.Pos);
                    e.Root = 1.3f;
                    e.DashTime = 0;
                    Emit(EventType.Snared, e, 0, z.Pos, Effect.Snare);
                    Zones.RemoveAt(i);
                }
                else if (z.Time <= 0)
                {
                    if (z.Kind == ZoneKind.Meteor)
                    {
                        Emit(EventType.Blast, owner, z.Radius, z.Pos, z.Effect);
                        if (e.Alive && d < z.Radius + e.Body * 0.5f) Hurt(e, z.Damage, e.Pos);
                    }
                    Zones.RemoveAt(i);
                }
            }
        }

        void Hurt(Fighter f, float amount, V2 pos)
        {
            if (!f.Alive) return;
            if (f.Shield > 0) amount *= 1 - f.Class.Abilities[2].Power;
            f.Hp = Math.Max(0, f.Hp - amount);
            Emit(EventType.Hit, f, amount, pos, Effect.None);
        }

        // ---- movement and walls ----

        void Move(Fighter f, V2 delta)
        {
            f.Pos += delta;
            PushOut(f, Pillars);
            PushOut(f, Zones);
            float max = StartRadius - f.Body;
            if (f.Pos.Len > max) f.Pos = f.Pos.Norm * max;
        }

        static void PushOut(Fighter f, List<Zone> solids)
        {
            foreach (Zone z in solids)
            {
                if (z.Kind != ZoneKind.Wall) continue;
                V2 d = f.Pos - z.Pos;
                float need = z.Radius + f.Body;
                if (d.Len < need) f.Pos = z.Pos + (d.Len < 1e-3f ? new V2(1, 0) : d.Norm) * need;
            }
        }

        void Separate()
        {
            V2 d = Fighters[1].Pos - Fighters[0].Pos;
            float need = Fighters[0].Body + Fighters[1].Body;
            if (d.Len >= need || !Fighters[0].Alive || !Fighters[1].Alive) return;
            V2 n = d.Len < 1e-3f ? new V2(0, 1) : d.Norm;
            float push = (need - d.Len) / 2;
            Move(Fighters[0], n * -push);
            Move(Fighters[1], n * push);
        }

        public bool HitsSolid(V2 p, float r)
        {
            foreach (Zone z in Pillars) if ((p - z.Pos).Len < z.Radius + r) return true;
            foreach (Zone z in Zones) if (z.Kind == ZoneKind.Wall && (p - z.Pos).Len < z.Radius + r) return true;
            return false;
        }

        public bool CanSee(V2 a, V2 b)
        {
            V2 d = b - a;
            int steps = (int)(d.Len / 0.3f);
            for (int i = 1; i < steps; i++)
                if (HitsSolid(a + d * ((float)i / steps), 0.05f)) return false;
            return true;
        }

        void CheckEnd()
        {
            bool a = Fighters[0].Alive, b = Fighters[1].Alive;
            if (a && b) return;
            Over = true;
            Winner = a ? 0 : b ? 1 : -1;
            foreach (Fighter f in Fighters) if (!f.Alive) Emit(EventType.Death, f, 0, f.Pos, Effect.None);
        }

        void Emit(EventType type, Fighter f, float amount, V2 pos, Effect effect)
        {
            Events.Add(new DuelEvent { Type = type, Fighter = f.Index, Amount = amount, Pos = pos, Effect = effect });
        }
    }
}

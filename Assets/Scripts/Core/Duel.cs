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
        public V2 Move;         // length 0..1
        public int Cast;        // 0 = nothing, 1..3 = spells, 4 = ultimate, 5 = dodge
        public bool HasAim;     // false = aim at the nearest enemy
        public V2 Aim;          // from the caster to the target point, in metres
        public bool Fire, Reload, Swap;
        public V2 Look;         // where the gun points, in metres. Zero = the gun takes the nearest enemy itself
    }

    public enum EventType { Swing, Shoot, Cast, Hit, Heal, Blast, Snared, WallUp, Death, Windup, Interrupt, Phase, Immune, Reflect, Spawn, WallCrash, Status, Reload, Swap, Trap, Arc, Respawn, Capture, Pickup }

    public struct DuelEvent
    {
        public EventType Type;
        public int Fighter;     // who it is about
        public int By;          // who did it, or -1
        public float Amount;
        public V2 Pos;
        public Effect Effect;
    }

    public class Fighter
    {
        public const int Statuses = 16, UltimateSlot = 3, DodgeSlot = 4;
        public int Index, Team;
        public ClassInfo Class;
        public Progress Progress;
        public Loadout Loadout = Loadout.Starter;
        public Power Gear = Power.None;
        public Ability[] Kit;                   // heroes: three spells, ultimate, dodge. Monsters: all their spells
        public float[] Cooldowns, SlotPower;
        public V2 Pos, Facing, DashVel, Vel;
        public float Hp, MaxHp, Mana, MaxMana;
        public float AttackCd, DashTime;
        public readonly float[] Time = new float[Statuses], Mag = new float[Statuses];
        public int CastSlot = -1;               // a spell being prepared, or -1
        public float CastTime, CastTotal;
        public V2 CastAim;
        public bool Moving;
        public Command Input;
        // Guns. Only heroes carry them; monsters strike with their class attack.
        public readonly int[] Arms = { -1, -1 }, Ammo = new int[2];
        public readonly float[] ArmPower = { 1, 1 };
        public int Held, Burst;
        public int Rounds;                      // counts shots and decides their spread, so phone and server agree
        public float GunCd, Reloading, ReloadTotal, Bloom, Spin, Swapping, Trigger, Aiming;
        public V2 Look;
        public float LookFar;
        public bool Hidden;                     // in tall grass, and the other team cannot see it
        public float Calm = 9, Quiet = 9;       // seconds without a wound, seconds without noise
        // The rune trap: the first hit marks one side, a hit from another side closes it.
        public float MarkTime, TrapCd;
        public V2 MarkSide;
        public int MarkBy = -1;
        public int Kills, Deaths, Assists, Traps;
        public float Holding;                   // seconds on a post
        public bool Armed { get { return Arms[0] >= 0; } }
        public GunDef Gun { get { return Guns.Get(Arms[Held]); } }

        public int WeaponHits, SpellCasts, Phase = 1;
        public int Master = -1;                 // who called this helper, or -1
        public float Life;                      // helpers vanish when this runs out; 0 = never
        public float Taken, Dealt, Healed;      // totals for stars and results
        public int Interrupts, SnaresHit;

        internal Ability DashSpell;             // set while a dash can hurt somebody
        internal float DashDamage, Primed, Clock, LinkHeal;      // Primed: seconds of stronger shots after a roll
        internal readonly Dictionary<int, float> HurtBy = new Dictionary<int, float>();
        internal int LastBy = -1;
        internal int LinkTarget = -1, HardCc, DotTicks;
        internal float HardCcReset;
        internal bool StoodUp, Hooked;

        public float Body { get { return Class.Body; } }
        public bool Alive { get { return Hp > 0; } }
        public bool Has(Status s) { return Time[(int)s] > 0; }
        public float Stun { get { return Time[(int)Status.Stun]; } }
        public float Root { get { return Time[(int)Status.Root]; } }
        public float Slow { get { return Time[(int)Status.Slow]; } }
        public float Shield { get { return Time[(int)Status.Shield]; } }
        public bool Casting { get { return CastSlot >= 0; } }
        public bool Dashing { get { return DashTime > 0; } }
        public bool Passive(ClassId c, int n) { return !Class.Monster && Class.Id == c && Loadout.Passive == n; }
        public float WeaponPower { get { return LevelPower * (1 + 0.015f * (Progress.WeaponSkill - Progress.StartSkill)); } }
        public float MagicPower { get { return LevelPower * (1 + 0.015f * (Progress.MagicSkill - Progress.StartSkill)); } }
        float LevelPower { get { return (1 + 0.05f * (Progress.Level - 1)) * Gear.Damage; } }
    }

    // How a hero enters a fight.
    public class Build
    {
        public ClassInfo Class;
        public Progress Progress;
        public Power Gear = Power.None;
        public Loadout Loadout = Loadout.Starter;
        public int[] Ranks = new int[7];        // training rank of the six spells and the ultimate
        public int GunRank, SideRank;           // smithing, missions only

        // The same for everybody: level 10, no gear, no ranks.
        public static Build Fair(ClassId c, Loadout l)
        {
            return new Build { Class = Classes.Get(c), Progress = Progress.Typical(NetConfig.DuelLevel), Loadout = l };
        }
    }

    public class Shot
    {
        public int Id, Owner;
        public Effect Effect;   // None = normal attack
        public V2 Pos, Vel;
        public float Life, Damage, Radius = Duel.ShotRadius;
        public GunDef Gun;      // null = a spell or a monster's shot
        public float Total;     // seconds from muzzle to full range
        internal Ability Spell;
        internal List<int> Pierced;
    }

    public enum ZoneKind { Snare, Meteor, Wall, Hazard, Ring, Lane, Sector, Seal, Thread, Storm, Tornado }

    public class Zone
    {
        public int Id, Owner;
        public ZoneKind Kind;
        public Effect Effect;
        public V2 Pos, Dir;                 // Dir: lanes, ring gaps, sectors and moving zones
        public float Radius, Length;        // Length: lanes; rings use it for the current size
        public float Time, Total;           // seconds left, and at the start
        public float Arm;                   // seconds until it becomes dangerous
        public float Damage;
        public int Team { get; internal set; }
        internal Ability Spell;
        internal float Beat;
        internal int Beats;
        internal ulong Hits;                // fighters already hit by a ring
        public bool Warning { get { return Arm > 0 || Kind == ZoneKind.Meteor || Kind == ZoneKind.Lane; } }
        // 0 = just drawn, 1 = strikes now
        public float Fill { get { return Kind == ZoneKind.Meteor || Kind == ZoneKind.Lane ? 1 - Time / Math.Max(0.01f, Total) : 1; } }
    }

    // One fight. Any number of fighters in two teams; Fighters[0] is the hero (or player A).
    public partial class Duel
    {
        public const float Tick = 1f / 30f;
        public const float StartRadius = 11f, ShotRadius = 0.25f, NoRing = 100000;
        const float ShrinkStart = 25f, ShrinkEnd = 75f, SmallRadius = 3f, CloseEnd = 95f;
        const float Accel = 42f, Brake = 60f;

        public readonly List<Fighter> Fighters = new List<Fighter>();
        public readonly List<Shot> Shots = new List<Shot>();
        public readonly List<Zone> Zones = new List<Zone>();
        public readonly List<Zone> Pillars = new List<Zone>();
        public readonly List<DuelEvent> Events = new List<DuelEvent>();
        public readonly ArenaDef Arena;
        public float Time;
        public float Radius;
        public bool Over;
        public int Winner = -1;          // team, -1 = draw
        public bool AutoEnd = true;      // missions decide for themselves when the fight is over
        int nextId = 1, nextFighter;
        uint rng = 2463534242;
        readonly float ringDelay;

        // An equal duel: no gear, only class, level and skill.
        public Duel(ClassId a, Progress pa, ClassId b, Progress pb)
            : this(new Build { Class = Classes.Get(a), Progress = pa }, new Build { Class = Classes.Get(b), Progress = pb }, Arenas.Court, 0) { }

        public Duel(Build a, Build b, ArenaDef arena, float ringDelay, uint seed = 1)
        {
            Arena = arena;
            this.ringDelay = ringDelay;
            Seed(seed);
            Radius = arena.Radius;
            foreach (Solid s in arena.Solids) Pillars.Add(new Zone { Kind = ZoneKind.Wall, Pos = new V2(s.X, s.Z), Radius = s.R, Owner = -1, Team = -1, Time = 1, Total = 1 });
            if (a == null) return;
            AddHero(a, 0, new V2(0, -7));
            if (b != null) AddHero(b, 1, new V2(0, 7));
        }

        public void Seed(uint seed) { rng = seed * 2654435761u ^ 2463534242u; if (rng == 0) rng = 1; }

        public float Roll()
        {
            rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5;
            return (rng & 0xFFFFFF) / 16777216f;
        }

        public Fighter AddHero(Build b, int team, V2 pos)
        {
            Fighter f = Add(b.Class, b.Progress, b.Gear, team, pos);
            f.Loadout = b.Loadout;
            ClassInfo c = b.Class;
            if (!c.Monster)
            {
                f.Kit = new[] { c.Abilities[b.Loadout.A], c.Abilities[b.Loadout.B], c.Abilities[b.Loadout.C], c.Ultimate, Classes.DodgeRoll };
                f.Cooldowns = new float[5];
                f.Cooldowns[Fighter.UltimateSlot] = c.Ultimate.Cooldown * 0.4f;
                f.SlotPower = new float[5];
                for (int i = 0; i < 3; i++) f.SlotPower[i] = Classes.RankPower(b.Ranks[b.Loadout.Slot(i)]);
                f.SlotPower[3] = Classes.RankPower(b.Ranks[6]);
                f.SlotPower[4] = 1;
                f.Arms[0] = b.Loadout.Gun; f.Arms[1] = b.Loadout.Side;
                f.ArmPower[0] = Guns.RankPower(b.GunRank); f.ArmPower[1] = Guns.RankPower(b.SideRank);
                for (int i = 0; i < 2; i++) f.Ammo[i] = Guns.Get(f.Arms[i]).Magazine;
                f.Look = f.Facing;
            }
            return f;
        }

        public Fighter AddUnit(ClassInfo c, int level, Power power, int team, V2 pos, int master = -1, float life = 0)
        {
            Fighter f = Add(c, Progress.Typical(level), power, team, Free(pos, c.Body));
            f.Master = master;
            f.Life = life;
            Emit(EventType.Spawn, f, 0, f.Pos, Effect.None);
            return f;
        }

        Fighter Add(ClassInfo c, Progress p, Power g, int team, V2 pos)
        {
            g = g.Capped();
            var f = new Fighter { Index = nextFighter++, Team = team, Class = c, Progress = p, Pos = pos, Gear = g, Kit = c.Abilities };
            f.MaxHp = f.Hp = (c.Hp + c.HpPerLevel * (p.Level - 1)) * g.Health;
            f.MaxMana = f.Mana = c.Mana + c.ManaPerLevel * (p.Level - 1);
            f.AttackCd = 0.5f;
            f.Facing = new V2(0, team == 0 ? 1 : -1);
            f.Cooldowns = new float[f.Kit.Length];
            f.SlotPower = new float[f.Kit.Length];
            for (int i = 0; i < f.Kit.Length; i++) { f.SlotPower[i] = 1; f.Cooldowns[i] = c.Monster ? Math.Min(4, 0.8f + i * 0.9f) : 0; }
            Fighters.Add(f);
            return f;
        }

        public Fighter Find(int index)
        {
            foreach (Fighter f in Fighters) if (f.Index == index) return f;
            return null;
        }

        // The nearest living opponent, or a fallen one when nobody is left, or null.
        public Fighter Enemy(Fighter f)
        {
            Fighter best = null;
            float bestScore = float.MaxValue;
            foreach (Fighter e in Fighters)
            {
                if (e.Team == f.Team) continue;
                float s = (e.Pos - f.Pos).Len + (e.Alive ? 0 : 1000) + (e.Hidden ? 100 : 0) + (f.Class.Monster || CanSee(f.Pos, e.Pos) ? 0 : 6);
                if (s < bestScore) { bestScore = s; best = e; }
            }
            return best;
        }

        // The nearest portal that a mission asks the hero to destroy, or null. Portals called by a boss are not meant.
        public Fighter Portal(Fighter f)
        {
            Fighter best = null;
            float bestScore = float.MaxValue;
            foreach (Fighter e in Fighters)
            {
                if (e.Team == f.Team || !e.Alive || e.Class.Brain != Brain.Portal || e.Master >= 0) continue;
                float s = (e.Pos - f.Pos).Len + (CanSee(f.Pos, e.Pos) ? 0 : 6);
                if (s < bestScore) { bestScore = s; best = e; }
            }
            return best;
        }

        bool InReach(Fighter f, Fighter e) { return (e.Pos - f.Pos).Len <= f.Class.AttackRange + e.Body - 0.45f && CanSee(f.Pos, e.Pos); }

        // Advance the whole match by one tick (1/30 s). Same commands in = same match out.
        public void Step(Command c0, Command c1)
        {
            Fighters[0].Input = c0;
            if (Fighters.Count > 1) Fighters[1].Input = c1;
            Step();
        }

        public void Step()
        {
            Events.Clear();
            if (Over) return;
            Time += Tick;
            UpdateRing();
            for (int i = 0; i < Fighters.Count; i++) StepFighter(Fighters[i]);
            Separate();
            StepShots();
            StepZones();
            StepPatches();
            for (int i = Fighters.Count - 1; i > 0; i--)
                if (!Fighters[i].Alive && Fighters[i].Class.Monster && (Fighters[i].Clock -= Tick) < -1.6f) Fighters.RemoveAt(i);
            if (AutoEnd) CheckEnd();
        }

        public void Finish(int winner)
        {
            if (Over) return;
            Over = true;
            Winner = winner;
        }

        public static float RingAt(float t, float start = StartRadius)
        {
            if (t < ShrinkStart) return start;
            if (t < ShrinkEnd) return start + (SmallRadius - start) * (t - ShrinkStart) / (ShrinkEnd - ShrinkStart);
            return Math.Max(0, SmallRadius * (1 - (t - ShrinkEnd) / (CloseEnd - ShrinkEnd)));
        }

        public float RingStart, RingPace = 1;       // rounds start the ring again; big maps close more slowly

        void UpdateRing()
        {
            Radius = RingAt((Time - RingStart - ringDelay) * RingPace, Arena.Radius);
            foreach (Fighter f in Fighters)
            {
                if (!f.Alive || f.Pos.Len <= Radius) continue;
                f.Hp = Math.Max(0, f.Hp - f.MaxHp * 0.07f * Tick);
                if (!f.Alive) Fall(f, null);
            }
        }

        // ---------------- fighters ----------------

        void StepFighter(Fighter f)
        {
            f.Moving = false;
            if (!f.Alive) return;
            ClassInfo k = f.Class;
            Command c = f.Input;

            if (f.Life > 0 && (f.Life -= Tick) <= 0) { f.Hp = 0; Emit(EventType.Death, f, 0, f.Pos, Effect.None); return; }
            float regen = k.ManaRegen * (1 + 0.04f * (f.Progress.Level - 1));
            if (f.Passive(ClassId.Flamecaller, 1)) regen *= 1.35f;
            f.Mana = Math.Min(f.MaxMana, f.Mana + regen * Tick);
            f.AttackCd -= Tick * (1 + f.Gear.Haste);
            float cool = Tick * (1 + f.Gear.Cooldown);
            for (int i = 0; i < f.Cooldowns.Length; i++) f.Cooldowns[i] = Math.Max(0, f.Cooldowns[i] - cool);
            for (int i = 0; i < Fighter.Statuses; i++) f.Time[i] = Math.Max(0, f.Time[i] - Tick);
            f.MarkTime = Math.Max(0, f.MarkTime - Tick);
            f.TrapCd = Math.Max(0, f.TrapCd - Tick);
            f.HardCcReset -= Tick;
            if (f.HardCcReset <= 0) f.HardCc = 0;
            Dots(f);
            if (!f.Alive) return;
            if (k.Boss) CheckPhase(f);
            Helpers(f);
            if (f.Armed) GunClock(f, c);

            if (f.DashTime > 0) { StepDash(f); return; }
            if (f.Stun > 0) { f.Vel = new V2(0, 0); return; }

            V2 move = c.Move;
            if (f.Has(Status.Fear)) { Fighter scare = Enemy(f); if (scare != null) move = (f.Pos - scare.Pos).Norm * 0.8f; }
            StepWalk(f, move);

            if (f.CastSlot >= 0)
            {
                f.CastTime -= Tick;
                if (f.CastTime <= 0) { int slot = f.CastSlot; f.CastSlot = -1; Release(f, slot, f.CastAim, move); }
                return;
            }
            if (c.Cast >= 1 && c.Cast <= f.Kit.Length) StartCast(f, c.Cast - 1, c);
            if (f.CastSlot >= 0 || f.DashTime > 0) return;
            if (f.Armed) StepGun(f, c); else AutoAttack(f);
        }

        void StepWalk(Fighter f, V2 move)
        {
            float len = move.Len;
            V2 want = new V2(0, 0);
            if (len > 0.08f && f.Root <= 0 && !f.Class.Fixed)
            {
                float speed = f.Class.Speed * (1 + f.Gear.Speed);
                if (f.Slow > 0) speed *= 1 - f.Mag[(int)Status.Slow];
                if (f.Has(Status.Haste)) speed *= 1 + f.Mag[(int)Status.Haste];
                if (f.CastSlot >= 0) speed *= f.Class.Monster ? 0.15f : 0.65f;
                if (f.Armed) speed *= f.Gun.Hold * (f.Trigger > 0 ? f.Gun.Walk : 1);
                want = move * (speed * Math.Min(1, len) / len);
                f.Moving = true;
            }
            // Quick start, quicker stop: no sliding feet, no sudden jumps.
            V2 diff = want - f.Vel;
            float most = (f.Moving ? Accel : Brake) * Tick;
            f.Vel = diff.Len <= most ? want : f.Vel + diff.Norm * most;
            if (f.Root > 0) f.Vel = new V2(0, 0);
            if (f.Vel.Len > 0.01f) Move(f, f.Vel * Tick);
            if (len > 0.08f && f.CastSlot < 0 && f.Aiming <= 0) f.Facing = move.Norm;
        }

        void AutoAttack(Fighter f)
        {
            ClassInfo k = f.Class;
            if (f.AttackCd > 0 || k.AttackDamage <= 0 || f.Has(Status.Fear)) return;
            Fighter e = Enemy(f);
            if (e == null || !e.Alive || e.Hidden || !InReach(f, e)) return;
            V2 to = e.Pos - f.Pos;
            f.AttackCd = k.AttackDelay;
            f.Facing = to.Norm;
            float dmg = k.AttackDamage * f.WeaponPower;
            if (k.AttackIsShot)
            {
                Shoot(f, null, to.Norm, 13f, k.AttackRange + 1.5f, dmg);
                Emit(EventType.Shoot, f, 0, f.Pos, Effect.None);
            }
            else
            {
                Emit(EventType.Swing, f, 0, f.Pos, Effect.None);
                WeaponHit(f, e, dmg);
            }
        }

        void WeaponHit(Fighter f, Fighter e, float dmg)
        {
            f.WeaponHits++;
            if (f.Passive(ClassId.Hunter, 2) && f.WeaponHits % 4 == 0) dmg *= 1.6f;
            if (f.Armed) Rune(e, f);
            Hurt(e, dmg, f.Armed ? School.Physical : f.Class.AttackSchool, f);
            if (f.Passive(ClassId.Shaman, 2)) Apply(e, Status.Slow, 0.6f, 0.2f, f);
        }

        void StepDash(Fighter f)
        {
            f.DashTime -= Tick;
            V2 before = f.Pos, step = f.DashVel * Tick;
            Move(f, step);
            bool blocked = (f.Pos - before).Len < step.Len * 0.45f;
            Ability a = f.DashSpell;
            if (a != null && !Replica)
            {
                foreach (Fighter e in Fighters)
                {
                    if (e.Team == f.Team || !e.Alive || (e.Pos - f.Pos).Len > f.Body + e.Body + 0.35f) continue;
                    f.DashTime = 0;
                    f.DashSpell = null;
                    Hurt(e, f.DashDamage, a.School, f);
                    if (a.StatusTime > 0) Apply(e, a.Status, a.StatusTime, a.StatusPower, f);
                    break;
                }
                if (blocked && f.DashSpell != null)
                {
                    f.DashTime = 0;
                    Emit(EventType.WallCrash, f, 0, f.Pos, a.Effect);
                    // A monster that misses its charge into stone is open for a moment.
                    if (f.Class.Monster) { f.Time[(int)Status.Vulnerable] = 3f; f.Mag[(int)Status.Vulnerable] = 0.35f; f.Time[(int)Status.Stun] = 0.9f; }
                }
            }
            if (f.DashTime <= 0) { f.DashSpell = null; f.Vel = new V2(0, 0); f.Hooked = false; }
        }

        void Dash(Fighter f, V2 dir, float speed, float distance, Ability hits = null, float damage = 0)
        {
            f.DashVel = dir * speed;
            f.DashTime = distance / speed;
            f.DashSpell = hits;
            f.DashDamage = damage;
        }

        void Dots(Fighter f)
        {
            if (++f.DotTicks % 15 != 0) return;
            float burn = f.Has(Status.Burn) ? f.Mag[(int)Status.Burn] * 0.5f : 0, poison = f.Has(Status.Poison) ? f.Mag[(int)Status.Poison] * 0.5f : 0;
            if (burn > 0) Hurt(f, burn, School.Fire, null, true);
            if (poison > 0 && f.Alive) Hurt(f, poison, School.Nature, null, true);
        }

        // Totems, healing roots and portals.
        void Helpers(Fighter f)
        {
            Brain b = f.Class.Brain;
            if (b != Brain.Totem && b != Brain.Root && b != Brain.Portal) return;
            f.Clock += Tick;
            if (b == Brain.Totem && f.Clock >= 1)
            {
                f.Clock = 0;
                Fighter m = Find(f.Master);
                float amount = Classes.All[(int)ClassId.Shaman].Abilities[3].Power * (m != null ? m.MagicPower * HealBonus(m) : 1);
                foreach (Fighter o in Fighters) if (o.Team == f.Team && o != f && o.Alive && (o.Pos - f.Pos).Len < 3f) Heal(o, amount, Effect.SpiritTotem);
            }
            else if (b == Brain.Root && f.Clock >= 1)
            {
                f.Clock = 0;
                Fighter m = Find(f.Master);
                if (m != null && m.Alive) Heal(m, m.MaxHp * 0.005f, Effect.HealingRoots);
            }
            else if (b == Brain.Portal && f.Clock >= (f.Master < 0 ? PortalDelay : 7))
            {
                f.Clock = 0;
                if (f.Kit.Length > 0 && (f.Master >= 0 || Crowd(f.Team) < PortalCrowd)) CallUnits(f, f.Kit[0]);
            }
        }

        // Mission portals share one limit. Without it every portal fills the field on its own and the fight never thins out.
        public const float PortalDelay = 11;
        public const int PortalCrowd = 3;
        public int Crowd(int team) { int n = 0; foreach (Fighter f in Fighters) if (f.Team == team && f.Alive && !f.Class.Fixed) n++; return n; }

        static readonly float[] PhaseAt = { 0.7f, 0.35f };

        void CheckPhase(Fighter f)
        {
            int phase = f.Hp > f.MaxHp * PhaseAt[0] ? 1 : f.Hp > f.MaxHp * PhaseAt[1] ? 2 : 3;
            if (phase <= f.Phase) return;       // healing never turns a phase back, and a big hit may skip one
            f.Phase = phase;
            f.CastSlot = -1;
            f.Time[(int)Status.Immune] = 1.2f;
            f.Time[(int)Status.Stun] = 0;
            for (int i = 0; i < f.Cooldowns.Length; i++) f.Cooldowns[i] = Math.Max(f.Cooldowns[i], 1.6f);
            Emit(EventType.Phase, f, phase, f.Pos, Effect.None);
        }

        // ---------------- casting ----------------

        public bool Unlocked(Fighter f, int slot)
        {
            return f.Class.Monster || slot == Fighter.DodgeSlot || f.Kit[slot].Unlock <= f.Progress.Level;
        }

        public bool Ready(Fighter f, int slot)
        {
            return slot >= 0 && slot < f.Kit.Length && f.Alive && f.Stun <= 0 && f.DashTime <= 0 && f.CastSlot < 0 && !f.Has(Status.Fear)
                && (!f.Has(Status.Silence) || slot == Fighter.DodgeSlot && !f.Class.Monster)
                && f.Cooldowns[slot] <= 0 && f.Mana >= f.Kit[slot].Mana && Unlocked(f, slot);
        }

        static bool IsDash(Effect e) { return e == Effect.Charge || e == Effect.Roll || e == Effect.Dodge || e == Effect.CinderStep; }

        // Where a spell goes: the player's own aim, or the nearest enemy.
        public V2 AimOf(Fighter f, Ability a, Command c)
        {
            V2 aim;
            if (c.HasAim && c.Aim.Len > 0.05f) aim = c.Aim;
            else
            {
                Fighter e = Enemy(f);
                aim = e != null && e.Alive && (e.Pos - f.Pos).Len > 0.01f ? e.Pos - f.Pos : f.Facing * Math.Max(1, a.Range * 0.6f);
                if (a.Aim == AimKind.Wall) aim = aim.Norm * Math.Max(1.2f, aim.Len * 0.5f);
            }
            float max = a.Aim == AimKind.Wall ? (c.HasAim ? a.Range : 2.2f) : a.Range;
            if (max > 0 && aim.Len > max) aim = aim.Norm * max;
            return aim;
        }

        void StartCast(Fighter f, int slot, Command c)
        {
            if (!Ready(f, slot)) return;
            Ability a = f.Kit[slot];
            if (IsDash(a.Effect) && f.Root > 0) return;
            if (a.Effect != Effect.Dodge) f.Quiet = 0;
            f.Burst = 0;
            V2 aim = AimOf(f, a, c);
            f.Mana -= a.Mana;
            f.Cooldowns[slot] = a.Cooldown * (a.Effect == Effect.Dodge && f.Passive(ClassId.Hunter, 1) ? 0.7f : 1);
            if (!IsDash(a.Effect)) f.Facing = aim.Norm;
            if (a.Windup > 0)
            {
                f.CastSlot = slot;
                f.CastTime = f.CastTotal = a.Windup;
                f.CastAim = aim;
                Emit(EventType.Windup, f, a.Windup, f.Pos, a.Effect);
            }
            else Release(f, slot, aim, c.Move);
        }

        // Stops a spell that is being prepared. Its cooldown is already spent.
        void Interrupt(Fighter f, Fighter by)
        {
            if (f.CastSlot < 0) return;
            Emit(EventType.Interrupt, f, 0, f.Pos, f.Kit[f.CastSlot].Effect);
            f.CastSlot = -1;
            if (by != null) by.Interrupts++;
        }

        static float HealBonus(Fighter f) { return (1 + f.Gear.Healing) * (f.Passive(ClassId.Shaman, 0) ? 1.18f : 1); }

        void Release(Fighter f, int slot, V2 aim, V2 move)
        {
            Ability a = f.Kit[slot];
            V2 dir = aim.Len > 0.01f ? aim.Norm : f.Facing;
            V2 spot = Inside(f.Pos + aim, 0.4f);
            float dmg = a.Power * (a.Magic ? f.MagicPower : f.WeaponPower) * f.SlotPower[slot];
            Fighter e = Enemy(f);
            if (a.Effect != Effect.Dodge) f.SpellCasts++;
            Emit(EventType.Cast, f, 0, a.Aim == AimKind.Point ? spot : f.Pos, a.Effect);
            if (f.Passive(ClassId.Shaman, 1) && a.Effect != Effect.Dodge) Heal(f, f.MaxHp * 0.03f, Effect.None);

            switch (a.Effect)
            {
                case Effect.Charge:
                    f.Facing = dir;
                    Dash(f, dir, a.Speed, a.Range, a, dmg);
                    break;
                case Effect.Whirl:
                    bool any = false;
                    foreach (Fighter o in Near(f, f.Pos, a.Range)) { Hurt(o, dmg, a.School, f); any = true; }
                    if (any) f.WeaponHits++;
                    break;
                case Effect.ShieldUp:
                    f.Time[(int)Status.Shield] = a.Time > 0 ? a.Time : 2.5f;
                    f.Mag[(int)Status.Shield] = a.Power;
                    break;
                case Effect.TripleShot:
                    int half = a.Count / 2;
                    for (int i = -half; i <= half; i++) Shoot(f, a, dir.Turn(i * 0.17f), a.Speed, a.Range, dmg);
                    break;
                case Effect.Roll:
                case Effect.Dodge:
                    V2 way = move.Len > 0.1f ? move.Norm : a.Effect == Effect.Roll ? dir * -1f : f.Facing;
                    f.Facing = way;
                    Dash(f, way, a.Speed, a.Range);
                    if (a.Effect == Effect.Roll) { f.Primed = 1.5f; if (f.Armed) { f.Ammo[f.Held] = f.Gun.Magazine; f.Reloading = 0; } }
                    else if (f.Passive(ClassId.Hunter, 1)) Apply(f, Status.Haste, 1.2f, 0.25f, f);
                    break;
                case Effect.Snare:
                    AddZone(f, a, ZoneKind.Snare, f.Pos, a.Radius, a.Time, dmg).Arm = 0.35f;
                    break;
                case Effect.SnareField:
                    for (int i = -1; i <= 1; i++) AddZone(f, a, ZoneKind.Snare, Inside(f.Pos + dir.Turn(i * 0.7f) * 2.4f, 0.9f), 0.9f, 9f, dmg).Arm = 0.6f;
                    break;
                case Effect.Fireball:
                case Effect.FrostBolt:
                case Effect.PiercingArrow:
                case Effect.IronHook:
                    for (int i = 0; i < a.Count; i++) Shoot(f, a, dir.Turn((i - (a.Count - 1) / 2f) * 0.22f), a.Speed, a.Range, dmg);
                    break;
                case Effect.Meteor:
                case Effect.SolarCollapse:
                    AddZone(f, a, ZoneKind.Meteor, spot, a.Radius, a.Time, dmg);
                    break;
                case Effect.Slam:
                    AddZone(f, a, ZoneKind.Meteor, f.Pos, a.Range, 0.9f, dmg);
                    f.Time[(int)Status.Root] = Math.Max(f.Root, 0.9f);
                    break;
                case Effect.Citadel:
                    Apply(f, Status.Fortress, a.Time, 0.6f, f);
                    AddZone(f, a, ZoneKind.Meteor, f.Pos, a.Radius, 0.9f, dmg);
                    break;
                case Effect.ArrowVolley:
                    for (int i = 0; i < a.Count; i++) AddZone(f, a, ZoneKind.Meteor, spot, a.Radius, a.Time + 0.55f * i, dmg);
                    break;
                case Effect.MeteorRain:
                    for (int i = 0; i < 4 && e != null; i++)
                        AddZone(f, a, ZoneKind.Meteor, Inside(e.Pos + (i == 0 ? new V2(0, 0) : dir.Turn(i * 2.09f) * 2.7f), 0.5f), 1.5f, 1.0f + 0.25f * i, dmg);
                    break;
                case Effect.RockFall:
                    for (int i = 0; i < a.Count && e != null; i++)
                        AddZone(f, a, ZoneKind.Meteor, Inside(e.Pos + new V2(1, 0).Turn(Roll() * 6.28f) * (i * 0.9f), 0.5f), a.Radius, 0.9f + 0.3f * i, dmg);
                    break;
                case Effect.IceSpikes:
                    for (int i = 0; i < a.Count; i++) AddZone(f, a, ZoneKind.Meteor, f.Pos + dir * (1.7f + i * 1.45f), a.Radius, 0.55f + 0.14f * i, dmg);
                    break;
                case Effect.IceBurst:
                    for (int i = 0; i < a.Count; i++) AddZone(f, a, ZoneKind.Meteor, Inside(new V2(0, 1).Turn(i * 6.283f / a.Count + Time) * (Arena.Radius * 0.55f), 0.5f), a.Radius, 1.2f + 0.35f * i, dmg);
                    break;
                case Effect.FalconDive:
                case Effect.VoidLance:
                    Lane(f, a, f.Pos, dir, a.Range, a.Radius, a.Time, dmg);
                    break;
                case Effect.RuneWall:
                    V2 mid = f.Pos + (aim.Len < 1.2f ? dir * 1.2f : aim);
                    for (int i = -2; i <= 2; i++)
                    {
                        V2 at = mid + dir.Side * (i * 0.85f);
                        if (!Occupied(at, 0.45f)) AddZone(f, a, ZoneKind.Wall, at, 0.5f, a.Power, 0);
                    }
                    Emit(EventType.WallUp, f, 0, mid, a.Effect);
                    break;
                case Effect.FireBarrier:
                    for (int i = 0; i < 7; i++)
                    {
                        V2 at = f.Pos + dir.Turn(0.45f + i * 0.76f) * 2.3f;
                        if (!Occupied(at, 0.45f)) AddZone(f, a, ZoneKind.Wall, at, 0.5f, a.Time, 0);
                    }
                    Emit(EventType.WallUp, f, 0, f.Pos, a.Effect);
                    break;
                case Effect.Heal:
                    Heal(f, f.Class.Boss ? f.MaxHp * a.Power / 100 : dmg * HealBonus(f), a.Effect);
                    break;
                case Effect.MendAlly:
                    Fighter hurt = null;
                    foreach (Fighter o in Fighters) if (o.Team == f.Team && o.Alive && !o.Class.Fixed && (hurt == null || o.Hp / o.MaxHp < hurt.Hp / hurt.MaxHp)) hurt = o;
                    if (hurt != null) Heal(hurt, dmg, a.Effect);
                    break;
                case Effect.Gust:
                    foreach (Fighter o in Near(f, f.Pos, a.Range))
                    {
                        if (V2.Dot((o.Pos - f.Pos).Norm, dir) < 0.35f || !CanSee(f.Pos, o.Pos)) continue;
                        Hurt(o, dmg, a.School, f);
                        Knock(o, (o.Pos - f.Pos).Norm, 15f, 0.27f, f);
                    }
                    break;
                case Effect.ShieldBash:
                    foreach (Fighter o in Near(f, f.Pos, a.Range))
                    {
                        if (V2.Dot((o.Pos - f.Pos).Norm, dir) < 0.4f) continue;
                        bool caught = o.Casting;
                        Interrupt(o, f);
                        Hurt(o, dmg, a.School, f);
                        Apply(o, a.Status, a.StatusTime, 0, f);
                        if (caught) Apply(o, Status.Stun, 0.6f, 0, f);
                    }
                    break;
                case Effect.Counterguard:
                    f.Time[(int)Status.Reflect] = a.Time;
                    f.Mag[(int)Status.Reflect] = a.Power;
                    break;
                case Effect.HuntersMark:
                case Effect.SpiritLink:
                    Fighter t = Nearest(f, spot, 3.5f) ?? e;
                    if (t == null || !t.Alive || (t.Pos - f.Pos).Len > a.Range + 1) break;
                    Apply(t, a.Status, a.StatusTime, a.StatusPower, f);
                    if (a.Effect == Effect.SpiritLink) { f.LinkTarget = t.Index; f.LinkHeal = f.MaxHp * 0.25f; }
                    break;
                case Effect.CinderStep:
                    for (int i = 0; i < 4; i++) Pool(f, a, Inside(f.Pos + dir * (i * a.Range / 3.6f), 0.3f), a.Radius, a.Time, dmg, 0.3f);
                    f.Facing = dir;
                    Dash(f, dir, a.Speed, a.Range);
                    break;
                case Effect.FlameFan:
                    foreach (Fighter o in Near(f, f.Pos, a.Range))
                    {
                        if (V2.Dot((o.Pos - f.Pos).Norm, dir) < (float)Math.Cos(a.Radius) || !CanSee(f.Pos, o.Pos)) continue;
                        Hurt(o, dmg, a.School, f);
                        Apply(o, a.Status, a.StatusTime, a.StatusPower * f.MagicPower, f);
                        Knock(o, (o.Pos - f.Pos).Norm, 10f, 0.16f, f);
                    }
                    Kindle(f, f.Pos + dir * 2f, 1.6f);
                    break;
                case Effect.EmberSeal:
                    AddZone(f, a, ZoneKind.Seal, spot, a.Radius, a.Time, dmg).Arm = 0.4f;
                    break;
                case Effect.SpiritTotem:
                    RemoveHelpers(f, Brain.Totem);
                    AddUnit(Units.Totem, f.Progress.Level, new Power(1, 1), f.Team, spot, f.Index, a.Time);
                    break;
                case Effect.StormThread:
                    AddZone(f, a, ZoneKind.Thread, spot, a.Radius, a.Time, dmg).Arm = 0.4f;
                    break;
                case Effect.AncestralStorm:
                    AddZone(f, a, ZoneKind.Storm, spot, a.Radius, a.Time, dmg).Arm = 0.5f;
                    break;
                case Effect.Shockwave:
                    Zone ring = AddZone(f, a, ZoneKind.Ring, f.Pos, a.Range, a.Time, dmg);
                    ring.Length = 0.6f;
                    ring.Dir = new V2(0, 1).Turn(Roll() * 6.28f);
                    break;
                case Effect.FireTornado:
                    Zone storm = AddZone(f, a, ZoneKind.Tornado, f.Pos + dir * 1.5f, a.Radius, a.Time, dmg);
                    storm.Arm = 0.4f;
                    storm.Dir = dir;
                    break;
                case Effect.BurnGround:
                case Effect.PoisonPool:
                    if (CountZones(f, a.Effect) < 6 && e != null) Pool(f, a, e.Pos, a.Radius, a.Time, dmg, 0.9f);
                    break;
                case Effect.BreakFloor:
                    if (CountZones(f, a.Effect) < 5) Pool(f, a, new V2(0, 1).Turn(Roll() * 6.28f) * (Arena.Radius - 2.2f), a.Radius, a.Time, dmg, 1.6f);
                    break;
                case Effect.ToxicBurst:
                    for (int i = Zones.Count - 1; i >= 0; i--)
                    {
                        Zone z = Zones[i];
                        if (z.Owner != f.Index || z.Kind != ZoneKind.Hazard || z.Effect != Effect.PoisonPool) continue;
                        Zones.RemoveAt(i);
                        AddZone(f, a, ZoneKind.Meteor, z.Pos, z.Radius + 0.6f, 1.1f, dmg);
                    }
                    break;
                case Effect.FlameSectors:
                    Zone sec = AddZone(f, a, ZoneKind.Sector, f.Pos, a.Range, a.Time, dmg);
                    sec.Arm = 1.3f;
                    sec.Dir = dir.Turn(0.5f);
                    break;
                case Effect.Teleport:
                    if (e != null) f.Pos = Free(Inside(e.Pos + (f.Pos - e.Pos).Norm.Turn(Roll() * 3 - 1.5f) * a.Range, 1), f.Body);
                    break;
                case Effect.Ambush:
                    if (e == null || !e.Alive) break;
                    f.Pos = Free(e.Pos - e.Facing * (e.Body + f.Body + 0.3f), f.Body);
                    f.Facing = (e.Pos - f.Pos).Norm;
                    AddZone(f, a, ZoneKind.Meteor, f.Pos + f.Facing * 0.9f, a.Radius, 0.45f, dmg);
                    break;
                case Effect.Summon:
                case Effect.IceClones:
                case Effect.HealingRoots:
                case Effect.Portal:
                    CallUnits(f, a);
                    break;
            }
        }

        void CallUnits(Fighter f, Ability a)
        {
            int alive = 0;
            foreach (Fighter o in Fighters) if (o.Alive && o.Master == f.Index && o.Class == a.Unit) alive++;
            for (int i = 0; i < a.Count && alive < a.Count + 1; i++, alive++)
            {
                V2 at = f.Pos + f.Facing.Turn(1.2f + i * 2.1f + Roll() * 0.5f) * Math.Max(1.6f, a.Range);
                AddUnit(a.Unit, f.Progress.Level, new Power(a.Power, Math.Min(1, f.Gear.Damage)), f.Team, Inside(at, 1), f.Index, a.Time);
            }
        }

        void RemoveHelpers(Fighter f, Brain b)
        {
            foreach (Fighter o in Fighters) if (o.Alive && o.Master == f.Index && o.Class.Brain == b) { o.Hp = 0; Emit(EventType.Death, o, 0, o.Pos, Effect.None); }
        }

        int CountZones(Fighter f, Effect e) { int n = 0; foreach (Zone z in Zones) if (z.Owner == f.Index && z.Effect == e) n++; return n; }

        // ---------------- shots and zones ----------------

        void Shoot(Fighter f, Ability a, V2 dir, float speed, float range, float damage)
        {
            Shots.Add(new Shot
            {
                Id = nextId++, Owner = f.Index, Spell = a, Effect = a == null ? Effect.None : a.Effect, Pos = f.Pos + dir * 0.5f, Vel = dir * speed,
                Life = range / speed, Damage = damage, Pierced = a != null && a.Effect == Effect.PiercingArrow ? new List<int>() : null
            });
        }

        Zone AddZone(Fighter f, Ability a, ZoneKind kind, V2 pos, float radius, float time, float damage)
        {
            var z = new Zone { Id = nextId++, Owner = f.Index, Team = f.Team, Kind = kind, Effect = a.Effect, Spell = a, Pos = pos, Radius = radius, Time = time, Total = time, Damage = damage };
            Zones.Add(z);
            return z;
        }

        void Pool(Fighter f, Ability a, V2 pos, float radius, float time, float dmg, float arm)
        {
            Zone z = AddZone(f, a, ZoneKind.Hazard, pos, radius, time + arm, dmg);
            z.Arm = arm;
        }

        void Lane(Fighter f, Ability a, V2 pos, V2 dir, float length, float width, float delay, float dmg)
        {
            Zone z = AddZone(f, a, ZoneKind.Lane, pos, width, delay, dmg);
            z.Dir = dir;
            z.Length = length;
        }

        // Fast bullets cross more than a metre per tick, so the whole way is tested and not only its end.
        void StepShots()
        {
            for (int i = Shots.Count - 1; i >= 0; i--)
            {
                if (i >= Shots.Count) continue;
                Shot s = Shots[i];
                Fighter owner = Find(s.Owner), hit = null;
                if (owner == null) { Shots.RemoveAt(i); continue; }
                V2 from = s.Pos, way = s.Vel * Tick;
                float len = Math.Max(1e-4f, way.Len), free = 1, best = 2;
                int parts = Math.Max(1, (int)Math.Ceiling(len / 0.35f));
                bool blocked = false;
                for (int n = 1; n <= parts; n++) if (HitsSolid(from + way * ((float)n / parts), ShotRadius * 0.6f)) { blocked = true; free = (n - 0.5f) / parts; break; }
                for (int k = 0; k < Fighters.Count; k++)
                {
                    Fighter e = Fighters[k];
                    if (e.Team == owner.Team || !e.Alive || s.Pierced != null && s.Pierced.Contains(e.Index)) continue;
                    float t = Math.Max(0, Math.Min(free, V2.Dot(e.Pos - from, way) / (len * len)));
                    if ((from + way * t - e.Pos).Len >= e.Body + s.Radius) continue;
                    if (s.Pierced == null) { if (t < best) { best = t; hit = e; } continue; }
                    s.Pierced.Add(e.Index);
                    if (s.Gun != null) { GunHit(owner, e, s, s.Pierced.Count > 1 ? 0.7f : 1); continue; }
                    owner.WeaponHits++;
                    if (owner.Armed) Rune(e, owner);
                    Hurt(e, s.Damage, School.Physical, owner, false, 0.5f);
                }
                s.Pos = from + way * (hit != null ? best : free);
                s.Life -= Tick;
                if (hit == null && !blocked && s.Life > 0) continue;
                Shots.Remove(s);
                Land(s, owner, hit);
            }
        }

        void Land(Shot s, Fighter owner, Fighter hit)
        {
            Ability a = s.Spell;
            if (Replica) return;
            if (s.Gun != null) { if (hit != null) GunHit(owner, hit, s, 1); return; }
            if (s.Effect == Effect.Fireball)
            {
                Emit(EventType.Blast, owner, 1.5f, s.Pos, s.Effect);
                Blast(owner, a, s.Pos, a.Radius, s.Damage);
                Kindle(owner, s.Pos, a.Radius);
                return;
            }
            if (hit == null) return;
            if (a == null)
            {
                float far = owner.Passive(ClassId.Hunter, 0) && (hit.Pos - owner.Pos).Len > 5 ? 1.12f : 1;
                WeaponHit(owner, hit, s.Damage * far);
                return;
            }
            if (a.Effect == Effect.TripleShot) owner.WeaponHits++;
            if (owner.Armed) Rune(hit, owner);
            Hurt(hit, s.Damage, a.School, owner);
            if (a.StatusTime > 0) Apply(hit, a.Status, a.StatusTime, a.StatusPower, owner);
            if (a.Effect == Effect.IronHook)
            {
                // Heavy enemies do not move, so the hook pulls the guardian instead.
                Fighter pulled = hit.Class.Boss || hit.Class.Fixed ? owner : hit, other = pulled == hit ? owner : hit;
                V2 way = other.Pos - pulled.Pos;
                float gap = way.Len - pulled.Body - other.Body - 0.3f;
                if (gap > 0.2f && pulled.Alive) { if (pulled == hit) Interrupt(hit, owner); Dash(pulled, way.Norm, 16f, gap); pulled.Hooked = true; }
            }
        }

        // Everybody of the other team inside a circle is hurt once.
        void Blast(Fighter owner, Ability a, V2 pos, float radius, float damage)
        {
            for (int i = 0; i < Fighters.Count; i++)
            {
                Fighter e = Fighters[i];
                if (e.Team == owner.Team || !e.Alive) continue;
                float edge = a.Effect == Effect.Fireball ? e.Body : e.Body * 0.5f;
                if ((e.Pos - pos).Len >= radius + edge) continue;
                Hurt(e, damage, a.School, owner);
                if (a.StatusTime > 0) Apply(e, a.Status, a.StatusTime, a.StatusPower, owner);
                if (a.Effect == Effect.Citadel) Knock(e, (e.Pos - pos).Norm, 14f, 0.25f, owner);
            }
        }

        // Fire spells set off the caster's own Ember Seals.
        void Kindle(Fighter owner, V2 pos, float radius)
        {
            for (int i = Zones.Count - 1; i >= 0; i--)
            {
                Zone z = i < Zones.Count ? Zones[i] : null;
                if (z == null || z.Kind != ZoneKind.Seal || z.Owner != owner.Index || z.Arm > 0 || (z.Pos - pos).Len > z.Radius + radius) continue;
                Zones.RemoveAt(i);
                Emit(EventType.Blast, owner, z.Radius, z.Pos, z.Effect);
                Blast(owner, z.Spell, z.Pos, z.Radius, z.Damage);
            }
        }

        void StepZones()
        {
            for (int i = Zones.Count - 1; i >= 0; i--)
            {
                if (i >= Zones.Count) continue;
                Zone z = Zones[i];
                z.Time -= Tick;
                z.Arm = Math.Max(0, z.Arm - Tick);
                Fighter owner = Find(z.Owner);
                if (owner == null || (!owner.Alive && owner.Class.Monster)) { Zones.RemoveAt(i); continue; }
                if (z.Arm <= 0) Act(z, owner);
                if (z.Time > 0 || !Zones.Contains(z)) continue;
                Zones.Remove(z);
                if (z.Kind == ZoneKind.Meteor)
                {
                    Emit(EventType.Blast, owner, z.Radius, z.Pos, z.Effect);
                    Blast(owner, z.Spell, z.Pos, z.Radius, z.Damage);
                    if (z.Spell.School == School.Fire) Kindle(owner, z.Pos, z.Radius);
                }
                else if (z.Kind == ZoneKind.Lane)
                {
                    Emit(EventType.Blast, owner, z.Radius, z.Pos + z.Dir * (z.Length * 0.5f), z.Effect);
                    for (int n = 0; n < Fighters.Count; n++)
                    {
                        Fighter e = Fighters[n];
                        if (e.Team == z.Team || !e.Alive || !InLane(z, e.Pos, e.Body * 0.5f)) continue;
                        Hurt(e, z.Damage * (e.Has(Status.Marked) ? 1.25f : 1), z.Spell.School, owner);
                    }
                }
            }
        }

        public static bool InLane(Zone z, V2 p, float extra)
        {
            V2 d = p - z.Pos;
            float along = V2.Dot(d, z.Dir), side = Math.Abs(V2.Dot(d, z.Dir.Side));
            return along > -extra && along < z.Length + extra && side < z.Radius + extra;
        }

        // Three burning wedges with three clear lanes between them.
        public static bool InSector(Zone z, V2 p)
        {
            V2 d = p - z.Pos;
            if (d.Len > z.Radius || d.Len < 0.6f) return false;
            double a = Math.Atan2(V2.Dot(d, z.Dir.Side), V2.Dot(d, z.Dir));
            if (a < 0) a += Math.PI * 2;
            return a % (Math.PI * 2 / 3) < 0.9;
        }

        // A ring has three gaps to walk through.
        public static bool InRingGap(Zone z, V2 p)
        {
            V2 d = (p - z.Pos).Norm;
            for (int i = 0; i < 3; i++) if (V2.Dot(d, z.Dir.Turn(i * 2.094f)) > 0.93f) return true;
            return false;
        }

        void Act(Zone z, Fighter owner)
        {
            z.Beat += Tick;
            switch (z.Kind)
            {
                case ZoneKind.Snare:
                    foreach (Fighter e in Fighters)
                    {
                        if (e.Team == z.Team || !e.Alive || e.Class.Fixed || (e.Pos - z.Pos).Len >= z.Radius) continue;
                        Hurt(e, z.Damage, School.Physical, owner);
                        e.DashTime = 0;
                        e.SnaresHit++;
                        Apply(e, Status.Root, 1.3f, 0, owner);
                        Emit(EventType.Snared, e, 0, z.Pos, Effect.Snare);
                        Zones.Remove(z);
                        return;
                    }
                    break;
                case ZoneKind.Meteor:
                    if (z.Effect == Effect.SolarCollapse)
                        foreach (Fighter e in Fighters)
                            if (e.Team != z.Team && e.Alive && !e.Class.Fixed && !e.Class.Boss && e.DashTime <= 0 && (e.Pos - z.Pos).Len < z.Radius + 1.5f && (e.Pos - z.Pos).Len > 0.4f)
                                Move(e, (z.Pos - e.Pos).Norm * (1.5f * Tick));
                    break;
                case ZoneKind.Hazard:
                    if (z.Beat < 0.5f) break;
                    z.Beat = 0;
                    for (int i = 0; i < Fighters.Count; i++)
                    {
                        Fighter e = Fighters[i];
                        if (e.Team == z.Team || !e.Alive || e.Class.Fixed || (e.Pos - z.Pos).Len >= z.Radius + e.Body * 0.3f) continue;
                        Hurt(e, z.Damage * 0.5f, z.Spell.School, owner, true);
                        if (z.Spell.StatusTime > 0) Apply(e, z.Spell.Status, z.Spell.StatusTime, z.Spell.StatusPower, owner);
                    }
                    if (z.Spell.School == School.Fire && z.Effect == Effect.CinderStep) Kindle(owner, z.Pos, 0.2f);
                    break;
                case ZoneKind.Ring:
                    z.Length = z.Radius * (1 - z.Time / z.Total);
                    for (int i = 0; i < Fighters.Count; i++)
                    {
                        Fighter e = Fighters[i];
                        ulong bit = 1UL << (e.Index & 63);
                        if (e.Team == z.Team || !e.Alive || (z.Hits & bit) != 0 || Math.Abs((e.Pos - z.Pos).Len - z.Length) > 0.3f + e.Body * 0.4f) continue;
                        if (e.DashTime > 0 || InRingGap(z, e.Pos)) continue;       // dodge through it or use a gap
                        z.Hits |= bit;
                        Hurt(e, z.Damage, z.Spell.School, owner);
                        Knock(e, (e.Pos - z.Pos).Norm, 9f, 0.15f, owner);
                    }
                    break;
                case ZoneKind.Sector:
                    z.Dir = z.Dir.Turn(0.55f * Tick);
                    if (z.Beat < 0.5f) break;
                    z.Beat = 0;
                    for (int i = 0; i < Fighters.Count; i++)
                        if (Fighters[i].Team != z.Team && Fighters[i].Alive && InSector(z, Fighters[i].Pos)) Hurt(Fighters[i], z.Damage * 0.5f, z.Spell.School, owner);
                    break;
                case ZoneKind.Tornado:
                    Fighter prey = Enemy(owner);
                    if (prey != null) z.Dir = (z.Dir + (prey.Pos - z.Pos).Norm * (0.9f * Tick)).Norm;     // turns slowly, so you can sidestep it
                    z.Pos += z.Dir * (3.1f * Tick);
                    if (z.Beat < 0.4f) break;
                    z.Beat = 0;
                    foreach (Fighter e in Near(owner, z.Pos, z.Radius)) Hurt(e, z.Damage * 0.4f, z.Spell.School, owner);
                    break;
                case ZoneKind.Thread:
                    if (z.Beat < 0.5f) break;
                    z.Beat = 0;
                    Fighter near = Nearest(owner, z.Pos, z.Radius);
                    if (near == null) break;
                    Hurt(near, z.Damage, z.Spell.School, owner);
                    Emit(EventType.Blast, near, 0.5f, near.Pos, z.Effect);
                    break;
                case ZoneKind.Storm:
                    if (z.Beat < 0.75f) break;
                    z.Beat = 0;
                    z.Beats++;
                    bool strike = z.Beats % 2 == 0;
                    Emit(EventType.Blast, owner, strike ? z.Radius : -z.Radius, z.Pos, z.Effect);      // minus = the healing beat
                    if (strike) foreach (Fighter e in Near(owner, z.Pos, z.Radius)) Hurt(e, z.Damage, z.Spell.School, owner);
                    else foreach (Fighter o in Fighters) if (o.Team == z.Team && o.Alive && !o.Class.Fixed && (o.Pos - z.Pos).Len < z.Radius) Heal(o, z.Damage * 0.7f * HealBonus(owner), z.Effect);
                    break;
            }
        }

        float patchBeat;
        void StepPatches()
        {
            if (Arena.Patches.Length == 0) return;
            patchBeat += Tick;
            if (patchBeat < 0.5f) return;
            patchBeat = 0;
            foreach (Patch p in Arena.Patches)
                for (int i = 0; i < Fighters.Count; i++)
                {
                    Fighter f = Fighters[i];
                    if (!f.Alive || f.Class.Fixed || f.Class.Boss || f.DashTime > 0 || (f.Pos - new V2(p.X, p.Z)).Len > p.R) continue;
                    // Lava knows no sides, but monsters live here and barely feel it.
                    float scale = (1 + 0.05f * (f.Progress.Level - 1)) * (f.Class.Monster ? 0.25f : 1);
                    if (p.Damage > 0) Hurt(f, p.Damage * 0.5f * scale, p.School, null, true);
                    if (p.StatusTime > 0) Apply(f, p.Status, p.StatusTime, p.Status == Status.Slow ? p.StatusPower : p.StatusPower * scale, null);
                }
        }

        // ---------------- damage, healing and status ----------------

        List<Fighter> Near(Fighter f, V2 pos, float radius)
        {
            var found = new List<Fighter>();
            foreach (Fighter e in Fighters) if (e.Team != f.Team && e.Alive && (e.Pos - pos).Len <= radius + e.Body - 0.45f) found.Add(e);
            return found;
        }

        Fighter Nearest(Fighter f, V2 pos, float radius)
        {
            Fighter best = null;
            foreach (Fighter e in Fighters)
                if (e.Team != f.Team && e.Alive && (e.Pos - pos).Len < radius && (best == null || (e.Pos - pos).Len < (best.Pos - pos).Len)) best = e;
            return best;
        }

        // Every wound in the game goes through here. quiet = damage over time, which is never reflected or critical.
        public void Hurt(Fighter f, float amount, School school, Fighter by, bool quiet = false, float pierce = 0)
        {
            if (!f.Alive || amount <= 0 || Replica) return;
            if (f.Has(Status.Immune)) { if (!quiet) Emit(EventType.Immune, f, 0, f.Pos, Effect.None); return; }

            if (by != null)
            {
                if (by.Passive(ClassId.Guardian, 1) && by.Hp < by.MaxHp * 0.5f) amount *= 1.18f;
                if (by.Passive(ClassId.Flamecaller, 2) && f.Has(Status.Burn)) amount *= 1.14f;
                if (!quiet && by.Gear.Crit > 0 && Roll() < by.Gear.Crit) amount *= 1.5f + by.Gear.CritDamage;
            }
            if (f.Has(Status.Vulnerable)) amount *= 1 + f.Mag[(int)Status.Vulnerable];
            if (f.Has(Status.Marked)) amount *= 1 + f.Mag[(int)Status.Marked];

            if (f.Has(Status.Reflect) && by != null && !quiet)
            {
                float back = f.Mag[(int)Status.Reflect];
                f.Time[(int)Status.Reflect] = 0;
                Emit(EventType.Reflect, f, amount * back, f.Pos, Effect.Counterguard);
                float returned = Math.Min(amount * back, by.MaxHp * 0.2f);
                amount *= 1 - back;
                Hurt(by, returned, school, f, true);
                if ((by.Pos - f.Pos).Len < 3) Apply(by, Status.Stun, 0.5f, 0, f);
            }
            // A shield covers the front and the sides. Whoever gets behind it hits in full.
            if (f.Shield > 0 && (by == null || V2.Dot((by.Pos - f.Pos).Norm, f.Facing) > -0.35f)) amount *= 1 - f.Mag[(int)Status.Shield] * (1 - pierce);
            if (f.Has(Status.Fortress)) amount *= 1 - f.Mag[(int)Status.Fortress] * (1 - pierce);
            float armor = school == School.Physical ? f.Class.Armor : f.Class.Resist[(int)school] + f.Gear.Resist;
            amount *= 1 - Math.Min(0.75f, Math.Max(-0.5f, armor));
            amount *= 1 - f.Gear.Armor;
            if (f.Passive(ClassId.Guardian, 0)) amount *= 0.9f;

            f.Hp -= amount;
            f.Taken += amount;
            f.Calm = f.Quiet = 0;
            if (by != null)
            {
                by.Dealt += amount;
                if (by.Team != f.Team) { f.HurtBy[by.Index] = Time; f.LastBy = by.Index; }
                if (by.LinkTarget == f.Index && f.Has(Status.Link))
                {
                    if ((by.Pos - f.Pos).Len > 8.5f) { f.Time[(int)Status.Link] = 0; by.LinkTarget = -1; }
                    else if (by.LinkHeal > 0) { float h = Math.Min(by.LinkHeal, amount * 0.35f); by.LinkHeal -= h; Heal(by, h, Effect.SpiritLink); }
                }
                if (!quiet && school == School.Fire && by.Passive(ClassId.Flamecaller, 0)) Apply(f, Status.Burn, 2.5f, 2.2f * by.MagicPower, by);
            }
            if (f.Hp <= 0 && f.Passive(ClassId.Guardian, 2) && !f.StoodUp)
            {
                f.StoodUp = true;
                f.Hp = 1;
                f.Time[(int)Status.Shield] = 2.5f;
                f.Mag[(int)Status.Shield] = 0.75f;
            }
            f.Hp = Math.Max(0, f.Hp);
            Emit(EventType.Hit, f, amount, f.Pos, by != null && by.CastSlot >= 0 ? by.Kit[by.CastSlot].Effect : Effect.None, by != null ? by.Index : -1);
            if (f.Hp <= 0) Fall(f, by);
        }

        void Fall(Fighter f, Fighter by)
        {
            f.Hp = 0;
            f.Clock = 0;
            f.CastSlot = -1;
            f.DashTime = 0;
            // Burning to death still counts for whoever lit the fire.
            float when;
            if (by == null && f.LastBy >= 0 && f.HurtBy.TryGetValue(f.LastBy, out when) && Time - when < 6) by = Find(f.LastBy);
            Fighter owner = by != null && by.Master >= 0 ? Find(by.Master) ?? by : by;
            if (owner != null && !f.Class.Fixed)
            {
                if (owner.Team != f.Team) owner.Kills++;
                foreach (KeyValuePair<int, float> h in f.HurtBy)
                {
                    Fighter a = h.Key == owner.Index || Time - h.Value > 6 ? null : Find(h.Key);
                    if (a != null && a.Team == owner.Team) a.Assists++;
                }
            }
            f.Deaths++;
            f.HurtBy.Clear();
            f.LastBy = -1;
            f.MarkTime = 0;
            Emit(EventType.Death, f, 0, f.Pos, Effect.None, owner != null ? owner.Index : -1);
        }

        void Heal(Fighter f, float amount, Effect e)
        {
            if (!f.Alive || Replica) return;
            if (f.Has(Status.HealCut)) amount *= 1 - f.Mag[(int)Status.HealCut];
            amount = Math.Min(amount, f.MaxHp - f.Hp);
            if (amount <= 0) return;
            f.Hp += amount;
            f.Healed += amount;
            if (amount >= 1) Emit(EventType.Heal, f, amount, f.Pos, e);
        }

        static bool IsHard(Status s) { return s == Status.Stun || s == Status.Root || s == Status.Fear || s == Status.Silence; }

        // Holding effects get shorter when repeated (full, half, quarter, none) until 8 calm seconds pass.
        // That makes endless stun chains impossible for everybody.
        public void Apply(Fighter f, Status s, float time, float power, Fighter by)
        {
            if (!f.Alive || time <= 0 || Replica) return;
            if (f.Has(Status.Immune) && by != null && by.Team != f.Team) return;
            if (IsHard(s))
            {
                if (f.Class.Fixed) return;
                if (f.Class.Boss) time *= 0.35f;
                time *= f.HardCc == 0 ? 1 : f.HardCc == 1 ? 0.5f : f.HardCc == 2 ? 0.25f : 0;
                if (time <= 0) return;
                f.HardCc++;
                f.HardCcReset = 8;
                if (s != Status.Root) Interrupt(f, by);
                if (s != Status.Silence && s != Status.Root) f.DashTime = 0;
            }
            if (f.Class.Boss && s == Status.Slow) power *= 0.5f;
            int i = (int)s;
            f.Mag[i] = f.Time[i] > 0 ? Math.Max(f.Mag[i], power) : power;
            f.Time[i] = Math.Max(f.Time[i], time);
            Emit(EventType.Status, f, i, f.Pos, Effect.None);
        }

        void Knock(Fighter f, V2 dir, float speed, float time, Fighter by)
        {
            if (!f.Alive || f.Class.Fixed || f.Class.Boss || f.Has(Status.Fortress) || f.Has(Status.Immune) || Replica) return;
            Interrupt(f, by);
            f.DashVel = dir * speed;
            f.DashTime = time;
            f.DashSpell = null;
        }

        // ---------------- movement and walls ----------------

        V2 Inside(V2 p, float margin) { return Arena.Inside(p, margin); }

        bool Occupied(V2 p, float r)
        {
            foreach (Fighter f in Fighters) if (f.Alive && (f.Pos - p).Len < f.Body + r - 0.1f) return true;
            return Arena.Map.Hits(p, 0.05f, false) || !Arena.Contains(p);
        }

        // The closest free place to p.
        public V2 Free(V2 p, float body)
        {
            p = Inside(p, body);
            for (int i = 0; i < 48; i++)
            {
                V2 q = i == 0 ? p : Inside(p + new V2(0.5f + 0.25f * (i / 6), 0).Turn(i * 1.05f), body);
                if (!Blocked(q, body)) return q;
            }
            return p;
        }

        void Move(Fighter f, V2 delta)
        {
            if (f.Class.Fixed) return;
            // Small steps, so a fast dash never jumps through a wall.
            int steps = Math.Max(1, (int)Math.Ceiling(delta.Len / 0.3f));
            for (int i = 0; i < steps; i++)
            {
                f.Pos = Arena.Map.Push(f.Pos + delta * (1f / steps), f.Body);
                PushOut(f, Zones);
                f.Pos = Inside(f.Pos, f.Body);
            }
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
            for (int a = 0; a < Fighters.Count; a++)
                for (int b = a + 1; b < Fighters.Count; b++)
                {
                    Fighter f = Fighters[a], g = Fighters[b];
                    if (!f.Alive || !g.Alive) continue;
                    V2 d = g.Pos - f.Pos;
                    float need = f.Body + g.Body;
                    if (d.Len >= need) continue;
                    V2 n = d.Len < 1e-3f ? new V2(0, 1) : d.Norm;
                    float push = need - d.Len;
                    if (f.Class.Fixed) Move(g, n * push);
                    else if (g.Class.Fixed) Move(f, n * -push);
                    else { Move(f, n * (-push / 2)); Move(g, n * (push / 2)); }
                }
        }

        bool WallZone(V2 p, float r)
        {
            foreach (Zone z in Zones) if (z.Kind == ZoneKind.Wall && (p - z.Pos).Len < z.Radius + r) return true;
            return false;
        }

        // Stops shots and sight.
        public bool HitsSolid(V2 p, float r) { return Arena.Map.Hits(p, r, false) || WallZone(p, r); }
        // Stops feet: also low cover and water.
        public bool Blocked(V2 p, float body) { return Arena.Map.Hits(p, body, true) || WallZone(p, body); }

        public bool CanSee(V2 a, V2 b)
        {
            V2 d = b - a;
            float len = Math.Max(1e-4f, V2.Dot(d, d));
            foreach (Zone z in Zones)
                if (z.Kind == ZoneKind.Wall && (a + d * Math.Max(0, Math.Min(1, V2.Dot(z.Pos - a, d) / len)) - z.Pos).Len < z.Radius + 0.05f) return false;
            return Arena.Map.Sees(a, b);
        }

        void CheckEnd()
        {
            bool a = false, b = false;
            foreach (Fighter f in Fighters)
                if (f.Alive && f.Master < 0) { if (f.Team == 0) a = true; else b = true; }
            if (a && b) return;
            Over = true;
            Winner = a ? 0 : b ? 1 : -1;
        }

        void Emit(EventType type, Fighter f, float amount, V2 pos, Effect effect, int by = -1)
        {
            Events.Add(new DuelEvent { Type = type, Fighter = f.Index, By = by, Amount = amount, Pos = pos, Effect = effect });
        }
    }
}

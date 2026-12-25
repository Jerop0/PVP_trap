using System;
using System.Collections.Generic;

namespace RuneTrap.Core
{
    // Guns, the rune trap, coming back to life, and what a phone may calculate ahead of the server.
    public partial class Duel
    {
        // Hit somebody from one side and the rune under them lights up there. A second hit from another side,
        // by you or by a friend, closes the trap.
        public const float TrapWindow = 1.8f, TrapWait = 9;
        static readonly float TrapCos = (float)Math.Cos(80 * Math.PI / 180);

        public float Regen;             // share of health per second after five calm seconds
        public bool Replica;            // true on a phone that only shows what a server decides

        static readonly Ability Lobbed = new Ability("Cinderlob", Effect.Grenade, 0, 0, 0, 0) { School = School.Fire, Aim = AimKind.Point };

        // ---------------- guns ----------------

        void GunClock(Fighter f, Command c)
        {
            float dt = Tick * (1 + f.Gear.Haste);
            GunDef g = f.Gun;
            f.GunCd = Math.Max(-Tick, f.GunCd - dt);        // a little below zero keeps the average rate exact
            f.Swapping = Math.Max(0, f.Swapping - dt);
            f.Trigger = Math.Max(0, f.Trigger - Tick);
            f.Aiming = Math.Max(0, f.Aiming - Tick);
            f.Primed = Math.Max(0, f.Primed - Tick);
            f.Calm += Tick;
            f.Quiet += Tick;
            if (f.Trigger <= 0) f.Bloom = Math.Max(0, f.Bloom - Tick * 3);
            if (Regen > 0 && f.Calm > 5 && !Replica) f.Hp = Math.Min(f.MaxHp, f.Hp + f.MaxHp * Regen * Tick);
            f.Hidden = !Replica && f.Quiet > 0.9f && Arena.Map.Bush(f.Pos) && !Close(f, 2.4f);
            if (f.Stun > 0) return;

            if (c.Swap && f.Swapping <= 0)
            {
                f.Held = 1 - f.Held;
                f.Swapping = f.Gun.Swap;
                f.Reloading = f.Spin = f.Bloom = 0;
                f.Burst = 0;
                f.GunCd = 0;
                Emit(EventType.Swap, f, f.Arms[f.Held], f.Pos, Effect.None);
                return;
            }
            if (f.Reloading > 0)
            {
                f.Reloading -= dt;
                if (f.Reloading <= 0) { f.Reloading = 0; f.Ammo[f.Held] = g.Magazine; }
            }
            else if (g.Magazine > 0 && f.Swapping <= 0 && (f.Ammo[f.Held] <= 0 || c.Reload && f.Ammo[f.Held] < g.Magazine))
            {
                f.Reloading = f.ReloadTotal = g.Reload;
                f.Burst = 0;
                Emit(EventType.Reload, f, g.Reload, f.Pos, Effect.None);
            }
        }

        bool Close(Fighter f, float gap)
        {
            foreach (Fighter e in Fighters) if (e.Team != f.Team && e.Alive && !e.Class.Fixed && (e.Pos - f.Pos).Len < gap) return true;
            return false;
        }

        // The enemy a gun points at when the player only taps.
        public Fighter GunTarget(Fighter f, float reach, bool overWalls = false)
        {
            Fighter best = null;
            float bestScore = reach;
            foreach (Fighter e in Fighters)
            {
                if (e.Team == f.Team || !e.Alive || e.Hidden) continue;
                float s = (e.Pos - f.Pos).Len - e.Body + 0.45f;
                if (s >= bestScore || !overWalls && !CanSee(f.Pos, e.Pos)) continue;
                bestScore = s;
                best = e;
            }
            return best;
        }

        // Where to aim so that a bullet and a walking enemy meet.
        public static V2 Lead(Fighter f, Fighter e, float speed, float share)
        {
            V2 to = e.Pos - f.Pos;
            return to + (e.DashTime > 0 ? e.DashVel : e.Vel) * (to.Len / speed * share);
        }

        void StepGun(Fighter f, Command c)
        {
            GunDef g = f.Gun;
            bool want = (c.Fire || f.Burst > 0) && !f.Has(Status.Fear) && f.Swapping <= 0;
            if (c.Look.Len > 0.05f) { f.Look = c.Look.Norm; f.LookFar = c.Look.Len; f.Aiming = 0.45f; }
            else if (want && f.Burst <= 0)
            {
                Fighter t = GunTarget(f, g.Range + 1.5f, g.Kind == GunKind.Lob);
                V2 to = t != null ? Lead(f, t, g.Kind == GunKind.Lob ? g.Speed * 1.3f : g.Speed, 0.75f) : f.Facing * (g.Range * 0.6f);
                f.Look = to.Norm;
                f.LookFar = to.Len;
                f.Aiming = 0.45f;
            }
            if (f.Aiming > 0) f.Facing = f.Look;

            bool loaded = g.Magazine == 0 || f.Ammo[f.Held] > 0;
            if (g.Spin > 0) f.Spin = want && loaded && f.Reloading <= 0 ? Math.Min(1, f.Spin + Tick / g.Spin) : Math.Max(0, f.Spin - Tick * 1.5f);
            if (!want || !loaded || f.Reloading > 0 || f.GunCd > 0 || g.Spin > 0 && f.Spin < 0.4f) return;
            Fire(f, g);
        }

        // -1 .. 1, always the same for the same shot
        static float Chance(int a, int b, int c)
        {
            unchecked
            {
                uint h = (uint)(a * 73856093 ^ b * 19349663 ^ c * 83492791);
                h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15; h *= 0x27d4eb2d; h ^= h >> 16;
                return (h & 0xFFFFFF) / 8388608f - 1;
            }
        }

        void Fire(Fighter f, GunDef g)
        {
            f.Rounds = (f.Rounds + 1) & 0xFFFF;
            if (g.Magazine > 0) f.Ammo[f.Held]--;
            f.Trigger = 0.22f;
            f.Quiet = 0;
            f.Time[(int)Status.Immune] = 0;         // whoever shoots gives up the protection after coming back
            float rate = g.Rate * (g.Spin > 0 ? 0.5f + 0.5f * f.Spin : 1);
            if (g.Burst > 1)
            {
                if (f.Burst <= 0) f.Burst = g.Burst;
                f.Burst--;
                if (f.Ammo[f.Held] <= 0) f.Burst = 0;
                f.GunCd += f.Burst > 0 ? 0.066f : Math.Max(0.1f, 1 / rate - 0.066f * (g.Burst - 1));
            }
            else f.GunCd += 1 / rate;

            float dmg = g.Damage * f.WeaponPower * f.ArmPower[f.Held] * (f.Primed > 0 ? 1.2f : 1);
            float open = (g.Spread + g.Bloom * f.Bloom) * (f.Moving ? 1.12f : 1) * (g.Spin > 0 ? 1.5f - 0.5f * f.Spin : 1);
            f.Bloom = Math.Min(1, f.Bloom + 1.1f / (g.Rate * g.Burst));
            V2 look = f.Look, muzzle = f.Pos + look * 0.8f + look.Side * -0.15f;
            if (HitsSolid(muzzle, 0.1f)) muzzle = f.Pos + look * 0.2f;

            switch (g.Kind)
            {
                case GunKind.Pellets:
                    float half = (g.Pellets - 1) / 2f;
                    for (int i = 0; i < g.Pellets; i++) Bullet(f, g, muzzle, look.Turn(g.Spread * ((i - half) / half) + 0.04f * Chance(f.Index, f.Rounds, i)), dmg);
                    break;
                case GunKind.Lob:
                    float far = Math.Max(1.5f, Math.Min(g.Range, f.LookFar));
                    V2 spot = Inside(f.Pos + look.Turn(open * Chance(f.Index, f.Rounds, 1)) * far, 0.4f);
                    if (Replica) break;
                    Zone z = AddZone(f, Lobbed, ZoneKind.Meteor, spot, g.Radius, Math.Max(0.42f, far / g.Speed + 0.12f), dmg);
                    z.Dir = f.Pos - spot;
                    break;
                case GunKind.Arc: Lightning(f, g, dmg); break;
                case GunKind.Blade: Slash(f, g, dmg); return;
                default: Bullet(f, g, muzzle, look.Turn(open * 0.5f * (Chance(f.Index, f.Rounds, 1) + Chance(f.Index, f.Rounds, 2))), dmg); break;
            }
            Emit(EventType.Shoot, f, g.Id, muzzle, Effect.None);
        }

        void Bullet(Fighter f, GunDef g, V2 from, V2 dir, float dmg)
        {
            Shots.Add(new Shot
            {
                Id = Replica ? -nextId++ : nextId++, Owner = f.Index, Gun = g, Pos = from, Vel = dir * g.Speed, Life = g.Range / g.Speed, Total = g.Range / g.Speed, Damage = dmg, Radius = g.Size,
                Pierced = g.Kind == GunKind.Rail ? new List<int>() : null
            });
        }

        void GunHit(Fighter f, Fighter e, Shot s, float share)
        {
            if (Replica) return;
            float way = 1 - Math.Max(0, s.Life) / Math.Max(0.01f, s.Total);
            float k = way < 0.5f ? 1 : 1 - (1 - s.Gun.Falloff) * (way - 0.5f) * 2;
            if (f.Passive(ClassId.Hunter, 0) && (e.Pos - f.Pos).Len > 7) k *= 1.12f;
            if (s.Gun.Knock > 0 && !e.Class.Boss && !e.Class.Fixed && !e.Has(Status.Fortress))
            {
                V2 v = e.Vel + s.Vel.Norm * s.Gun.Knock;
                e.Vel = v.Len > 9 ? v.Norm * 9 : v;
            }
            WeaponHit(f, e, s.Damage * k * share);
        }

        void Lightning(Fighter f, GunDef g, float dmg)
        {
            Fighter t = null;
            float best = 99;
            foreach (Fighter e in Fighters)
            {
                if (e.Team == f.Team || !e.Alive || e.Hidden) continue;
                V2 d = e.Pos - f.Pos;
                float turn = V2.Dot(d.Norm, f.Look);
                if (d.Len > g.Range + e.Body || turn < 0.88f && d.Len > 1.2f || d.Len * (2 - turn) >= best || !CanSee(f.Pos, e.Pos)) continue;
                best = d.Len * (2 - turn);
                t = e;
            }
            Emit(EventType.Arc, f, 0, t != null ? t.Pos : f.Pos + f.Look * (g.Range * 0.55f), Effect.None, t != null ? t.Index : -1);
            if (t == null || Replica) return;
            Fighter next = null;
            foreach (Fighter e in Fighters)
                if (e != t && e.Team != f.Team && e.Alive && (e.Pos - t.Pos).Len < 3.6f && (next == null || (e.Pos - t.Pos).Len < (next.Pos - t.Pos).Len) && CanSee(t.Pos, e.Pos)) next = e;
            WeaponHit(f, t, dmg);
            if (next == null) return;
            Emit(EventType.Arc, t, 0, next.Pos, Effect.None, next.Index);
            WeaponHit(f, next, dmg * 0.5f);
        }

        void Slash(Fighter f, GunDef g, float dmg)
        {
            Emit(EventType.Swing, f, g.Id, f.Pos, Effect.None);
            if (Replica) return;
            Fighter near = null;
            foreach (Fighter e in Fighters)
            {
                if (e.Team == f.Team || !e.Alive || (e.Pos - f.Pos).Len > 4.2f || V2.Dot((e.Pos - f.Pos).Norm, f.Look) < 0.55f || !CanSee(f.Pos, e.Pos)) continue;
                if (near == null || (e.Pos - f.Pos).Len < (near.Pos - f.Pos).Len) near = e;
            }
            if (near == null) return;
            float gap = (near.Pos - f.Pos).Len - near.Body - f.Body;
            if (gap > 0.9f && f.Root <= 0) { Dash(f, (near.Pos - f.Pos).Norm, 15, gap - 0.3f); f.Hooked = false; }
            foreach (Fighter e in Near(f, f.Pos, Math.Max(g.Range, gap + 1.6f)))
                if (V2.Dot((e.Pos - f.Pos).Norm, f.Look) > 0.3f) WeaponHit(f, e, dmg);
        }

        // ---------------- the rune trap ----------------

        void Rune(Fighter f, Fighter by)
        {
            if (Replica || !f.Alive || f.Class.Fixed || by == null || by.Team == f.Team || f.Has(Status.Immune)) return;
            if (f.TrapCd > 0) return;
            V2 side = (by.Pos - f.Pos).Norm;
            if (f.MarkTime <= 0) { f.MarkTime = TrapWindow; f.MarkSide = side; f.MarkBy = by.Index; return; }
            if (V2.Dot(side, f.MarkSide) > TrapCos) return;

            Fighter first = Find(f.MarkBy);
            f.MarkTime = 0;
            f.TrapCd = TrapWait;
            by.Traps++;
            if (first != null && first != by) first.Traps++;
            float amount = f.MaxHp * (f.Class.Boss ? 0.02f : 0.1f);
            Emit(EventType.Trap, f, amount, f.Pos, Effect.RuneSnap, by.Index);
            Apply(f, Status.Root, 0.55f, 0, by);
            Apply(f, Status.Vulnerable, 2, f.Class.Boss ? 0.08f : 0.12f, by);
            Hurt(f, amount, School.Storm, by);
        }

        // ---------------- rounds and coming back ----------------

        public void Revive(Fighter f, V2 pos, V2 facing, float safe)
        {
            f.Hp = f.MaxHp;
            f.Mana = f.MaxMana;
            f.Pos = Free(pos, f.Body);
            f.Vel = f.DashVel = new V2(0, 0);
            f.DashTime = f.CastTime = f.MarkTime = f.TrapCd = f.Bloom = f.Spin = f.Reloading = f.Swapping = f.GunCd = f.Primed = f.HardCcReset = 0;
            f.DashSpell = null;
            f.CastSlot = f.LinkTarget = f.LastBy = -1;
            f.HardCc = f.Held = f.Burst = 0;
            f.StoodUp = f.Hidden = false;
            f.Calm = f.Quiet = 9;
            f.HurtBy.Clear();
            Array.Clear(f.Time, 0, Fighter.Statuses);
            Array.Clear(f.Mag, 0, Fighter.Statuses);
            f.Time[(int)Status.Immune] = safe;
            for (int i = 0; i < 2 && f.Armed; i++) f.Ammo[i] = Guns.Get(f.Arms[i]).Magazine;
            f.Facing = f.Look = facing;
            Emit(EventType.Respawn, f, 0, f.Pos, Effect.None);
        }

        // Between rounds: nothing stays on the ground, helpers leave.
        public void Sweep()
        {
            Shots.Clear();
            Zones.Clear();
            Fighters.RemoveAll(f => f.Master >= 0);
            RingStart = Time;
        }

        public void Tell(EventType type, Fighter f, float amount, V2 pos, int by = -1) { Emit(type, f, amount, pos, Effect.None, by); }

        public void Restore(Fighter f, float share) { Heal(f, f.MaxHp * share, Effect.Heal); }

        // ---------------- on a phone that shows a server's fight ----------------

        // Moves the own hero at once; the server corrects it later. replay = only walking, for commands the server has not answered yet.
        public void Predict(Fighter f, Command c, bool replay)
        {
            if (!f.Alive) return;
            if (!replay)
            {
                for (int i = 0; i < f.Cooldowns.Length; i++) f.Cooldowns[i] = Math.Max(0, f.Cooldowns[i] - Tick);
                GunClock(f, c);
            }
            f.Moving = false;
            if (f.DashTime > 0) { StepDash(f); return; }
            if (f.Stun > 0) { f.Vel = new V2(0, 0); return; }
            if (c.Cast == Fighter.DodgeSlot + 1 && f.CastSlot < 0 && f.Root <= 0 && (replay || Ready(f, Fighter.DodgeSlot)))
            {
                Ability a = f.Kit[Fighter.DodgeSlot];
                V2 way = c.Move.Len > 0.1f ? c.Move.Norm : f.Facing;
                f.Facing = way;
                Dash(f, way, a.Speed, a.Range);
                if (!replay) f.Cooldowns[Fighter.DodgeSlot] = a.Cooldown;
                return;
            }
            StepWalk(f, c.Move);
            if (!replay && f.CastSlot < 0) StepGun(f, c);
        }

        // Everything between two messages of the server: bullets fly on, circles fill up.
        public void Ghost()
        {
            Time += Tick;
            StepShots();
            foreach (Zone z in Zones) { z.Time = Math.Max(0, z.Time - Tick); z.Arm = Math.Max(0, z.Arm - Tick); if (z.Kind == ZoneKind.Ring) z.Length = z.Radius * (1 - z.Time / Math.Max(0.01f, z.Total)); }
        }

        public void AddGhost(int id, int owner, GunDef gun, Effect effect, V2 pos, V2 vel, float life, float total)
        {
            Shots.Add(new Shot { Id = id, Owner = owner, Gun = gun, Effect = effect, Pos = pos, Vel = vel, Life = life, Total = total, Radius = gun != null ? gun.Size : ShotRadius, Pierced = gun != null && gun.Kind == GunKind.Rail || effect == Effect.PiercingArrow ? new List<int>() : null });
        }
    }
}

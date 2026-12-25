using System;

namespace RuneTrap.Core
{
    // Plays one fighter. It only uses the same Command a human sends, so it cannot cheat.
    // It reacts late on purpose and never looks at a button the player has not pressed yet.
    public class Bot
    {
        readonly Random rng;
        readonly float skill;       // 0 = clumsy, 1 = sharp
        float think, strafe = 1, strafeTime;
        V2 move;
        int step;                   // place in a boss pattern
        int lastSlot = -1, lastPhase = 1;
        int around;                 // side taken around a wall on the way to a portal, 0 = none
        readonly Gunner gun;

        public Bot(float skill, int seed) { this.skill = skill; rng = new Random(seed); gun = new Gunner(skill, seed + 17); }

        public Command Think(Duel d, int index) { return Think(d, d.Fighters[index]); }

        public Command Think(Duel d, Fighter me)
        {
            Brain b = me.Class.Brain;
            if (b >= Brain.Totem) return new Command();         // things and walkers do not think
            Fighter foe = Prey(d, me);
            if (foe == null || !foe.Alive) return new Command();
            var c = new Command();
            think -= Duel.Tick;
            strafeTime -= Duel.Tick;
            if (strafeTime <= 0) { strafe = rng.Next(2) * 2 - 1; strafeTime = 0.6f + (float)rng.NextDouble() * 1.2f; }
            if (think <= 0)
            {
                think = me.Class.Monster ? me.Class.Reaction * (1.5f - 0.7f * skill) : 0.45f - 0.33f * skill;
                move = Steer(d, me, foe);
                if (rng.NextDouble() < 0.35 + 0.65 * skill) c.Cast = b == Brain.Boss ? BossSpell(d, me, foe) : PickSpell(d, me, foe);
                if (c.Cast > 0) Aim(d, me, foe, ref c);
            }
            c.Move = move;
            if (me.Armed) gun.Use(d, me, foe, ref c);
            return c;
        }

        // The spells of a team bot: the same choice, without the walking.
        public void Spell(Duel d, Fighter me, Fighter foe, ref Command c)
        {
            think -= Duel.Tick;
            if (think > 0) return;
            think = 0.45f - 0.33f * skill;
            if (rng.NextDouble() > 0.3 + 0.6 * skill) return;
            c.Cast = PickSpell(d, me, foe);
            if (c.Cast > 0) Aim(d, me, foe, ref c);
        }

        // Most monsters go for the nearest target. Some prefer what the hero must protect.
        static Fighter Prey(Duel d, Fighter me)
        {
            // A hero closes the portals first: as long as one is open, more enemies come.
            if (!me.Class.Monster) return d.Portal(me) ?? d.Enemy(me);
            Fighter near = d.Enemy(me);
            if (!me.Class.Monster || me.Class.Brain == Brain.Assassin || me.Class.Boss) return near;
            if (me.Index % 2 == 0)
                foreach (Fighter f in d.Fighters)
                    if (f.Team != me.Team && f.Alive && (f.Class.Brain == Brain.Crystal || f.Class.Brain == Brain.Walker) && (near.Pos - me.Pos).Len > 3.2f) return f;
            return near;
        }

        // Sharp bots lead their shots a little; clumsy ones shoot where you are.
        void Aim(Duel d, Fighter me, Fighter foe, ref Command c)
        {
            Ability a = me.Kit[c.Cast - 1];
            if (a.Aim == AimKind.Self || a.Aim == AimKind.Wall) return;
            V2 to = foe.Pos - me.Pos;
            float wait = a.Windup + (a.Aim == AimKind.Point ? a.Time * 0.55f : a.Speed > 1 && !(a.Effect == Effect.VoidLance || a.Effect == Effect.IceSpikes) ? to.Len / a.Speed : 0.3f);
            to += foe.Vel * (wait * 0.65f * skill * (float)rng.NextDouble());
            if (a.Effect == Effect.SpiritTotem) to = to.Norm * -1f;
            c.HasAim = true;
            c.Aim = to;
        }

        V2 Steer(Duel d, Fighter me, Fighter foe)
        {
            Brain b = me.Class.Brain;
            V2 to = foe.Pos - me.Pos;
            float dist = to.Len, keep = (me.Armed ? Gunner.Keep(me) : me.Class.BotRange) + foe.Body - 0.45f;
            V2 dir = to.Norm, want;
            bool sees = d.CanSee(me.Pos, foe.Pos), hunt = !me.Class.Monster && b == Brain.Hero && foe.Class.Brain == Brain.Portal;
            if (sees) around = 0;

            // Wounded careful monsters hide behind cover.
            if ((b == Brain.Mage || b == Brain.Healer || b == Brain.Ranged) && me.Hp < me.MaxHp * 0.3f && sees && dist < keep + 1) want = dir * -1f + dir.Side * (0.5f * strafe);
            else if (!sees && hunt) want = Around(d, me, dir);
            else if (!sees) want = dir + dir.Side * (0.9f * strafe);          // walk around cover
            else if (dist > keep + 0.5f) want = dir + dir.Side * ((b == Brain.Assassin ? 0.8f : 0.35f) * strafe);
            else if (dist < keep - 0.8f) want = dir * -1f + dir.Side * (0.7f * strafe);
            else if (b == Brain.Melee || b == Brain.Tank || b == Brain.Boss) want = dir.Side * (0.25f * strafe);
            else want = dir.Side * strafe;

            // An assassin strikes, then steps away until its tricks are ready again.
            if (b == Brain.Assassin && me.AttackCd > 0.45f && dist < 2.4f && rng.NextDouble() < 0.5) want = dir * -1f + dir.Side * strafe;
            // Healers stay behind their friends.
            if (b == Brain.Healer)
                foreach (Fighter f in d.Fighters)
                    if (f != me && f.Alive && f.Team == me.Team) { want = want + (f.Pos - dir * -1.5f - me.Pos).Norm * 0.4f; break; }

            want = Leave(d, me, want, dir.Side * strafe);
            foreach (Patch p in d.Arena.Patches)
            {
                V2 away = me.Pos - new V2(p.X, p.Z);
                if (p.Damage > 0 && away.Len < p.R + 0.6f) want = want.Norm + away.Norm * 1.4f;
            }

            // Stay inside the ring.
            float edge = d.Radius - 1.2f;
            if (me.Pos.Len > edge) want = want + me.Pos.Norm * -(1.2f + (me.Pos.Len - edge) * 2f);

            // Do not walk in one big heap.
            foreach (Fighter f in d.Fighters)
                if (f != me && f.Team == me.Team && f.Alive && (f.Pos - me.Pos).Len < f.Body + me.Body + 0.4f) want = want.Norm + (me.Pos - f.Pos).Norm * 0.6f;

            // Slide past pillars.
            V2 next = me.Pos + want.Norm * 0.8f;
            if (d.HitsSolid(next, me.Body)) want = hunt ? Around(d, me, want.Norm) : want.Norm.Side * strafe;
            return want.Norm;
        }

        // Away from dangerous ground, or simply the way it wanted to go.
        public V2 Leave(Duel d, Fighter me, V2 want, V2 side)
        {
            foreach (Zone z in d.Zones)
            {
                if (z.Team == me.Team || rng.NextDouble() > skill + 0.1f) continue;
                V2 away = me.Pos - z.Pos;
                bool danger = (z.Kind == ZoneKind.Meteor || z.Kind == ZoneKind.Hazard || z.Kind == ZoneKind.Thread || z.Kind == ZoneKind.Storm || z.Kind == ZoneKind.Seal) && away.Len < z.Radius + 0.6f;
                if (z.Kind == ZoneKind.Lane && Duel.InLane(z, me.Pos, 0.7f)) return z.Dir.Side * (V2.Dot(away, z.Dir.Side) < 0 ? -1 : 1);
                if (danger) return away.Len < 0.1f ? side : away.Norm;
            }
            return want;
        }

        // Follows a wall on one side until the way is free. Portals do not walk, so waiting for them does not help.
        V2 Around(Duel d, Fighter me, V2 dir)
        {
            if (Clear(d, me, dir)) return dir;
            float left = Bend(d, me, dir, 1), right = Bend(d, me, dir, -1);
            if (around == 0) around = left <= right ? 1 : -1;
            if ((around > 0 ? left : right) > 3) around = -around;      // closed on this side
            float turn = around > 0 ? left : right;
            return turn > 3 ? dir.Side * strafe : dir.Turn(turn * around);
        }

        static float Bend(Duel d, Fighter me, V2 dir, int side)
        {
            for (float t = 0.3f; t < 2.8f; t += 0.3f) if (Clear(d, me, dir.Turn(t * side))) return t;
            return 9;
        }

        static bool Clear(Duel d, Fighter me, V2 dir)
        {
            V2 far = me.Pos + dir * 0.8f;
            return far.Len < d.Radius - me.Body && !d.HitsSolid(me.Pos + dir * 0.4f, me.Body) && !d.HitsSolid(far, me.Body);
        }

        // A boss follows the pattern of its phase, so players can learn it. It skips a step that makes no sense right now.
        int BossSpell(Duel d, Fighter me, Fighter foe)
        {
            if (me.Phase != lastPhase) { lastPhase = me.Phase; step = 0; }
            int[] pattern = me.Class.Phases[Math.Min(me.Phase, me.Class.Phases.Length) - 1];
            // Never stack a heavy strike on a player who is held.
            if (foe.Root > 0.3f || foe.Stun > 0.3f) return 0;
            for (int i = 0; i < pattern.Length; i++)
            {
                int slot = pattern[(step + i) % pattern.Length];
                if (!d.Ready(me, slot) || (slot == lastSlot && pattern.Length > 1) || !Useful(d, me, foe, me.Kit[slot])) continue;
                step = (step + i + 1) % pattern.Length;
                lastSlot = slot;
                return slot + 1;
            }
            return 0;
        }

        int PickSpell(Duel d, Fighter me, Fighter foe)
        {
            // Among the useful spells take a random one, but strong ones first for sharp bots.
            int best = 0;
            double bestScore = 0;
            for (int i = 0; i < me.Kit.Length; i++)
            {
                if (!d.Ready(me, i) || !Useful(d, me, foe, me.Kit[i])) continue;
                if (me.Class.Monster && rng.NextDouble() > me.Class.Aggression) continue;
                double score = rng.NextDouble() * 1.5 + me.Kit[i].Cooldown * 0.06 * skill + (i == lastSlot ? 0 : 0.4);
                if (score > bestScore) { bestScore = score; best = i + 1; }
            }
            if (best > 0) lastSlot = best - 1;
            return best;
        }

        bool Useful(Duel d, Fighter me, Fighter foe, Ability a)
        {
            float dist = (foe.Pos - me.Pos).Len - (foe.Body - 0.45f);
            bool sees = d.CanSee(me.Pos, foe.Pos), held = foe.Root > 0 || foe.Slow > 0 || foe.Stun > 0;
            switch (a.Effect)
            {
                case Effect.Charge: return sees && dist > 2.3f && dist < a.Range;
                case Effect.Whirl: return dist < a.Range - 0.2f;
                case Effect.ShieldUp: return dist < 7f && me.Hp < me.MaxHp * 0.8f;
                case Effect.TripleShot: return sees && dist < 5.8f;
                case Effect.Roll: return dist < 3f;
                case Effect.Dodge: return InDanger(d, me) && rng.NextDouble() < skill * 0.8;
                case Effect.Snare: return dist < 4.5f;
                case Effect.Fireball: case Effect.FrostBolt: case Effect.PiercingArrow: return sees && dist < 7.8f;
                case Effect.Meteor: case Effect.ArrowVolley: case Effect.EmberSeal: case Effect.StormThread: return dist < a.Range && (held || rng.NextDouble() < 0.4);
                case Effect.SolarCollapse: case Effect.AncestralStorm: case Effect.FalconDive: return dist < a.Range && (held || rng.NextDouble() < 0.25);
                case Effect.RuneWall: return dist < 3f;
                case Effect.CinderStep: return dist > 1.5f && dist < a.Range + 1;
                case Effect.FlameFan: case Effect.ShieldBash: return sees && dist < a.Range - 0.3f;
                case Effect.IronHook: return sees && dist > 2.5f && dist < a.Range - 0.5f;
                case Effect.Counterguard: return dist < 2.5f && rng.NextDouble() < 0.5;
                case Effect.Citadel: return dist < a.Radius;
                case Effect.HuntersMark: case Effect.SpiritLink: return sees && dist < a.Range - 1;
                case Effect.SpiritTotem: return me.Hp < me.MaxHp * 0.85f;
                case Effect.Heal: return me.Hp < me.MaxHp * 0.65f;
                case Effect.Gust: return sees && dist < 2.8f;
                case Effect.Slam: return dist < a.Range - 0.5f;
                case Effect.MendAlly:
                    foreach (Fighter f in d.Fighters) if (f.Team == me.Team && f.Alive && !f.Class.Fixed && f.Hp < f.MaxHp * 0.7f) return true;
                    return false;
                case Effect.ToxicBurst:
                    int pools = 0;
                    foreach (Zone z in d.Zones) if (z.Owner == me.Index && z.Effect == Effect.PoisonPool) pools++;
                    return pools >= 2;
                case Effect.Teleport: return me.Class.Boss || dist < 2.6f;
                case Effect.Ambush: return dist > 2f && dist < a.Range;
                case Effect.SnareField: case Effect.FireBarrier: return dist < 5f;
                case Effect.IceSpikes: case Effect.VoidLance: return dist < a.Range;
                default: return dist < Math.Max(a.Range, 9f);
            }
        }

        static bool InDanger(Duel d, Fighter me)
        {
            foreach (Zone z in d.Zones)
            {
                if (z.Team == me.Team || z.Time > 0.45f) continue;
                if (z.Kind == ZoneKind.Meteor && (z.Pos - me.Pos).Len < z.Radius + 0.3f) return true;
                if (z.Kind == ZoneKind.Lane && Duel.InLane(z, me.Pos, 0.3f)) return true;
            }
            return false;
        }
    }

    // How a computer player handles a gun: it needs a moment to notice somebody, misses a little, and reloads when it is safe.
    public class Gunner
    {
        readonly Random rng;
        readonly float skill;
        int target = -1;
        float seen, wander, wanderGoal, wanderTime, pause, burst;
        public Fighter Target { get; private set; }

        public Gunner(float skill, int seed) { this.skill = skill; rng = new Random(seed); }
        public void Reset() { target = -1; Target = null; seen = pause = burst = 0; }

        // The distance at which this gun is happy.
        public static float Keep(Fighter me) { GunDef g = me.Gun; return g.Kind == GunKind.Blade ? 1.5f : Math.Max(2.2f, g.Range * (g.Kind == GunKind.Rail ? 0.62f : g.Kind == GunKind.Pellets ? 0.42f : 0.6f)); }

        public void Use(Duel d, Fighter me, Fighter prefer, ref Command c)
        {
            GunDef g = me.Gun, other = Guns.Get(me.Arms[1 - me.Held]);
            bool lob = g.Kind == GunKind.Lob, blade = g.Kind == GunKind.Blade;
            float reach = blade ? 4.4f : g.Range + 0.4f;
            Fighter t = prefer != null && prefer.Alive && !prefer.Hidden && (prefer.Pos - me.Pos).Len < reach + prefer.Body && (lob || d.CanSee(me.Pos, prefer.Pos)) ? prefer : d.GunTarget(me, reach, lob);
            Target = t;
            if (t == null)
            {
                target = -1;
                seen = 0;
                if (me.Held == 1 && me.Swapping <= 0 && (me.Calm > 1 || blade)) c.Swap = true;
                else if (g.Magazine > 0 && me.Ammo[me.Held] < g.Magazine * 0.55f && me.Quiet > 0.8f) c.Reload = true;
                return;
            }
            if (t.Index != target) { target = t.Index; seen = 0; }
            seen += Duel.Tick;
            if ((wanderTime -= Duel.Tick) <= 0)
            {
                wanderTime = 0.22f + (float)rng.NextDouble() * 0.35f;
                wanderGoal = (float)(rng.NextDouble() + rng.NextDouble() - 1) * (0.27f - 0.21f * skill);
            }
            wander += (wanderGoal - wander) * 0.2f;
            c.Look = Duel.Lead(me, t, lob ? g.Speed * 1.3f : g.Speed, 0.2f + 0.7f * skill).Turn(wander);
            if (seen < 0.45f - 0.32f * skill || t.Has(Status.Immune)) return;

            float dist = (t.Pos - me.Pos).Len;
            bool dry = g.Magazine > 0 && me.Ammo[me.Held] <= 0;
            bool loaded = other.Magazine == 0 || me.Ammo[1 - me.Held] > 0;
            if (dry && me.Swapping <= 0 && loaded && dist < other.Range + (other.Kind == GunKind.Blade ? 1.5f : 0) && rng.NextDouble() < 0.02 + 0.12 * skill) { c.Swap = true; return; }
            if (blade && dist > 4 && loaded && me.Swapping <= 0) { c.Swap = true; return; }
            if (pause > 0) { pause -= Duel.Tick; return; }
            c.Fire = true;
            burst += Duel.Tick;
            if (g.Magazine > 12 && burst > 0.5f + skill * 1.8f) { burst = 0; pause = 0.45f - 0.35f * skill; }
        }
    }

    // A computer player in a battle: knows the goal of the mode, finds its way, fights, hides when wounded.
    public class Soldier
    {
        readonly Random rng;
        readonly float skill;
        readonly Bot spells;
        readonly Gunner gun;
        float think, strafe = 1, strafeTime, plan, stuck;
        V2 goal, move, before;
        bool hiding;
        int post = -1;

        public Soldier(float skill, int seed) { this.skill = skill; rng = new Random(seed); spells = new Bot(skill, seed + 3); gun = new Gunner(skill, seed + 5); }
        public int PostIndex { get { return post; } }
        public void Reset() { gun.Reset(); plan = think = 0; hiding = false; stuck = 0; }

        float R { get { return (float)rng.NextDouble(); } }

        public Command Think(Battle b, Fighter me)
        {
            Duel d = b.Duel;
            var c = new Command();
            Fighter foe = Choose(b, me);
            gun.Use(d, me, foe, ref c);
            if (foe != null) spells.Spell(d, me, foe, ref c);

            strafeTime -= Duel.Tick;
            if (strafeTime <= 0) { strafe = rng.Next(2) * 2 - 1; strafeTime = 0.5f + R * 1.1f; }
            if ((plan -= Duel.Tick) <= 0) { plan = 0.6f + R * 0.6f; Plan(b, me, foe); }
            if ((think -= Duel.Tick) <= 0)
            {
                think = 0.2f - 0.1f * skill;
                move = Walk(b, me, foe);
                // Caught on a corner: try somewhere else.
                stuck = (me.Pos - before).Len < 0.05f && move.Len > 0.5f && me.Root <= 0 && me.Stun <= 0 ? stuck + 1 : 0;
                before = me.Pos;
                if (stuck > 4) { move = move.Turn(1.3f * strafe); strafe = -strafe; stuck = 0; think = 0.4f; }
            }
            c.Move = move;
            // A dodge out of trouble: low health and somebody is shooting.
            if (c.Cast == 0 && me.Calm < 0.15f && me.Hp < me.MaxHp * 0.6f && d.Ready(me, Fighter.DodgeSlot) && R < 0.06f * skill) c.Cast = Fighter.DodgeSlot + 1;
            return c;
        }

        // Near, wounded and marked enemies first.
        Fighter Choose(Battle b, Fighter me)
        {
            Fighter best = null;
            float bestScore = 17;
            foreach (Fighter e in b.Duel.Fighters)
            {
                if (e.Team == me.Team || !e.Alive || e.Hidden || e.Class.Fixed) continue;
                float dist = (e.Pos - me.Pos).Len;
                if (dist > 20) continue;
                float s = dist + e.Hp / e.MaxHp * 3 - (e.MarkTime > 0 && V2.Dot((me.Pos - e.Pos).Norm, e.MarkSide) < 0.26f ? 4 : 0) - (e == gun.Target ? 2.5f : 0) - (e.Class.Boss ? 3 : 0) + (e.Has(Status.Immune) ? 6 : 0);
                if (s >= bestScore || !b.Duel.CanSee(me.Pos, e.Pos)) continue;
                bestScore = s;
                best = e;
            }
            return best;
        }

        // Where to go. Changes about once per second.
        void Plan(Battle b, Fighter me, Fighter foe)
        {
            float share = me.Hp / me.MaxHp;
            if (b.Mode.Rule != Rule.Rounds) hiding = hiding ? share < 0.75f : share < 0.22f + 0.16f * skill && me.Calm < 4;
            else hiding = false;
            if (hiding)
            {
                float bestWay = 26;
                bool found = false;
                foreach (Pack p in b.Info.Packs)
                {
                    float way = p.Back > 0 ? 99 : b.Nav.Distance(me.Pos, p.Pos);
                    if (way < bestWay) { bestWay = way; goal = p.Pos; found = true; }
                }
                if (found) return;
                Fighter near = foe ?? Nearest(b, me);
                V2 away = near != null ? (me.Pos - near.Pos).Norm : new V2(0, -1);
                goal = b.Duel.Free(me.Pos + away.Turn((R - 0.5f) * 1.2f) * 7, me.Body);
                return;
            }
            switch (b.Mode.Rule)
            {
                case Rule.Control:
                    goal = Around(b.Info.Posts[0], me);
                    break;
                case Rule.Conquest:
                    if (post < 0 || R < 0.25f) post = Tower(b, me);
                    goal = Around(b.Info.Posts[post], me);
                    break;
                case Rule.Raid:
                    // Spread around the boss: hits from two sides close the rune trap.
                    Fighter boss = b.Boss;
                    V2 side = new V2(0, -1).Turn((me.Index - 1.5f) * 0.95f + (float)Math.Sin(b.Duel.Time * 0.12f) * 0.7f);
                    goal = boss.Pos + side * (Gunner.Keep(me) + boss.Body);
                    break;
                case Rule.Showdown:
                    // Nobody hurries here: look around, drift inwards with the ring, fight whoever comes along.
                    if (foe != null) { goal = foe.Pos; break; }
                    if ((goal - me.Pos).Len > 2 && goal.Len < b.Duel.Radius - 3 && R < 0.9f) break;
                    float wide = Math.Max(2, Math.Min(b.Duel.Radius - 4, me.Pos.Len * 0.92f));
                    goal = b.Duel.Free((me.Pos.Len < 1 ? new V2(1, 0) : me.Pos.Norm).Turn((R - 0.5f) * 1.6f) * (wide * (0.6f + 0.4f * R)), me.Body);
                    break;
                default:
                    Fighter e = foe ?? Nearest(b, me);
                    goal = e != null ? e.Pos : new V2(0, 0);
                    // Nobody in sight: come from the side now and then.
                    if (foe == null && e != null && R < 0.35f) goal = b.Duel.Free(e.Pos + (e.Pos - me.Pos).Norm.Side * (R < 0.5f ? 7 : -7), me.Body);
                    break;
            }
        }

        V2 Around(Post p, Fighter me) { return (me.Pos - p.Pos).Len < p.Radius * 0.8f && R < 0.6f ? me.Pos : p.Pos + new V2(p.Radius * 0.65f * (float)Math.Sqrt(R), 0).Turn(R * 6.28f); }

        // Weak towers close by first, and not all to the same one.
        int Tower(Battle b, Fighter me)
        {
            int best = 0;
            float bestScore = float.MaxValue;
            for (int i = 0; i < b.Info.Posts.Count; i++)
            {
                Post p = b.Info.Posts[i];
                float s = b.Nav.Distance(me.Pos, p.Pos) * 0.6f + (p.Owner == me.Team ? (p.Fought || Math.Abs(p.Value) < 1 ? 6 : 26) : 0) + (me.Index * 7 + i * 5) % 11;
                foreach (Fighter f in b.Duel.Fighters) if (f != me && f.Team == me.Team && f.Alive && (f.Pos - p.Pos).Len < 7) s += 4;
                if (s < bestScore) { bestScore = s; best = i; }
            }
            return best;
        }

        static Fighter Nearest(Battle b, Fighter me)
        {
            Fighter best = null;
            foreach (Fighter e in b.Duel.Fighters) if (e.Team != me.Team && e.Alive && !e.Class.Fixed && (best == null || (e.Pos - me.Pos).Len < (best.Pos - me.Pos).Len)) best = e;
            return best;
        }

        V2 Walk(Battle b, Fighter me, Fighter foe)
        {
            Duel d = b.Duel;
            V2 way = b.Nav.Toward(me.Pos, goal), want = way;
            V2 dir = foe != null ? (foe.Pos - me.Pos).Norm : me.Facing;
            if (foe != null && !hiding)
            {
                float dist = (foe.Pos - me.Pos).Len, keep = Gunner.Keep(me) + foe.Body - 0.45f;
                bool post = b.Mode.Rule == Rule.Control || b.Mode.Rule == Rule.Conquest, held = post && (me.Pos - goal).Len < 3.2f;
                if (me.Reloading > 0.4f && me.Hp < me.MaxHp * 0.7f) want = dir * -0.8f + dir.Side * strafe;
                else if (dist > keep + 1.5f) want = held ? dir.Side * strafe : post ? way + dir.Side * (0.5f * strafe) : b.Nav.Toward(me.Pos, foe.Pos) + dir.Side * (0.55f * strafe);
                else if (dist < keep - 1.4f) want = dir * -1f + dir.Side * (0.8f * strafe);
                else want = dir.Side * strafe + (post && !held ? way * 0.8f : new V2(0, 0));
            }
            else if (foe != null) want = way + dir.Side * (0.5f * strafe);
            want = spells.Leave(d, me, want, dir.Side * strafe);
            foreach (Patch p in d.Arena.Patches)
            {
                V2 off = me.Pos - new V2(p.X, p.Z);
                if (p.Damage > 0 && off.Len < p.R + 0.7f) want = want.Norm + off.Norm * 1.5f;
            }
            float edge = d.Radius - 2;
            if (me.Pos.Len > edge) want = b.Nav.Toward(me.Pos, me.Pos * (Math.Max(0, edge - 3) / Math.Max(0.1f, me.Pos.Len))) * 2 + want * 0.4f;
            foreach (Fighter f in d.Fighters)
                if (f != me && f.Team == me.Team && f.Alive && !f.Class.Fixed && (f.Pos - me.Pos).Len < 1.3f) want = want.Norm + (me.Pos - f.Pos).Norm * 0.5f;
            if (want.Len < 0.05f) return new V2(0, 0);
            want = want.Norm;
            // Not into a wall: bend until the way is free.
            for (int i = 0; i < 7; i++)
            {
                V2 w = want.Turn((i + 1) / 2 * 0.5f * (i % 2 == 0 ? strafe : -strafe));
                if (!d.Blocked(me.Pos + w * 0.7f, 0.42f) && d.Arena.Contains(me.Pos + w * 0.8f)) return w;
            }
            return way;
        }
    }
}

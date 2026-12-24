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

        public Bot(float skill, int seed) { this.skill = skill; rng = new Random(seed); }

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
            return c;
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
            float dist = to.Len, keep = me.Class.BotRange + foe.Body - 0.45f;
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

            // Leave dangerous ground.
            foreach (Zone z in d.Zones)
            {
                if (z.Team == me.Team || rng.NextDouble() > skill + 0.1f) continue;
                V2 away = me.Pos - z.Pos;
                bool danger = (z.Kind == ZoneKind.Meteor || z.Kind == ZoneKind.Hazard || z.Kind == ZoneKind.Thread || z.Kind == ZoneKind.Storm || z.Kind == ZoneKind.Seal) && away.Len < z.Radius + 0.6f;
                if (z.Kind == ZoneKind.Lane && Duel.InLane(z, me.Pos, 0.7f)) { want = z.Dir.Side * (V2.Dot(away, z.Dir.Side) < 0 ? -1 : 1); break; }
                if (danger) { want = away.Len < 0.1f ? dir.Side * strafe : away.Norm; break; }
            }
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
}

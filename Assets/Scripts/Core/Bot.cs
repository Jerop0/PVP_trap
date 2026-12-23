using System;

namespace RuneTrap.Core
{
    // Offline opponent. It only uses the same Command a human sends, so it cannot cheat.
    public class Bot
    {
        readonly Random rng;
        readonly float skill;       // 0 = clumsy, 1 = sharp
        float think, strafe = 1, strafeTime;
        V2 move;
        int cast;

        public Bot(float skill, int seed) { this.skill = skill; rng = new Random(seed); }

        public Command Think(Duel d, int index)
        {
            Fighter me = d.Fighters[index], foe = d.Enemy(me);
            cast = 0;
            think -= Duel.Tick;
            strafeTime -= Duel.Tick;
            if (strafeTime <= 0) { strafe = rng.Next(2) * 2 - 1; strafeTime = 0.6f + (float)rng.NextDouble() * 1.2f; }
            if (think <= 0)
            {
                think = 0.45f - 0.33f * skill;
                move = Steer(d, me, foe);
                if (rng.NextDouble() < 0.35 + 0.65 * skill) cast = PickSpell(d, me, foe);
            }
            return new Command { Move = move, Cast = cast };
        }

        V2 Steer(Duel d, Fighter me, Fighter foe)
        {
            V2 to = foe.Pos - me.Pos;
            float dist = to.Len;
            V2 dir = to.Norm, want;

            if (!d.CanSee(me.Pos, foe.Pos)) want = dir + dir.Side * (0.9f * strafe);          // walk around cover
            else if (dist > me.Class.BotRange + 0.5f) want = dir + dir.Side * (0.35f * strafe);
            else if (dist < me.Class.BotRange - 0.8f) want = dir * -1f + dir.Side * (0.7f * strafe);
            else want = dir.Side * strafe;

            // Dodge meteors.
            foreach (Zone z in d.Zones)
                if (z.Kind == ZoneKind.Meteor && z.Owner != me.Index && (me.Pos - z.Pos).Len < z.Radius + 0.6f && rng.NextDouble() < skill)
                    want = (me.Pos - z.Pos).Len < 0.1f ? dir.Side * strafe : (me.Pos - z.Pos).Norm;

            // Stay inside the ring.
            float edge = d.Radius - 1.2f;
            if (me.Pos.Len > edge) want = want + me.Pos.Norm * -(1.2f + (me.Pos.Len - edge) * 2f);

            // Slide past pillars.
            V2 next = me.Pos + want.Norm * 0.8f;
            if (d.HitsSolid(next, me.Body)) want = want.Norm.Side * strafe;
            return want.Norm;
        }

        int PickSpell(Duel d, Fighter me, Fighter foe)
        {
            float dist = (foe.Pos - me.Pos).Len;
            bool sees = d.CanSee(me.Pos, foe.Pos);
            for (int i = 0; i < 3; i++)
            {
                if (!d.Ready(me, i)) continue;
                Ability a = me.Class.Abilities[i];
                bool use = false;
                switch (a.Effect)
                {
                    case Effect.Charge: use = sees && dist > 2.5f && dist < a.Range; break;
                    case Effect.Whirl: use = dist < a.Range - 0.2f; break;
                    case Effect.ShieldUp: use = dist < 7f && me.Hp < me.MaxHp * 0.8f; break;
                    case Effect.TripleShot: use = sees && dist < 5.5f; break;
                    case Effect.Roll: use = dist < 3f; break;
                    case Effect.Snare: use = dist < 4.5f; break;
                    case Effect.Fireball: use = sees && dist < 7.5f; break;
                    case Effect.Meteor: use = dist < a.Range && (foe.Root > 0 || foe.Slow > 0 || foe.Stun > 0 || rng.NextDouble() < 0.4); break;
                    case Effect.RuneWall: use = dist < 3f; break;
                    case Effect.Heal: use = me.Hp < me.MaxHp * 0.65f; break;
                    case Effect.FrostBolt: use = sees && dist < 7.5f; break;
                    case Effect.Gust: use = sees && dist < 2.8f; break;
                    case Effect.Slam: use = dist < a.Range - 0.5f; break;
                    case Effect.MeteorRain: use = dist < a.Range; break;
                    case Effect.SnareField: use = dist < 5f; break;
                }
                if (use) return i + 1;
            }
            return 0;
        }
    }
}

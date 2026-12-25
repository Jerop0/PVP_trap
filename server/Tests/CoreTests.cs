using RuneTrap.Core;
using Xunit;
using Xunit.Abstractions;

[assembly: CollectionBehavior(DisableTestParallelization = true)]      // live balancing changes shared numbers

namespace RuneTrap.Tests;

// Helpers for all rule tests.
public static class Lab
{
    // An empty flat field, 100 m in every direction.
    public static MapDef Field(params Box[] boxes)
    {
        var m = new MapDef { Id = 99, Key = "field", Name = "Field", HalfX = 100, HalfZ = 100, Boxes = boxes, Ramps = [], Picks = [], Spawns = [[new V3(0, 0, -10)], [new V3(0, 0, 10)], [new V3(0, 0, -10), new V3(0, 0, 10)]], Posts = [], Sites = [] };
        return m;
    }

    public static Fight Duel(float gap, string gunA = "ak47", string gunB = "ak47", MapDef? map = null, int manA = 4, int manB = 4)
    {
        var f = new Fight(map ?? Field());
        for (int i = 0; i < 2; i++)
        {
            var s = new Soldier { Index = i, Team = i }; PlayerInfo p = PlayerInfo.Plain("P" + i, i == 0 ? manA : manB);
            Weapon w = Weapons.Get(i == 0 ? gunA : gunB)!; p.Arms[w.Slot] = w.Id; s.Arm(p); f.Soldiers.Add(s);
            s.Fresh(new V3(0, 0, i == 0 ? 0 : gap), i == 0 ? 0 : Num.Pi); s.Safe = 0; s.Held = w.Slot > 2 ? 0 : w.Slot;
        }
        return f;
    }

    // The view that puts the crosshair on this point.
    public static (float yaw, float pitch) At(Fight f, Soldier s, V3 target)
    {
        float yaw = s.Yaw, pitch = 0;
        for (int i = 0; i < 6; i++) { V3 d = target - f.Shoulder(s, yaw); yaw = (float)Math.Atan2(d.X, d.Z); pitch = (float)Math.Atan2(d.Y, d.Flat.Len); }
        return (yaw, pitch);
    }

    public static Command Aim(Fight f, Soldier s, V3 target, bool fire = false, byte stance = 0) { var (y, p) = At(f, s, target); return new Command { Yaw = y, Pitch = p, Fire = fire, Aim = true, Stance = stance }; }

    // Aims for a moment, then pulls the trigger once.
    public static List<Event> Shoot(Fight f, V3 target, byte stance = 0, float seconds = 1)
    {
        var all = new List<Event>(); Soldier a = f.Soldiers[0];
        for (int i = 0; i < seconds * 30; i++) { a.Input = Aim(f, a, target, false, stance); f.Step(); }
        a.Input = Aim(f, a, target, true, stance); f.Step(); all.AddRange(f.Events);
        a.Input = Aim(f, a, target, false, stance); f.Step(); all.AddRange(f.Events);
        return all;
    }
    public static void Run(Fight f, float seconds, Command a = default, Command b = default) { for (int i = 0; i < seconds * 30; i++) { f.Soldiers[0].Input = a; if (f.Soldiers.Count > 1) f.Soldiers[1].Input = b; f.Step(); } }
}

public class ShotTests(ITestOutputHelper output)
{
    static V3 Mid(Soldier s, Part p) { var j = new V3[17]; Body.Joints(s.Now(0), j); return p == Part.Head ? j[Body.Head] : s.Pos + new V3(0, Body.Height(s.Low) * (p == Part.Chest ? 0.74f : p == Part.Leg ? 0.25f : 0.58f), 0); }

    [Theory]
    [InlineData(3), InlineData(12), InlineData(40)]
    public void The_bullet_goes_where_the_crosshair_is(float gap)
    {
        Fight f = Lab.Duel(gap, "awm"); Soldier v = f.Soldiers[1]; List<Event> e = Lab.Shoot(f, Mid(v, Part.Head));
        Event hit = Assert.Single(e, x => x.Type == What.Hit); Assert.Equal((int)Part.Head, hit.Kind); Assert.False(v.Alive);
        f = Lab.Duel(gap, "m4a1"); v = f.Soldiers[1]; e = Lab.Shoot(f, Mid(v, Part.Chest)); hit = Assert.Single(e, x => x.Type == What.Hit);
        Assert.True(hit.Kind is (int)Part.Chest or (int)Part.Arm, ((Part)hit.Kind).ToString()); Assert.True((hit.Pos - Mid(v, Part.Chest)).Len < 0.5f);
    }

    // The user's most important wish: the body is the target, not a circle around it.
    [Theory]
    [InlineData(5), InlineData(20)]
    public void A_shot_next_to_the_body_hits_nothing(float gap)
    {
        foreach (V3 off in new[] { new V3(0.62f, 1.2f, 0), new V3(-0.62f, 1.2f, 0), new V3(0, 2.05f, 0), new V3(0.4f, 1.72f, 0), new V3(-0.4f, 1.72f, 0) })
        {
            Fight f = Lab.Duel(gap, "awm"); Assert.DoesNotContain(Lab.Shoot(f, f.Soldiers[1].Pos + off), e => e.Type == What.Hit);
        }
    }

    [Fact]
    public void Head_counts_most_and_legs_least()
    {
        float Hurt(float high) { Fight f = Lab.Duel(8, "m4a1"); Event e = Lab.Shoot(f, f.Soldiers[1].Pos + new V3(high < 0.6f ? 0.12f : 0, high, 0)).FirstOrDefault(x => x.Type == What.Hit); return e.Amount; }
        float head = Hurt(1.68f), chest = Hurt(1.32f), leg = Hurt(0.4f); output.WriteLine($"head {head} chest {chest} leg {leg}");
        Assert.True(head > chest * 2); Assert.True(chest > leg); Assert.True(leg > 0);
    }

    [Fact]
    public void Who_lies_down_or_kneels_is_missed_by_a_shot_at_head_height()
    {
        foreach (byte low in new byte[] { 1, 2 })
        {
            Fight f = Lab.Duel(15, "awm"); for (int i = 0; i < 45; i++) { f.Soldiers[1].Input = new Command { Yaw = Num.Pi, Stance = low }; f.Step(); }
            Assert.DoesNotContain(Lab.Shoot(f, f.Soldiers[1].Pos + new V3(0, 1.7f, 0)), e => e.Type == What.Hit);
            Assert.Contains(Lab.Shoot(f, Mid(f.Soldiers[1], Part.Head), 0, 2), e => e.Type == What.Hit);
        }
    }

    [Fact]
    public void The_gun_points_up_and_down_too()
    {
        var tower = new Box { X0 = -3, X1 = 3, Z0 = 8, Z1 = 14, Y0 = 0, Y1 = 6 };
        Fight f = Lab.Duel(9, "awm", map: Lab.Field(tower)); f.Soldiers[1].Pos = new V3(0, 6, 8.5f); f.Soldiers[1].Input = new Command { Yaw = Num.Pi };
        Assert.Contains(Lab.Shoot(f, f.Soldiers[1].Pos + new V3(0, 1.6f, 0)), e => e.Type == What.Hit);
        f = Lab.Duel(9, "awm", map: Lab.Field(new Box { X0 = -3, X1 = 3, Z0 = -5, Z1 = 0.6f, Y0 = 0, Y1 = 6 })); f.Soldiers[0].Pos = new V3(0, 6, 0);
        Assert.Contains(Lab.Shoot(f, f.Soldiers[1].Pos + new V3(0, 1.3f, 0)), e => e.Type == What.Hit);
    }

    [Fact]
    public void Walls_stop_bullets_and_a_window_does_not()
    {
        Fight f = Lab.Duel(20, "awm", map: Lab.Field(new Box { X0 = -4, X1 = 4, Z0 = 9, Z1 = 9.4f, Y0 = 0, Y1 = 3 }));
        Assert.DoesNotContain(Lab.Shoot(f, f.Soldiers[1].Pos + new V3(0, 1.4f, 0)), e => e.Type == What.Hit);
        f = Lab.Duel(20, "awm", map: Lab.Field(new Box { X0 = -4, X1 = 4, Z0 = 9, Z1 = 9.4f, Y0 = 0, Y1 = 1.1f }, new Box { X0 = -4, X1 = 4, Z0 = 9, Z1 = 9.4f, Y0 = 2.1f, Y1 = 3 }));
        Assert.Contains(Lab.Shoot(f, f.Soldiers[1].Pos + new V3(0, 1.4f, 0)), e => e.Type == What.Hit);
    }

    [Fact]
    public void Nobody_shoots_through_the_wall_at_the_own_shoulder()
    {
        // The wall touches the right side of the shooter: the bullet must start on this side of it.
        Fight f = Lab.Duel(12, "awm", map: Lab.Field(new Box { X0 = 0.4f, X1 = 0.7f, Z0 = -5, Z1 = 6, Y0 = 0, Y1 = 3 })); f.Soldiers[1].Pos = new V3(3, 0, 4);
        Assert.DoesNotContain(Lab.Shoot(f, f.Soldiers[1].Pos + new V3(0, 1.4f, 0)), e => e.Type == What.Hit);
    }

    [Fact]
    public void The_server_looks_back_to_what_the_player_saw()
    {
        // The enemy runs to the side. The shooter sees him 0.2 seconds late and aims at that picture.
        Fight f = Lab.Duel(25, "awm"); Soldier a = f.Soldiers[0], v = f.Soldiers[1];
        for (int i = 0; i < 40; i++) { v.Input = new Command { Yaw = Num.Pi, X = 1 }; a.Input = new Command { Aim = true, Yaw = 0 }; f.Step(); }
        float seen = f.Time - 0.2f; V3 then = f.PoseAt(v, seen).Pos; Assert.True((then - v.Pos).Len > 0.7f);
        var (y, p) = Lab.At(f, a, then + new V3(0, 1.3f, 0)); Command c = new() { Yaw = y, Pitch = p, Aim = true, Fire = true, Seen = seen };
        a.Input = c; v.Input = default; f.Step(); Assert.Contains(f.Events, e => e.Type == What.Hit);
        // The same shot without looking back would have missed. Nobody can look back further than half a second.
        Struck now = f.Trace(a, f.Shoulder(a, y), V3.Dir(y, p), 200, 0); Assert.True(now.Who < 0);
        Assert.Equal(f.PoseAt(v, f.Time - 0.5f).Pos.X, f.PoseAt(v, f.Time - 1).Pos.X, 3);
    }

    [Fact]
    public void Every_weapon_kills_at_its_distance_and_the_times_are_fair()
    {
        var text = new System.Text.StringBuilder();
        foreach (Weapon w in Weapons.All.Where(w => w.Slot < 2))
        {
            Fight f = Lab.Duel(w.Kind == Kind.Shotgun ? 6 : 12, w.Key); Soldier a = f.Soldiers[0], v = f.Soldiers[1]; int ticks = 0;
            for (int i = 0; i < 30; i++) { a.Input = Lab.Aim(f, a, v.Pos + new V3(0, 1.25f, 0)); f.Step(); }
            while (v.Alive && ticks < 300) { bool pull = w.Mode == Fire.Auto || ticks % 2 == 0; a.Input = Lab.Aim(f, a, v.Pos + new V3(0, 1.25f, 0), pull); f.Step(); ticks++; }
            text.Append($"{w.Key} {ticks / 30f:0.00}s  "); Assert.False(v.Alive, w.Key); Assert.InRange(ticks / 30f, 0.03f, 1.75f);
        }
        output.WriteLine(text.ToString());
    }

    [Fact]
    public void Shots_that_are_not_aimed_or_come_from_running_spread_more()
    {
        Fight f = Lab.Duel(10); Soldier a = f.Soldiers[0]; Lab.Run(f, 1, new Command { Aim = true }); float aimed = Fight.SpreadOf(a);
        Lab.Run(f, 1); float hip = Fight.SpreadOf(a); Lab.Run(f, 1, new Command { Z = 1 }); float walking = Fight.SpreadOf(a); Lab.Run(f, 1.2f, new Command { Aim = true, Stance = 2 }); float lying = Fight.SpreadOf(a);
        output.WriteLine($"aimed {aimed} hip {hip} walking {walking} lying {lying}"); Assert.True(lying < aimed && aimed < hip && hip < walking);
    }
}

public class BodyTests(ITestOutputHelper output)
{
    [Fact]
    public void Walking_sprinting_kneeling_and_crawling_have_the_right_speed()
    {
        float Way(Command c, float wait) { Fight f = Lab.Duel(60); Lab.Run(f, wait, new Command { Stance = c.Stance }); float z = f.Soldiers[0].Pos.Z; Lab.Run(f, 2, c); return (f.Soldiers[0].Pos.Z - z) / 2; }
        float walk = Way(new Command { Z = 1 }, 0), run = Way(new Command { Z = 1, Sprint = true }, 0), kneel = Way(new Command { Z = 1, Stance = 1 }, 1), crawl = Way(new Command { Z = 1, Stance = 2 }, 1.5f); output.WriteLine($"{walk} {run} {kneel} {crawl}");
        Assert.InRange(walk, 4, 5); Assert.InRange(run, 5.8f, 7); Assert.InRange(kneel, 2, 2.6f); Assert.InRange(crawl, 0.8f, 1.2f);
    }

    [Fact]
    public void Arrow_keys_walk_to_all_sides_of_the_view()
    {
        foreach ((float x, float z) in new[] { (1f, 0f), (-1f, 0f), (0f, 1f), (0f, -1f) })
        {
            Fight f = Lab.Duel(60); Lab.Run(f, 1, new Command { X = x, Z = z, Yaw = 1.2f }); V3 way = f.Soldiers[0].Pos.Norm, want = new V3(x, 0, z).Turn(1.2f); Assert.True(V3.Dot(way, want) > 0.99f);
        }
    }

    [Fact]
    public void A_jump_reaches_a_crate_but_not_a_wall()
    {
        float High(float top)
        {
            Fight f = Lab.Duel(60, map: Lab.Field(new Box { X0 = -3, X1 = 3, Z0 = 2, Z1 = 30, Y0 = 0, Y1 = top }));
            for (int i = 0; i < 60; i++) { f.Soldiers[0].Input = new Command { Z = 1, Jump = i == 8 }; f.Step(); }
            return f.Soldiers[0].Pos.Y;
        }
        Assert.Equal(1.1f, High(1.1f), 2); Assert.Equal(0, High(2), 2); Assert.Equal(0.4f, High(0.4f), 2);       // a low step needs no jump
    }

    [Fact]
    public void Only_lying_soldiers_fit_under_a_low_bar_and_nobody_stands_up_inside()
    {
        MapDef map = Lab.Field(new Box { X0 = -3, X1 = 3, Z0 = 3, Z1 = 7, Y0 = 0.75f, Y1 = 2.4f }); Fight f = Lab.Duel(60, map: map);
        Lab.Run(f, 2, new Command { Z = 1 }); Assert.True(f.Soldiers[0].Pos.Z < 3);
        Lab.Run(f, 1.2f, new Command { Stance = 2 }); Lab.Run(f, 3, new Command { Z = 1, Stance = 2 }); float z = f.Soldiers[0].Pos.Z; Assert.InRange(z, 3.5f, 7);
        Lab.Run(f, 1, new Command()); Assert.True(Body.Height(f.Soldiers[0].Low) <= 0.76f, "stood up inside the bar");
        Lab.Run(f, 6, new Command { Z = 1, Stance = 2 }); Lab.Run(f, 1, new Command()); Assert.True(f.Soldiers[0].Low < 0.05f);
    }

    [Fact]
    public void Falling_far_hurts_and_falling_a_little_does_not()
    {
        float Fall(float high) { Fight f = Lab.Duel(60); f.Soldiers[0].Pos = new V3(0, high, 0); f.Soldiers[0].Ground = false; Lab.Run(f, 2); return Fight.Health - f.Soldiers[0].Hp; }
        Assert.Equal(0, Fall(2)); Assert.True(Fall(6) > 5); Assert.True(Fall(14) >= 90);
    }

    [Fact]
    public void Nobody_leaves_the_world_or_gets_stuck()
    {
        var rng = new Random(4);
        foreach (int m in Enumerable.Range(0, 7))
        {
            MapDef map = Maps.Get(m); var f = new Fight(map); var s = new Soldier { Index = 0 }; s.Arm(PlayerInfo.Plain("x")); f.Soldiers.Add(s); s.Fresh(map.Spawns[0][0], 0); float way = 0;
            for (int i = 0; i < 30 * 60; i++)
            {
                if (i % 25 == 0) s.Input = new Command { X = (float)rng.NextDouble() * 2 - 1, Z = (float)rng.NextDouble() * 2 - 0.6f, Yaw = (float)(rng.NextDouble() * 6.28), Sprint = rng.Next(3) == 0, Jump = rng.Next(3) == 0, Stance = (byte)(rng.Next(6) == 0 ? rng.Next(3) : 0) };
                V3 was = s.Pos; f.Step(); way += (s.Pos - was).Len; if (!s.Alive) s.Fresh(map.Spawns[0][0], 0);
                Assert.True(Math.Abs(s.Pos.X) <= map.HalfX + 0.1f && Math.Abs(s.Pos.Z) <= map.HalfZ + 0.1f && s.Pos.Y > -0.01f && s.Pos.Y < 30, map.Name + " " + s.Pos.X + " " + s.Pos.Y + " " + s.Pos.Z);
            }
            Assert.True(way > 60, map.Name + " " + way);
        }
    }
}

public class ArmsTests(ITestOutputHelper output)
{
    [Fact]
    public void Everybody_starts_with_a_rifle_a_pistol_a_knife_and_a_grenade()
    {
        Assert.Equal([0, 16, 21, 25], Weapons.Starter); for (int i = 0; i < 4; i++) Assert.True(Weapons.Fits(Weapons.Starter[i], i)); Assert.All(Weapons.All, w => Assert.Equal(w.Id, Weapons.IdOf(w.Key)));
    }

    [Fact]
    public void An_empty_magazine_is_reloaded_and_the_spare_bullets_get_fewer()
    {
        Fight f = Lab.Duel(90); Soldier a = f.Soldiers[0]; int total = a.Ammo[0] + a.Spare[0], reloads = 0;
        for (int i = 0; i < 30 * 30; i++) { a.Input = new Command { Fire = i % 60 < 58, Yaw = 2 }; f.Step(); reloads += f.Events.Count(e => e.Type == What.Reload); Assert.InRange(a.Ammo[0], 0, 30); Assert.Equal(total, a.Ammo[0] + a.Spare[0] + a.Shots); }
        Assert.Equal(4, reloads); Assert.Equal(0, a.Ammo[0] + a.Spare[0]);
    }

    [Fact]
    public void Burst_single_and_automatic_react_differently_to_the_trigger()
    {
        int Hold(string gun) { Fight f = Lab.Duel(90, gun); Lab.Run(f, 0.5f); Lab.Run(f, 1, new Command { Fire = true, Yaw = 2 }); return f.Soldiers[0].Shots; }
        Assert.Equal(1, Hold("m9")); Assert.InRange(Hold("ak47"), 9, 11); Assert.Equal(3, Hold("m16")); Assert.Equal(1, Hold("awm")); Assert.InRange(Hold("minigun"), 20, 23);
    }

    [Fact]
    public void Knives_reach_only_two_metres_and_kill_from_behind()
    {
        float Cut(float gap, float turn) { Fight f = Lab.Duel(gap, "knife"); f.Soldiers[1].Input = new Command { Yaw = turn }; f.Step(); f.Soldiers[0].Input = new Command(); f.Step(); f.Soldiers[0].Input = new Command { Fire = true }; f.Step(); f.Step(); return Fight.Health - f.Soldiers[1].Hp; }
        Assert.Equal(55, Cut(1.4f, Num.Pi), 0); Assert.Equal(100, Cut(1.4f, 0), 0); Assert.Equal(0, Cut(3.4f, Num.Pi), 0);
    }

    [Fact]
    public void Grenades_hurt_near_ones_but_not_behind_a_wall()
    {
        float Bang(MapDef map, V3 victim) { Fight f = Lab.Duel(9, map: map); f.Soldiers[1].Pos = victim; f.Flying.Add(new Flying { Id = 5, Kind = Weapons.IdOf("frag"), Owner = 0, Team = 0, Pos = new V3(0, 0.1f, 9), Rest = true, Fuse = 0.1f }); Lab.Run(f, 0.5f); return Fight.Health - f.Soldiers[1].Hp; }
        float near = Bang(Lab.Field(), new V3(0, 0, 10)), far = Bang(Lab.Field(), new V3(0, 0, 14)), wall = Bang(Lab.Field(new Box { X0 = -3, X1 = 3, Z0 = 9.6f, Z1 = 10, Y0 = 0, Y1 = 3 }), new V3(0, 0, 11)); output.WriteLine($"{near} {far} {wall}");
        Assert.True(near >= 95); Assert.InRange(far, 5, 70); Assert.Equal(0, wall);
    }

    [Fact]
    public void A_throw_flies_far_bounces_and_explodes()
    {
        Fight f = Lab.Duel(60); f.Soldiers[0].Input = new Command { Throw = true, Pitch = 0.4f }; f.Step(); Assert.Single(f.Flying); f.Soldiers[0].Input = default; V3 last = default; bool boom = false;
        for (int i = 0; i < 120 && !boom; i++) { f.Step(); if (f.Flying.Count > 0) last = f.Flying[0].Pos; boom = f.Events.Any(e => e.Type == What.Blast); }
        Assert.True(boom); output.WriteLine($"{last.Z} m"); Assert.InRange(last.Z, 14, 40); Assert.Equal(1, f.Soldiers[0].Nades);
    }

    [Fact]
    public void Flash_blinds_who_looks_and_smoke_and_fire_stay_for_a_while()
    {
        float Blind(float yaw) { Fight f = Lab.Duel(20); f.Soldiers[1].Input = new Command { Yaw = yaw }; f.Flying.Add(new Flying { Id = 5, Kind = Weapons.IdOf("flash"), Owner = 0, Team = 0, Pos = new V3(0, 1, 14), Rest = true, Fuse = 0.1f }); for (int i = 0; i < 6; i++) f.Step(); return f.Soldiers[1].Blind; }
        Assert.True(Blind(Num.Pi) > 2); Assert.True(Blind(0) < 1);
        foreach ((string key, float time) in new[] { ("smoke", 12f), ("molotov", 6f) }) { Fight f = Lab.Duel(20); f.Flying.Add(new Flying { Id = 5, Kind = Weapons.IdOf(key), Owner = 0, Team = 0, Pos = new V3(0, 0.5f, 20), Vel = new V3(0, -3, 0), Fuse = 1 }); Lab.Run(f, 2); Assert.Single(f.Zones); if (key == "molotov") Assert.True(f.Soldiers[1].Hp < 80); Lab.Run(f, time); Assert.Empty(f.Zones); }
    }

    [Fact]
    public void Armour_takes_a_part_and_medkits_heal()
    {
        Fight f = Lab.Duel(10); Soldier v = f.Soldiers[1]; v.Armour = 50; f.Hurt(v, f.Soldiers[0], 40, Part.Chest, 0, v.Pos, 0, 0); Assert.Equal(80, v.Hp, 1); Assert.Equal(30, v.Armour, 1);
        v.Hp = 20; Lab.Run(f, 0.1f, default, new Command { Heal = true }); Assert.True(v.Healing > 0); Lab.Run(f, 3); Assert.Equal(85, v.Hp, 1); Assert.Equal(0, v.Medkits);
    }

    [Fact]
    public void Every_skill_does_what_it_says()
    {
        Fight Use(string man, out Soldier a, out Soldier v, float gap = 12) { Fight f = Lab.Duel(gap, manA: Array.FindIndex(Men.All, m => m.Key == man)); a = f.Soldiers[0]; v = f.Soldiers[1]; a.Input = new Command { Skill = true, Pitch = -0.1f }; f.Step(); a.Input = default; Assert.True(a.SkillWait > 5, man); return f; }
        Fight f = Use("swat", out Soldier a, out Soldier v); Assert.Equal(DeployKind.Shield, Assert.Single(f.Deploys).Kind); Lab.Run(f, 0.3f); Assert.DoesNotContain(Lab.Shoot(f, v.Pos + new V3(0, 0.9f, 0), 1), e => e.Type == What.Hit);
        f = Use("scout", out a, out v); Lab.Run(f, 0.2f); Assert.True(v.Marked > 0);
        f = Use("commando", out a, out v, 14); Assert.Single(f.Zones); Lab.Run(f, 5); Assert.True(v.Hp < 100);
        f = Use("medic", out a, out v); a.Hp = 30; Lab.Run(f, 4); Assert.True(a.Hp > 55); Assert.Equal(100, v.Hp);
        f = Use("ranger", out a, out v); float z = a.Pos.Z; Lab.Run(f, 1, new Command { Z = 1 }); Assert.True(a.Pos.Z - z > 5.2f);
        f = Use("agent", out a, out v); Assert.True(a.Cloak > 3); Lab.Run(f, 0.2f, new Command { Fire = true, Yaw = 2 }); Assert.Equal(0, a.Cloak);
        f = Use("riot", out a, out v); Assert.Equal(75, a.Armour, 1);
        f = Use("rebel", out a, out v); Lab.Run(f, 2); v.Pos = a.Pos + new V3(0.5f, 0, 0.8f); a.Pos = new V3(0, 0, -20); Lab.Run(f, 0.5f); Assert.True(v.Hp < 60);
        f = Lab.Duel(12, manA: 8); a = f.Soldiers[0]; a.Nades = 0; a.Spare[0] = 0; a.Input = new Command { Skill = true }; f.Step(); Assert.Equal(1, a.Nades); Assert.True(a.Spare[0] > 0);
    }

    [Fact]
    public void Soldiers_who_just_came_back_cannot_be_hurt_until_they_shoot()
    {
        Fight f = Lab.Duel(10); f.Soldiers[1].Safe = 2; Lab.Shoot(f, f.Soldiers[1].Pos + new V3(0, 1.3f, 0), 0, 0.3f); Assert.Equal(100, f.Soldiers[1].Hp); f.Soldiers[1].Input = new Command { Fire = true, Yaw = 1 }; f.Step(); Assert.Equal(0, f.Soldiers[1].Safe);
    }
}

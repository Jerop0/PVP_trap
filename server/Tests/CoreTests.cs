using RuneTrap.Core;
using Xunit;
using Xunit.Abstractions;

[assembly: CollectionBehavior(DisableTestParallelization = true)]      // live balancing changes shared numbers

namespace RuneTrap.Tests;

public class CombatTests(ITestOutputHelper output)
{
    static Duel Fight(ClassId a, ClassId b, Loadout? la = null, Loadout? lb = null, float gap = 2)
    {
        var d = new Duel(Build.Fair(a, la ?? Loadout.Starter), Build.Fair(b, lb ?? Loadout.Starter), Arenas.Court, 0);
        d.Fighters[0].Pos = new V2(0, -gap / 2);
        d.Fighters[1].Pos = new V2(0, gap / 2);
        return d;
    }

    static void Run(Duel d, float seconds, Command a = default, Command b = default)
    {
        for (int i = 0; i < seconds * 30 && !d.Over; i++) { d.Step(a, b); a.Cast = 0; b.Cast = 0; }
    }

    static Command Cast(int button, float x = 0, float z = 1) => new() { Cast = button, HasAim = true, Aim = new V2(x, z) };

    [Fact]
    public void Every_unit_has_its_own_number()
    {
        Assert.Equal(Units.All.Length, Units.All.Select(u => u.Uid).Distinct().Count());
        Assert.All(Units.All, u => Assert.Same(u, Units.Get(u.Uid)));
    }

    [Fact]
    public void A_spell_costs_mana_and_waits_for_its_cooldown()
    {
        Duel d = Fight(ClassId.Flamecaller, ClassId.Guardian, gap: 8);
        Fighter f = d.Fighters[0];
        float mana = f.Mana;
        d.Step(Cast(1, 0, 8), default);
        Assert.InRange(mana - f.Mana, 19, 20.1);
        Assert.False(d.Ready(f, 0));
        Run(d, Classes.Get(ClassId.Flamecaller).Abilities[0].Cooldown + 0.2f);
        Assert.True(d.Ready(f, 0));
    }

    [Fact]
    public void Shield_blocks_with_the_strength_stored_at_the_cast_in_any_slot()
    {
        foreach (var l in new[] { Loadout.Starter, new Loadout { A = 2, B = 0, C = 1, Passive = -1 } })
        {
            Duel d = Fight(ClassId.Guardian, ClassId.Hunter, l, gap: 9);
            d.Step(Cast(l.A == 2 ? 1 : 3), default);
            Fighter g = d.Fighters[0];
            float hp = g.Hp;
            d.Hurt(g, 100, School.Physical, null);
            Assert.InRange(hp - g.Hp, 44.9, 45.1);
        }
    }

    [Fact]
    public void Charge_uses_its_own_power_in_any_slot()
    {
        float Damage(Loadout l, int button)
        {
            Duel d = Fight(ClassId.Guardian, ClassId.Hunter, l, gap: 5);
            d.Fighters[0].AttackCd = 99;
            d.Fighters[1].AttackCd = 99;
            Run(d, 0.6f, Cast(button, 0, 5));
            return d.Fighters[1].Taken;
        }
        float first = Damage(Loadout.Starter, 1), last = Damage(new Loadout { A = 1, B = 2, C = 0, Passive = -1 }, 3);
        Assert.True(first > 0);
        Assert.Equal(first, last, 3);
    }

    [Fact]
    public void Stuns_get_shorter_and_never_become_a_chain()
    {
        Duel d = Fight(ClassId.Guardian, ClassId.Hunter, gap: 9);
        Fighter f = d.Fighters[1];
        float held = 0;
        for (int i = 0; i < 240; i++)       // somebody stuns for one second, all the time, for eight seconds
        {
            d.Apply(f, Status.Stun, 1, 0, d.Fighters[0]);
            if (f.Stun > 0) held += Duel.Tick;
            d.Step(default, default);
        }
        Assert.InRange(held, 0.5, 1.9);
    }

    [Fact]
    public void A_stun_interrupts_a_cast()
    {
        Duel d = Fight(ClassId.Hunter, ClassId.Guardian, new Loadout { A = 3, B = 1, C = 2, Passive = -1 }, gap: 8);
        d.Step(Cast(1, 0, 8), default);
        Assert.True(d.Fighters[0].Casting);
        d.Apply(d.Fighters[0], Status.Stun, 0.5f, 0, d.Fighters[1]);
        Assert.False(d.Fighters[0].Casting);
        Run(d, 1);
        Assert.Equal(0, d.Fighters[1].Taken, 3);
    }

    [Fact]
    public void Counterguard_turns_one_hit_back()
    {
        Duel d = Fight(ClassId.Guardian, ClassId.Hunter, new Loadout { A = 5, B = 1, C = 2, Passive = -1 }, gap: 9);
        d.Step(Cast(1), default);
        d.Hurt(d.Fighters[0], 50, School.Physical, d.Fighters[1]);
        Assert.True(d.Fighters[1].Taken > 20);
        Assert.InRange(d.Fighters[0].Taken, 19, 21);
        Assert.False(d.Fighters[0].Has(Status.Reflect));
    }

    [Fact]
    public void Nobody_walks_through_walls_or_out_of_the_arena()
    {
        foreach (ArenaDef arena in Arenas.All)
        {
            var d = new Duel(Build.Fair(ClassId.Hunter, Loadout.Starter), Build.Fair(ClassId.Guardian, Loadout.Starter), arena, Duel.NoRing);
            var rng = new Random(5);
            var move = new V2(1, 0);
            for (int i = 0; i < 3000 && !d.Over; i++)
            {
                if (i % 20 == 0) move = new V2(1, 0).Turn((float)rng.NextDouble() * 6.28f);
                d.Step(new Command { Move = move, Cast = i % 50 == 0 ? 5 : 0 }, default);
                Fighter f = d.Fighters[0];
                f.Hp = f.MaxHp;
                d.Fighters[1].Hp = d.Fighters[1].MaxHp;
                Assert.True(f.Pos.Len <= arena.Radius + 0.01f, arena.Name + ": outside");
                foreach (Zone p in d.Pillars) Assert.True((p.Pos - f.Pos).Len > p.Radius * 0.6f, arena.Name + ": inside a wall");
            }
        }
    }

    [Fact]
    public void A_dash_does_not_jump_over_a_wall()
    {
        Duel d = Fight(ClassId.Flamecaller, ClassId.Guardian, gap: 9);
        Fighter g = d.Fighters[1];
        d.Fighters[0].Pos = new V2(0, 0);
        g.Pos = new V2(0, 6);
        d.Step(Cast(3, 0, 3), new Command());
        Assert.Contains(d.Zones, z => z.Kind == ZoneKind.Wall);
        Run(d, 0.8f, default, Cast(1, 0, -6));
        Assert.True(g.Pos.Z > 3, "the guardian passed the rune wall");
    }

    [Fact]
    public void Walking_starts_and_stops_quickly_and_diagonals_are_not_faster()
    {
        Duel d = Fight(ClassId.Hunter, ClassId.Guardian, gap: 9);
        Fighter f = d.Fighters[0];
        f.Pos = new V2(-2, -8);
        V2 from = f.Pos;
        for (int i = 0; i < 30; i++) d.Step(new Command { Move = new V2(1, 1) }, default);
        Assert.InRange((f.Pos - from).Len, f.Class.Speed * 0.85, f.Class.Speed * 1.001);
        for (int i = 0; i < 5; i++) d.Step(default, default);
        Assert.Equal(0, f.Vel.Len, 3);
    }

    [Fact]
    public void Shockwaves_have_gaps_and_can_be_dodged()
    {
        var z = new Zone { Pos = new V2(0, 0), Dir = new V2(0, 1), Radius = 8, Length = 3 };
        Assert.True(Duel.InRingGap(z, new V2(0, 3)));
        Assert.False(Duel.InRingGap(z, new V2(0, -3)));
    }

    [Fact]
    public void Every_hero_spell_can_be_cast_and_does_something()
    {
        foreach (ClassInfo c in Classes.All)
            for (int a = 0; a < 7; a++)
            {
                Loadout l = a < 6 ? new Loadout { A = a, B = (a + 1) % 6, C = (a + 2) % 6, Passive = -1 } : Loadout.Starter;
                Duel d = Fight(c.Id, ClassId.Guardian, l, gap: 2.2f);
                Fighter f = d.Fighters[0];
                f.Hp = f.MaxHp * 0.5f;
                f.Cooldowns[3] = 0;
                f.AttackCd = 99; d.Fighters[1].AttackCd = 99;
                float hp = f.Hp;
                int changes = 0;
                d.Step(Cast(a < 6 ? 1 : 4, 0, 2.2f), default);
                Assert.True(f.Mana < f.MaxMana, c.Name + " " + a + " was not cast");
                for (int i = 0; i < 150 && !d.Over; i++)
                {
                    d.Step(default, i == 20 ? Cast(1, 0, -2) : default);
                    if (d.Zones.Count > 0 || d.Shots.Count > 0 || d.Fighters.Count > 2 || f.Hp > hp || f.Shield > 0 || f.Has(Status.Reflect) || f.DashTime > 0 || d.Fighters[1].Time.Any(t => t > 0)) changes++;
                }
                Assert.True(changes > 0 || d.Fighters[1].Taken > 0, c.Name + ": spell " + a + " did nothing");
            }
    }

    [Fact]
    public void Bosses_change_phase_once_each_even_after_a_huge_hit()
    {
        foreach (ClassInfo boss in Monsters.Bosses)
        {
            var d = new Duel(Build.Fair(ClassId.Hunter, Loadout.Starter), null, Arenas.Court, Duel.NoRing) { AutoEnd = false };
            Fighter b = d.AddUnit(boss, 10, Power.None, 1, new V2(0, 6));
            d.Hurt(b, b.Hp * 0.9f, School.Physical, null);
            int phases = 0;
            for (int i = 0; i < 90; i++) { d.Step(); phases += d.Events.Count(e => e.Type == EventType.Phase); }
            Assert.Equal(3, b.Phase);
            Assert.Equal(1, phases);
            Assert.Equal(3, boss.Phases.Length);
            Assert.All(boss.Phases, p => Assert.All(p, slot => Assert.InRange(slot, 0, boss.Abilities.Length - 1)));
        }
    }

    [Fact]
    public void The_same_input_gives_the_same_fight()
    {
        string Play()
        {
            Duel d = Fight(ClassId.Shaman, ClassId.Flamecaller, gap: 8);
            var a = new Bot(0.8f, 1);
            var b = new Bot(0.8f, 2);
            for (int i = 0; i < 1500 && !d.Over; i++) d.Step(a.Think(d, 0), b.Think(d, 1));
            return Convert.ToHexString(Codec.Write(d, null));
        }
        Assert.Equal(Play(), Play());
    }

    [Fact]
    public void Class_balance_report()
    {
        // Not a proof of balance, but it catches a class that always or never wins.
        const int games = 40;
        foreach (ClassInfo c in Classes.All)
        {
            double wins = 0; int n = 0;
            foreach (ClassInfo e in Classes.All)
            {
                if (e == c) continue;
                double w = 0;
                for (int g = 0; g < games; g++)
                {
                    Duel d = new(Build.Fair(c.Id, Random(g)), Build.Fair(e.Id, Random(g * 7 + 3)), Arenas.Court, 0, (uint)g + 1);
                    var a = new Bot(0.85f, g + 1); var b = new Bot(0.85f, g + 900);
                    while (!d.Over) d.Step(a.Think(d, 0), b.Think(d, 1));
                    w += d.Winner == 0 ? 1 : d.Winner < 0 ? 0.5 : 0;
                }
                output.WriteLine($"{c.Name} against {e.Name}: {w / games:P0}");
                wins += w; n += games;
            }
            output.WriteLine($"{c.Name} overall: {wins / n:P0}");
            Assert.True(wins / n is > 0.15 and < 0.85, $"{c.Name} wins {wins / n:P0}");
        }
        static Loadout Random(int seed)
        {
            int[] p = Enumerable.Range(0, 6).OrderBy(i => (i * 7919 + seed * 104729) % 101).ToArray();
            return new Loadout { A = p[0], B = p[1], C = p[2], Passive = seed % 3 };
        }
    }
}

public class NetworkTests
{
    [Fact]
    public void A_snapshot_survives_the_trip_and_flips_for_the_other_side()
    {
        var d = new Duel(Build.Fair(ClassId.Shaman, new Loadout { A = 3, B = 1, C = 2, Passive = 0 }), Build.Fair(ClassId.Flamecaller, Loadout.Starter), Arenas.Court, 0);
        var a = new Bot(1, 3); var b = new Bot(1, 4);
        var same = new Duel(Build.Fair(ClassId.Shaman, Loadout.Starter), Build.Fair(ClassId.Flamecaller, Loadout.Starter), Arenas.Court, 0);
        var turned = new Duel(Build.Fair(ClassId.Flamecaller, Loadout.Starter), Build.Fair(ClassId.Shaman, Loadout.Starter), Arenas.Court, 0);
        for (int i = 0; i < 900 && !d.Over; i++)
        {
            d.Step(a.Think(d, 0), b.Think(d, 1));
            byte[] m = Codec.Write(d, null);
            Assert.True(m.Length < 15900);
            Codec.Read(same, new BinaryReader(new MemoryStream(m)), false, null);
            Codec.Read(turned, new BinaryReader(new MemoryStream(m)), true, null);
            Assert.Equal(d.Fighters.Count, same.Fighters.Count);
            Assert.Equal(d.Fighters[0].Hp, same.Fighters[0].Hp);
            Assert.Equal(d.Fighters[0].Hp, turned.Fighters[1].Hp);
            Assert.Equal(-d.Fighters[1].Pos.X, turned.Fighters[0].Pos.X);
            Assert.Equal(d.Zones.Count, turned.Zones.Count);
        }
        if (d.Winner >= 0) Assert.Equal(1 - d.Winner, turned.Winner);
    }

    [Fact]
    public void A_mission_snapshot_carries_its_markers()
    {
        var e = new Encounter(Missions.All[1], Build.Fair(ClassId.Hunter, Loadout.Starter), 5);
        for (int i = 0; i < 200; i++) e.Step(default);
        var view = new Duel(Build.Fair(ClassId.Hunter, Loadout.Starter), null, Missions.All[1].Arena, Duel.NoRing);
        var info = new FieldInfo();
        Codec.Read(view, new BinaryReader(new MemoryStream(Codec.Write(e.Duel, e))), false, info);
        Assert.Equal(e.Markers.Count, info.Markers.Count);
        Assert.Equal(e.Duel.Fighters.Count, view.Fighters.Count);
    }

    [Fact]
    public void Commands_cannot_break_the_speed_limit_or_invent_buttons()
    {
        byte[] m = CommandCodec.Write(new Command { Move = new V2(1, 1), Cast = 2, HasAim = true, Aim = new V2(3.21f, -4) });
        Command c = CommandCodec.Read(new BinaryReader(new MemoryStream(m)), true);
        Assert.InRange(c.Move.Len, 0.99, 1.001);
        Assert.Equal(-3.21f, c.Aim.X, 2);
        m[2] = 9;
        Assert.Throws<InvalidDataException>(() => CommandCodec.Read(new BinaryReader(new MemoryStream(m)), false));
    }

    [Fact]
    public void Illegal_player_data_is_refused()
    {
        var p = new PlayerInfo { Class = ClassId.Hunter, Outfit = 0, Wings = 20, Aura = 30, Spells = 60, Title = 70, Loadout = Loadout.Starter, Name = "Ann" };
        Assert.Equal("Ann", PlayerInfo.Read(new BinaryReader(new MemoryStream(p.Write()))).Name);
        p.Loadout = new Loadout { A = 1, B = 1, C = 2, Passive = -1 };
        Assert.Throws<InvalidDataException>(() => PlayerInfo.Read(new BinaryReader(new MemoryStream(p.Write()))));
        byte[] old = p.Write();
        old[0] = 1;
        Assert.Throws<VersionException>(() => PlayerInfo.Read(new BinaryReader(new MemoryStream(old))));
    }
}

public class MissionTests(ITestOutputHelper output)
{
    [Fact]
    public void There_are_thirty_missions_with_different_goals()
    {
        Assert.Equal(30, Missions.All.Length);
        Assert.Equal(5, Missions.All.Count(m => m.Boss >= 0));
        Assert.True(Missions.All.Select(m => m.Objective).Distinct().Count() >= 11);
        Assert.True(Missions.All.Select(m => m.Second.Text + m.Third.Text).Distinct().Count() >= 20);
        Assert.All(Missions.All, m => Assert.NotEmpty(m.Story));
    }

    // Plays every mission with a bot that also knows how to follow objectives.
    [Fact]
    public void Every_mission_can_end_and_can_be_won()
    {
        var never = new List<string>();
        for (int i = 0; i < Missions.All.Length; i++)
        {
            Mission m = Missions.All[i];
            int wins = 0; float time = 0;
            const int tries = 12;
            for (int g = 0; g < tries; g++)
            {
                var id = (ClassId)(g % 4);
                var hero = new Build { Class = Classes.Get(id), Progress = Progress.Typical(m.Level + 2), Gear = new Power(1.1f + 0.012f * i, 1.1f + 0.012f * i), Loadout = Loadout.Starter };
                var e = new Encounter(m, hero, (uint)(g + 1));
                var bot = new Bot(0.95f, g + 5);
                int ticks = 0;
                while (!e.Duel.Over && ticks++ < 30 * 400) e.Step(Follow(e, bot));
                Assert.True(e.Duel.Over, m.Name + " never ends");
                if (e.Won) wins++;
                time += e.Clock;
            }
            output.WriteLine($"{i + 1,2} {m.Name,-24} {m.Objective,-10} won {wins}/{tries}, {time / tries:0}s");
            if (wins == 0) never.Add(m.Name);
        }
        Assert.True(never.Count == 0, "Never won: " + string.Join(", ", never));
    }

    static Command Follow(Encounter e, Bot bot)
    {
        Command c = bot.Think(e.Duel, 0);
        V2? goal = null;
        for (int i = 0; i < e.Markers.Count; i++)
            if (!e.Markers[i].Done && e.Open(i) && (goal == null || (e.Markers[i].Pos - e.Hero.Pos).Len < (goal.Value - e.Hero.Pos).Len)) goal = e.Markers[i].Pos;
        if (e.Mission.Objective == Objective.Escort && e.Ally != null) goal = e.Ally.Pos + new V2(0, 1);
        if (goal == null) return c;
        V2 to = goal.Value - e.Hero.Pos;
        V2 dir = to.Norm;
        if (e.Duel.HitsSolid(e.Hero.Pos + dir * 0.8f, e.Hero.Body)) dir = (dir * 0.3f + dir.Side).Norm;
        c.Move = to.Len > 0.4f ? dir : new V2(0, 0);
        return c;
    }

    [Fact]
    public void A_hero_at_a_mission_portal_strikes_the_portal_and_not_its_guards()
    {
        foreach (ClassInfo c in Classes.All)
        {
            var d = new Duel(Build.Fair(c.Id, Loadout.Starter), null, Arenas.Court, Duel.NoRing) { AutoEnd = false };
            Fighter hero = d.Fighters[0];
            hero.Pos = new V2(0, 0);
            Fighter portal = d.AddUnit(Monsters.Portal, 5, Power.None, 1, new V2(0, 1.8f));
            Fighter guard = d.AddUnit(Monsters.Rattler, 5, Power.None, 1, new V2(0, -1));
            for (int i = 0; i < 40; i++) d.Step();
            Assert.True(portal.Taken > 0, c.Name);
            Assert.Equal(0, guard.Taken, 3);
        }
    }

    [Fact]
    public void Mission_portals_do_not_flood_the_field()
    {
        foreach (Mission m in Missions.All.Where(m => m.Objective == Objective.Portals))
        {
            var e = new Encounter(m, Build.Fair(ClassId.Guardian, Loadout.Starter), 3);
            for (int i = 0; i < 30 * 90; i++)
            {
                e.Hero.Hp = e.Hero.MaxHp;
                e.Step(default);
                // The limit, one wave unit and the pair that this unit may call itself.
                Assert.True(e.Duel.Fighters.Count(f => f.Team == 1 && f.Alive && !f.Class.Fixed) <= Duel.PortalCrowd + 4, m.Name);
            }
        }
    }

    [Fact]
    public void A_first_win_pays_full_and_a_replay_half_and_stars_only_grow()
    {
        var p = new Profile();
        p.Choose(ClassId.Hunter);
        Reward first = p.FinishMission(0, 1 | 2), again = p.FinishMission(0, 1);
        Assert.True(first.FirstClear);
        Assert.False(again.FirstClear);
        Assert.Equal(Missions.All[0].Gold, first.Gold);
        Assert.Equal(Missions.All[0].Gold / 2, again.Gold);
        Assert.Equal(3, p.Stars[0]);
        Assert.Equal(0, p.FinishMission(5, 7).Gold);        // still locked
    }

    [Fact]
    public void A_boss_trophy_and_its_item_come_once()
    {
        var p = new Profile();
        p.Choose(ClassId.Shaman);
        for (int i = 0; i < 5; i++) p.FinishMission(i, 1);
        Reward a = p.FinishMission(5, 1), b = p.FinishMission(5, 1);
        Assert.True(a.Trophy && a.Item.HasValue);
        Assert.True(!b.Trophy && !b.Item.HasValue);
        Assert.Equal(1, p.TrophyCount);
    }
}

public class ProfileTests
{
    static Profile Copy(Profile p, Dictionary<string, int> save = null)
    {
        save ??= new();
        p.Save((k, v) => save[k] = v);
        var q = new Profile();
        q.Load((k, d) => save.TryGetValue(k, out int v) ? v : d);
        return q;
    }

    [Fact]
    public void The_vocation_is_chosen_once()
    {
        var p = new Profile();
        Assert.False(p.Equip(0, 1));
        Assert.True(p.Choose(ClassId.Guardian));
        Assert.False(p.Choose(ClassId.Hunter));
        Assert.False(p.ChooseFromOldSave(ClassId.Hunter, (_, d) => d));
        Assert.Equal(0, p.Vocation);
        Assert.Equal(0, Copy(p).Vocation);
    }

    [Fact]
    public void Equipment_of_another_class_or_a_higher_level_is_refused()
    {
        var p = new Profile { Gold = 100000 };
        p.Choose(ClassId.Hunter);
        Assert.False(p.Buy(Items.IdOf(ItemSlot.Weapon, 0, ClassId.Guardian), false));
        Assert.False(p.Buy(Items.IdOf(ItemSlot.Weapon, 3, ClassId.Hunter), false));
        p.Hero.Level = 20;
        Assert.True(p.Buy(Items.IdOf(ItemSlot.Weapon, 3, ClassId.Hunter), false));
        Assert.True(p.Wear(p.Bag.Count - 1));
        Assert.True(p.TotalPower().Damage > 1.3f);
        Assert.False(p.Salvage(p.Bag.Count - 1));       // worn
    }

    [Fact]
    public void Skills_need_their_level_and_cannot_be_doubled()
    {
        var p = new Profile();
        p.Choose(ClassId.Shaman);
        Assert.False(p.Equip(0, 3));
        p.Hero.Level = 7;
        Assert.True(p.Equip(0, 3));
        Assert.True(p.Equip(1, 3));
        Assert.Equal(3, new[] { p.Loadout.A, p.Loadout.B, p.Loadout.C }.Distinct().Count());
        Assert.True(p.ChoosePassive(1));
        Assert.False(p.ChooseTalent(0, 1));
    }

    [Fact]
    public void A_full_save_is_the_same_after_loading()
    {
        var p = new Profile { Gold = 5000, Iron = 200, Dust = 50 };
        p.Choose(ClassId.Flamecaller);
        p.Hero.Level = 30;
        p.Buy(Items.IdOf(ItemSlot.Ring, 2, ClassId.Flamecaller), false);
        p.Wear(2);
        Assert.True(p.Upgrade(2));
        p.Train(1);
        p.ChooseTalent(0, 2); p.ChooseTalent(1, 1); p.ChooseTalent(2, 1);
        p.BuyLook(1); p.WearLook(1);
        p.FinishMission(0, 7);
        p.NewDay(20000);
        var a = new Dictionary<string, int>(); var b = new Dictionary<string, int>();
        Profile q = Copy(p, a);
        q.Save((k, v) => b[k] = v);
        Assert.Equal(a, b);
        Assert.Equal(p.TotalPower().Crit, q.TotalPower().Crit);
    }

    [Theory]
    [InlineData(0), InlineData(1), InlineData(2), InlineData(3), InlineData(4), InlineData(5), InlineData(6), InlineData(7), InlineData(8), InlineData(9), InlineData(10), InlineData(11), InlineData(12)]
    public void The_oldest_saves_keep_their_wins(int done)
    {
        var save = new Dictionary<string, int> { ["missions"] = done, ["gold"] = 777, ["c1.level"] = 9, ["c1.own0"] = 6, ["c1.worn0"] = 2, ["c1.own2"] = 2, ["c1.worn2"] = 1, ["c2.level"] = 4 };
        int Get(string k, int d) => save.TryGetValue(k, out int v) ? v : d;
        var p = new Profile();
        p.Load(Get);
        Assert.Equal(-1, p.Vocation);
        Assert.Equal(777, p.Gold);
        Assert.Equal(done, p.StarCount);        // one star for every old win, no free gold
        for (int c = 0; c < done / 3; c++) Assert.True(p.Restored(c));
        Assert.True(p.ChooseFromOldSave(ClassId.Hunter, Get));
        Assert.Equal(9, p.Hero.Level);
        Assert.Equal(3, p.Bag.Count(i => i.Info.Slot == ItemSlot.Weapon));
        Assert.Equal(Rarity.Rare, p.WornIn(ItemSlot.Weapon).Value.Info.Rarity);
        Assert.Equal(1, p.Wears[0]);
        Profile again = Copy(p, save);
        Assert.Equal(p.Bag.Count, again.Bag.Count);         // converting twice gives nothing twice
        Assert.Equal(Rarity.Rare, again.WornIn(ItemSlot.Weapon).Value.Info.Rarity);
        Assert.Equal(done, again.StarCount);
    }

    [Theory]
    [InlineData(0), InlineData(1), InlineData(2), InlineData(3), InlineData(5), InlineData(8), InlineData(11), InlineData(12)]
    public void An_old_save_keeps_its_road_open_however_often_it_is_loaded(int done)
    {
        var save = new Dictionary<string, int> { ["missions"] = done, ["trophies"] = (1 << (done / 3)) - 1 };
        int Get(string k, int d) => save.TryGetValue(k, out int v) ? v : d;
        var p = new Profile();
        for (int i = 0; i < 3; i++)
        {
            p.Load(Get);
            Assert.Equal(done, p.StarCount);
            Assert.Equal(done, p.Stats[(int)Stat.Missions]);
            Assert.Equal(done / 3, p.TrophyCount);
            p.Save((k, v) => save[k] = v);
        }
        for (int c = 0; c < done / 3; c++) Assert.True(p.Restored(c));
        int next = done / 3 * 6;
        Assert.True(p.Open(next));                                          // the chapter that was open stays open
        if (done % 3 == 2) for (int s = 0; s < 6; s++) Assert.True(p.Open(next + s));      // and so does its boss
        Assert.True(p.Next >= next);                                        // the map does not send a veteran back
    }

    [Fact]
    public void A_damaged_save_never_crashes_or_picks_a_class()
    {
        var rng = new Random(3);
        for (int i = 0; i < 300; i++)
        {
            var p = new Profile();
            p.Load((k, d) => k == "rt.hero" ? 99 : rng.Next(-5000, 5000));
            Assert.Equal(-1, p.Vocation);
            p = new Profile();
            p.Load((k, d) => k == "rt.hero" ? 1 : rng.Next(-5000, 5000));
            p.MissionBuild();
            Assert.InRange(p.Hero.Level, 1, 100);
        }
    }

    [Fact]
    public void Daily_rewards_come_once_and_turning_the_clock_back_does_not_help()
    {
        var p = new Profile();
        p.Choose(ClassId.Guardian);
        p.NewDay(100);
        Assert.True(p.ClaimLogin() > 0);
        Assert.Equal(0, p.ClaimLogin());
        p.NewDay(99);
        Assert.Equal(0, p.ClaimLogin());
        Assert.Equal(75, p.FirstWin());
        Assert.Equal(0, p.FirstWin());
        for (int i = 0; i < p.Stats.Length; i++) p.Stats[i] += 500;
        Assert.True(p.ClaimQuest(0));
        Assert.False(p.ClaimQuest(0));
        Assert.True(p.ClaimAchievement(0));
        Assert.False(p.ClaimAchievement(0));
    }

    [Fact]
    public void Gear_does_not_reach_equal_duels()
    {
        var p = new Profile { Gold = 100000 };
        p.Choose(ClassId.Guardian);
        p.Hero.Level = 60;
        p.Buy(Items.IdOf(ItemSlot.Weapon, 5, ClassId.Guardian), false);
        p.Wear(p.Bag.Count - 1);
        Build b = p.FairBuild();
        Assert.Equal(10, b.Progress.Level);
        Assert.Equal(1, b.Gear.Damage);
        Assert.All(b.Ranks, r => Assert.Equal(0, r));
    }

    [Fact]
    public void Rune_looks_cannot_be_bought_on_the_phone()
    {
        var p = new Profile { Gold = 100000, Threads = 100 };
        p.Choose(ClassId.Guardian);
        foreach (Cosmetic c in Cosmetics.All.Where(c => c.Runes > 0)) { Assert.False(p.BuyLook(c.Id)); Assert.False(p.WeaveLook(c.Id)); Assert.False(p.WearLook(c.Id)); }
    }

    [Fact]
    public void Live_balancing_is_limited_and_can_be_undone()
    {
        Ability a = Classes.Get(ClassId.Flamecaller).Abilities[5];
        float before = a.Power;
        Balance.Apply(new Dictionary<string, float> { ["Ember Seal.power"] = 100, ["Nonsense.power"] = 2 });
        Assert.Equal(before * 4, a.Power, 2);
        Balance.Apply(new Dictionary<string, float>());
        Assert.Equal(before, a.Power, 3);
    }
}

public class ScoringTests
{
    [Fact]
    public void Elo_follows_the_published_rule()
    {
        Assert.Equal(16, Scoring.Elo(1000, 1000, 1));
        Assert.Equal(-16, Scoring.Elo(1000, 1000, 0));
        Assert.Equal(0, Scoring.Elo(1000, 1000, 0.5));
        Assert.True(Scoring.Elo(1000, 1400, 1) > 28);
        Assert.Equal(1100, Scoring.SoftReset(1200));
    }

    [Theory]
    [InlineData(999, 0), InlineData(1000, 1), InlineData(1199, 1), InlineData(1200, 2), InlineData(1400, 3), InlineData(1600, 4), InlineData(1800, 5), InlineData(2000, 6), InlineData(2200, 7), InlineData(3000, 7)]
    public void Divisions(int rating, int division) => Assert.Equal(division, Scoring.Division(rating));

    [Fact]
    public void Overall_score_matches_the_worked_example()
    {
        Assert.Equal(6125, Scoring.Overall(9000, 1400, new[] { 4, 5, 6, 5 }));
        Assert.Equal(0, Scoring.Overall(0, 0, new int[4]));
        Assert.Equal(10000, Scoring.Overall(12000, 2400, new[] { 20, 20, 20, 20 }));
    }

    [Fact]
    public void Trials_score_between_zero_and_a_thousand()
    {
        Assert.Equal(0, Scoring.Trial(0, 10, 60));
        Assert.Equal(1000, Scoring.Trial(7, 30, 60));
        Assert.Equal(600, Scoring.Trial(1, 200, 60));
        Assert.Equal(12, Season.Trials.Length);
        Assert.True(Season.TrialOpen(2, 1));
        Assert.False(Season.TrialOpen(3, 1));
    }
}

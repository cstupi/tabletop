using Tabletop.Content;
using Tabletop.Engine.Effects;
using Tabletop.Engine.Properties;
using Tabletop.Engine.Rules;
using Tabletop.GameServer.Tests.Infrastructure;
using Tabletop.Geometry;
using Tabletop.Protocol;
using Tabletop.Protocol.Tests;
using Tabletop.Rules.Opr;
using static Tabletop.GameServer.Tests.Infrastructure.Armies;

namespace Tabletop.GameServer.Tests;

/// <summary>B: "as long as they haven't activated and moved during their activation this round" (army-books spec → B), the shipped AoF entries by name.</summary>
public partial class GfAofHandPartTests
{
    static void Moved(Sim sim, Unit unit) => sim.Append([new ConditionSet(new Subject(SubjectKind.Unit, unit.Id), GfNames.ActivatedAndMoved, true)]);

    static LiveSet Live(Sim sim, Unit attacker, Unit defender, AttackKind kind, string? action = null, double? range = 12)
    {
        var s = sim.State;
        var weapons = s.Projection.Models.Values.Where(m => m.UnitId == attacker.Id).SelectMany(m => m.Slot.Weapons).Select(w => w.Id).ToList();
        return LiveProperties.Settle(new Interaction(s, TestProperties.CoreAof, Party.Of(s, attacker.Id, Lookup.AliveModels(s, attacker.Id), weapons), Party.Whole(s, defender.Id), kind, action, range, []));
    }

    /// <summary>The rule rows only: the weapon's AP is itself a modifier on the roll.</summary>
    static int Mod(LiveSet l, Side side, string roll) => l.Effects(side, EffectKind.ModifyRoll).Where(x => x.Effect.TargetRoll == roll && x.Source.Entry.Name != "AP").Sum(x => x.Effect.EffectiveAmount(x.Source.Parameter));

    static int RangeCut(LiveSet l) => l.Effects(Side.Attacker, EffectKind.ModifyStat).Where(x => x.Effect.TargetStat is { Name: "Range" }).Sum(x => x.Effect.EffectiveAmount(x.Source.Parameter));

    static (Sim Sim, Unit Holder, Unit Enemy) Pair(params PropertyInstance[] rules)
    {
        var holder = Unit("H", "4+", "4+", [], 3, [P("Tough", 9), .. rules]);
        var enemy = Unit("E", "4+", "4+", [], 1, [], Gun("Rifle", "24\"", 1), Melee("Blade", 1));
        return (Sim.Aof(State([holder], [enemy]), 6), holder, enemy);
    }

    /// <summary>The defense rows of the next shot at `holder`, as the roll to block carried them.</summary>
    static int BlockBonus(Sim sim, Unit shooter, Unit holder, string rule)
    {
        sim.Start(GfNames.AttackSequence, new SequenceContext(shooter.Id, [holder.Id], shooter.Models.SelectMany(m => m.Weapons.Select(w => w.Id)).Take(1).ToList(), GfNames.Hold));
        return sim.Steps("roll-to-block").Last().Rolls.SelectMany(r => r.Modifiers).Where(m => m.Source == rule).Sum(m => m.Amount);
    }

    [Fact]
    public void Guarded_blocks_at_plus_1_unactivated_and_after_a_Hold_not_after_its_Advance_and_again_next_round()
    {
        var (sim, g, e) = Pair(P("Guarded"));
        Assert.Equal(1, BlockBonus(sim, e, g, "Guarded"));
        sim.Append([new ActionRecorded(g.Id, GfNames.Hold)]);
        sim.Start(GfNames.HoldSeq, new SequenceContext(g.Id, [], [], GfNames.Hold));
        Drain(sim);
        Assert.Equal(1, BlockBonus(sim, e, g, "Guarded"));

        sim.Append([new ActionRecorded(g.Id, GfNames.Advance)]);
        sim.Start(GfNames.AdvanceSeq, new SequenceContext(g.Id, [], [], GfNames.Advance));
        var at = ((OnTable)sim.Model(g.Models[0].Id).Location).Placement;
        sim.Answer(Samples.Team1, new Destinations([.. g.Models.Select(m => new ModelRelocation(m.Id, sim.Model(m.Id).Location,
            new OnTable(new Placement(((OnTable)sim.Model(m.Id).Location).Placement.Position with { X = at.Position.X + 4 }, new Yaw(0)))))]));
        Drain(sim);
        Assert.Contains(GfNames.ActivatedAndMoved, sim.Unit(g.Id).Conditions);
        Assert.Equal(0, BlockBonus(sim, e, g, "Guarded"));

        sim.Append([.. GrimdarkFutureRules.Aof36.OnRoundStarted(sim.State, TestProperties.CoreAof, 2), new RoundStarted(2, [Samples.Team1, Samples.Team2], [])]);
        Assert.Equal(1, BlockBonus(sim, e, g, "Guarded"));
    }

    [Theory]
    [InlineData("Sturdy", "defense", 1)]
    [InlineData("Hold the Line", "morale", 1)]
    public void The_plus_1_rules_stop_after_the_move_and_their_Enhanced_form_keeps_them(string rule, string roll, int amount)
    {
        var (sim, h, e) = Pair(P(rule));
        Assert.Equal(amount, Mod(Live(sim, e, h, AttackKind.Shooting), Side.Defender, roll));
        Moved(sim, h);
        Assert.Equal(0, Mod(Live(sim, e, h, AttackKind.Shooting), Side.Defender, roll));

        var (esim, eh, ee) = Pair(P(rule), P("Enhanced " + rule));
        Moved(esim, eh);
        Assert.Equal(amount, Mod(Live(esim, ee, eh, AttackKind.Shooting), Side.Defender, roll));
    }

    [Theory]
    [InlineData("Screened")]
    [InlineData("Changebound")]
    [InlineData("Empyrean Spirit")]
    public void The_minus_1_to_hit_rules_stop_after_the_move_and_their_Enhanced_form_keeps_them(string rule)
    {
        var (sim, h, e) = Pair(P(rule));
        foreach (var (kind, action) in new[] { (AttackKind.Shooting, (string?)null), (AttackKind.Melee, GfNames.Charge) })
            Assert.Equal(-1, Mod(Live(sim, e, h, kind, action), Side.Attacker, "hit"));
        Moved(sim, h);
        Assert.Equal(0, Mod(Live(sim, e, h, AttackKind.Shooting), Side.Attacker, "hit"));

        if (rule == "Screened") return;                       // no Enhanced Screened in the books
        var (esim, eh, ee) = Pair(P(rule), P("Enhanced " + rule));
        Moved(esim, eh);
        Assert.Equal(-1, Mod(Live(esim, ee, eh, AttackKind.Shooting), Side.Attacker, "hit"));
    }

    [Theory]
    [InlineData("Shadowborn")]
    [InlineData("Wild Veil")]
    [InlineData("Ranged Shrouding")]
    public void The_range_rules_cut_4_inches_while_unmoved_and_their_Enhanced_form_after_the_move(string rule)
    {
        var (sim, h, e) = Pair(P(rule));
        Assert.Equal(-4, RangeCut(Live(sim, e, h, AttackKind.Shooting)));
        Moved(sim, h);
        Assert.Equal(0, RangeCut(Live(sim, e, h, AttackKind.Shooting)));
        if (rule == "Ranged Shrouding") return;
        var (esim, eh, ee) = Pair(P(rule), P("Enhanced " + rule));
        Moved(esim, eh);
        Assert.Equal(-4, RangeCut(Live(esim, ee, eh, AttackKind.Shooting)));
    }

    [Fact]
    public void Enhanced_Shadowborn_takes_4_inches_off_a_shots_range_after_the_unit_moved()
    {
        var shooter = Unit("S", "4+", "4+", [], 1, [], Gun("Rifle", "12\"", 1));
        var target = Unit("T", "4+", "4+", [], 1, [P("Shadowborn"), P("Enhanced Shadowborn")]);
        var sim = Sim.Aof(State([shooter], [target], x1: -5, x2: 5), 6);
        Moved(sim, target);
        var range = Assert.Single(GrimdarkFutureRules.Aof36.ShotRanges(sim.State, TestProperties.CoreAof, shooter.Id, target.Id));
        Assert.Equal((12.0, 8.0), (range.Printed, range.Inches));
    }

    [Fact]
    public void Melee_Shrouding_cuts_the_charge_by_2_while_unmoved()
    {
        var (sim, h, e) = Pair(P("Melee Shrouding"));
        Assert.Equal(-2, Live(sim, e, h, AttackKind.Melee, GfNames.Charge).Effects(Side.Attacker, EffectKind.ModifyStat).Sum(x => x.Effect.EffectiveAmount(x.Source.Parameter)));
        Moved(sim, h);
        Assert.Equal(0, Live(sim, e, h, AttackKind.Melee, GfNames.Charge).Effects(Side.Attacker, EffectKind.ModifyStat).Sum(x => x.Effect.EffectiveAmount(x.Source.Parameter)));
    }

    static int[] Ignores(Sim sim, Unit attacker, Unit defender, AttackKind kind) =>
        [.. RollEffects.OwnRolls(Live(sim, attacker, defender, kind), Side.Defender, c => c is { Kind: EffectKind.OverrideResult, TargetResult: TargetResult.Wound }).Select(r => r.Roll.Threshold ?? 0).Order()];

    [Fact]
    public void Angelic_Blessing_ignores_a_spells_wound_on_2_plus_and_a_shots_on_6_plus_only_while_unmoved()
    {
        var (sim, h, e) = Pair(P("Angelic Blessing"));
        Assert.Equal([2], Ignores(sim, e, h, AttackKind.Spell));
        Assert.Equal([6], Ignores(sim, e, h, AttackKind.Shooting));
        Assert.Equal([6], Ignores(sim, e, h, AttackKind.Melee));
        Moved(sim, h);
        Assert.Equal([2], Ignores(sim, e, h, AttackKind.Spell));
        Assert.Empty(Ignores(sim, e, h, AttackKind.Shooting));

        var (esim, eh, ee) = Pair(P("Angelic Blessing"), P("Enhanced Angelic Blessing"));
        Moved(esim, eh);
        Assert.Equal([2], Ignores(esim, ee, eh, AttackKind.Spell));
        Assert.Equal([6], Ignores(esim, ee, eh, AttackKind.Shooting));
    }

    [Fact]
    public void Versatile_Defense_offers_its_pick_only_while_unmoved()
    {
        var entry = TestProperties.CoreAof.Entry("Versatile Defense")!;
        Assert.All(entry.Effects.Where(r => r.Kind == EffectKind.SetCondition), r => Assert.Contains(r.Conditions, c => c.Kind == ConditionKind.ActorState && c.Comparison == Comparison.Neq));
    }
}

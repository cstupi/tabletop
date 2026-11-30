using Tabletop.Content;
using Tabletop.Engine.Effects;
using Tabletop.Engine.Rules;
using Tabletop.GameServer.Tests.Infrastructure;
using Tabletop.Geometry;
using Tabletop.Protocol;
using Tabletop.Protocol.Tests;
using Tabletop.Rules.Opr;
using static Tabletop.GameServer.Tests.Infrastructure.Armies;

namespace Tabletop.GameServer.Tests;

/// <summary>A: the AoF army books' "closest valid target" rules (army-books spec → A) as the shipped AoF set holds them, by name.</summary>
public partial class GfAofHandPartTests
{
    static Unit Archer(params PropertyInstance[] rules) => Unit("A", "4+", "4+", [], 1, rules, Gun("Bow", "24\"", 1), Melee("Blade", 1));
    static Unit Mark(string name) => Unit(name, "4+", "4+", [], 1, [P("Tough", 9)], Melee("Fist", 1));

    static void Place(Sim sim, params (Unit Unit, double X, double Y)[] at) =>
        sim.Append([new ModelsMoved([.. at.Select(a => new ModelRelocation(a.Unit.Models[0].Id, sim.Model(a.Unit.Models[0].Id).Location,
            new OnTable(new Placement(new Point3(a.X, a.Y, 0), new Yaw(0)))))])]);

    static void Drain(Sim sim)
    {
        for (var i = 0; i < 80; i++)
        {
            var open = sim.State.Projection.OpenAsks.Values.FirstOrDefault(a => a.Ask.Teams.Any(t => !a.Answers.ContainsKey(t)));
            if (open is null) return;
            var team = open.Ask.Teams.First(t => !open.Answers.ContainsKey(t));
            sim.Answer(team, open.Ask switch
            {
                { Question: "strike_back" } => new Chosen("strike"),
                { Question: "counter" } => new Chosen("pass"),
                { Legal: Allocation al } => new Allocated(new Dictionary<Guid, int> { [al.Targets[0]] = al.Amount }),
                { Legal: PieceSelection ps } when ps.Min > 0 => new SelectedPieces([ps.Eligible[0]]),
                { Question: AskQuestions.Confirm } => new Confirmed(),
                _ => new Passed(),
            });
        }
    }

    /// <summary>The attacks `unit` made, by target: the extra hits scored and the modifiers its rolls to block carried.</summary>
    static (int Extra, IReadOnlyList<string> BlockMods) Outcome(Sim sim, Guid unit, Guid target)
    {
        var frame = sim.Emitted.OfType<SequenceStarted>().Single(s => s.Sequence == GfNames.AttackSequence && s.Context.ActorUnitId == unit && s.Context.TargetUnitIds.Single() == target);
        var resolve = sim.Emitted.OfType<SequenceStarted>().Where(s => s.Sequence == GfNames.ResolveHits && s.Context.ActorUnitId == unit).Select(s => s.FrameId).ToHashSet();
        var mods = sim.Steps("roll-to-block").Where(s => resolve.Contains(s.FrameId)).SelectMany(s => s.Rolls).SelectMany(r => r.Modifiers).Select(m => $"{m.Source}{m.Amount:+0;-0}");
        return (sim.Steps("score-hits").Single(s => s.FrameId == frame.FrameId).Values!["extra_hits"], [.. mods]);
    }

    /// <summary>`a` at (20, 24) shoots `pick` of Near (10" off) and Far (14" off), every die a 6.</summary>
    static (int Extra, IReadOnlyList<string> BlockMods) ShootOf(Unit a, bool near)
    {
        var (n, f) = (Mark("Near"), Mark("Far"));
        var sim = Sim.Aof(State([a], [n, f]), 6);
        Place(sim, (a, 20, 24), (n, 30, 24), (f, 20, 38));
        sim.Append([new ActionRecorded(a.Id, GfNames.Hold)]);
        sim.Start(GfNames.Shooting, new SequenceContext(a.Id, [], [], GfNames.Hold));
        var target = near ? n : f;
        sim.Answer(Samples.Team1, new Assigned(new Dictionary<string, Guid> { ["Bow"] = target.Id }));
        Drain(sim);
        return Outcome(sim, a.Id, target.Id);
    }

    /// <summary>`a` at (30, 24) charges Near (4" off) or Far (7" off), every die a 6.</summary>
    static (int Extra, IReadOnlyList<string> BlockMods) ChargeOf(Unit a, bool near)
    {
        var (n, f) = (Mark("Near"), Mark("Far"));
        var sim = Sim.Aof(State([a], [n, f]), 6);
        Place(sim, (a, 30, 24), (n, 34, 24), (f, 30, 31));
        sim.Append([new ActionRecorded(a.Id, GfNames.Charge)]);
        sim.Start(GfNames.ChargeSeq, new SequenceContext(a.Id, [], [], GfNames.Charge));
        var target = near ? n : f;
        sim.Answer(Samples.Team1, new SelectedPieces([target.Id]));
        var at = ((OnTable)sim.Model(target.Models[0].Id).Location).Placement.Position;
        sim.Answer(Samples.Team1, new Destinations([new ModelRelocation(a.Models[0].Id, sim.Model(a.Models[0].Id).Location, new OnTable(new Placement(at with { X = at.X - 1.3 }, new Yaw(0))))]));
        Drain(sim);
        return Outcome(sim, a.Id, target.Id);
    }

    [Theory]
    [InlineData("Ferocious")]
    [InlineData("Lucky")]
    [InlineData("Buccaneer")]
    public void A_6_to_hit_on_the_closest_target_adds_a_hit_and_on_the_farther_none(string rule)
    {
        Assert.Equal(1, ShootOf(Archer(P(rule)), near: true).Extra);
        Assert.Equal(0, ShootOf(Archer(P(rule)), near: false).Extra);
    }

    [Theory]
    [InlineData("Ferocious")]
    [InlineData("Lucky")]
    public void A_charge_into_the_closest_target_adds_a_hit_and_into_the_farther_none(string rule)
    {
        Assert.Equal(1, ChargeOf(Archer(P(rule)), near: true).Extra);
        Assert.Equal(0, ChargeOf(Archer(P(rule)), near: false).Extra);
    }

    [Fact]
    public void Buccaneer_adds_nothing_on_a_charge()
    {
        Assert.Equal(0, ChargeOf(Archer(P("Buccaneer")), near: true).Extra);
        Assert.Equal(1, ChargeOf(Archer(P("Ferocious")), near: true).Extra);
    }

    [Theory]
    [InlineData("Ferocious")]
    [InlineData("Lucky")]
    [InlineData("Buccaneer")]
    public void The_Enhanced_form_adds_the_hit_on_every_target(string rule)
    {
        Assert.Equal(1, ShootOf(Archer(P(rule), P("Enhanced " + rule)), near: true).Extra);
        Assert.Equal(1, ShootOf(Archer(P(rule), P("Enhanced " + rule)), near: false).Extra);
    }

    [Fact]
    public void Havocbound_gives_AP_1_against_the_closest_target_only_and_its_Enhanced_form_against_both()
    {
        Assert.Contains("AP-1", ShootOf(Archer(P("Havocbound")), near: true).BlockMods);
        Assert.DoesNotContain("AP-1", ShootOf(Archer(P("Havocbound")), near: false).BlockMods);
        Assert.Contains("AP-1", ShootOf(Archer(P("Havocbound"), P("Enhanced Havocbound")), near: false).BlockMods);
        Assert.Contains("AP-1", ChargeOf(Archer(P("Havocbound")), near: true).BlockMods);
        Assert.DoesNotContain("AP-1", ChargeOf(Archer(P("Havocbound")), near: false).BlockMods);
    }

    [Theory]
    [InlineData("Warbound")]
    [InlineData("Destroyer")]
    public void A_raw_1_to_block_deals_a_wound_against_the_closest_target_only(string rule)
    {
        var (near, far) = (WoundsTaken(rule, near: true), WoundsTaken(rule, near: false));
        Assert.Equal((2, 1), (near, far));          // the failed block's wound and, on the closest target, one more
    }

    /// <summary>Every die a 1 except the hit: the block is a raw 1, a Tough(9) target takes its wound(s).</summary>
    static int WoundsTaken(string rule, bool near)
    {
        var a = Archer(P(rule));
        var (n, f) = (Mark("Near"), Mark("Far"));
        var sim = Sim.Aof(State([a], [n, f]), 6, 1);
        Place(sim, (a, 20, 24), (n, 30, 24), (f, 20, 38));
        sim.Append([new ActionRecorded(a.Id, GfNames.Hold)]);
        sim.Start(GfNames.Shooting, new SequenceContext(a.Id, [], [], GfNames.Hold));
        var target = near ? n : f;
        sim.Answer(Samples.Team1, new Assigned(new Dictionary<string, Guid> { ["Bow"] = target.Id }));
        Drain(sim);
        return sim.Model(target.Models[0].Id).Wounds;
    }
}

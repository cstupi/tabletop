using Tabletop.Content;
using Tabletop.Engine.Engine;
using Tabletop.Engine.Dice;
using Tabletop.Engine.Rules;
using Tabletop.Engine.Scheduler;
using Tabletop.GameServer.Tests.Infrastructure;
using Tabletop.Geometry;
using Tabletop.Protocol;
using Tabletop.Protocol.Tests;
using Tabletop.Rules.Opr;
using static Tabletop.GameServer.Tests.Infrastructure.Armies;

namespace Tabletop.GameServer.Tests;

/// <summary>GfCarrying: Relic Hunt and Capture &amp; Hold's carried markers (3.5.1 pp.25-26, 3.6.0 pp.24-25).</summary>
public class GfCarryingTests
{
    static readonly Guid T1 = Samples.Team1, T2 = Samples.Team2;
    const string Gf36 = RuleSets.Gf360Id, Gf35 = RuleSets.Gf351Id;

    static GfScoringTests.Game Game(string scoring = "relic_hunt", string rules = Gf36) => new(scoring, rules, (12, 24), (60, 24));
    static Sim Play(GfScoringTests.Game g, IScheduler? scheduler = null) => new(g.S, g.S.Rules, TestProperties.Core36, new ScriptedDice([4]), scheduler);
    static ConditionSet Shaken(Guid unit) => new(new Subject(SubjectKind.Unit, unit), GfNames.Shaken, true);
    static ModelsMoved Removed(GfScoringTests.Game g, Tabletop.Content.Unit unit) =>
        new(unit.Models.Select(m => new ModelRelocation(m.Id, g.S.Projection.Models[m.Id].Location, new OnShelf())).ToList());

    /// <summary>Red carries the first marker from round 1.</summary>
    static GfScoringTests.Game Carried(string scoring = "relic_hunt", string rules = Gf36)
    {
        var g = Game(scoring, rules);
        g.Put(g.Red, 12, 24);
        g.End(1);
        return g;
    }

    [Fact]
    public void A_seized_marker_leaves_the_table_and_its_carrier_keeps_it()
    {
        var g = Game();
        g.Put(g.Red, 12, 24);
        Assert.Equal([new ObjectiveControlSet(g.Markers[0], T1), new ObjectiveCarried(g.Markers[0], g.Red.Id)], g.End(1));
        Assert.Equal(g.Red.Id, g.S.Projection.CarriedMarkers[g.Markers[0]]);
        Assert.DoesNotContain(g.S.Projection.MarkersOnTable, m => m.Id == g.Markers[0]);
        g.Put(g.Blue, 12, 24);                                                     // where it stood: nothing is left to contest
        Assert.Empty(g.End(2));
        Assert.Equal([T1], g.Winners);
        Assert.Equal(1, g.S.Rules.Scores(g.S)!.Teams[T1]);
    }

    [Theory]
    [InlineData(Gf36, 1 + 2 + 3 + 4)]
    [InlineData(Gf35, 1 + 1 + 1 + 1 + 1)]                                          // p.26: and 1 VP at the end for more markers
    public void Capture_and_hold_pays_a_carried_marker_every_round(string rules, int total)
    {
        var g = Carried("capture_and_hold", rules);
        for (var r = 2; r <= 4; r++) g.End(r);
        Assert.Equal((total, 0), g.Vp);
        Assert.Equal([T1], g.Winners);
    }

    [Fact]
    public void A_Shaken_carrier_drops_its_marker_where_the_opponent_places_it()
    {
        var g = Carried(); var sim = Play(g);
        Assert.Empty(sim.Run());
        g.Apply(Shaken(g.Red.Id));
        sim.Run();
        var ask = sim.AskFor(T2);
        var place = Assert.IsType<MarkerPlacement>(ask.Legal);
        Assert.Equal((g.Markers[0], 1d), (place.MarkerId, place.Within));
        Assert.Equal(new Point2(12, 24), Assert.Single(place.Near).Placement.Position.Horizontal);
        var edge = 24 + place.Near[0].Body.Base.A / 2;
        Assert.True(place.Allows(new Point2(12, edge + 0.99)));
        Assert.False(place.Allows(new Point2(12, edge + 1.01)));
        Assert.IsType<Tabletop.Engine.Dispatch.Refused>(Strict(g).Dispatch(new AnswerAsk(ask.Id, new MarkerPlaced(new Point3(20, 24, 0))), P2, T2));
        sim.Answer(T2, new MarkerPlaced(new Point3(13, 24, 0)));
        Assert.Empty(g.S.Projection.CarriedMarkers);
        Assert.Equal(new Point3(13, 24, 0), g.S.Projection.MarkersOnTable.Single(m => m.Id == g.Markers[0]).Position);
        Assert.Equal(T1, g.S.Projection.Control[g.Markers[0]]);                    // p.6: still its team's until seized or contested
        Assert.Empty(g.S.Projection.Stack);
        g.Put(g.Blue, 13, 24);                                                     // Red is Shaken, so Blue seizes it
        Assert.Equal([new ObjectiveControlSet(g.Markers[0], T2), new ObjectiveCarried(g.Markers[0], g.Blue.Id)], g.End(2));
    }

    static Sim Strict(GfScoringTests.Game g)
    {
        var info = g.S.Info with { Enforcement = Enforcement.Strict };
        var applier = new EventApplier(g.S.Board, info);
        foreach (var e in g.S.Applier.Log) applier.Apply(e);
        return new Sim(new GameState(info, g.S.Board, applier, g.S.Rules), g.S.Rules, TestProperties.Core36, new ScriptedDice([4]));
    }

    [Fact]
    public void A_destroyed_carrier_drops_its_markers_one_at_a_time_where_it_last_stood()
    {
        var g = Carried(); var sim = Play(g);
        g.Put(g.Red, 60, 24); g.End(2);                                            // now two
        g.Apply(Removed(g, g.Red));
        sim.Run();
        var first = Assert.IsType<MarkerPlacement>(sim.AskFor(T2).Legal);
        Assert.Equal(new Point2(60, 24), Assert.Single(first.Near).Placement.Position.Horizontal);
        sim.Answer(T2, new MarkerPlaced(new Point3(60, 24, 0)));
        var second = Assert.IsType<MarkerPlacement>(sim.AskFor(T2).Legal);
        Assert.NotEqual(first.MarkerId, second.MarkerId);
        sim.Answer(T2, new MarkerPlaced(new Point3(61, 24, 0)));
        Assert.Empty(g.S.Projection.CarriedMarkers);
        Assert.Null(sim.AskForOrNull(T2));
    }

    [Fact]
    public void A_carrier_inside_a_transport_keeps_its_marker_until_it_is_destroyed_there()
    {
        var g = Carried(); var sim = Play(g);
        g.Put(g.Blue, 40, 10);                                                     // any model stands in for the transport
        g.Apply(new ModelsMoved([new ModelRelocation(g.Red.Models[0].Id, g.S.Projection.Models[g.Red.Models[0].Id].Location, new Inside(g.Blue.Models[0].Id))]));
        Assert.Empty(sim.Run());
        Assert.Empty(g.End(2));
        Assert.Equal(g.Red.Id, g.S.Projection.CarriedMarkers[g.Markers[0]]);
        g.Apply(Removed(g, g.Red)); g.Apply(Removed(g, g.Blue));
        sim.Run();
        Assert.Equal(new Point2(40, 10), Assert.Single(Assert.IsType<MarkerPlacement>(sim.AskFor(T2).Legal).Near).Placement.Position.Horizontal);
    }

    [Fact]
    public void The_team_picks_the_carrier_when_several_of_its_units_seize_a_marker()
    {
        var g = Game(); var sim = Play(g);
        // Red's second unit: Armies.State gives each side one here, so Blue joins team 1 for this test.
        var info = g.S.Info with { Participants = [.. g.S.Info.Participants.Select(p => p.TeamId == T2 ? p with { TeamId = T1 } : p)] };
        var state = new GameState(info, g.S.Board, g.S.Applier, g.S.Rules);
        g.Put(g.Red, 12, 24); g.Put(g.Blue, 12, 22);
        var start = Assert.IsType<SequenceStart>(state.Rules.BeforeRoundEnd(state, TestProperties.Core36, 1));
        sim = new Sim(state, state.Rules, TestProperties.Core36, new ScriptedDice([4]));
        sim.Start(start.Sequence, start.Context);
        var options = Assert.IsType<Options>(sim.AskFor(T1).Legal);
        Assert.Equal(["Red", "Blue"], options.Choices.Select(c => c.Label));
        sim.Answer(T1, new Chosen(options.Choices[1].Id));
        Assert.Equal(g.Blue.Id, state.Projection.CarriedMarkers[g.Markers[0]]);
        Assert.Equal(T1, state.Projection.Control[g.Markers[0]]);
        Assert.Null(state.Rules.BeforeRoundEnd(state, TestProperties.Core36, 1));
    }

    [Fact]
    public void The_other_scorings_carry_nothing()
    {
        var g = Game("progressive");
        g.Put(g.Red, 12, 24);
        Assert.Equal([new ObjectiveControlSet(g.Markers[0], T1), new ScoreSet(T1, 1, 1)], g.End(1));
        Assert.Null(g.S.Rules.BeforeRoundEnd(g.S, TestProperties.Core36, 1));
    }
}

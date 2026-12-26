using Tabletop.Content;
using Tabletop.Engine.Dice;
using Tabletop.Engine.Scheduler;
using Tabletop.GameServer.Tests.Infrastructure;
using Tabletop.Geometry;
using Tabletop.Protocol;
using Tabletop.Protocol.Tests;
using Tabletop.Rules.Opr;
using static Tabletop.GameServer.Tests.Infrastructure.Armies;

namespace Tabletop.GameServer.Tests;

/// <summary>
/// #151: a rule that is all a unit is offered opens at once, its first question naming it (Ask.Rule), and declining that question passes the window and uses
/// nothing. #158: a unit activated inside a Transport makes the choices of its activation's start.
/// </summary>
public class GfDirectOffersTests
{
    static Sim Holding(Unit a, int[] dice, params Unit[] theirs)
    {
        var sim = Sim.Aof(State([a], theirs, x1: -4, x2: 4), dice);
        sim.Start(GfNames.HoldSeq, new SequenceContext(a.Id, [], [], GfNames.Hold));
        return sim;
    }

    static Destinations By(Sim sim, Unit unit, double dx) => new(unit.Models.Select(m =>
    {
        var at = ((OnTable)sim.Model(m.Id).Location).Placement;
        return new ModelRelocation(m.Id, sim.Model(m.Id).Location, new OnTable(at with { Position = at.Position with { X = at.Position.X + dx } }));
    }).ToList());

    static Sim Fought(Unit charger, Unit defender)
    {
        var sim = Sim.Gf36(State([charger], [defender], x1: 0, x2: 1.3), Enumerable.Repeat(2, 80).ToArray());
        Fight(sim, charger, defender);
        return sim;
    }

    static void Fight(Sim sim, Unit charger, Unit defender)
    {
        sim.Start(GfNames.Melee, new SequenceContext(charger.Id, [defender.Id], [], GfNames.Charge));
        for (var i = 0; i < 20; i++)
        {
            var open = sim.State.Projection.OpenAsks.Values.FirstOrDefault(o => o.Ask.Rule is null)?.Ask;
            if (open is null) return;
            sim.Answer(open.Teams[0], open.AllowPass ? new Passed() : new Chosen("pass"));
        }
    }

    [Fact]
    public void A_rolled_move_is_rolled_and_asked_at_once_naming_the_rule_and_its_roll()
    {
        var a = Unit("A", "4+", "4+", [], 1, [P("Wave-Step")]);
        var ask = Holding(a, [3], Unit("E", "4+", "4+", [], 1, [])).AskFor(Samples.Team1);
        Assert.Equal(("move", "Wave-Step", "Wave-Step: rolled 3, move up to 2\"", true), (ask.Question, ask.Rule, ask.Prompt, ask.AllowPass));
    }

    [Fact]
    public void One_choice_of_effect_opens_on_its_effects()
    {
        var a = Unit("A", "4+", "4+", [], 1, [P("Vinci Tech")]);
        var ask = Holding(a, [4], Unit("E", "4+", "4+", [], 1, [])).AskFor(Samples.Team1);
        Assert.Equal(("choose_effect", "Vinci Tech"), (ask.Question, ask.Rule));
        Assert.Equal(2, Assert.IsType<Options>(ask.Legal).Choices.Count);
    }

    [Fact]
    public void Two_rules_are_a_list_and_a_skip_of_the_one_picked_returns_to_it()
    {
        var a = Unit("A", "4+", "4+", [], 1, [P("Vinci Tech"), P("Wave-Step")]);
        var sim = Holding(a, [3], Unit("E", "4+", "4+", [], 1, []));
        Assert.Equal((AskQuestions.React, 2), (sim.AskFor(Samples.Team1).Question, sim.Offered(Samples.Team1).Count));
        sim.Use(Samples.Team1, $"Vinci Tech|{a.Id:N}");
        sim.Answer(Samples.Team1, new Passed());
        Assert.Equal((AskQuestions.React, 2), (sim.AskFor(Samples.Team1).Question, sim.Offered(Samples.Team1).Count));   // the skip used nothing
        sim.Use(Samples.Team1, $"Wave-Step|{a.Id:N}");
        sim.Answer(Samples.Team1, By(sim, a, 1));
        Assert.Equal("Vinci Tech", sim.AskFor(Samples.Team1).Rule);                                                      // the one left opens at once
        sim.Answer(Samples.Team1, new Passed());
        Assert.Empty(sim.State.Projection.Stack);
    }

    [Fact]
    public void A_once_per_game_rule_is_asked_for_first()
    {
        var a = Unit("A", "4+", "4+", [], 1, [P("Speed Feat")]);
        var sim = Sim.Gf36(State([a], [Unit("E", "4+", "4+", [], 1, [])]), 4);
        sim.Start(GfNames.AdvanceSeq, new SequenceContext(a.Id, [], [], GfNames.Advance));
        Assert.Equal(AskQuestions.React, sim.AskFor(Samples.Team1).Question);
    }

    [Fact]
    public void A_skipped_hit_and_run_is_still_the_units_to_use_that_round()
    {
        var charger = Unit("C", "4+", "4+", [], 3, [], Melee("Claws", 1)); var defender = Unit("D", "4+", "4+", [], 3, [P("Hit & Run Fighter")], Melee("Spear", 1));
        var sim = Fought(charger, defender);
        Assert.Equal("Hit & Run Fighter", sim.AskFor(Samples.Team2).Rule);
        sim.Answer(Samples.Team2, new Passed());
        Assert.Empty(sim.State.Projection.Stack);
        Fight(sim, charger, defender);
        Assert.Equal("Hit & Run Fighter", sim.AskFor(Samples.Team2).Rule);
        sim.Answer(Samples.Team2, By(sim, defender, 3));
        Fight(sim, charger, defender);
        Assert.Null(sim.AskForOrNull(Samples.Team2));                                                                    // used this round
    }

    [Fact]
    public void A_skip_is_not_asked_again_when_the_other_teams_use_reopens_the_window()
    {
        var charger = Unit("C", "4+", "4+", [], 3, [P("Hit & Run Fighter")], Melee("Claws", 1)); var defender = Unit("D", "4+", "4+", [], 3, [P("Hit & Run Fighter")], Melee("Spear", 1));
        var sim = Fought(charger, defender);
        sim.Answer(Samples.Team2, new Passed());
        sim.Answer(Samples.Team1, By(sim, charger, -3));
        Assert.Empty(sim.State.Projection.Stack);
    }

    /// <summary>The activate Ask of a unit inside a Transport, the Transport's stand 5.5" from the enemy.</summary>
    static (Sim Sim, Unit Unit) Embarked(params PropertyInstance[] rules)
    {
        var a = Unit("A", "4+", "4+", [], 1, rules, Melee("Fist", 1));
        var bus = Unit("Bus", "4+", "4+", [], 1, [P("Transport", 11), P("Tough", 3)]);
        var e = Unit("E", "4+", "4+", [], 1, [], Melee("Fist", 1)); var far = Unit("Far", "4+", "4+", [], 1, [], Melee("Fist", 1));
        var props = TestProperties.CoreAof;
        var sim = new Sim(State([a, bus], [e, far]).Under(RuleSets.Aof36Id), GrimdarkFutureRules.Aof36, props, new ScriptedDice(Enumerable.Repeat(4, 200).ToArray()), new AlternatingActivationScheduler(props));
        ModelRelocation To(Unit u, double x, double y) => new(u.Models[0].Id, sim.Model(u.Models[0].Id).Location, new OnTable(new Placement(new Point3(x, y, 0), new Yaw(0))));
        sim.Append([new ModelsMoved([To(bus, 20, 20), To(e, 25.5, 20), To(far, 24, 25.5), new ModelRelocation(a.Models[0].Id, sim.Model(a.Models[0].Id).Location, new Inside(bus.Models[0].Id))]),
            new RoundStarted(1, [Samples.Team1, Samples.Team2], []), new PhaseStarted(SchedulerBase.RoundsPhase)]);
        sim.Run();
        return (sim, a);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void A_unit_inside_a_transport_picks_its_effect_and_charges_out_with_it(int effect)
    {
        var (sim, a) = Embarked(P("Vinci Tech"));
        sim.Answer(Samples.Team1, new Chosen(ActivationOption.Id(a.Id, ActivationOption.Activate)));
        var ask = sim.AskFor(Samples.Team1);
        Assert.Equal("Vinci Tech", ask.Rule);
        var choice = Assert.IsType<Options>(ask.Legal).Choices[effect].Id;
        sim.Answer(Samples.Team1, new Chosen(choice));
        Assert.Contains(choice, sim.Unit(a.Id).Conditions);
        sim.Answer(Samples.Team1, new Chosen(ActivationOption.Id(a.Id, GfNames.Charge)));
        var targets = Assert.IsType<PieceSelection>(sim.AskFor(Samples.Team1).Legal);
        var closest = Assert.Single(targets.Closest!);                                                                   // measured from the Transport
        sim.Answer(Samples.Team1, new SelectedPieces([closest]));
        sim.Answer(Samples.Team1, new Destinations([new ModelRelocation(a.Models[0].Id, sim.Model(a.Models[0].Id).Location, new OnTable(new Placement(new Point3(24.2, 20, 0), new Yaw(0))))]));
        for (var i = 0; i < 20 && sim.Steps("roll-to-hit").Count == 0; i++)
        {
            var open = sim.State.Projection.OpenAsks.Values.First().Ask;
            sim.Answer(open.Teams[0], open.AllowPass ? new Passed() : new Chosen(((Options)open.Legal).Choices[0].Id));
        }
        Assert.Contains("Vinci Tech", sim.Emitted.OfType<StepCompleted>().SelectMany(s => s.Applied ?? []));
    }

    [Fact]
    public void A_unit_inside_a_transport_is_offered_no_move_as_it_activates()
    {
        var (sim, a) = Embarked(P("Wave-Step"));
        Assert.DoesNotContain(((Options)sim.AskFor(Samples.Team1).Legal).Choices, c => c.Id == ActivationOption.Id(a.Id, ActivationOption.Activate));
    }
}

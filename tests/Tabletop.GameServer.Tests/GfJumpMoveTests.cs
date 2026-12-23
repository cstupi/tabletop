using Tabletop.Content;
using Tabletop.Engine.Dice;
using Tabletop.Engine.Rules;
using Tabletop.Engine.Interpreter;
using Tabletop.Engine.Properties;
using Tabletop.GameServer.Tests.Infrastructure;
using Tabletop.Geometry;
using Tabletop.Protocol;
using Tabletop.Protocol.Tests;
using Tabletop.Rules.Opr;
using static Tabletop.GameServer.Tests.Infrastructure.Armies;

namespace Tabletop.GameServer.Tests;

/// <summary>
/// A placement taken inside the move it belongs to (spec 2026-12-22-teleport-in-one-drag-design.md): one answer holds walk, jump and walk. Teleport: "Once per
/// activation, before attacking, you may place this model anywhere fully within 3" of its position when using Advance/Charge actions, or fully within 6" of
/// its position when using Rush actions." AoF Ethereal: "Once per activation, before attacking, you may place this model anywhere fully within 6" of its
/// position. If you do, this model moves -6" when using Advance, and -6" when using Rush/Charge until the end of that activation."
/// Unless a test says otherwise A's models stand at x 10, 1.5" apart from y 24 up, on 1.26" bases, and E's one model far off at (60, 44).
/// </summary>
public class GfJumpMoveTests
{
    const string Teleport = "Teleport", Ethereal = "Ethereal";

    static readonly (double X, double Y)[] Far = [(60, 44)];

    /// <summary>The unit's action started, its move Ask open.</summary>
    static Sim Game(string rules, Unit a, string action, Unit? e = null, (double X, double Y)[]? enemies = null, TerrainPlacement[]? terrain = null,
        Enforcement enforcement = Enforcement.Strict, (double X, double Y)[]? at = null, PropertySet? props = null, StateChange[]? before = null, int die = 4)
    {
        e ??= Unit("E", "4+", "4+", [], 1, []);
        var state = State([a], [e], enforcement: enforcement, terrain: terrain).Under(rules);
        var sim = new Sim(state, GrimdarkFutureRules.Of(rules), props ?? PropsOf(rules), new ScriptedDice(Enumerable.Repeat(die, 60).ToArray()));
        sim.Append([new ModelsMoved([.. a.Models.Select((m, i) => Put(sim, m.Id, at?[i] ?? (10, 24 + 1.5 * i))), .. e.Models.Select((m, i) => Put(sim, m.Id, (enemies ?? Far)[i]))])]);
        sim.Append([.. before ?? []]);
        Act(sim, a.Id, action);
        return sim;
    }

    static PropertySet PropsOf(string rules) => rules switch { RuleSets.Gf351Id => TestProperties.Core, RuleSets.Gf360Id => TestProperties.Core36, _ => TestProperties.CoreAof };

    static void Act(Sim sim, Guid unit, string action)
    {
        sim.Append([new ActionRecorded(unit, action)]);
        sim.Start(action == GfNames.Advance ? GfNames.AdvanceSeq : action == GfNames.Rush ? GfNames.RushSeq : action == GfNames.Charge ? GfNames.ChargeSeq : GfNames.HoldSeq,
            new SequenceContext(unit, [], [], action));
    }

    static Unit Mover(string rule, int models = 1, params PropertyInstance[] more) => Unit("A", "4+", "4+", [], models, [P(rule), .. more], Melee("Fist", 1));

    /// <summary>The unit with its last model (a joined Hero, say) holding no rule.</summary>
    static Unit Mixed(string rule, int models = 3)
    {
        var a = Mover(rule, models);
        return a with { Models = [.. a.Models.SkipLast(1), a.Models[^1] with { Properties = [] }] };
    }

    static Placement Pose(double x, double y) => new(new Point3(x, y, 0), new Yaw(0));
    static ModelRelocation Put(Sim sim, Guid m, (double X, double Y) at) => new(m, sim.Model(m).Location, new OnTable(Pose(at.X, at.Y)));
    static Point3 Where(Sim sim, Guid m) => ((OnTable)sim.Model(m).Location).Placement.Position;
    static MoveRegion Region(Sim sim) => Assert.IsType<MoveRegion>(sim.AskFor(Samples.Team1).Legal);

    /// <summary>One model's drag: its walk to `from`, its jump to `to`, and its walk on to `end`.</summary>
    static Destinations Drag(Sim sim, Guid m, string rule, (double X, double Y) from, (double X, double Y) to, (double X, double Y) end, bool stop = false) =>
        new([Put(sim, m, end)], stop, [new ModelJump(m, rule, Pose(from.X, from.Y), Pose(to.X, to.Y))]);

    static Destinations All(params Destinations[] each) => new([.. each.SelectMany(d => d.Moves)], false, [.. each.SelectMany(d => d.Jumps ?? [])]);

    static string? Breach(Sim sim, Destinations answer) => sim.State.Rules.AnswerBreach(sim.State, sim.AskFor(Samples.Team1), answer)?.Rule;

    static TerrainPlacement Piece(double x, double y, double width, double length, TerrainDeclarations d, VolumeKind kind = VolumeKind.Area, double height = 3) =>
        new(Guid.CreateVersion7(), VisualRef.OfBuiltin("piece"), new Point3(x, y, 0), new Yaw(0), 1,
            [new TerrainVolume(Guid.CreateVersion7(), new Volume(kind, Footprint.Rect(width, length), new Point2(0, 0), new Yaw(0), 0, height, d, null))]);

    /// <summary>A strip 4" wide from edge to edge, x 14..18, so there is no way round it.</summary>
    static TerrainPlacement Strip(TerrainDeclarations d) => Piece(16, 24, 4, 48, d);

    static List<ModelsMoved> MovesOf(Sim sim) => [.. sim.Steps("move").SelectMany(s => s.Changes.OfType<ModelsMoved>())];

    // --- how far -----------------------------------------------------------------------------------------------------------------------------------

    /// <summary>The spec's rules table. The whole distance stands on the Ask; what a jump takes off the walk stands on its offer.</summary>
    [Theory]
    [InlineData(RuleSets.Gf351Id, Teleport, GfNames.Advance, 6, 3, 0)]
    [InlineData(RuleSets.Gf351Id, Teleport, GfNames.Rush, 12, 6, 0)]
    [InlineData(RuleSets.Gf360Id, Teleport, GfNames.Advance, 6, 3, 0)]
    [InlineData(RuleSets.Gf360Id, Teleport, GfNames.Rush, 12, 6, 0)]
    [InlineData(RuleSets.Aof36Id, Teleport, GfNames.Advance, 6, 3, 0)]
    [InlineData(RuleSets.Aof36Id, Teleport, GfNames.Rush, 12, 6, 0)]
    [InlineData(RuleSets.Aof36Id, Ethereal, GfNames.Advance, 6, 6, 6)]
    [InlineData(RuleSets.Aof36Id, Ethereal, GfNames.Rush, 12, 6, 6)]
    public void One_answer_holds_the_whole_walk_and_the_jump_and_no_more(string rules, string rule, string action, double distance, double within, double less)
    {
        var a = Mover(rule); var m = a.Models[0].Id;
        var sim = Game(rules, a, action);
        var region = Region(sim);
        Assert.Equal(distance, region.Allowance);
        var offer = Assert.Single(region.Jumps!);
        Assert.Equal((rule, within, less), (offer.Rule, offer.Within, offer.Less));
        Assert.Equal([m], offer.ModelIds);
        Assert.Null(offer.WalkOver);
        Assert.Null(region.Slowed);
        Assert.False(region.Stoppable);                                                     // no window opens at a stop; the clients offer one for the jump

        var walk = distance - less;
        (double, double) At(double dx) => (10 + dx, 24);
        foreach (var first in new[] { 0, walk / 2, walk })                                // before the walk, in the middle of it, after it
        {
            Assert.Null(Breach(sim, Drag(sim, m, rule, At(first), At(first + within), At(walk + within))));
            Assert.Equal(GfNames.MoveAllowanceRule, Breach(sim, Drag(sim, m, rule, At(first), At(first + within), At(walk + within + 0.1))));
            Assert.Equal(GfNames.MoveNotOfferedRule, Breach(sim, Drag(sim, m, rule, At(first), At(first + within + 0.1), At(walk + within))));
        }
        Assert.Equal(GfNames.MoveAllowanceRule, Breach(sim, Drag(sim, m, rule, At(walk + 0.1), At(walk + 0.1 + within), At(walk + 0.1 + within))));
        Assert.Null(Breach(sim, new Destinations([Put(sim, m, At(distance))])));          // no jump: the walk is the whole distance
    }

    [Theory]
    [InlineData(RuleSets.Gf351Id, Teleport)]
    [InlineData(RuleSets.Gf360Id, Teleport)]
    [InlineData(RuleSets.Aof36Id, Teleport)]
    [InlineData(RuleSets.Aof36Id, Ethereal)]
    public void The_move_is_one_step_of_walk_jump_and_walk(string rules, string rule)
    {
        var a = Mover(rule); var m = a.Models[0].Id;
        var sim = Game(rules, a, GfNames.Rush);
        sim.Answer(Samples.Team1, Drag(sim, m, rule, (13, 24), (13, 29), (16, 29)));
        Assert.Equal(new Point3(16, 29, 0), Where(sim, m));
        var step = Assert.Single(sim.Steps("move"), s => s.Changes.OfType<ModelsMoved>().Any());
        var moved = step.Changes.OfType<ModelsMoved>().ToList();
        Assert.Equal([null, rule, null], moved.Select(x => x.Rule));
        Assert.Equal([(10.0, 24.0, 13.0, 24.0), (13, 24, 13, 29), (13, 29, 16, 29)], moved.Select(x => Assert.Single(x.Moves)).Select(x =>
            (((OnTable)x.From).Placement.Position.X, ((OnTable)x.From).Placement.Position.Y, ((OnTable)x.To).Placement.Position.X, ((OnTable)x.To).Placement.Position.Y)));
        Assert.Contains(rule, step.Applied!);
        Assert.Equal(60, step.Values!["distance_used_tenths"]);                           // 3" and 3": the jump is no part of the walk
        Assert.DoesNotContain(sim.Emitted.OfType<SequenceStarted>(), s => s.Sequence == GfNames.RepositionSeq);
        Assert.Null(sim.AskForOrNull(Samples.Team1));                                     // Commit was the end of it: no prompt follows
        Assert.Equal(rule == Ethereal, sim.Model(m).Conditions.Contains(GfNames.Ethereal));
    }

    [Theory]
    [InlineData(0, 6, 6, 1)]        // only the jump
    [InlineData(0, 6, 9, 2)]        // the jump, then a walk
    [InlineData(4, 10, 10, 2)]      // a walk, then the jump
    public void A_leg_of_nothing_is_not_recorded(double from, double to, double end, int legs)
    {
        var a = Mover(Teleport); var m = a.Models[0].Id;
        var sim = Game(RuleSets.Gf360Id, a, GfNames.Rush);
        sim.Answer(Samples.Team1, Drag(sim, m, Teleport, (10 + from, 24), (10 + to, 24), (10 + end, 24)));
        Assert.Equal(legs, MovesOf(sim).Count);
        Assert.Single(MovesOf(sim), x => x.Rule == Teleport);
        Assert.Equal(10 + end, Where(sim, m).X, 9);
    }

    [Fact]
    public void A_jump_alone_is_a_move()
    {
        var a = Mover(Teleport);
        var sim = Game(RuleSets.Gf360Id, a, GfNames.Rush);
        sim.Answer(Samples.Team1, Drag(sim, a.Models[0].Id, Teleport, (10, 24), (15, 24), (15, 24)));
        Assert.Contains(GfNames.Moved, sim.Unit(a.Id).Conditions);
        Assert.Contains(GfNames.ActivatedAndMoved, sim.Unit(a.Id).Conditions);
    }

    [Fact]
    public void Under_warn_a_jump_no_rule_gives_is_dropped_and_the_model_walks()
    {
        var a = Mixed(Teleport, 2); var (m, hero) = (a.Models[0].Id, a.Models[1].Id);
        var sim = Game(RuleSets.Gf360Id, a, GfNames.Rush, enforcement: Enforcement.Warn);
        Assert.Equal([m], Assert.Single(Region(sim).Jumps!).ModelIds);
        sim.Answer(Samples.Team1, Drag(sim, m, Teleport, (12, 24), (19, 24), (20, 24)));                            // 7": farther than the rule places
        Assert.All(MovesOf(sim), x => Assert.Null(x.Rule));
        Assert.Equal(20, Where(sim, m).X, 9);
        sim = Game(RuleSets.Gf360Id, a, GfNames.Rush);
        Assert.IsType<Tabletop.Engine.Dispatch.Refused>(sim.Dispatch(new AnswerAsk(sim.AskFor(Samples.Team1).Id, Drag(sim, hero, Teleport, (10, 25.5), (14, 25.5), (14, 25.5))), Samples.P1, Samples.Team1));
    }

    // --- the ground ---------------------------------------------------------------------------------------------------------------------------------

    /// <summary>Owner ruling: "if a unit jumps INTO difficult/dangerous it's as if it moved into it … However a unit can teleport past it".</summary>
    [Theory]
    [InlineData(TerrainDeclarations.Difficult)]
    [InlineData(TerrainDeclarations.Steep)]
    public void Difficult_ground_jumped_over_caps_nothing_and_landed_in_caps_the_walk(TerrainDeclarations d)
    {
        var a = Mover(Teleport); var m = a.Models[0].Id;
        var strip = d == TerrainDeclarations.Steep ? Piece(16, 24, 4, 48, d, VolumeKind.Solid, 2) : Strip(d);
        var sim = Game(RuleSets.Gf360Id, a, GfNames.Rush, terrain: [strip]);
        Assert.Null(Breach(sim, Drag(sim, m, Teleport, (13.2, 24), (18.8, 24), (27.6, 24))));                        // 3.2" and 8.8": the whole 12"
        Assert.Null(Breach(sim, Drag(sim, m, Teleport, (13.2, 24), (16, 24), (18.7, 24))));                          // 3.2" and 2.7": under 6"
        Assert.Equal(GfNames.DifficultCapRule, Breach(sim, Drag(sim, m, Teleport, (13.2, 24), (16, 24), (18.9, 24)))); // 3.2" and 2.9": over it
        Assert.Null(Breach(sim, Drag(sim, m, Teleport, (10.4, 24), (16.3, 24), (16.3, 24))));                         // the jump's own length is no part of the cap
        Assert.Equal(GfNames.DifficultCapRule, Breach(sim, new Destinations([Put(sim, m, (19, 24))])));
    }

    [Theory]
    [InlineData(RuleSets.Gf360Id, 18.8, 0)]
    [InlineData(RuleSets.Gf360Id, 16, 1)]
    [InlineData(RuleSets.Gf351Id, 18.8, 0)]
    [InlineData(RuleSets.Gf351Id, 16, 1)]
    public void Dangerous_ground_tests_a_model_that_lands_in_it_not_one_that_jumps_over_it(string rules, double lands, int tests)
    {
        var a = Mover(Teleport); var m = a.Models[0].Id;
        var sim = Game(rules, a, GfNames.Rush, terrain: [Strip(TerrainDeclarations.Dangerous)]);
        sim.Answer(Samples.Team1, Drag(sim, m, Teleport, (13.2, 24), (lands, 24), (lands, 24)));                      // no walk after it: the landing itself is the moving in
        Assert.Equal(tests, sim.Steps("test").Count);
    }

    /// <summary>3.6.0 p.12 Unstable: "moves over 6” when moving into or through unstable terrain"; a jump's inches are not walked.</summary>
    [Theory]
    [InlineData(18, 0)]      // 3.2" and 2" of walking
    [InlineData(20.5, 1)]    // 3.2" and 4.5"
    public void Unstable_ground_counts_the_walks_alone(double end, int tests)
    {
        var a = Mover(Teleport); var m = a.Models[0].Id;
        var sim = Game(RuleSets.Gf360Id, a, GfNames.Rush, terrain: [Strip(TerrainDeclarations.DangerousOnRushCharge)]);
        sim.Answer(Samples.Team1, Drag(sim, m, Teleport, (13.2, 24), (16, 24), (end, 24)));
        Assert.Equal(tests, sim.Steps("test").Count);
    }

    [Fact]
    public void A_wall_is_jumped_over_never_landed_in_and_never_walked_through()
    {
        var a = Mover(Teleport); var m = a.Models[0].Id;
        var sim = Game(RuleSets.Gf360Id, a, GfNames.Rush, terrain: [Strip(TerrainDeclarations.Impassable)]);
        Assert.Null(Breach(sim, Drag(sim, m, Teleport, (13, 24), (19, 24), (27, 24))));
        Assert.Equal(GfNames.MoveImpassableRule, Breach(sim, Drag(sim, m, Teleport, (13, 24), (16, 24), (16, 24))));
        Assert.Equal(GfNames.MoveImpassableRule, Breach(sim, Drag(sim, m, Teleport, (13, 24), (16, 24), (20, 24))));   // not on the way either
        Assert.Equal(GfNames.MoveImpassableRule, Breach(sim, Drag(sim, m, Teleport, (19, 24), (21, 24), (21, 24))));   // the walk to the jump
    }

    [Fact]
    public void A_jump_does_not_leave_the_table()
    {
        var a = Mover(Teleport); var m = a.Models[0].Id;
        var sim = Game(RuleSets.Gf360Id, a, GfNames.Rush, at: [(3, 24)]);
        Assert.Equal(GfNames.MoveOffTableRule, Breach(sim, Drag(sim, m, Teleport, (3, 24), (0.3, 24), (5, 24))));
    }

    // --- other units --------------------------------------------------------------------------------------------------------------------------------

    /// <summary>Owner ruling: the 1" holds "only when move ends".</summary>
    [Fact]
    public void A_landing_on_the_way_may_be_within_one_inch_and_the_moves_end_may_not()
    {
        var a = Mover(Teleport); var m = a.Models[0].Id;
        var sim = Game(RuleSets.Gf360Id, a, GfNames.Rush, enemies: [(15, 24)]);
        Assert.Null(Breach(sim, Drag(sim, m, Teleport, (12.9, 24), (17, 24), (20, 24))));                               // 0.84" and 0.74" clear of it on the way
        Assert.Equal(GfNames.MoveSeparationRule, Breach(sim, Drag(sim, m, Teleport, (12.9, 24), (17, 24), (17, 24))));
        Assert.Equal(GfNames.MoveOverlapRule, Breach(sim, Drag(sim, m, Teleport, (12.9, 24), (15.5, 24), (15.5, 24))));
        Assert.Equal(GfNames.MoveThroughModelsRule, Breach(sim, Drag(sim, m, Teleport, (12.9, 24), (15.5, 24), (20, 24))));   // on its base, on the way
    }

    [Fact]
    public void A_landing_on_the_way_is_not_inside_another_unit()
    {
        var a = Mover(Teleport); var m = a.Models[0].Id;
        var sim = Game(RuleSets.Gf360Id, a, GfNames.Rush, Unit("E", "4+", "4+", [], 2, []), [(15, 21), (15, 27)]);
        Assert.Equal(GfNames.MoveThroughModelsRule, Breach(sim, Drag(sim, m, Teleport, (12, 24), (15, 24), (20, 24))));      // 2.37" from either model, between them
        Assert.Null(Breach(sim, Drag(sim, m, Teleport, (12, 24), (15, 24), (15, 24))));                                       // the move may end there
        Assert.Null(Breach(sim, Drag(sim, m, Teleport, (13, 24), (17, 24), (20, 24))));                                       // and pass over
    }

    // --- stops ------------------------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void After_a_stop_a_model_that_has_jumped_is_offered_none_and_the_others_keep_theirs()
    {
        var a = Mover(Teleport, 2); var (m, n) = (a.Models[0].Id, a.Models[1].Id);
        var sim = Game(RuleSets.Gf360Id, a, GfNames.Rush);
        sim.Answer(Samples.Team1, new Destinations([Put(sim, m, (12, 24)), Put(sim, n, (12, 25.5))], Continues: true));
        Assert.Equal(10, Region(sim).Allowance, 9);
        Assert.Equal([m, n], Assert.Single(Region(sim).Jumps!).ModelIds);                                                    // a walk does not use it
        sim.Answer(Samples.Team1, Drag(sim, m, Teleport, (12, 24), (12, 27), (12, 27), stop: true));
        Assert.Equal(10, Region(sim).Allowance, 9);
        Assert.Equal([n], Assert.Single(Region(sim).Jumps!).ModelIds);
        sim.Answer(Samples.Team1, Drag(sim, n, Teleport, (12, 25.5), (17, 25.5), (17, 25.5), stop: true));
        Assert.Null(Region(sim).Jumps);
    }

    /// <summary>The owner, 2026-12-23: the jump may still be taken by hand, a stop where it leaves and a second drag, or a third to walk on. Each is its own Undo.</summary>
    [Theory]
    [InlineData(RuleSets.Gf351Id, Teleport, GfNames.Rush, 2, 6, 4)]
    [InlineData(RuleSets.Gf360Id, Teleport, GfNames.Rush, 2, 6, 4)]
    [InlineData(RuleSets.Gf360Id, Teleport, GfNames.Advance, 2, 3, 4)]
    [InlineData(RuleSets.Aof36Id, Teleport, GfNames.Rush, 2, 6, 4)]
    [InlineData(RuleSets.Aof36Id, Ethereal, GfNames.Rush, 2, 6, 4)]
    public void A_jump_may_be_taken_by_hand_between_stops(string rules, string rule, string action, double walk, double within, double onward)
    {
        var a = Mover(rule); var m = a.Models[0].Id;
        var sim = Game(rules, a, action);
        (double, double) At(double dx) => (10 + dx, 24);
        sim.Answer(Samples.Team1, new Destinations([Put(sim, m, At(walk))], Continues: true));
        Assert.Equal([m], Assert.Single(Region(sim).Jumps!).ModelIds);                                                       // no window, the move goes on
        sim.Answer(Samples.Team1, Drag(sim, m, rule, At(walk), At(walk + within), At(walk + within), stop: true));
        Assert.Null(Region(sim).Jumps);
        sim.Answer(Samples.Team1, new Destinations([Put(sim, m, At(walk + within + onward))]));
        Assert.Equal(10 + walk + within + onward, Where(sim, m).X, 9);
        Assert.Null(sim.AskForOrNull(Samples.Team1));
        foreach (var back in new[] { walk + within, walk, 0 })
        {
            UndoLast(sim);
            Assert.Equal(10 + back, Where(sim, m).X, 9);
        }
    }

    [Fact]
    public void A_whole_walk_with_a_stop_still_has_the_jump()
    {
        var a = Mover(Teleport); var m = a.Models[0].Id;
        var sim = Game(RuleSets.Gf360Id, a, GfNames.Rush);
        sim.Answer(Samples.Team1, new Destinations([Put(sim, m, (22, 24))], Continues: true));
        Assert.Equal(0, Region(sim).Allowance, 9);
        sim.Answer(Samples.Team1, Drag(sim, m, Teleport, (22, 24), (28, 24), (28, 24)));
        Assert.Equal(28, Where(sim, m).X, 9);
        Assert.Null(sim.AskForOrNull(Samples.Team1));
    }

    [Theory]
    [InlineData(4, 8, 6)]        // 2" of its own 6" left of the 8"
    [InlineData(6, 6, 6)]        // none left: the jump alone
    [InlineData(6.5, 5.5, -1)]   // it has walked more than it may with the jump
    public void Ethereal_is_not_taken_after_more_walking_than_it_leaves(double walked, double left, double less)
    {
        var a = Mover(Ethereal); var m = a.Models[0].Id;
        var sim = Game(RuleSets.Aof36Id, a, GfNames.Rush);
        sim.Answer(Samples.Team1, new Destinations([Put(sim, m, (10 + walked, 24))], Continues: true));
        Assert.Equal(left, Region(sim).Allowance, 9);
        if (less < 0) { Assert.Null(Region(sim).Jumps); return; }
        Assert.Equal(less, Assert.Single(Region(sim).Jumps!).Less, 9);
        var x = 10 + walked;
        Assert.Null(Breach(sim, Drag(sim, m, Ethereal, (x, 24), (x + 6, 24), (x + 6 + left - less, 24))));
        Assert.Equal(GfNames.MoveAllowanceRule, Breach(sim, Drag(sim, m, Ethereal, (x, 24), (x + 6, 24), (x + 6 + left - less + 0.1, 24))));
    }

    [Fact]
    public void After_a_stop_only_the_models_that_took_Ethereal_are_slowed()
    {
        var a = Mixed(Ethereal, 2); var (m, hero) = (a.Models[0].Id, a.Models[1].Id);
        var sim = Game(RuleSets.Aof36Id, a, GfNames.Rush);
        sim.Answer(Samples.Team1, Drag(sim, m, Ethereal, (13, 24), (13, 27), (13, 27), stop: true) with
            { Moves = [Put(sim, m, (13, 27)), Put(sim, hero, (13, 25.5))] });
        var region = Region(sim);
        Assert.Equal(9, region.Allowance, 9);
        Assert.Null(region.Jumps);
        Assert.Equal(6, Assert.Single(region.Slowed!, kv => kv.Key == m).Value, 9);                                            // 3" of its own 6"
        Assert.Null(Breach(sim, new Destinations([Put(sim, m, (16, 27)), Put(sim, hero, (16, 25.5))])));
        Assert.Equal(GfNames.MoveAllowanceRule, Breach(sim, new Destinations([Put(sim, m, (16.1, 27)), Put(sim, hero, (16, 25.5))])));
        sim.Answer(Samples.Team1, new Destinations([Put(sim, hero, (16, 25.5))], Continues: true));                              // the Hero alone, 3" more
        Assert.Equal(6, Region(sim).Allowance, 9);
        Assert.Equal(3, Region(sim).Slowed![m], 9);                                                                             // its own 3" are left it still
    }

    // --- a unit where some can jump and some cannot -------------------------------------------------------------------------------------------------

    /// <summary>Owner ruling: "etherial is on the model and the rules apply. the total distance still matches normal move. its just some can jump and some cant."</summary>
    [Fact]
    public void A_joined_hero_without_Ethereal_walks_its_whole_distance_beside_models_that_jump()
    {
        var a = Mixed(Ethereal); var (m, n, hero) = (a.Models[0].Id, a.Models[1].Id, a.Models[2].Id);
        var sim = Game(RuleSets.Aof36Id, a, GfNames.Rush);
        Assert.Equal([m, n], Assert.Single(Region(sim).Jumps!).ModelIds);
        Destinations Drags(double walk, double heroWalk) => All(Drag(sim, m, Ethereal, (10 + walk, 24), (16 + walk, 24), (16 + walk, 24)),
            Drag(sim, n, Ethereal, (10 + walk, 25.5), (16 + walk, 25.5), (16 + walk, 25.5)), new Destinations([Put(sim, hero, (10 + heroWalk, 27))]));
        Assert.Equal(GfNames.MoveAllowanceRule, Breach(sim, Drags(6.1, 12)));
        Assert.Equal(GfNames.MoveAllowanceRule, Breach(sim, Drags(6, 12.1)));
        sim.Answer(Samples.Team1, Drags(6, 12));
        Assert.Equal([22.0, 22, 22], a.Models.Select(x => Math.Round(Where(sim, x.Id).X, 6)));
        Assert.Equal([true, true, false], a.Models.Select(x => sim.Model(x.Id).Conditions.Contains(GfNames.Ethereal)));
        // One record of the walks, one of the jumps.
        Assert.Equal([(null, 3), (Ethereal, 2)], MovesOf(sim).Select(x => (x.Rule, x.Moves.Count)));
    }

    /// <summary>A stop is no way round the cap: what was walked before it counts, so a jump into difficult ground after more than 6" is refused as the same
    /// move in one drag is, while one past it goes.</summary>
    [Theory]
    [InlineData(RuleSets.Gf351Id)]
    [InlineData(RuleSets.Gf360Id)]
    public void A_jump_into_difficult_ground_counts_the_walk_before_a_stop(string rules)
    {
        foreach (var (y, breach) in new[] { (28.0, (string?)null), (32.5, GfNames.DifficultCapRule) })       // 5" and 9.01" to x 13
        {
            var a = Mover(Teleport); var m = a.Models[0].Id;
            var sim = Game(rules, a, "Rush", terrain: [Strip(TerrainDeclarations.Difficult)]);
            Assert.Equal(breach, Breach(sim, Drag(sim, m, Teleport, (13, y), (16, y), (16, y))));
            sim.Answer(Samples.Team1, new Destinations([Put(sim, m, (13, y))], Continues: true));
            Assert.Equal(breach, Breach(sim, Drag(sim, m, Teleport, (13, y), (16, y), (16, y))));
            Assert.Null(Breach(sim, Drag(sim, m, Teleport, (13, y), (18.8, y), (18.8, y))));
        }
    }

    /// <summary>Owner ruling: "If a hero needs to pass by difficult tho, it will get capped at 6"". p.11 holds every model's walk to it.</summary>
    [Fact]
    public void A_hero_walking_through_a_wood_is_held_to_six_inches_and_the_jumps_are_not()
    {
        var a = Mixed(Ethereal); var (m, n, hero) = (a.Models[0].Id, a.Models[1].Id, a.Models[2].Id);
        var sim = Game(RuleSets.Aof36Id, a, GfNames.Rush, terrain: [Strip(TerrainDeclarations.Difficult)]);
        Destinations Drags(double heroWalk) => All(Drag(sim, m, Ethereal, (13.2, 24), (19, 24), (19, 24)), Drag(sim, n, Ethereal, (13.2, 25.5), (19, 25.5), (19, 25.5)),
            new Destinations([Put(sim, hero, (10 + heroWalk, 27))]));
        var (ask, region) = (sim.AskFor(Samples.Team1), Region(sim));
        Assert.Null(GfMoves.DifficultCapBreach(sim.State, ask, region, Drags(6)));                          // the others have moved 9" in all
        Assert.Equal(GfNames.DifficultCapRule, Breach(sim, Drags(9)));
    }

    [Fact]
    public void A_hero_that_goes_round_the_wood_the_others_jump_walks_its_whole_distance()
    {
        var a = Mixed(Ethereal); var (m, n, hero) = (a.Models[0].Id, a.Models[1].Id, a.Models[2].Id);
        var sim = Game(RuleSets.Aof36Id, a, GfNames.Rush, terrain: [Piece(16, 24.9, 4, 5, TerrainDeclarations.Difficult)]);   // y 22.4..27.4
        var answer = All(Drag(sim, m, Ethereal, (13.2, 24), (19, 24), (21, 24)), Drag(sim, n, Ethereal, (13.2, 25.5), (19, 25.5), (21, 25.5)),
            new Destinations([Put(sim, hero, (21, 27))]));
        Assert.Null(Breach(sim, answer));                                                                                  // 11" and the bend
    }

    [Fact]
    public void Without_a_jump_Ethereal_slows_nobody()
    {
        var a = Mover(Ethereal); var m = a.Models[0].Id;
        var sim = Game(RuleSets.Aof36Id, a, GfNames.Rush);
        sim.Answer(Samples.Team1, new Destinations([Put(sim, m, (22, 24))]));
        Assert.Equal(22, Where(sim, m).X, 9);
        Assert.DoesNotContain(GfNames.Ethereal, sim.Model(m).Conditions);
        Assert.DoesNotContain(sim.Steps("move"), s => s.Applied?.Contains(Ethereal) == true);
    }

    // --- charges ----------------------------------------------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(RuleSets.Gf351Id, Teleport, 12, 3)]
    [InlineData(RuleSets.Gf360Id, Teleport, 12, 3)]
    [InlineData(RuleSets.Aof36Id, Teleport, 12, 3)]
    [InlineData(RuleSets.Aof36Id, Ethereal, 6, 6)]
    public void A_charge_walks_and_jumps_into_contact_and_fights(string rules, string rule, double walk, double within)
    {
        var a = Mover(rule); var m = a.Models[0].Id; var e = Unit("E", "4+", "4+", [], 1, [], Melee("Fist", 1));
        var contact = 10 + walk + within - 0.05;                                                                                // the centre of a base touching E's
        var sim = Game(rules, a, GfNames.Charge, e, [(contact + 1.26, 24)]);
        sim.Answer(Samples.Team1, new SelectedPieces([e.Id]));
        Assert.Equal((within, 12 - walk), (Assert.Single(Region(sim).Jumps!).Within, Region(sim).Jumps![0].Less));
        sim.Answer(Samples.Team1, Drag(sim, m, rule, (10 + walk, 24), (contact - 0.3, 24), (contact - 0.3, 24)));               // 0.3" short: drawn in, by the jump itself
        Assert.Equal(contact, Where(sim, m).X, 6);
        Assert.Equal([null, rule], MovesOf(sim).Take(2).Select(x => x.Rule));
        while (sim.AskForOrNull(Samples.Team2) is { Question: "move" }) sim.Answer(Samples.Team2, new Passed());
        Assert.Contains(sim.Emitted.OfType<SequenceStarted>(), s => s.Sequence == GfNames.Melee);
    }

    /// <summary>p.9: "Charging models must move by up to 12” to get into base contact with the target". A charge only the jump completes has no pass and must make it.</summary>
    [Theory]
    [InlineData(Teleport)]
    [InlineData(Ethereal)]
    public void A_charge_only_a_jump_completes_must_be_made(string rule)
    {
        // A wall from edge to edge, 3" thick for Ethereal's 6" and 1" for Teleport's 3": no walk gets past it.
        var thick = rule == Ethereal ? 3.0 : 1.0;
        Sim Charging(Unit a, Unit e) => Game(RuleSets.Aof36Id, a, GfNames.Charge, e, [(20, 24)], [Piece(15, 24, thick, 48, TerrainDeclarations.Impassable)]);
        var a = Mover(rule); var m = a.Models[0].Id; var e = Unit("E", "4+", "4+", [], 1, [], Melee("Fist", 1));
        var walker = Unit("A", "4+", "4+", [], 1, [], Melee("Fist", 1));
        Assert.Null(Charging(walker, Unit("E", "4+", "4+", [], 1, [])).AskForOrNull(Samples.Team1));                               // no target without the rule
        var sim = Charging(a, e);
        sim.Answer(Samples.Team1, new SelectedPieces([e.Id]));
        Assert.False(sim.AskFor(Samples.Team1).AllowPass);
        Assert.Equal(GfNames.ChargeContactRule, Breach(sim, new Destinations([Put(sim, m, (12, 24))])));
        var (from, to) = rule == Ethereal ? (12.8, 17.2) : (13.8, 16.2);
        Assert.Null(Breach(sim, Drag(sim, m, rule, (from, 24), (to, 24), (18.7, 24))));
        sim.Answer(Samples.Team1, Drag(sim, m, rule, (from, 24), (to, 24), (18.7, 24)));
        Assert.Equal(20 - 1.26, Where(sim, m).X, 6);
    }

    /// <summary>What is offered for a jump can be done: the charge move's own search finds the contact the offer promised (no pass). A lone model on small
    /// and large bases, walls and woods between; a unit may be offered what one model reaches and the rest cannot follow in coherency, as by walking.</summary>
    [Theory]
    [InlineData(Teleport, 1)]
    [InlineData(Teleport, 2)]
    [InlineData(Ethereal, 3)]
    [InlineData(Ethereal, 4)]
    public void Every_charge_offered_for_a_jump_can_be_made(string rule, int seed)
    {
        var random = new Random(seed); var offered = 0;
        for (var i = 0; i < 150; i++)
        {
            var size = Base.Circle(new[] { 1.26, 1.57, 2.36 }[random.Next(3)]);
            Unit On(Unit u) => u with { Models = [.. u.Models.Select(x => x with { Base = size })] };
            var a = On(Mover(rule)); var e = Unit("E", "4+", "4+", [], 1, [], Melee("Fist", 1));
            var terrain = Enumerable.Range(0, 3).Select(_ => Piece(13 + random.NextDouble() * 8, 18 + random.NextDouble() * 12, 0.5 + random.NextDouble() * 4, 3 + random.NextDouble() * 12,
                random.Next(2) == 0 ? TerrainDeclarations.Impassable : TerrainDeclarations.Difficult)).ToArray();
            (double, double)[] at = [(9, 24)];
            var x = 17 + random.NextDouble() * 8; var y = 20 + random.NextDouble() * 8;
            var state = State([a], [e], terrain: terrain).Under(RuleSets.Aof36Id);
            var walls = Battlefield.Terrain(state).Where(v => v.Volume.Declarations.HasFlag(TerrainDeclarations.Impassable)).ToList();
            var body = new PlacedModel(new ModelBody(Base.Circle(1.26), 1.5), Pose(x, y));
            if (walls.Any(v => Distance.EdgeToEdge(body, v) < 0.2)) continue;
            var sim = Game(RuleSets.Aof36Id, a, GfNames.Charge, e, [(x, y)], terrain, at: at);
            if (sim.AskForOrNull(Samples.Team1) is not { Question: "charge_target" }) continue;
            var walks = Game(RuleSets.Aof36Id, On(Unit("A", "4+", "4+", [], 1, [], Melee("Fist", 1))), GfNames.Charge, Unit("E", "4+", "4+", [], 1, []), [(x, y)], terrain, at: at);
            if (walks.AskForOrNull(Samples.Team1) is { Question: "charge_target" }) continue;                                       // a walk makes it: not the jump's
            offered++;
            sim.Answer(Samples.Team1, new SelectedPieces([e.Id]));
            Assert.False(sim.AskFor(Samples.Team1).AllowPass, $"table {i}: offered and not finished");
        }
        Assert.True(offered >= 5, $"only {offered} charges were the jump's");
    }

    // --- boarding ---------------------------------------------------------------------------------------------------------------------------------------------

    /// <summary>p.15: "Units may embark by moving into contact". The bus stands 1.5" on from where the walk alone touches it.</summary>
    [Theory]
    [InlineData(RuleSets.Gf360Id, Teleport, true)]
    [InlineData(RuleSets.Gf360Id, "Fearless", false)]
    [InlineData(RuleSets.Aof36Id, Teleport, true)]
    public void A_transport_the_jump_reaches_is_offered_and_boarded(string rules, string rule, bool reached)
    {
        var bus = Unit("Bus", "4+", "4+", [], 1, [P("Transport", 11), P("Tough", 3)]); var a = Mover(rule); var m = a.Models[0].Id; var container = bus.Models[0].Id;
        var sim = new Sim(State([bus, a], [Unit("E", "4+", "4+", [], 1, [])]).Under(rules), GrimdarkFutureRules.Of(rules), PropsOf(rules), new ScriptedDice(4));
        sim.Append([new ModelsMoved([Put(sim, container, (10 + 6 + 1.5 + 1.26, 24)), Put(sim, m, (10, 24))])]);
        Act(sim, a.Id, GfNames.Advance);
        Assert.Equal(reached, Region(sim).Containment?.Enterable.Contains(container) == true);
        if (!reached) return;
        sim.Answer(Samples.Team1, new Destinations([new ModelRelocation(m, sim.Model(m).Location, new Inside(container))]));
        Assert.Equal(new Inside(container), sim.Model(m).Location);
        Assert.All(MovesOf(sim), x => Assert.Null(x.Rule));                                                                          // the Transport is the whole answer
    }

    // --- when it is not offered, and when the prompt still is ----------------------------------------------------------------------------------------

    [Fact]
    public void A_shaken_unit_and_one_that_may_not_be_moved_are_offered_no_jump()
    {
        var a = Mover(Teleport);
        Assert.Null(Region(Game(RuleSets.Gf360Id, a, GfNames.Rush, before: [new ConditionSet(new Subject(SubjectKind.Unit, a.Id), GfNames.Shaken, true)])).Jumps);
        Assert.Null(Region(Game(RuleSets.Gf360Id, Mover(Teleport, 1, P(GfNames.Immobile)), GfNames.Rush)).Jumps);
        Assert.NotNull(Region(Game(RuleSets.Gf360Id, a, GfNames.Rush)).Jumps);
    }

    /// <summary>A Hold has no drag to put it in.</summary>
    [Fact]
    public void On_a_hold_Ethereal_is_still_offered_on_its_own()
    {
        var a = Mover(Ethereal);
        var sim = Game(RuleSets.Aof36Id, a, GfNames.Hold);
        Assert.Equal([$"{Ethereal}|{a.Id:N}"], Assert.IsType<Options>(sim.AskFor(Samples.Team1).Legal).Choices.Select(c => c.Id));
    }

    [Fact]
    public void An_aircraft_is_still_offered_the_placement_on_its_own()
    {
        var a = Mover(Teleport, 1, P("Aircraft"));
        var sim = Game(RuleSets.Gf360Id, a, GfNames.Advance);
        Assert.Equal([$"{Teleport}|{a.Id:N}"], Assert.IsType<Options>(sim.AskFor(Samples.Team1).Legal).Choices.Select(c => c.Id));
        sim.Answer(Samples.Team1, new Passed());
        Assert.Null(Region(sim).Jumps);
    }

    /// <summary>The way out of a Transport is a placement within 6" of it, not a walk a jump could be put in: the rule is offered after it.</summary>
    [Fact]
    public void After_leaving_a_transport_the_placement_is_still_offered_on_its_own()
    {
        var bus = Unit("Bus", "4+", "4+", [], 1, [P("Transport", 11), P("Tough", 3)]); var a = Mover(Teleport); var m = a.Models[0].Id;
        var sim = new Sim(State([bus, a], [Unit("E", "4+", "4+", [], 1, [])]).Under(RuleSets.Gf360Id), GrimdarkFutureRules.V360, TestProperties.Core36, new ScriptedDice(4));
        sim.Append([new ModelsMoved([Put(sim, bus.Models[0].Id, (10, 24)), new ModelRelocation(m, sim.Model(m).Location, new Inside(bus.Models[0].Id))])]);
        Act(sim, a.Id, GfNames.Advance);
        Assert.Null(Region(sim).Jumps);
        sim.Answer(Samples.Team1, new Destinations([Put(sim, m, (14, 24))]));
        Assert.Equal([$"{Teleport}|{a.Id:N}"], Assert.IsType<Options>(sim.AskFor(Samples.Team1).Legal).Choices.Select(c => c.Id));
        sim.Answer(Samples.Team1, new Chosen($"{Teleport}|{a.Id:N}"));
        sim.Answer(Samples.Team1, new Destinations([Put(sim, m, (17, 24))]));
        Assert.Equal(17, Where(sim, m).X, 9);
    }

    // --- what a jump is not ------------------------------------------------------------------------------------------------------------------------------

    /// <summary>Crossing Attack: "Once per activation, when this model moves through enemy units, pick one of them and roll X dice."</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_jump_over_an_enemy_unit_is_no_move_through_it(bool jumps)
    {
        var a = Mover(Teleport, 1, P(GfNames.CrossingAttack, 3), P(GfNames.Flying)); var m = a.Models[0].Id; var e = Unit("E", "4+", "4+", [], 1, []);
        var sim = Game(RuleSets.Gf360Id, a, GfNames.Rush, e, [(15, 24)]);
        Assert.Equal([e.Id], Assert.Single(Region(sim).Jumps!).WalkOver!);                                                 // where a walk is worth more than a jump
        sim.Answer(Samples.Team1, jumps ? Drag(sim, m, Teleport, (12, 24), (18, 24), (20, 24)) : new Destinations([Put(sim, m, (20, 24))]));
        Assert.Equal(!jumps, sim.AskForOrNull(Samples.Team1)?.Question == "crossing_target");
    }

    static EntryDocument OnceTeleport() => new("Wild Dance", CatalogKind.Spell, false, null, 1, null, "Grants Teleport once.", new SpellTargeting(TargetSide.Friendly, TargetGrain.Unit, 1, 18),
        [new EffectDocument(EffectSubject.Self, 10, EffectKind.GrantProperty, null, null, Teleport, null, null, null, null, null, false, null, null, null, EffectDuration.Once, [], [])]);

    /// <summary>Dance of Death's "get Teleport once (next time the effect would apply)": a move that does not jump has not used it.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Teleport_granted_once_is_spent_by_the_move_that_jumps(bool jumps)
    {
        var doc = TestProperties.CoreDocumentAof;
        var props = PropertiesJson.ToSet(doc with { Entries = [.. doc.Entries, OnceTeleport()], Books = [.. doc.Books ?? [], new BookRecord(TestProperties.TestBook, "Test Book", null, ["Wild Dance"])] }, Guid.CreateVersion7);
        var a = Unit("A", "4+", "4+", [], 1, []); var m = a.Models[0].Id;
        var sim = Game(RuleSets.Aof36Id, a, GfNames.Rush, props: props,
            before: [new GrantAdded(a.Id, new Tabletop.Protocol.Grant(Guid.CreateVersion7(), props.Entry("Wild Dance")!.Effects[0].Id, "Wild Dance", a.Id, 1))]);
        Assert.Equal(Teleport, Assert.Single(Region(sim).Jumps!).Rule);
        sim.Answer(Samples.Team1, jumps ? Drag(sim, m, Teleport, (12, 24), (18, 24), (20, 24)) : new Destinations([Put(sim, m, (20, 24))]));
        Assert.Equal(jumps ? 0 : 1, sim.Unit(a.Id).Grants.Count);
    }

    // --- the log -------------------------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void One_undo_takes_back_the_whole_drag()
    {
        var a = Mover(Teleport); var m = a.Models[0].Id;
        var sim = Game(RuleSets.Gf360Id, a, GfNames.Rush);
        sim.Answer(Samples.Team1, Drag(sim, m, Teleport, (13, 24), (13, 29), (16, 29)));
        UndoLast(sim);
        Assert.Equal(new Point3(10, 24, 0), Where(sim, m));
        Assert.Equal([m], Assert.Single(Region(sim).Jumps!).ModelIds);                                                      // unused again
    }

    /// <summary>As the clients undo (UndoPlan): to the event before the last player action.</summary>
    static void UndoLast(Sim sim)
    {
        var live = EventApplier.EffectiveLog(sim.State.Applier.Log).ToList();
        var at = live.FindLastIndex(e => e.Actor is not null && e.Payload is not AskClosed);
        Assert.IsNotType<Tabletop.Engine.Dispatch.Refused>(sim.Dispatch(new Undo(live[at - 1].Seq), Samples.P1, Samples.Team1));
        sim.Run();
    }

    /// <summary>A game saved with the old Teleport prompt open: its log holds the Ask, which the engine no longer opens. It is answered and played out as it began.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_game_saved_with_the_prompt_open_finishes_it(bool takes)
    {
        var a = Mover(Teleport); var m = a.Models[0].Id;
        var first = Game(RuleSets.Gf360Id, a, GfNames.Rush);
        first.Answer(Samples.Team1, new Destinations([Put(first, m, (15, 24))]));
        var applier = new EventApplier(first.State.Board, first.State.Info);
        GameEvent? moved = null;
        foreach (var e in first.State.Applier.Log)
        {
            applier.Apply(e);
            if (e.Payload is StepCompleted { Step: "move" } s && s.Changes.OfType<ModelsMoved>().Any()) { moved = e; break; }
        }
        var frame = applier.Projection.Stack[^1].Id;
        applier.Apply(new GameEvent(moved!.Seq + 1, null, new AskOpened(new Ask(Guid.CreateVersion7(), AskQuestions.React, "Before attacking", [Samples.Team1],
            new Options([new AskOption($"{Teleport}|{a.Id:N}", Teleport, [a.Id])]), AllowPass: true, Sealed: false, GfNames.BeforeAttacking, frame)), null));
        var sim = new Sim(new GameState(first.State.Info, first.State.Board, applier, GrimdarkFutureRules.V360), GrimdarkFutureRules.V360, TestProperties.Core36, new ScriptedDice(4));
        sim.Run();
        sim.Answer(Samples.Team1, takes ? new Chosen($"{Teleport}|{a.Id:N}") : new Passed());
        if (!takes) { Assert.Null(sim.AskForOrNull(Samples.Team1)); return; }
        Assert.Equal(6, Region(sim).Allowance);
        sim.Answer(Samples.Team1, new Destinations([Put(sim, m, (20, 24))]));
        Assert.Equal(20, Where(sim, m).X, 9);
        while (sim.AskForOrNull(Samples.Team1) is { Question: "move" } ask) { Assert.Null(((MoveRegion)ask.Legal).Jumps); sim.Answer(Samples.Team1, new Passed()); }
        Assert.Null(sim.AskForOrNull(Samples.Team1));                                                                        // used: not offered again, neither way
    }
}

using Tabletop.Content;
using Tabletop.Engine.Dice;
using Tabletop.Engine.Interpreter;
using Tabletop.Engine.Properties;
using Tabletop.GameServer.Tests.Infrastructure;
using Tabletop.Protocol;
using Tabletop.Protocol.Tests;
using Tabletop.Rules.Opr;
using static Tabletop.GameServer.Tests.Infrastructure.Armies;

namespace Tabletop.GameServer.Tests;

/// <summary>
/// #163: a charging caster kills its target with a spell before contact. 3.6.1 p.7: "if being within charge distance becomes impossible (due to killed models,
/// special rules, etc.), then the unit may complete its move in any direction and ends its activation."
/// </summary>
public class GfChargeTargetKilledTests
{
    static readonly EntryDocument Spark = new("Spark", CatalogKind.Spell, false, null, 1, "Test Book", "Target enemy unit within 18\" takes 1 hit.",
        new SpellTargeting(TargetSide.Enemy, TargetGrain.Unit, 1, 18),
        [new EffectDocument(EffectSubject.Self, 10, EffectKind.AddHit, null, null, null, null, null, null, null, 1, false, null, null, null, EffectDuration.Interaction, [], [])]);

    static readonly EntryDocument[] Spells = [Spark, Spark with { Name = "Spark Two" }];
    static PropertySet Book(PropertySetDocument d) => PropertiesJson.ToSet(d with { Name = "t", Entries = [.. d.Entries, .. Spells],
        Books = [.. d.Books ?? [], new BookRecord(TestProperties.TestBook, "Test Book", null, Spells.Select(x => x.Name).ToList())] }, Guid.CreateVersion7);

    public static TheoryData<string, double, bool, bool, bool, int> Cases()
    {
        var d = new TheoryData<string, double, bool, bool, bool, int>();
        foreach (var r in new[] { RuleSets.Gf360Id, RuleSets.Aof36Id }) foreach (var dx in new[] { 0, 4, 8.74 }) foreach (var stop in new[] { true, false }) foreach (var second in new[] { true, false })
            foreach (var inside in new[] { false, true }) foreach (var n in new[] { 1, 3 }) if ((stop || dx > 8) && !(inside && dx != 4)) d.Add(r, dx, stop, second, inside, n);
        return d;
    }

    [Theory][MemberData(nameof(Cases))]
    public void The_charger_may_complete_its_move_in_any_direction_or_end_and_its_turn_ends(string rules, double dx, bool stop, bool second, bool inside, int models)
    {
        var a = Unit("Wizards", "4+", "4+", [], models, [P("Caster", 3)], Melee("Staff", 1));
        var other = Unit("Other", "4+", "4+", [], 1, [], Melee("Fist", 1));
        var bus = Unit("Bus", "4+", "4+", [], 1, [P("Transport", 11), P("Tough", 3)]);
        var e = Unit("E", "4+", "4+", [], 1, [], Melee("Fist", 1));
        var e2 = Unit("E2", "4+", "4+", [], 2, [], Melee("Fist", 1));
        var game = rules == RuleSets.Aof36Id ? GrimdarkFutureRules.Aof36 : GrimdarkFutureRules.V360;
        var props = Book(rules == RuleSets.Aof36Id ? TestProperties.CoreDocumentAof : TestProperties.CoreDocument36);
        var sim = new Sim(State(inside ? [a, other, bus] : [a, other], second ? [e, e2] : [e, Unit("Far", "4+", "4+", [], 1, [])], x1: 10, x2: 20).Under(rules), game, props,
            new ScriptedDice([5, 1, .. Enumerable.Repeat(1, 90)]), new Tabletop.Engine.Scheduler.AlternatingActivationScheduler(props));
        // Beside the target once every row stands on the table (40" up).
        Tabletop.Geometry.Point3 Beside(double dx, double dy) => ((OnTable)sim.Model(e.Models[0].Id).Location).Placement.Position is var q ? new(q.X + dx, (q.Y < 0 ? q.Y + 40 : q.Y) + dy, 0) : default;
        sim.Append([new ModelsMoved(sim.State.Projection.Models.Values.Where(m => m.Location is OnTable).Select(m => new ModelRelocation(m.Id, m.Location, new OnTable(((OnTable)m.Location).Placement is var q ? q with { Position = q.Position with { Y = q.Position.Y + 40 } } : q))).ToList()),
            .. inside ? new EventPayload[] { new ModelsMoved([new ModelRelocation(bus.Models[0].Id, sim.Model(bus.Models[0].Id).Location, new OnTable(new Tabletop.Geometry.Placement(Beside(-5.5, 0), new Tabletop.Geometry.Yaw(0))))]), new ModelsMoved([.. a.Models.Select(m => new ModelRelocation(m.Id, sim.Model(m.Id).Location, new Inside(bus.Models[0].Id)))]) } : [],
            .. a.Models.Select(m => new SpellTokensSet(m.Id, 3)),
            new RoundStarted(1, [Samples.Team1, Samples.Team2], []), new PhaseStarted(Tabletop.Engine.Scheduler.SchedulerBase.RoundsPhase)]);
        sim.Run();
        var moved = false; var began = false; var told = 0; var ended = false;
        for (var i = 0; i < 60; i++)
        {
            var open = sim.State.Projection.OpenAsks.Values.FirstOrDefault(x => x.Ask.Teams.Any(t => !x.Answers.ContainsKey(t)));
            var ask = open!.Ask; var team = ask.Teams.First(t => !open.Answers.ContainsKey(t));
            var alive = sim.State.Projection.Models[e.Models[0].Id].Location is OnTable;
            if (ask.FrameId is null && began) { Assert.Equal(Samples.Team2, team); Assert.False(alive); Assert.True(told > 0 || !stop); return; }
            Assert.False(ended, $"asked after the charge was ended: {ask.Prompt}");   // no spell list, which a stop on the move already offered
            if (ask.Legal is MoveRegion region && !alive)
            {
                told++;
                Assert.StartsWith("E is destroyed. ", ask.Prompt);
                Assert.EndsWith("or end the charge", ask.Prompt);
                Assert.True(ask.AllowPass);
                Assert.Null(region.ContactWith);
                Assert.Equal(GfNames.Separation, region.Separation);
            }
            AskAnswer answer = ask.Legal switch
            {
                Options when !began => new Chosen(Tabletop.Engine.Scheduler.ActivationOption.Id(a.Id, GfNames.Charge)),
                MoveRegion when !moved => new Destinations([.. a.Models.Select((m, k) => inside
                    ? new ModelRelocation(m.Id, sim.Model(m.Id).Location, new OnTable(new Tabletop.Geometry.Placement(Beside(-3, 1.4 * k), new Tabletop.Geometry.Yaw(0))))
                    : new ModelRelocation(m.Id, sim.Model(m.Id).Location, new OnTable(((OnTable)sim.Model(m.Id).Location).Placement is var at ? at with { Position = at.Position with { X = at.Position.X + dx } } : at)))], Continues: stop),
                Options when ask.Question == "cast" && !alive => new Passed(),
                Options o when !ask.AllowPass || ask.Question == "cast" => new Chosen(o.Choices[0].Id),
                PieceSelection p when p.Eligible.Contains(e.Id) => new SelectedPieces([e.Id]),
                PieceSelection p => new SelectedPieces([p.Eligible[0]]),
                Allocation al => new Allocated(new Dictionary<Guid, int> { [al.Targets[0]] = al.Amount }),
                _ => new Passed(),
            };
            began = true;
            ended = ask.Legal is MoveRegion && !alive && answer is Passed;
            if (ask.Legal is MoveRegion) moved = true;
            sim.Answer(team, answer);
        }
        Assert.Fail("the charge did not end");
    }
}

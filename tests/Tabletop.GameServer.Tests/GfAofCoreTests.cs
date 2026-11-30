using Tabletop.Content;
using Tabletop.Engine.Dice;
using Tabletop.Engine.Effects;
using Tabletop.Engine.Engine;
using Tabletop.Engine.Properties;
using Tabletop.Engine.Rules;
using Tabletop.Engine.Scheduler;
using Tabletop.GameServer.Tests.Infrastructure;
using Tabletop.Protocol;
using Tabletop.Protocol.Tests;
using Tabletop.Rules.Opr;
using static Tabletop.GameServer.Tests.Infrastructure.Armies;

namespace Tabletop.GameServer.Tests;

/// <summary>
/// The Age of Fantasy core document played: the Command Groups (AoF p.13 Sergeant, Musician, Banner), Brace(X) (p.13) and Parry(X) (p.14) as core
/// entries, and no Aircraft (spec S4).
/// </summary>
public class GfAofCoreTests
{
    static readonly PropertySetDocument CoreFile = OprModule.Part(RuleSets.Aof36.Id, "core.properties.json")!;

    static void InCore(string name) => Assert.Contains(CoreFile.Entries, e => e.Name == name);

    static List<Guid> Weapons(Unit u) => [.. u.Models.SelectMany(m => m.Weapons.Select(w => w.Id))];
    static IReadOnlyList<RollRecord> Rolls(Sim sim, string roll) => [.. sim.Emitted.OfType<StepCompleted>().SelectMany(s => s.Rolls).Where(r => r.Roll == roll)];
    static int Ap(RollRecord r) => r.Modifiers.Where(m => m.Source == "AP").Sum(m => m.Amount);

    /// <summary>Answers the open Asks of a melee as GfParry36Tests does (the defender passes its moves and picks, the attacker passes; wounds go to
    /// the first model offered) until none is open.</summary>
    static Sim Fight(Sim sim)
    {
        static AskAnswer Reply(Ask ask, AskAnswer otherwise) =>
            ask.Legal is Allocation al ? new Allocated(new Dictionary<Guid, int> { [al.Targets[0]] = al.Amount }) : otherwise;
        for (var i = 0; i < 16; i++)
        {
            if (sim.AskForOrNull(Samples.Team2) is { } ask) sim.Answer(Samples.Team2, Reply(ask, ask.Question == "move" ? new Passed() : new Chosen("pass")));
            else if (sim.AskForOrNull(Samples.Team1) is { } mine) sim.Answer(Samples.Team1, Reply(mine, new Passed()));
            else break;
        }
        return sim;
    }

    static Sim Charge(Sim sim, Unit charger, Unit defender) =>
        Fight(Start(sim, charger, defender));

    static Sim Start(Sim sim, Unit charger, Unit defender)
    {
        sim.Start(GfNames.Melee, new SequenceContext(charger.Id, [defender.Id], Weapons(charger), GfNames.Charge));
        return sim;
    }

    /// <summary>p.13 Sergeant: "This model gets AP(+1) on its weapons when attacking."</summary>
    [Fact]
    public void A_sergeant_blocks_at_minus_one_and_its_squad_at_zero()
    {
        InCore("Sergeant");
        var squad = Unit("Squad", "4+", "4+", [], 3, [], Gun("Rifle", "24\"", 1));
        squad = squad with { Models = [squad.Models[0] with { Properties = [P("Sergeant")] }, .. squad.Models.Skip(1)] };
        var target = Unit("T", "4+", "2+", [], 5, []);
        var sim = Sim.Aof(State([squad], [target], x1: -6, x2: 6), 6);
        sim.Start(GfNames.Shooting, new SequenceContext(squad.Id, [], [], GfNames.Hold));
        sim.Answer(Samples.Team1, new Assigned(new Dictionary<string, Guid> { ["Rifle"] = target.Id }));
        var blocks = Rolls(sim, GfNames.DefenseRoll);
        Assert.Contains(blocks, r => r.Dice.Count == 1 && Ap(r) == -1);
        Assert.Contains(blocks, r => r.Dice.Count == 2 && Ap(r) == 0);
    }

    /// <summary>p.13 Musician: "This model and its unit move by +1" when taking move actions." A second one adds nothing (p.13: instances don't stack).</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Musicians_move_the_unit_one_inch_further(int musicians)
    {
        InCore("Musician");
        var unit = Unit("Band", "4+", "4+", [], 4, []);
        unit = unit with { Models = [.. unit.Models.Select((m, i) => i < musicians ? m with { Properties = [P("Musician")] } : m)] };
        var state = State([unit], [Unit("E", "4+", "4+", [], 1, [])]).Under(RuleSets.Aof36.Id);
        double Distance(string action) =>
            GfMoves.SlowestDistance(state, unit.Id, action, p => new Interaction(state, TestProperties.CoreAof, p, null, null, action, null, []));
        Assert.Equal((7.0, 13.0, 13.0), (Distance(GfNames.Advance), Distance(GfNames.Rush), Distance(GfNames.Charge)));
    }

    static bool BannerOn(Sim sim) => sim.Steps("test").Last().Rolls.Single().Modifiers.Any(m => m.Source == "Banner" && m.Amount == 1);

    static (Sim Sim, Unit Shooter, Unit Holder) BannerTable()
    {
        var a = Unit("A", "4+", "4+", [], 1, [], Gun("Rifle", "24\"", 1));
        var b = Unit("B", "4+", "6+", [], 1, [P("Banner"), P(GfNames.Tough, 9)]);
        return (Sim.Aof(State([a], [b], x1: -4, x2: 4), [.. Enumerable.Repeat(4, 20)]), a, b);
    }

    /// <summary>p.13 Banner: "This model and its unit get +1 to Morale Test rolls triggered by shooting/melee."</summary>
    [Fact]
    public void A_morale_test_after_shooting_gets_the_banner()
    {
        InCore("Banner");
        var (sim, a, b) = BannerTable();
        sim.Start(GfNames.AttackSequence, new SequenceContext(a.Id, [b.Id], Weapons(a), GfNames.Hold));
        sim.Start(GfNames.MoraleTest, new SequenceContext(b.Id, [], [], "wounds"));
        Assert.True(BannerOn(sim));
    }

    [Fact]
    public void A_spells_morale_test_gets_no_banner()
    {
        var (sim, _, b) = BannerTable();
        sim.Start(GfNames.MoraleTest, new SequenceContext(b.Id, [], [], "spell"));
        Assert.False(BannerOn(sim));
    }

    /// <summary>p.13 Brace(X): "Enemies charging this unit get -X total Impact rolls, unless this unit is Fatigued."</summary>
    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 3)]
    public void Brace_takes_impact_dice_unless_fatigued(bool fatigued, int dice)
    {
        InCore(GfNames.Brace);
        var riders = Unit("Riders", "4+", "4+", [], 1, [P("Impact", 3), P("Tough", 3)], Melee("Lance", 1));
        var spears = Unit("Spears", "4+", "4+", [], 5, [], Melee("Spear", 1, P(GfNames.Brace, 1)));
        var sim = Sim.Aof(State([riders], [spears], x1: -3, x2: 0), [.. Enumerable.Repeat(1, 40)]);
        if (fatigued) sim.Append([new ConditionSet(new Subject(SubjectKind.Unit, spears.Id), GfNames.Fatigued, true)]);
        Start(sim, riders, spears);
        Assert.Equal(dice, sim.Steps("impact").First().Rolls.Sum(r => r.Dice.Count));
    }

    /// <summary>p.14 Parry(X): "roll X dice per model with this rule in it, up to as many dice as hits taken. For each 6+ one hit is ignored."</summary>
    [Fact]
    public void Parry_rolls_up_to_the_hits_and_a_six_ignores_one()
    {
        InCore(GfNames.Parry);
        var charger = Unit("Charger", "4+", "4+", [], 1, [P("Tough", 6)], Melee("Claws", 2));
        var duelist = Unit("Duelist", "4+", "4+", [], 1, [P("Tough", 6)], Melee("Hand Weapon", 1, P(GfNames.Parry, 3)));
        var sim = Charge(Sim.Aof(State([charger], [duelist], x1: -3, x2: 0), [4, 4, 6, 1, .. Enumerable.Repeat(1, 40)]), charger, duelist);
        var parry = Rolls(sim, GfNames.Parry)[0];
        Assert.Equal([6, 1], parry.Dice.Select(d => d.Raw));
        Assert.Equal(1, sim.Steps("parry").First().Values!["parried"]);
        Assert.Single(Rolls(sim, GfNames.DefenseRoll)[0].Dice);
    }

    /// <summary>Spec S4: AoF has no Aircraft rule. A unit carrying the name is offered every action.</summary>
    [Fact]
    public void A_unit_named_aircraft_is_offered_every_action()
    {
        var jet = Unit("Jet", "4+", "4+", [P(GfNames.Aircraft)], 1, []);
        var state = State([jet], [Unit("Enemy", "4+", "4+", [], 1, [])], x1: -4, x2: 4).Under(RuleSets.Aof36.Id);
        state.Applier.Apply(new GameEvent(state.Projection.LastSeq + 1, null, new PhaseStarted(GfNames.Rounds), null));
        var options = Assert.IsType<Options>(GrimdarkFutureRules.Aof36.LegalTurn(state, TestProperties.CoreAof, Samples.Team1)!.Legal).Choices;
        Assert.Equal(new[] { GfNames.Hold, GfNames.Advance, GfNames.Rush, GfNames.Charge }.Select(a => ActivationOption.Id(jet.Id, a)).Order(),
            options.Where(o => o.Pieces.Contains(jet.Id)).Select(o => o.Id).Order());
        Assert.All(options, o => Assert.Null(o.Note));
    }

    /// <summary>The AoF set before this document: Sergeant and Musician on their army-book texts, Aircraft present (the Grimdark Future entry).</summary>
    static PropertySet PreChange()
    {
        var old = new Dictionary<string, string>
        {
            ["Sergeant"] = "This model gets AP(+1) when attacking.",
            ["Musician"] = "This model and its unit moves +1\" when using move actions.",
        };
        var doc = TestProperties.CoreDocumentAof;
        return PropertiesJson.ToSet(doc with
        {
            Entries = [TestProperties.CoreDocument36.Entries.Single(e => e.Name == GfNames.Aircraft),
                .. doc.Entries.Select(e => old.TryGetValue(e.Name, out var text) ? e with { RuleText = text } : e)],
        }, Guid.CreateVersion7);
    }

    /// <summary>
    /// Review focus 7: a game whose armies hold Sergeant, Brace and Parry by name, started under the AoF set before this document and paused inside a
    /// charge, moves to the current set at hydration (its log replayed into a fresh applier) and plays the charge to rest as a game begun under it does.
    /// </summary>
    [Fact]
    public void A_charge_begun_under_the_previous_set_hydrates_under_the_current_and_plays_the_same()
    {
        int[] dice = [4, 6, 2, 5, 1, 3, 6, 4, 2, 5, 3, 1];
        Unit Knights()
        {
            var u = Unit("Knights", "4+", "4+", [], 2, [P("Impact", 3)], Melee("Lance", 2));
            return u with { Models = [u.Models[0] with { Properties = [.. u.Models[0].Properties, P("Sergeant")] }, u.Models[1]] };
        }
        Unit Spears() => Unit("Spears", "4+", "4+", [], 3, [], Melee("Spear", 1, P(GfNames.Brace, 1), P(GfNames.Parry, 1)));

        var (k1, s1) = (Knights(), Spears());
        var fresh = Charge(Sim.Aof(State([k1], [s1], x1: -3, x2: 0), dice), k1, s1);

        var (k2, s2) = (Knights(), Spears());
        var state = State([k2], [s2], x1: -3, x2: 0).Under(RuleSets.Aof36.Id);
        var before = Start(new Sim(state, GrimdarkFutureRules.Aof36, PreChange(), new ScriptedDice(dice)), k2, s2);
        Assert.NotNull(before.AskForOrNull(Samples.Team2) ?? before.AskForOrNull(Samples.Team1));                   // paused inside the charge

        var applier = new EventApplier(state.Board, state.Info);
        foreach (var e in state.Applier.Log) applier.Apply(e);
        var hydrated = new Sim(new GameState(state.Info, state.Board, applier, GrimdarkFutureRules.Aof36), GrimdarkFutureRules.Aof36, TestProperties.CoreAof, new ScriptedDice(dice));
        hydrated.Run();
        Fight(hydrated);
        Assert.Null(hydrated.AskForOrNull(Samples.Team1) ?? hydrated.AskForOrNull(Samples.Team2));

        static IEnumerable<string> Played(IEnumerable<EventPayload> events) => events.OfType<StepCompleted>()
            .SelectMany(s => s.Rolls.Select(r => $"{s.Step} {r.Roll} [{string.Join(",", r.Dice.Select(d => d.Raw))}] {string.Join(",", r.Modifiers.Select(m => $"{m.Source}{m.Amount}"))}"));
        Assert.Equal(Played(fresh.Emitted), Played([.. before.Emitted, .. hydrated.Emitted]));
        Assert.Contains(Played(fresh.Emitted), p => p.StartsWith("parry "));
        Assert.Contains(Played(fresh.Emitted), p => p.StartsWith("impact "));
        Assert.Equal(fresh.Alive(s1.Id), hydrated.Alive(s2.Id));
        Assert.Equal(fresh.Alive(k1.Id), hydrated.Alive(k2.Id));
    }
}

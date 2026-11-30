using Tabletop.Content;
using Tabletop.Engine.Dice;
using Tabletop.Engine.Properties;
using Tabletop.Engine.Rules;
using Tabletop.Rules.Opr;
using Tabletop.GameServer.Tests.Infrastructure;
using Tabletop.Geometry;
using Tabletop.Protocol;
using Tabletop.Protocol.Tests;
using static Tabletop.GameServer.Tests.Infrastructure.Armies;

namespace Tabletop.GameServer.Tests;

/// <summary>3.6.1 p.14 Immobile: "May not move or be moved, and may only use Hold actions."; 3.5.1 p.14: "Models with this special rule may only use
/// Hold actions." Under 3.6 nothing moves an Immobile unit: the charged unit's 3" close-in, consolidation, its own rules' moves and a spell's move.</summary>
public class GfImmobile36Tests
{
    static (GameState State, IGameRules Rules) Under(string rules, GameState state) =>
        rules == RuleSets.Gf360.Id ? (state.Under(RuleSets.Gf360.Id), GrimdarkFutureRules.V360) : (state, GrimdarkFutureRules.V351);

    static void Put(Sim sim, Guid model, double x, double y) =>
        sim.Append([new ModelsMoved([new ModelRelocation(model, sim.Model(model).Location, new OnTable(new Placement(new Point3(x, y, 0), new Yaw(0))))])]);

    [Theory]
    [InlineData("grimdark-future", true)]
    [InlineData("grimdark-future-3.6", false)]
    public void A_charged_immobile_unit_closes_in_under_3_5_1_not_3_6(string rules, bool closes)
    {
        var charger = Unit("Charger", "4+", "4+", [], 1, [], Melee("Claw", 1));
        var bunker = Unit("Bunker", "4+", "4+", [], 2, [P(GfNames.Immobile)], Melee("Fist", 1));
        var sim = Sim.Gf(rules, State([charger], [bunker], x1: -8, x2: 0), 1, 1, 1, 1);
        Put(sim, bunker.Models[1].Id, 0, -14);                                                  // 4" from the first: out of the charger's contact
        sim.Start(GfNames.ChargeSeq, new SequenceContext(charger.Id, [], [], GfNames.Charge));
        sim.Answer(Samples.Team1, new SelectedPieces([bunker.Id]));
        var to = ((OnTable)sim.Model(bunker.Models[0].Id).Location).Placement.Position;
        sim.Answer(Samples.Team1, new Destinations([new ModelRelocation(charger.Models[0].Id, sim.Model(charger.Models[0].Id).Location,
            new OnTable(new Placement(to with { X = to.X - 1.26 }, new Yaw(0))))]));
        Assert.Equal(closes, sim.AskForOrNull(Samples.Team2) is { Question: "move" });
        Assert.Equal(closes ? 0 : 1, sim.Steps("defender-closes").Count);                         // an immobile unit's step completes with no Ask
    }

    [Theory]
    [InlineData("grimdark-future", true)]
    [InlineData("grimdark-future-3.6", false)]
    public void An_immobile_unit_that_destroys_its_charger_consolidates_under_3_5_1_not_3_6(string rules, bool consolidates)
    {
        var charger = Unit("Charger", "4+", "6+", [], 1, [], Melee("Claw", 1));
        var bunker = Unit("Bunker", "4+", "4+", [], 1, [P(GfNames.Immobile)], Melee("Fist", 1));
        var sim = Sim.Gf(rules, State([charger], [bunker], x1: -1.3, x2: 0), 1, 6, 1);           // the charger misses; the bunker hits, the charger fails to block
        sim.Start(GfNames.Melee, new SequenceContext(charger.Id, [bunker.Id], charger.Models.SelectMany(m => m.Weapons.Select(w => w.Id)).ToList(), GfNames.Charge));
        sim.Answer(Samples.Team2, new Chosen("strike"));
        Assert.Equal(0, sim.Alive(charger.Id));
        Assert.Equal(consolidates, sim.AskForOrNull(Samples.Team2) is { Question: "move" });
        Assert.Equal(consolidates ? 0 : 1, sim.Steps("consolidate").Count);
    }

    static EffectDocument Hop(EffectKind kind) =>
        new(EffectSubject.Self, 10, kind, null, null, null, null, null, null, null, 3, false, null, null, null, EffectDuration.Interaction,
            [new(ConditionKind.AtPoint, null, Comparison.Eq, null, [GfNames.AfterShooting])], []);

    [Theory]
    [InlineData("grimdark-future", EffectKind.Move, true)]
    [InlineData("grimdark-future-3.6", EffectKind.Move, false)]
    [InlineData("grimdark-future-3.6", EffectKind.Place, false)]
    public void An_immobile_unit_uses_its_own_move_rules_under_3_5_1_not_3_6(string rules, EffectKind kind, bool moves)
    {
        var props = TestProperties.WithSpells(new EntryDocument("Hop", CatalogKind.Model, false, Aggregation.All, null, null, "Hop.", null, [Hop(kind)]));
        var a = Unit("A", "4+", "4+", [P(GfNames.Immobile)], 1, [P("Hop")]);
        var (state, inner) = Under(rules, State([a], [Unit("B", "4+", "4+", [], 1, [])], x1: -20, x2: 20));
        Assert.Equal(moves, GfActivationEnd.HasRows(state, props, a.Id, GfNames.AfterShooting, null));
        var sim = new Sim(state, inner, props, new ScriptedDice(4));
        sim.Start(GfNames.RepositionSeq, new SequenceContext(a.Id, [], [], "Hop"));
        Assert.Equal(moves, sim.AskForOrNull(Samples.Team1) is { Question: "move" });
    }

    static EffectDocument Kind(EffectKind kind, EffectDuration duration, int? amount = null, string? roll = null, params EffectDocument[] children) =>
        new(EffectSubject.Self, 10, kind, roll, null, null, null, null, null, null, amount, false, null, null, null, duration, [], children);

    static readonly PropertySet Hypnosis = TestProperties.WithSpells(
        new EntryDocument("Hypnosis", CatalogKind.Spell, false, null, 1, null, "Hypnosis.", new SpellTargeting(TargetSide.Enemy, TargetGrain.Unit, 1, 24),
            [Kind(EffectKind.TakeTest, EffectDuration.Interaction, roll: "morale", children: [Kind(EffectKind.Move, EffectDuration.Interaction, amount: 6)])]));

    [Theory]
    [InlineData("grimdark-future", true)]
    [InlineData("grimdark-future-3.6", false)]
    public void A_spell_moves_an_immobile_unit_under_3_5_1_not_3_6(string rules, bool moved)
    {
        var wizard = Unit("Wizard", "4+", "4+", [], 1, [P("Caster", 6)]);
        var bunker = Unit("Bunker", "4+", "4+", [P(GfNames.Immobile)], 1, []);
        var (state, inner) = Under(rules, State([wizard], [bunker], x1: -4, x2: 4));
        var sim = new Sim(state, new WithSequences(inner, WithSequences.Parent("test-parent", "w")), Hypnosis, new ScriptedDice(6, 1));   // cast on a 6, the test failed on a 1
        sim.Append([new SpellTokensSet(wizard.Models[0].Id, 6)]);
        sim.Start(GfNames.CastingSeq, new SequenceContext(wizard.Id, [], [], null));
        sim.Answer(Samples.Team1, new Chosen($"Hypnosis|{wizard.Models[0].Id}"));
        for (var i = 0; i < 3 && sim.AskForOrNull(Samples.Team1) is { Question: not "move" } ask; i++)
            sim.Answer(Samples.Team1, ask.Legal is PieceSelection ? new SelectedPieces([bunker.Id]) : new Passed());
        Assert.Contains(sim.Steps("consequence"), s => s.Values?.GetValueOrDefault("passed", 1) == 0);   // the morale test failed
        Assert.Equal(moved, sim.AskForOrNull(Samples.Team1) is { Question: "move" });
    }

    [Theory]
    [InlineData("grimdark-future", "Immobile: may only use Hold actions")]
    [InlineData("grimdark-future-3.6", "Immobile: may not move or be moved, and may only use Hold actions")]
    public void The_hold_note_says_what_immobile_forbids(string rules, string note) =>
        Assert.Equal(note, GrimdarkFutureRules.Of(rules).Core.ImmobileNote);
}

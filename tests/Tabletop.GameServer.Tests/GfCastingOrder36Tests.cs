using Tabletop.Content;
using Tabletop.Engine.Dice;
using Tabletop.Engine.Properties;
using Tabletop.Engine.Rules;
using Tabletop.Rules.Opr;
using Tabletop.GameServer.Tests.Infrastructure;
using Tabletop.Protocol;
using Tabletop.Protocol.Tests;
using static Tabletop.GameServer.Tests.Infrastructure.Armies;

namespace Tabletop.GameServer.Tests;

/// <summary>3.6.0 p.13 Caster(X): "Pick a target and roll one die, and on 4+ resolve the spell’s effect. Models within 18” of the Caster may spend any
/// number of spell tokens at the same time before rolling": the target is picked before the spend and the roll. 3.5.1 p.13 picks it once the spell is cast.</summary>
public class GfCastingOrder36Tests
{
    static EffectDocument Hits(int amount) =>
        new(EffectSubject.Self, 10, EffectKind.AddHit, null, null, null, null, null, null, null, amount, false, null, null, null, EffectDuration.Interaction, [], []);
    static readonly PropertySet Book = TestProperties.WithSpells(new EntryDocument("Fireball", CatalogKind.Spell, false, null, 1, "Test Book",
        "Target enemy unit within 12\" takes 3 hits.", new SpellTargeting(TargetSide.Enemy, TargetGrain.Unit, 1, 12), [Hits(3)]));

    static (Sim Sim, Unit Wizard, Unit Grunts) Casting(string rules, IGameRules? over = null, params int[] dice)
    {
        var wizard = Unit("Wizard", "4+", "4+", [], 1, [P("Caster", 3)]);
        var grunts = Unit("Grunts", "4+", "4+", [], 1, []);
        var others = Unit("Others", "4+", "4+", [], 1, []);
        var state = State([wizard], [grunts, others], x1: -4, x2: 4);
        var (s, inner) = rules == RuleSets.Gf360.Id ? (state.Under(RuleSets.Gf360.Id), (IGameRules)GrimdarkFutureRules.V360) : (state, GrimdarkFutureRules.V351);
        var sim = new Sim(s, new WithSequences(over ?? inner, WithSequences.Parent("test-parent", "w")), Book, new ScriptedDice(dice));
        sim.Beside(grunts.Id, others.Id);
        sim.Append([new SpellTokensSet(wizard.Models[0].Id, 3)]);
        sim.Start(GfNames.CastingSeq, new SequenceContext(wizard.Id, [], [], null));
        sim.Answer(Samples.Team1, new Chosen($"Fireball|{wizard.Models[0].Id}"));
        return (sim, wizard, grunts);
    }

    /// <summary>The game hydrated from its log under the current code: the log replayed into a fresh applier, as Hydrator does, and run to rest.</summary>
    static Sim Hydrated(Sim first, params int[] dice)
    {
        var applier = new EventApplier(first.State.Board, first.State.Info);
        foreach (var e in first.State.Applier.Log) applier.Apply(e);
        var sim = new Sim(new GameState(first.State.Info, first.State.Board, applier, GrimdarkFutureRules.V360),
            new WithSequences(GrimdarkFutureRules.V360, WithSequences.Parent("test-parent", "w")), Book, new ScriptedDice(dice));
        sim.Run();
        return sim;
    }

    static string Kind(Ask ask) => ask.Legal switch { TokenSpend => "spend", PieceSelection => "target", _ => ask.Question };

    [Theory]
    [InlineData(RuleSets.Gf351Id, "spend")]
    [InlineData(RuleSets.Gf360Id, "target")]
    public void The_target_is_picked_before_the_spend_under_3_6_and_after_the_roll_under_3_5_1(string rules, string first)
    {
        var (sim, _, _) = Casting(rules, null, 1);
        Assert.Equal(first, Kind(sim.AskFor(Samples.Team1)));
    }

    [Fact]
    public void Under_3_6_the_target_spend_roll_and_result_come_in_the_books_order()
    {
        var (sim, _, grunts) = Casting(RuleSets.Gf360.Id, null, 1);                                      // the casting roll fails
        sim.Answer(Samples.Team1, new SelectedPieces([grunts.Id]));
        Assert.Equal("spend", Kind(sim.AskFor(Samples.Team1)));
        Assert.Empty(sim.Steps("roll"));
        sim.Answer(Samples.Team1, new Passed());
        var frame = sim.Emitted.OfType<StepCompleted>().Where(s => s.Step is "pick-spell" or "origin" or "targets" or "spend-tokens" or "roll" or "result").Select(s => s.Step);
        Assert.Equal(["pick-spell", "origin", "targets", "spend-tokens", "roll", "result"], frame);
        Assert.Equal(1, sim.Steps("pick-spell").Single().Values![GfCasting.TargetsFirstKey]);
        Assert.Equal(0, sim.Steps("result").Single().Values!["passed"]);
        Assert.Empty(sim.Steps("effects"));                                                          // a failed cast resolves nothing on the picked target
    }

    [Fact]
    public void A_3_6_cast_paused_at_its_spend_before_a_target_keeps_that_order()
    {
        // A 3.6 log written with the spend-first order (pick-spell, origin, spend-tokens, roll, result, targets, effects; no targets_first): paused at the spend.
        var (sim, wizard, grunts) = Casting(RuleSets.Gf360.Id, new WithSequences(GrimdarkFutureRules.V360, GfCasting.Casting(targetsFirst: false)));
        Assert.Equal("spend", Kind(sim.AskFor(Samples.Team1)));
        Assert.DoesNotContain(GfCasting.TargetsFirstKey, sim.Steps("pick-spell").Single().Values?.Keys ?? []);
        var resumed = Hydrated(sim, 6, 4, 4, 4, 1, 1, 1);
        resumed.Answer(Samples.Team1, new Passed());
        Assert.Single(resumed.Steps("roll"));
        Assert.Equal("target", Kind(resumed.AskFor(Samples.Team1)));
        resumed.Answer(Samples.Team1, new SelectedPieces([grunts.Id]));
        Assert.Single(resumed.Steps("targets"));
        Assert.Contains(resumed.Emitted.OfType<SequenceStarted>(), s => s.Sequence == GfNames.SpellHitsSeq && s.Context.TargetUnitIds.SequenceEqual([grunts.Id]));
        Assert.Equal(wizard.Id, resumed.Emitted.OfType<SequenceStarted>().First(s => s.Sequence == GfNames.SpellHitsSeq).Context.ActorUnitId);
    }

    [Fact]
    public void A_3_6_cast_paused_at_its_target_after_the_roll_keeps_that_order()
    {
        var (sim, _, grunts) = Casting(RuleSets.Gf360.Id, new WithSequences(GrimdarkFutureRules.V360, GfCasting.Casting(targetsFirst: false)), 6);
        sim.Answer(Samples.Team1, new Passed());
        Assert.Equal("target", Kind(sim.AskFor(Samples.Team1)));
        var resumed = Hydrated(sim, 4, 4, 4, 1, 1, 1);
        resumed.Answer(Samples.Team1, new SelectedPieces([grunts.Id]));
        Assert.Contains(resumed.Emitted.OfType<SequenceStarted>(), s => s.Sequence == GfNames.SpellHitsSeq);
        Assert.Empty(resumed.Steps("spend-tokens"));
    }
}

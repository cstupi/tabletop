using Tabletop.Content;
using Tabletop.Engine.Dice;
using Tabletop.Engine.Properties;
using Tabletop.GameServer.Tests.Infrastructure;
using Tabletop.Protocol;
using Tabletop.Protocol.Tests;
using Tabletop.Rules.Opr;
using static Tabletop.GameServer.Tests.Infrastructure.Armies;

namespace Tabletop.GameServer.Tests;

/// <summary>A spell's or a pick rule's target question carries the spell or rule, its range and the model it is measured from, which the clients draw
/// as a ring and whose rule text the card shows.</summary>
public class TargetRangeAskTests
{
    static readonly EntryDocument Fireball = new("Fireball", CatalogKind.Spell, false, null, 1, "Test Book", "Target enemy unit within 12\" takes 3 hits.",
        new SpellTargeting(TargetSide.Enemy, TargetGrain.Unit, 1, 12),
        [new EffectDocument(EffectSubject.Self, 10, EffectKind.AddHit, null, null, null, null, null, null, null, 3, false, null, null, null, EffectDuration.Interaction, [], [])]);

    [Theory]
    [InlineData(RuleSets.Gf351Id)]
    [InlineData(RuleSets.Gf360Id)]
    public void A_spells_target_question_names_the_spell_its_range_and_the_caster(string rules)
    {
        var wizard = Unit("Wizard", "4+", "4+", [], 1, [P("Caster", 3)]);
        var (b, c) = (Unit("B", "4+", "4+", [], 1, []), Unit("C", "4+", "4+", [], 1, []));
        var state = State([wizard], [b, c], x1: -4, x2: 4);
        var (s, inner) = rules == RuleSets.Gf360Id ? (state.Under(RuleSets.Gf360Id), GrimdarkFutureRules.V360) : (state, GrimdarkFutureRules.V351);
        var sim = new Sim(s, inner, TestProperties.WithSpells(Fireball), new ScriptedDice(Enumerable.Repeat(5, 20).ToArray()));
        sim.Beside(b.Id, c.Id);
        sim.Append([new SpellTokensSet(wizard.Models[0].Id, 3)]);
        sim.Start(GfNames.HoldSeq, new SequenceContext(wizard.Id, [], [], GfNames.Hold));
        sim.Use(Samples.Team1, GfCasting.CastOption);
        for (var i = 0; i < 6 && sim.AskFor(Samples.Team1).Question != "spell_targets"; i++)
        {
            var ask = sim.AskFor(Samples.Team1);
            sim.Answer(Samples.Team1, ask.Legal switch
            {
                Options o => new Chosen(o.Choices.First(c => c.Id.StartsWith("Fireball|", StringComparison.Ordinal) || !c.Id.Contains('|')).Id),
                TokenSpend => new TokensSpent(new Dictionary<Guid, int>()),
                _ => new Passed(),
            });
        }
        var pick = Assert.IsType<PieceSelection>(sim.AskFor(Samples.Team1).Legal);
        Assert.Equal(new TargetRange("Fireball", 12, wizard.Models[0].Id), pick.Range);
    }

    [Theory]
    [InlineData(RuleSets.Gf351Id)]
    [InlineData(RuleSets.Gf360Id)]
    public void Each_spell_option_of_the_cast_question_carries_its_range_from_the_caster(string rules)
    {
        var wizard = Unit("Wizard", "4+", "4+", [], 1, [P("Caster", 3)]);
        var state = State([wizard], [Unit("B", "4+", "4+", [], 1, [])], x1: -4, x2: 4);
        var (s, inner) = rules == RuleSets.Gf360Id ? (state.Under(RuleSets.Gf360Id), GrimdarkFutureRules.V360) : (state, GrimdarkFutureRules.V351);
        var sim = new Sim(s, inner, TestProperties.WithSpells(Fireball), new ScriptedDice(Enumerable.Repeat(5, 20).ToArray()));
        sim.Append([new SpellTokensSet(wizard.Models[0].Id, 3)]);
        sim.Start(GfNames.HoldSeq, new SequenceContext(wizard.Id, [], [], GfNames.Hold));
        sim.Use(Samples.Team1, GfCasting.CastOption);
        var cast = sim.AskFor(Samples.Team1);
        Assert.Equal("cast", cast.Question);
        var fireball = Assert.Single(((Options)cast.Legal).Choices, c => c.Id.StartsWith("Fireball|", StringComparison.Ordinal));
        Assert.Equal(new TargetRange("Fireball", 12, wizard.Models[0].Id), fireball.Range);
    }

    [Fact]
    public void A_pick_rules_before_attacking_option_carries_its_range_from_the_carrying_model()
    {
        var a = Unit("A", "4+", "4+", [], 2, [P("Defense Debuff")], Gun("Rifle", "24\"", 1)); var b = Unit("B", "4+", "4+", [], 1, []);   // two carriers: a list
        var sim = new Sim(State([a], [b], x1: -6, x2: 6), GrimdarkFutureRules.V351, TestProperties.Core, new ScriptedDice(Enumerable.Repeat(5, 20).ToArray()));
        sim.Start(GfNames.HoldSeq, new SequenceContext(a.Id, [], [], GfNames.Hold));
        var react = sim.AskFor(Samples.Team1);
        Assert.Equal(AskQuestions.React, react.Question);
        var debuff = Assert.Single(((Options)react.Legal).Choices, c => c.Id == GfPick.Key("Defense Debuff", a.Models[0].Id));
        Assert.Equal(new TargetRange("Defense Debuff", 18, a.Models[0].Id), debuff.Range);
    }

    [Fact]
    public void A_pick_rules_target_question_names_the_rule_its_range_and_the_carrying_model()
    {
        var a = Unit("A", "4+", "4+", [], 1, [P("Defense Debuff")], Gun("Rifle", "24\"", 1)); var b = Unit("B", "4+", "4+", [], 1, []);
        var sim = new Sim(State([a], [b], x1: -6, x2: 6), GrimdarkFutureRules.V351, TestProperties.Core, new ScriptedDice(Enumerable.Repeat(5, 20).ToArray()));
        sim.Start(GfNames.HoldSeq, new SequenceContext(a.Id, [], [], GfNames.Hold));
        sim.Use(Samples.Team1, GfPick.Key("Defense Debuff", a.Models[0].Id));
        var pick = Assert.IsType<PieceSelection>(sim.AskFor(Samples.Team1).Legal);
        Assert.Equal(new TargetRange("Defense Debuff", 18, a.Models[0].Id), pick.Range);
    }
}

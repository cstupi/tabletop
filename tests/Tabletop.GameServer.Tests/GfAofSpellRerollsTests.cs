using Tabletop.Content;
using Tabletop.Engine.Dice;
using Tabletop.GameServer.Tests.Infrastructure;
using Tabletop.Protocol;
using Tabletop.Protocol.Tests;
using Tabletop.Rules.Opr;
using static Tabletop.GameServer.Tests.Infrastructure.Armies;

namespace Tabletop.GameServer.Tests;

/// <summary>
/// The AoF spells whose hits carry a rule that re-rolls Defense faces as rolled, cast from the shipped AoF set with scripted dice: the re-roll is
/// decided inside roll-to-block on the dice as first rolled, so the spell games (SpellTablesAof3) check it on the faces the seed rolls and these
/// tests show it on a fixed face. Sky Blaze (Giant Tribes Change Disciples): "which takes 3 hits with Lacerate"; Lacerate: "When attacking, the target
/// must re-roll unmodified Defense results of 6." Great Trampling (Ogres): "which takes 4 hits with Fragment"; Fragment: "When attacking units where
/// most models have Defense 4+ to Defense 6+, the target must re-roll successful unmodified Defense results of 4-6."
/// </summary>
public class GfAofSpellRerollsTests
{
    const string GiantTribesChangeDisciples = "cZEjmUJf-qCSdWSA", Ogres = "lpRj9EBwROpO1um7";

    /// <summary>A Caster(6) wizard of the book casts the spell at the target 8" away: the casting die, then the given dice.</summary>
    static Sim Cast(string spell, string book, Unit target, params int[] dice)
    {
        var wizard = InBook(Unit("Wizard", "4+", "4+", [], 1, [P("Caster", 6), P("Tough", 3)]), book);
        var sim = new Sim(State([wizard], [target], x1: -4, x2: 4).Under(RuleSets.Aof36.Id),
            new WithSequences(GrimdarkFutureRules.Aof36, WithSequences.Parent("test-parent", "w")), TestProperties.CoreAof, new ScriptedDice(dice));
        sim.Append([new SpellTokensSet(wizard.Models[0].Id, 6)]);
        sim.Start(GfNames.CastingSeq, new SequenceContext(wizard.Id, [], [], null));
        sim.Answer(Samples.Team1, new Chosen($"{spell}|{wizard.Models[0].Id}"));
        sim.Answer(Samples.Team1, new SelectedPieces([target.Id]));   // AoF p.13: the target before the spend
        sim.Answer(Samples.Team1, new Passed());
        return sim;
    }

    static IReadOnlyList<DieReplacement> Rerolled(Sim sim) => [.. sim.Emitted.OfType<DiceRerolled>().SelectMany(r => r.Replaced).OrderBy(r => r.Index)];

    [Fact]
    public void Sky_Blaze_hits_re_roll_a_6_to_block_and_no_other_face()
    {
        var sim = Cast("Sky Blaze", GiantTribesChangeDisciples, Unit("T", "4+", "4+", [], 3, [P("Tough", 6)]), 6, 6, 5, 1, 2);
        var block = Assert.Single(sim.Steps("roll-to-block").Single().Rolls);
        Assert.Equal(3, block.Dice.Count);
        var reroll = Assert.Single(Rerolled(sim));
        Assert.Equal((0, 6, 2), (reroll.Index, reroll.Old.Raw, reroll.New.Raw));
    }

    [Fact]
    public void Great_Trampling_hits_re_roll_every_successful_4_to_6_to_block_at_Defense_4()
    {
        var sim = Cast("Great Trampling", Ogres, Unit("T", "4+", "4+", [], 3, [P("Tough", 6)]), 6, 4, 5, 6, 3, 1, 1, 1);
        var block = Assert.Single(sim.Steps("roll-to-block").Single().Rolls);
        Assert.Equal(4, block.Dice.Count);
        Assert.Equal([(0, 4), (1, 5), (2, 6)], Rerolled(sim).Select(r => (r.Index, r.Old.Raw)));
    }
}

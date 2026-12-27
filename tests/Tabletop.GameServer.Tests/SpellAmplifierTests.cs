using Tabletop.Content;
using Tabletop.Engine.Dice;
using Tabletop.Engine.Effects;
using Tabletop.Engine.Properties;
using Tabletop.GameServer.Tests.Infrastructure;
using Tabletop.Protocol;
using Tabletop.Protocol.Tests;
using Tabletop.Rules.Opr;
using static Tabletop.GameServer.Tests.Infrastructure.Armies;

namespace Tabletop.GameServer.Tests;

/// <summary>3.6.1 p.15 Spell Amplifier: "Gets +1 to casting rolls." The books print it on a staff, and it is its bearer's alone. Every cast here
/// runs the casting sequence on a rolled 3 against p.13's 4+.</summary>
public class SpellAmplifierTests
{
    const string DarkElves = "IKT625BeGZtF67EA", Vinci = "VU1EFPa2uODffW8D", PsychicBook = "z65fgu0l29i4lnlu";

    static (RollRecord Roll, Sim Sim) Cast(Unit caster, int modelIndex, string spell, string? grant = null, bool gf = false)
    {
        var props = gf ? TestProperties.Core36 : TestProperties.CoreAof;
        var sim = new Sim(State([caster], [Unit("Harlequins", "4+", "4+", [], 5, [])], x1: -4, x2: 4).Under(gf ? RuleSets.Gf360.Id : RuleSets.Aof36.Id),
            new WithSequences(gf ? GrimdarkFutureRules.V360 : GrimdarkFutureRules.Aof36, WithSequences.Parent("test-parent", "w")), props,
            new ScriptedDice([3, 1, 1, 1, 1, 1, 1, 1, 1, 1]));
        var model = caster.Models[modelIndex].Id;
        sim.Append([new SpellTokensSet(model, 3)]);
        if (grant is not null)
            sim.Append([.. props.Entry(grant)!.Effects.Where(e => e.Duration == EffectDuration.Once)
                .Select(e => new GrantAdded(caster.Id, new Grant(Guid.CreateVersion7(), e.Id, grant, caster.Id, 1)))]);
        sim.Start(GfNames.CastingSeq, new SequenceContext(caster.Id, [], [], null));
        sim.Answer(Samples.Team1, new Chosen($"{spell}|{model}"));
        for (var i = 0; i < 5 && !Rolls(sim).Any(); i++)   // the targets, then the token window
            sim.Answer(Samples.Team1, sim.AskFor(Samples.Team1).Legal is PieceSelection p ? new SelectedPieces([p.Eligible[0]]) : new Passed());
        return (Rolls(sim).Single(), sim);
    }

    static IEnumerable<RollRecord> Rolls(Sim sim) => sim.Steps("roll").SelectMany(s => s.Rolls).Where(r => r.Roll == GfNames.Casting);

    static Unit Joined(Unit host, Unit other) =>
        host with { Models = host.Models.Concat(other.Models).Select((m, i) => m with { Ordinal = i + 1 }).ToList() };

    static Weapon Staff(string name = "Sorceress Staff") => Melee(name, 2, P("Spell Amplifier"));

    static Unit Champion(params Weapon[] weapons) => InBook(Unit("Champion", "4+", "5+", [], 1, [P("Hero"), P("Caster", 2)], weapons), DarkElves);

    static string[] Shown(RollRecord r) => [.. r.Modifiers.Select(m => $"{m.Source} {m.Amount:+0;-0}")];

    static void AssertAmplified(RollRecord r)
    {
        Assert.Equal(["Spell Amplifier +1"], Shown(r));
        Assert.True(r.Dice.Single().Success);
    }

    static void AssertPlain(RollRecord r)
    {
        Assert.Empty(r.Modifiers);
        Assert.False(r.Dice.Single().Success);
    }

    [Fact]
    public void A_heros_staff_adds_one_to_its_casting_roll() => AssertAmplified(Cast(Champion(Staff()), 0, "Storm Wave").Roll);

    [Fact]
    public void A_joined_heros_staff_adds_one_to_its_casting_roll()
    {
        var militia = Unit("Militia", "5+", "5+", [], 10, [], Melee("Hand Weapon", 1));
        var scholar = Unit("Scholar", "4+", "5+", [], 1, [P("Hero"), P("Caster", 2)], Staff("Alchemist Staff"));
        AssertAmplified(Cast(InBook(Joined(militia, scholar), Vinci), 10, "Mesmer Oils").Roll);
    }

    [Fact]
    public void A_staff_adds_one_in_grimdark_future_3_6() =>
        AssertAmplified(Cast(InBook(Unit("Psychic", "4+", "4+", [], 1, [P("Caster", 2)], Staff("Mage Staff")), PsychicBook), 0, "Shock Speed", gf: true).Roll);

    [Fact]
    public void The_rule_on_the_caster_model_adds_one() =>
        AssertAmplified(Cast(InBook(Unit("Champion", "4+", "5+", [], 1, [P("Caster", 2), P("Spell Amplifier")]), DarkElves), 0, "Storm Wave").Roll);

    [Fact]
    public void A_staff_without_the_rule_adds_nothing() => AssertPlain(Cast(Champion(Melee("Staff", 2)), 0, "Storm Wave").Roll);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Another_models_amplifier_adds_nothing(bool onItsStaff)
    {
        var other = onItsStaff ? Unit("Other", "4+", "5+", [], 1, [], Staff()) : Unit("Other", "4+", "5+", [], 1, [P("Spell Amplifier")]);
        AssertPlain(Cast(InBook(Joined(Unit("Caster", "4+", "5+", [], 1, [P("Caster", 2)]), other), DarkElves), 0, "Storm Wave").Roll);
    }

    /// <summary>The unit's grants still reach the roll beside the staff, and a once grant is spent by it.</summary>
    [Fact]
    public void A_casting_buff_adds_to_the_staffs_and_is_spent()
    {
        var champion = Champion(Staff());
        var (roll, sim) = Cast(champion, 0, "Storm Wave", grant: "Casting Buff");
        Assert.Equal(["Casting Buff +1", "Spell Amplifier +1"], Shown(roll).Order());
        Assert.Empty(sim.State.Projection.Units[champion.Id].Grants);
    }
}

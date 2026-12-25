using Tabletop.Content;
using Tabletop.Engine.Engine;
using Tabletop.Engine.Rules;
using Tabletop.GameServer.Tests.Infrastructure;
using Tabletop.Geometry;
using Tabletop.Protocol;
using Tabletop.Protocol.Tests;
using Tabletop.Rules.Opr;
using static Tabletop.GameServer.Tests.Infrastructure.Armies;

namespace Tabletop.GameServer.Tests;

/// <summary>
/// 3.6.1 p.9 (both games): "After a melee where they attacked, units hit on unmodified rolls of 6 in melee until the end of that round"; 3.5.1 p.9: "After
/// attacking in melee for the first time during a round". A unit whose melee came to no attacks is not Fatigued, whatever it chose; one that rolled and
/// missed is. Issue #164: unit bases are 1.26" across, a file's models stand 2.2" apart, so the third is past 3.6's 3" (and 3.5.1's 2").
/// </summary>
public class GfFatigueOwedTests
{
    static SequenceContext MeleeOf(Unit charger, Unit target) => new(charger.Id, [target.Id], charger.Models.SelectMany(m => m.Weapons.Select(w => w.Id)).ToList(), GfNames.Charge);
    static Sim Game(string rules, GameState s, params int[] dice) => rules == RuleSets.Aof36.Id ? Sim.Aof(s, dice) : Sim.Gf(rules, s, dice);
    static bool Fatigued(Sim sim, Unit u) => sim.Unit(u.Id).Conditions.Contains(GfNames.Fatigued);
    static int Reaching(Sim sim) => sim.Steps("determine-attacks").Last().Values!["eligible_models"];

    /// <summary>The charger's and the target's files head to head, their first models in base contact.</summary>
    static Sim Files(string rules, Unit charger, Unit target, params int[] dice)
    {
        var sim = Game(rules, State([charger], [target], x1: -3, x2: 0), dice);
        foreach (var (unit, x, sign) in new[] { (charger, -1.26, -1), (target, 0.0, 1) })
            sim.Append([new ModelsMoved([.. unit.Models.Select((m, i) => new ModelRelocation(m.Id, sim.Model(m.Id).Location, new OnTable(new Placement(new Point3(x + sign * 2.2 * i, -10, 0), new Yaw(0)))))])]);
        sim.Start(GfNames.Melee, MeleeOf(charger, target));
        return sim;
    }

    static void LoseTheFront(Sim sim, Guid team, Unit u) => sim.Answer(team, new Allocated(new Dictionary<Guid, int> { [u.Models[0].Id] = 1, [u.Models[1].Id] = 1 }));

    [Theory]
    [InlineData(RuleSets.Gf360Id)]
    [InlineData(RuleSets.Gf351Id)]
    [InlineData("age-of-fantasy-3.6")]
    public void A_strike_back_no_model_can_reach_with_does_not_fatigue(string rules)
    {
        var rider = Unit("Rider", "4+", "4+", [], 1, [], Melee("Lance", 2));
        var harlequins = Unit("Harlequins", "4+", "4+", [], 4, [], Melee("Blade", 1));
        var sim = Files(rules, rider, harlequins, 6, 6, 1, 1, 6);                                       // two hits, two failed blocks; the morale test passes
        LoseTheFront(sim, Samples.Team2, harlequins);
        sim.Answer(Samples.Team2, new Chosen("strike"));
        Assert.Equal(0, Reaching(sim));
        Assert.False(Fatigued(sim, harlequins));
        Assert.True(Fatigued(sim, rider));
    }

    [Theory]
    [InlineData(RuleSets.Gf360Id)]
    [InlineData(RuleSets.Gf351Id)]
    public void A_strike_back_that_misses_still_fatigues(string rules)
    {
        var charger = Unit("Charger", "4+", "4+", [], 1, [], Melee("Lance", 1));
        var defender = Unit("Defender", "4+", "4+", [], 1, [], Melee("Blade", 1));
        var sim = Files(rules, charger, defender, 1, 1);
        sim.Answer(Samples.Team2, new Chosen("strike"));
        Assert.True(Fatigued(sim, defender));
        Assert.True(Fatigued(sim, charger));
    }

    [Theory]
    [InlineData(RuleSets.Gf360Id)]
    [InlineData(RuleSets.Gf351Id)]
    public void A_charger_whose_front_died_to_counter_and_reaches_nobody_is_not_fatigued(string rules)
    {
        var charger = Unit("Charger", "4+", "4+", [], 3, [], Melee("Claw", 1));
        var pikes = Unit("Pikes", "4+", "4+", [], 1, [], Melee("Pike", 2, P("Counter")));
        var sim = Files(rules, charger, pikes, 6, 6, 1, 1, 6);
        if (sim.AskForOrNull(Samples.Team2) is { Question: "counter" }) sim.Answer(Samples.Team2, new Chosen("strike"));   // 3.6 asks
        LoseTheFront(sim, Samples.Team1, charger);
        Assert.Equal(0, Reaching(sim));
        Assert.False(Fatigued(sim, charger));
        Assert.True(Fatigued(sim, pikes));                                                              // its Counter strike was its attack
    }

    [Fact]
    public void A_counter_strike_no_model_can_reach_with_does_not_fatigue_nor_does_impact_under_3_6()
    {
        var riders = Unit("Rider", "4+", "4+", [], 1, [P("Impact", 2)], Melee("Lance", 1));
        var pikes = Unit("Pikes", "4+", "4+", [], 4, [], Melee("Pike", 1, P("Counter")));
        var sim = Files(RuleSets.Gf360Id, riders, pikes, 6, 6, 1, 1, 6);                                // Impact: two hits, two wounds
        LoseTheFront(sim, Samples.Team2, pikes);
        sim.Answer(Samples.Team2, new Chosen("strike"));                                                // strike first with Counter
        Assert.False(Fatigued(sim, pikes));
        Assert.False(Fatigued(sim, riders));
    }

    /// <summary>3.6.1 p.14 Impact: "When charging, before either unit attacks, roll X dice"; 3.5.1 p.14: "Roll X dice when attacking after charging".</summary>
    [Theory]
    [InlineData(RuleSets.Gf360Id, false)]
    [InlineData(RuleSets.Gf351Id, true)]
    public void Impact_alone_is_an_attack_only_under_3_5_1(string rules, bool fatigues)
    {
        var rider = Unit("Rider", "4+", "4+", [], 1, [P("Impact", 1)], Melee("Lance", 1));
        var target = Unit("Target", "4+", "4+", [], 1, [], Melee("Blade", 1));
        var sim = Files(rules, rider, target, 6, 1);                                                    // Impact destroys the target before the Lance strikes
        Assert.Equal(0, sim.Alive(target.Id));
        Assert.Equal(fatigues, Fatigued(sim, rider));
    }

    /// <summary>Unwieldy "Strikes last when charging", so its strike comes after the strike back; the charger's fatigue counts both of its strikes.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void An_unwieldy_strike_that_reaches_nobody_fatigues_only_a_charger_that_attacked_before(bool knives)
    {
        Weapon[] weapons = knives ? [Melee("Knife", 1), Melee("Maul", 1, P(GfNames.Unwieldy))] : [Melee("Maul", 1, P(GfNames.Unwieldy))];
        var charger = Unit("Charger", "4+", "4+", [], 3, [], weapons);
        var defender = Unit("Defender", "4+", "4+", [], 1, [], Melee("Fist", 2));
        int[] misses = knives ? [1, 1] : [];                                                            // the first two models reach with their Knives
        var sim = Files(RuleSets.Gf360Id, charger, defender, [.. misses, 6, 6, 1, 1, 6]);
        sim.Answer(Samples.Team2, new Chosen("strike"));
        LoseTheFront(sim, Samples.Team1, charger);
        Assert.Equal(0, Reaching(sim));
        Assert.Equal(knives, Fatigued(sim, charger));
        Assert.True(Fatigued(sim, defender));
    }

    [Fact]
    public void A_charger_that_saves_its_only_limited_weapon_is_not_fatigued()
    {
        var charger = Unit("Charger", "4+", "4+", [], 1, [], Melee("Bomb", 1, P("Limited")));
        var defender = Unit("Defender", "4+", "4+", [], 1, [], Melee("Fist", 1));
        var sim = Files(RuleSets.Gf360Id, charger, defender, 1, 1);
        sim.Answer(Samples.Team1, new Chosen("no"));
        Assert.False(Fatigued(sim, charger));
    }
}

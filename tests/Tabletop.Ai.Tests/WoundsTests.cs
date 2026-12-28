using Tabletop.Ai.Thinking;
using Tabletop.Content;

namespace Tabletop.Ai.Tests;

/// <summary>The estimate against values worked by hand.</summary>
public class WoundsTests
{
    static Arm Weapon(int attacks, params (string Name, int? X)[] rules) => Ranged(attacks, "24\"", rules);
    static Arm Ranged(int attacks, string? range, params (string Name, int? X)[] rules) => Arm.Of(
        new Weapon(Guid.NewGuid(), "Gun", range is null ? new Dictionary<string, string> { ["Attacks"] = $"{attacks}" } : new Dictionary<string, string> { ["Attacks"] = $"{attacks}", ["Range"] = range },
            [.. rules.Select(r => new PropertyInstance(r.Name, r.X))]), quality: 3, []);

    static void Expect(double wounds, double actual) => Assert.Equal(wounds, actual, 3);

    [Fact] public void Hits_then_failed_blocks() => Expect(5 * 4 / 6.0 * 4 / 6.0, Wounds.Expect(Weapon(5, ("AP", 1)), new Target(4)));
    [Fact] public void Blast_multiplies_up_to_the_models_there()
    {
        Expect(2 * 4 / 6.0 * 3 * 3 / 6.0, Wounds.Expect(Weapon(2, ("Blast", 3)), new Target(4, Models: 5)));
        Expect(2 * 4 / 6.0 * 1 * 3 / 6.0, Wounds.Expect(Weapon(2, ("Blast", 3)), new Target(4, Models: 1)));
    }
    [Fact] public void Deadly_multiplies_up_to_the_wounds_a_model_has()
    {
        Expect(4 / 6.0 * 3 / 6.0 * 3, Wounds.Expect(Weapon(1, ("Deadly", 3)), new Target(4, Tough: 3)));
        Expect(4 / 6.0 * 3 / 6.0 * 1, Wounds.Expect(Weapon(1, ("Deadly", 3)), new Target(4, Tough: 1)));
    }
    [Fact] public void Cover_adds_one_to_the_block() => Expect(6 * 4 / 6.0 * 2 / 6.0, Wounds.Expect(Weapon(6), new Target(4, Cover: true)));
    [Fact] public void A_six_always_blocks_and_a_one_never_does()
    {
        Expect(6 * 4 / 6.0 * 5 / 6.0, Wounds.Expect(Weapon(6, ("AP", 4)), new Target(6)));
        Expect(6 * 4 / 6.0 * 1 / 6.0, Wounds.Expect(Weapon(6), new Target(2, Cover: true)));
    }
    [Fact] public void Reliable_hits_on_2s() => Expect(6 * 5 / 6.0 * 3 / 6.0, Wounds.Expect(Weapon(6, ("Reliable", null)), new Target(4)));
    [Fact] public void Rending_raises_the_AP_of_its_sixes() => Expect((3 * 3 / 6.0) + (1 * 5 / 6.0), Wounds.Expect(Weapon(6, ("Rending", null)), new Target(4)));
    [Theory]
    [InlineData("Lacerate", 6 * 4 / 6.0 * 3 / 6.0 * 7 / 6.0)]
    [InlineData("Bane", 6 * 4 / 6.0 * 3 / 6.0 * 7 / 6.0)]
    [InlineData("Shred", 6 * 4 / 6.0 * 4 / 6.0)]
    [InlineData("Bad Shot", 6 * 3 / 6.0 * 3 / 6.0)]
    [InlineData("Ferocious", 6 * 5 / 6.0 * 3 / 6.0)]
    public void The_rules_the_other_armies_carry(string rule, double wounds) => Expect(wounds, Wounds.Expect(Weapon(6, (rule, null)), new Target(4)));
    [Fact] public void Bad_Shot_is_for_shooting() => Expect(6 * 4 / 6.0 * 3 / 6.0, Wounds.Expect(Ranged(6, null, ("Bad Shot", null)), new Target(4)));
    [Fact] public void A_unit_that_shrugs_off_wounds_takes_fewer() => Expect(6 * 4 / 6.0 * 3 / 6.0 * 5 / 6.0, Wounds.Expect(Weapon(6), new Target(4, Guards: [.. RuleTable.GuardsOf(["Protected"])])));
    [Fact] public void A_rule_it_does_not_know_changes_nothing() =>
        Expect(Wounds.Expect(Weapon(3), new Target(4)), Wounds.Expect(Weapon(3, ("Wyrdstorm", 7)), new Target(4)));
    [Fact] public void A_weapon_without_a_range_is_for_melee()
    {
        Assert.Null(Ranged(1, null).Range);
        Assert.Equal(24, Weapon(1).Range);
    }

    [Fact]
    public void A_unit_shoots_with_what_is_in_range()
    {
        var g = new TestGame();
        var (mine, theirs) = (g.MyUnits[1], g.TheirUnits[1]);
        g.Stand(mine, 10, 10); g.Stand(theirs, 10, 25);
        var t = g.Table();
        // 15" apart, less the bases: four Heavy Rifles reach 18", the Flamer only 12".
        Expect(4 * 4 / 6.0 * 3 / 6.0, Wounds.Shooting(t.Force(mine.Id), t.Force(mine.Id).Places, t.Force(theirs.Id), cover: false));
        g.Stand(theirs, 10, 45);
        t = g.Table();
        Expect(0, Wounds.Shooting(t.Force(mine.Id), t.Force(mine.Id).Places, t.Force(theirs.Id), cover: false));
    }

    /// <summary>One model always gets its blows in; in a crowd some stand too far back, and as it shrinks more of what is left does.</summary>
    [Fact]
    public void Not_all_of_a_crowd_strikes()
    {
        Expect(1, Wounds.Reaching(1));
        Assert.InRange(Wounds.Reaching(10), 0.6, 0.9);
        Assert.True(Wounds.Reaching(5) > Wounds.Reaching(10));
        var g = new TestGame();
        g.Stand(g.MyUnits[1], 10, 10); g.Stand(g.TheirUnits[1], 10, 12);
        var t = g.Table();
        var (mine, theirs) = (t.Force(g.MyUnits[1].Id), t.Force(g.TheirUnits[1].Id));
        var half = Wounds.Melee(mine, theirs, charging: false, share: 0.5) / Wounds.Melee(mine, theirs, charging: false);
        Assert.InRange(half, 0.501, 0.7);
    }
}

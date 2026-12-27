using Tabletop.Ai.Armies;
using Tabletop.Content;

namespace Tabletop.Ai.Tests;

public class ComputerArmiesTests
{
    static readonly Army Army = ComputerArmies.For("grimdark-future-3.6", "Battle Brothers");

    [Fact]
    public void The_army_is_exactly_1000_points()
    {
        Assert.Equal(1000, ComputerArmies.Points(Army));
        Assert.Equal([245, 135, 150, 210, 260], Army.Units.Select(u => u.Points));   // the first holds the hero, 90, and the Battle Brothers, 155
        Assert.Equal(("grimdark-future", ArmyEditions.V36), (Army.GameSystem, Army.Edition));
    }

    [Fact]
    public void Its_units_and_special_weapons_are_the_designs()
    {
        Assert.Equal([6, 5, 5, 3, 3], Army.Units.Select(u => u.Models.Count));
        int Count(string weapon) => Army.Units.SelectMany(u => u.Models).SelectMany(m => m.Weapons).Count(w => w.Name == weapon);
        Assert.Equal((1, 1, 1, 3), (Count("Fusion Rifle"), Count("Flamer"), Count("Burst Heavy Rifle"), Count("Plasma Cannon")));
    }

    [Fact]
    public void It_holds_nothing_the_first_version_leaves_out()
    {
        var rules = Army.Units.SelectMany(u => u.Properties.Concat(u.Models.SelectMany(m => m.Properties))).Select(p => p.Name).ToHashSet();
        Assert.Empty(rules.Intersect(["Caster", "Transport", "Ambush", "Scout", "Aircraft", "Artillery"]));
    }

    /// <summary>One Page Rules stands no infantry on a base under 32 mm.</summary>
    [Fact]
    public void No_base_is_under_32_mm() => Assert.All(Army.Units.SelectMany(u => u.Models), m => Assert.True(Math.Max(m.Base.A, m.Base.B) >= 32 / 25.4 - 1e-9));

    /// <summary>Both sides of a simulated game may bring it, so no id may repeat between two.</summary>
    [Fact]
    public void Each_call_gives_fresh_ids()
    {
        static IEnumerable<Guid> Ids(Army a) => a.Units.SelectMany(u => u.Models.SelectMany(m => m.Weapons.Select(w => w.Id).Append(m.Id)).Append(u.Id)).Append(a.Id);
        var other = ComputerArmies.For("grimdark-future-3.6", "Battle Brothers");
        Assert.Empty(Ids(Army).Intersect(Ids(other)));
        Assert.Equal(Ids(Army).Count(), Ids(Army).Distinct().Count());
    }

    [Theory]
    [InlineData("grimdark-future-3.6", true), InlineData("grimdark-future", false), InlineData("age-of-fantasy-3.6", false)]
    public void It_plays_Grimdark_Future_3_6_only(string gameRules, bool plays) => Assert.Equal(plays, ComputerArmies.Plays(gameRules));
}

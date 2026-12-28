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

    public static TheoryData<string, string> Names
    {
        get
        {
            var data = new TheoryData<string, string>();
            foreach (var r in ComputerArmies.RuleSetsPlayed) foreach (var a in ComputerArmies.All(r.Id)) data.Add(r.Id, a.Name);
            return data;
        }
    }

    [Fact]
    public void There_is_an_army_of_each_style() => Assert.Equal(
        [("Battle Brothers", ComputerStyle.Balanced), ("Orc Marauders", ComputerStyle.Aggressive), ("Dark Elf Raiders", ComputerStyle.Fast), ("Alien Hives", ComputerStyle.Ambush), ("Robot Legions", ComputerStyle.Slow)],
        ComputerArmies.All("grimdark-future-3.6").Select(a => (a.Name, a.Style)));

    [Fact]
    public void Age_of_Fantasy_has_an_army_of_each_style() => Assert.Equal(
        [("Human Empire", ComputerStyle.Balanced), ("Orcs", ComputerStyle.Aggressive), ("Chivalrous Kingdoms", ComputerStyle.Fast), ("Shadow Stalkers", ComputerStyle.Ambush), ("Dwarves", ComputerStyle.Slow)],
        ComputerArmies.All("age-of-fantasy-3.6").Select(a => (a.Name, a.Style)));

    /// <summary>The style is found by the army's name alone.</summary>
    [Fact]
    public void No_two_armies_share_a_name() => Assert.Equal(10, ComputerArmies.RuleSetsPlayed.SelectMany(r => ComputerArmies.All(r.Id)).Select(a => a.Name).Distinct().Count());

    /// <summary>Age of Fantasy runs on three quarters of Grimdark Future's points: its 750 is the other's 1,000.</summary>
    static int Size(string rules) => rules == "age-of-fantasy-3.6" ? 750 : 1000;

    /// <summary>Force Organisation in Age of Fantasy: one unit for every 150 points, none worth over 35% of the army.</summary>
    [Fact]
    public void An_Age_of_Fantasy_army_is_within_Force_Organisation() => Assert.All(ComputerArmies.All("age-of-fantasy-3.6"), a =>
    {
        var units = ComputerArmies.For("age-of-fantasy-3.6", a.Name).Units;
        Assert.InRange(units.Count, 1, 5);
        Assert.All(units, u => Assert.InRange(u.Points ?? 0, 1, 262));
    });

    [Theory, MemberData(nameof(Names))]
    public void Every_army_is_its_games_size_on_true_bases_with_ids_of_its_own(string rules, string name)
    {
        var (army, other) = (ComputerArmies.For(rules, name), ComputerArmies.For(rules, name));
        Assert.Equal(Size(rules), ComputerArmies.Points(army));
        Assert.Null(RuleSets.Breach(army.GameSystem, army.Edition, RuleSets.Of(rules)));
        Assert.All(army.Units.SelectMany(u => u.Models), m => Assert.True(Math.Max(m.Base.A, m.Base.B) >= 32 / 25.4 - 1e-9));
        Assert.Empty(army.Units.Select(u => u.Id).Intersect(other.Units.Select(u => u.Id)));
    }

    [Theory, MemberData(nameof(Names))]
    public void No_army_needs_what_the_AI_does_not_do(string gameRules, string name)
    {
        var rules = ComputerArmies.For(gameRules, name).Units.SelectMany(u => u.Properties.Concat(u.Models.SelectMany(m => m.Properties))).Select(p => p.Name).ToHashSet();
        Assert.Empty(rules.Intersect(["Caster", "Transport", "Aircraft"]));
    }

    [Fact] public void An_army_it_does_not_bring_is_played_balanced() => Assert.Equal(ComputerStyle.Balanced, ComputerArmies.StyleOf("Somebody's Own"));

    [Theory]
    [InlineData("grimdark-future-3.6", true), InlineData("grimdark-future", false), InlineData("age-of-fantasy-3.6", true)]
    public void It_plays_both_games_on_3_6(string gameRules, bool plays) => Assert.Equal(plays, ComputerArmies.Plays(gameRules));
}

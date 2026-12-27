using Tabletop.Ai.Thinking;
using Tabletop.Content;

namespace Tabletop.Ai.Tests;

/// <summary>A unit's rules are read as the game loads, and again only for models it has lost.</summary>
public class RulebookTests
{
    static Army Everyone(Army a, params PropertyInstance[] rules) => a with { Units = [.. a.Units.Select(u => u with { Properties = [.. u.Properties, .. rules] })] };
    static Unit Block(TestGame g) => g.MyUnits.First(u => u.Models.Count >= 5);

    [Fact]
    public void Both_armies_are_read_once_and_thinking_reads_no_more()
    {
        var g = new TestGame();
        g.Stand(g.MyUnits[1], 10, 10); g.Stand(g.TheirUnits[1], 10, 25);
        var rules = g.Table().Situation.Rules;
        var units = g.MyUnits.Count + g.TheirUnits.Count;
        Assert.Equal(units, rules.Reads);
        Assert.Same(rules, g.Table().Situation.Rules);
        Assert.Equal(units, rules.Reads);
    }

    [Fact]
    public void A_lost_model_is_read_anew_once()
    {
        var g = new TestGame();
        var (book, unit) = (new Rulebook(), Block(g));
        var full = book.Of(unit, unit.Models);
        Assert.Same(full, book.Of(unit, unit.Models));
        var fewer = book.Of(unit, [.. unit.Models.Skip(1)]);
        Assert.NotSame(full, fewer);
        Assert.Same(fewer, book.Of(unit, [.. unit.Models.Skip(1)]));
        Assert.Equal(2, book.Reads);
    }

    [Fact]
    public void An_aura_is_its_units_while_its_bearer_stands()
    {
        var g = new TestGame(mine: a => a with { Units = [.. a.Units.Select(u => u with { Models = [.. u.Models.Select((m, i) => i > 0 ? m : m with { Properties = [.. m.Properties, new PropertyInstance("Evasive Aura", null)] })] })] });
        var unit = Block(g);
        Assert.Contains(new Rulebook().Of(unit, unit.Models).Guards, x => x.Hit == 1 && x.When == When.Always);
        Assert.DoesNotContain(new Rulebook().Of(unit, [.. unit.Models.Skip(1)]).Guards, x => x.Hit == 1 && x.When == When.Always);
    }

    [Fact]
    public void Attacks_a_rule_brings_are_among_the_units_own()
    {
        var g = new TestGame(mine: a => Everyone(a, new("Impact", 3), new("Ravage", 2), new("Fear", 2), new("Retaliate", 1)));
        var unit = Block(g);
        var read = new Rulebook().Of(unit, unit.Models);
        var arms = read.Arms(unit.Models[0].Id);
        Assert.Contains(arms, a => a is { Name: "Impact", Attacks: 3, OnCharge: true });
        Assert.Equal(2 / 6.0, Wounds.Expect(arms.Single(a => a.Name == "Ravage"), new Target(2)), 3);
        Assert.Equal((2, 1.0), (read.Dread, read.Retaliates));
    }

    [Fact]
    public void Morale_rules_make_a_unit_falter_less()
    {
        double Falters(params string[] rules)
        {
            var g = new TestGame(mine: a => Everyone(a, [.. rules.Select(r => new PropertyInstance(r, null))]));
            g.Stand(Block(g), 10, 10);
            return g.Table().Force(Block(g).Id).Falters;
        }
        Assert.True(Falters("Hold the Line") < Falters());
        Assert.True(Falters("No Retreat") < Falters());
    }
}

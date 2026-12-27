using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using Tabletop.Ai.Thinking;
using Tabletop.Content;

namespace Tabletop.Ai.Tests;

/// <summary>What the estimates make of the army books' rules, and that every rule in the books is either in them or left out on purpose.</summary>
public class RuleTableTests
{
    /// <summary>Six attacks at Quality 3+ against Defense 4+, range 24": 4 hits, 2 wounds.</summary>
    static double Six(string rule, Target? target = null, bool melee = false, bool charging = false, double distance = 5, bool held = false, int? x = null) => Wounds.Expect(
        Arm.Of(new Weapon(Guid.NewGuid(), "Gun", new Dictionary<string, string> { ["Attacks"] = "6", ["Range"] = "24\"" }, []), 3, [new PropertyInstance(rule, x)]),
        target ?? new Target(4), charging, distance, melee: melee, held: held);

    static Target With(string rule, int defense = 4, bool cover = false, bool still = true) =>
        new(defense, Cover: cover, Guards: [.. RuleTable.GuardsOf([rule]).Where(g => still || !g.When.HasFlag(When.Still)).Select(g => g with { When = g.When & ~(When.Still | When.Rested) })]);

    [Theory]
    [InlineData("Devout", 2.5)]
    [InlineData("Bloodborn", 2 * 7 / 6.0)]
    [InlineData("Enhanced Bloodborn", 2 * 8 / 6.0)]
    [InlineData("Good Shot", 2.5)]
    [InlineData("Havocbound", 4 * 4 / 6.0)]
    [InlineData("Hazardous", 4 * 5 / 6.0)]
    [InlineData("Fracture", 3 * 3 / 6.0 + 5 / 6.0)]
    [InlineData("Mischievous", 2 * 7 / 6.0)]
    [InlineData("Enhanced Mischievous", 2 * 8 / 6.0)]
    [InlineData("Fragment", 2 * 9 / 6.0)]
    [InlineData("Warbound", 4 * 4 / 6.0)]
    [InlineData("Limited", 1)]
    [InlineData("Good Fighter", 2)]
    [InlineData("Shred in Melee", 2)]
    [InlineData("Shred when Shooting", 4 * 4 / 6.0)]
    public void Shooting_with_a_rule(string rule, double wounds) => Assert.Equal(wounds, Six(rule), 3);

    [Theory]
    [InlineData("Good Fighter", false, 2.5)]
    [InlineData("Shred in Melee", false, 4 * 4 / 6.0)]
    [InlineData("Piercing Charge", false, 2)]
    [InlineData("Piercing Charge", true, 4 * 4 / 6.0)]
    [InlineData("Good Shot", false, 2)]
    public void Fighting_with_a_rule(string rule, bool charging, double wounds) => Assert.Equal(wounds, Six(rule, melee: true, charging: charging), 3);

    [Fact]
    public void Some_rules_look_at_the_target()
    {
        Assert.Equal(4 * 5 / 6.0, Six("Disintegrate", new Target(4, Tough: 3)), 3);
        Assert.Equal(2, Six("Disintegrate"), 3);
        Assert.Equal(4 * 5 / 6.0, Six("Purge", new Target(4, Weak: true)), 3);
        Assert.Equal(4 * 4 / 6.0, Six("Destructive", new Target(4)), 3);
        Assert.Equal(2, Six("Destructive", new Target(4, Whole: false)), 3);
        Assert.Equal(4 * 4 / 6.0, Six("Slayer", new Target(5, Tough: 3)), 3);
        Assert.Equal(4 * 5 / 6.0, Six("Slayer", new Target(4, Tough: 3), held: true), 3);
    }

    [Theory]
    [InlineData("Evasive", 1.5)]
    [InlineData("Changebound", 1.5)]
    [InlineData("Shielded", 4 * 2 / 6.0)]
    [InlineData("Regeneration", 2 * 4 / 6.0)]
    [InlineData("Plaguebound", 2 * 5 / 6.0)]
    [InlineData("Enhanced Plaguebound", 2 * 4 / 6.0)]
    [InlineData("Dodge", 2)]
    public void Shot_at_with_a_rule(string rule, double wounds) => Assert.Equal(wounds, Six("None", With(rule)), 3);

    [Fact]
    public void A_rule_of_the_attack_meets_one_of_the_target()
    {
        Assert.Equal(2, Six("Havocbound", With("Fortified")), 3);
        Assert.Equal(2, Six("None", With("Fortified")), 3);          // never below AP(0)
        Assert.Equal(2, Six("Bane", With("Regeneration")) / (7 / 6.0), 3);
        Assert.Equal(2, Six("Unstoppable", With("Evasive")), 3);
        Assert.Equal(2, Six("None", With("Changebound", still: false)), 3);
    }

    [Fact]
    public void A_hidden_unit_is_reached_from_nearer()
    {
        Assert.Equal(20, With("Darkborn").Reach(24));
        Assert.Equal(6, With("Darkborn").Reach(9));
        Assert.Equal(5, With("Darkborn").Reach(5));
        Assert.Equal(12, With("Aircraft").Reach(24));
    }

    /// <summary>The rules the estimates leave out, by what they are. A rule new to the books fails the test below until it is put in <see cref="RuleTable"/> or here.</summary>
    static readonly Regex LeftOut = new(@" (Buff|Debuff|Mark|Tag|Target|Spotter|Feat|Frenzy)$|^Storm of |^Unique");
    static readonly HashSet<string> LeftOutByName =
    [
        // Spells and what helps them.
        "Caster", "Caster Group", "Spell Amplifier", "Spell Conduit", "Spell Accumulator", "Spell Drain",
        // Where and when a unit comes in: read off the deployment questions.
        "Ambush", "Rapid Ambush", "Infiltrate", "Scout", "Vanguard", "Fanatic", "Drakesworn", "Re-Deployment", "Ambush Re-Deployment", "Ambush Beacon", "Repel Ambushers", "Surprise Attack",
        "Transport", "Reinforcement", "Spawn", "Split", "Ambushing Piercing Shot", "Infiltrating Precision Strike",
        // Distances the server's facts already have.
        "Highborn", "Highborn Boost", "Enhanced Highborn", "Royal Legion", "Enhanced Royal Legion", "Lustbound Boost", "Scurry Boost", "Increased Shooting Range", "Versatile Reach", "Rapid Rush",
        "Quick Shot", "Swift", "Grounded Speed", "Ethereal",
        // A move after the fighting, a second activation, one put off.
        "Dash", "Guerrilla", "Guerrilla Boost", "Enhanced Guerrilla", "Harassing", "Harassing Boost", "Enhanced Harassing", "Hit & Run", "Hit & Run Fighter", "Hit & Run Shooter",
        "Inquisitorial Agent", "Martial Prowess", "Coordinate", "Delayed Action", "Re-Position Artillery",
        // Used in passing or on others, and what only takes from Impact.
        "Crossing Attack", "Breath Attack", "Retreating Strike", "Mend", "Mind Control", "Vengeance", "Great Banner", "Great Musician", "Brace", "Brace in Melee",
        "Regenerative Strength", "Extended Buff Range",
        // Shots at what is out of sight, and terrain under the attacker.
        "Quick Throw", "Quick Readjustment", "Grounded Precision", "Banner of Eternal Flame",
    ];

    [Fact]
    public void Every_rule_in_the_books_is_weighed_or_left_out_on_purpose()
    {
        var missing = Books().Where(r => !RuleTable.Knows(r) && !LeftOut.IsMatch(Bare(r)) && !LeftOutByName.Contains(Bare(r))).Order().ToList();
        Assert.True(missing.Count == 0, string.Join(", ", missing));
    }

    static string Bare(string rule) => rule.EndsWith(" Aura") ? rule[..^5] : rule;

    static HashSet<string> Books([CallerFilePath] string path = "")
    {
        var names = new HashSet<string>();
        var content = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, "..", "..", "server", "rules", "opr", "Content"));
        foreach (var file in Directory.EnumerateFiles(content, "*.json", SearchOption.AllDirectories)) using (var json = JsonDocument.Parse(File.ReadAllText(file))) Walk(json.RootElement);
        Assert.True(names.Count > 400);
        return names;

        void Walk(JsonElement e)
        {
            if (e.ValueKind == JsonValueKind.Array) foreach (var x in e.EnumerateArray()) Walk(x);
            if (e.ValueKind != JsonValueKind.Object) return;
            if (e.TryGetProperty("ruleText", out _) && e.TryGetProperty("kind", out var kind) && kind.GetString() != "spell" && e.TryGetProperty("name", out var name)) names.Add(name.GetString()!);
            foreach (var x in e.EnumerateObject()) Walk(x.Value);
        }
    }
}

using Tabletop.Content;
using Tabletop.GameServer.Tests.Infrastructure;
using Tabletop.Rules.Opr;

namespace Tabletop.GameServer.Tests;

/// <summary>
/// The Age of Fantasy core document against AoF pp. 13–15 (the age-of-fantasy-rules skill's v3.6.1 pages): the 37 reference rules, read as
/// Core36TextTests reads Grimdark Future's, and the Command Groups box (p.13), whose paragraphs "Sergeant: …", "Musician: …", "Banner: …" are one
/// entry each, the name before the colon and the sentence after. Transport is kept with the Grimdark Future text (spec S5).
/// </summary>
public class CoreAofTextTests
{
    const string Skill = "age-of-fantasy-rules";
    static readonly string[] CommandGroups = ["Sergeant", "Musician", "Banner"];

    static readonly string[] Reference =
    [
        "Ambush", "AP", "Artillery", "Assault", "Bane", "Blast", "Brace", "Caster", "Counter", "Cumbersome", "Deadly", "Fast", "Fear", "Fearless",
        "Flying", "Furious", "Hero", "Immobile", "Impact", "Indirect", "Limited", "Parry", "Regeneration", "Relentless", "Reliable", "Rending",
        "Scout", "Shred", "Slow", "Spell Amplifier", "Stealth", "Strider", "Surge", "Takedown", "Thrust", "Tough", "Unstoppable",
    ];

    /// <summary>The p.13 Command Groups paragraphs: from a line "Name: …" to the next, ending at the reference's heading.</summary>
    static Dictionary<string, string> CommandGroupPages()
    {
        var lines = File.ReadAllLines(Path.Combine(Core36TextTests.PagesDir(Skill), "p13.md"));
        var result = new Dictionary<string, string>();
        string? name = null;
        foreach (var line in lines.SkipWhile(l => l != "COMMAND GROUPS").Skip(1).TakeWhile(l => l != "SPECIAL RULES REFERENCE"))
        {
            var colon = line.IndexOf(':');
            if (colon > 0 && CommandGroups.Contains(line[..colon])) { name = line[..colon]; result[name] = line[(colon + 1)..].Trim(); }
            else if (name != null) result[name] += " " + line;
        }
        return result.ToDictionary(kv => kv.Key, kv => Core36TextTests.Normalise(kv.Value));
    }

    [Fact]
    public void Every_core_entry_holds_its_page_text()
    {
        var pages = Core36TextTests.Pages(Skill);
        foreach (var (name, text) in CommandGroupPages()) pages[name] = text;
        Assert.Equal([.. Reference, .. CommandGroups], Reference.Concat(CommandGroups).Where(pages.ContainsKey));
        var mismatches = Reference.Concat(CommandGroups)
            .Select(name => (name, entry: Core36TextTests.Normalise(TestProperties.CoreAof.Entry(name)?.RuleText ?? "<absent>"), page: pages[name]))
            .Where(x => x.entry != x.page).Select(x => $"{x.name}\n  entry: {x.entry}\n  page:  {x.page}").ToList();
        Assert.True(mismatches.Count == 0, string.Join("\n", mismatches));
    }

    [Fact]
    public void The_core_holds_the_book_and_Transport()
    {
        var core = OprModule.Part(RuleSets.Aof36.Id, "core.properties.json")!;
        Assert.Equal("Age of Fantasy v3.6.1", core.Name);
        Assert.Equal([.. Reference, .. CommandGroups, "Transport"], core.Entries.Select(e => e.Name));
    }

    [Fact]
    public void Aircraft_is_not_an_entry() => Assert.Null(TestProperties.CoreAof.Entry("Aircraft"));

    [Fact]
    public void Transport_holds_the_Grimdark_Future_text() =>
        Assert.Equal(TestProperties.Core36.Entry("Transport")!.RuleText, TestProperties.CoreAof.Entry("Transport")!.RuleText);
}

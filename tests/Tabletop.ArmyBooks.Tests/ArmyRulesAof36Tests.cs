using Tabletop.Content;
using Tabletop.Engine.Properties;
using Tabletop.Rules.Opr;

namespace Tabletop.ArmyBooks.Tests;

/// <summary>The Age of Fantasy 3.6 hand part (OprModule.Part(RuleSets.Aof36.Id, "army-rules.part.json")) against the AoF dump's books: every name it defines is one an AoF
/// book describes or carries, and its text is that book's. Skips without the dump (git-ignored).</summary>
public class ArmyRulesAof36Tests
{
    /// <summary>The re-authored entries (the spec's A to D) still holding their Grimdark Future text: each is authored against its AoF text by Tasks 2.9 and 2.10.</summary>
    static readonly string[] AwaitingTheirAofText = [
        "Changebound", "Enhanced Changebound", "Enhanced Ferocious", "Enhanced Havocbound", "Enhanced Hold the Line", "Enhanced Shadowborn",
        "Enhanced Sturdy", "Enhanced Warbound", "Ferocious", "Fragment", "Guarded", "Havocbound", "Hold the Line", "Melee Shrouding", "Mind Control",
        "Obliterate", "Ranged Shrouding", "Reap", "Screened", "Shadowborn", "Sturdy", "Unpredictable", "Unpredictable Fighter",
        "Unpredictable Shooter", "Versatile Defense", "Versatile Expert", "Versatile Warrior", "Warbound"
    ];

    /// <summary>The hand entries no AoF book describes or carries: Task 2.9 removes them.</summary>
    static readonly string[] NotYetRemoved = [
        "Ambush Beacon", "Ambushing Piercing Shot", "Anti-Cover", "Anti-Cover Aura", "Anti-Cover when Shooting", "Anti-Cover when Shooting Aura",
        "Anti-Regen", "Bad Shot", "Bane in Melee Buff", "Battleborn", "Bloodborn", "Clan Warrior", "Counter in Melee Buff", "Darkborn", "Dash",
        "Defensive Growth", "Devout", "Enhanced Bloodborn", "Enhanced Clan Warrior", "Enhanced Darkborn", "Enhanced Devout", "Enhanced Guardian",
        "Enhanced Guerrilla", "Enhanced Hive Bond", "Enhanced Infected", "Enhanced Knightborn", "Enhanced Machine-Fog", "Enhanced Rapid Blink",
        "Enhanced Scrapper", "Enhanced Self-Repair", "Enhanced Targeting Visor", "Enhanced Watchborn", "Enhanced Wolfborn", "Entrenched", "Fanatic",
        "Grounded Evasion", "Grounded Precision", "Guardian", "Guerrilla", "Hive Bond", "Honor Code", "Increased Shooting Range Buff", "Infected",
        "Infiltrating Precision Strike", "Inquisitorial Agent", "Knightborn", "Machine-Fog", "Martial Prowess", "Piercing Debuff", "Piercing Growth",
        "Piercing Shooting Mark", "Precision Fighter", "Predator Shooter", "Primeborn", "Rapid Ambush", "Rapid Blink", "Scrapper", "Self-Destruct",
        "Self-Repair", "Shred in Melee", "Shred when Shooting", "Speed Buff", "Takedown Shot", "Targeting Visor", "Thrust in Melee Buff",
        "Unstoppable when Shooting", "Watchborn", "Wolfborn"
    ];

    static string? Up(string relative)
    {
        for (var d = new DirectoryInfo(Directory.GetCurrentDirectory()); d is not null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, relative))) return Path.Combine(d.FullName, relative);
        return null;
    }

    static (List<AfBook> Books, PropertySetDocument Hand, ILookup<string, string> Common) Load()
    {
        var index = Up(Path.Combine(".superpowers", "armyforge", "age-of-fantasy", "3.6", "index.json"));
        Skip.If(index is null, ".superpowers/armyforge/age-of-fantasy/3.6/index.json not found above the working directory (the dump is git-ignored)");
        var books = Directory.GetFiles(Path.Combine(Path.GetDirectoryName(index)!, "books"), "*.json").Select(f => ArmyForgeJson.ReadBook(File.ReadAllText(f))).ToList();
        var commonFile = Path.Combine(Path.GetDirectoryName(index)!, "common-rules.json");
        var common = File.Exists(commonFile) ? ArmyForgeJson.ReadCommonRules(File.ReadAllText(commonFile)) : [];
        return (books, OprModule.Part(RuleSets.Aof36.Id, "army-rules.part.json")!, common.ToLookup(c => c.Key, c => c.Value, StringComparer.Ordinal));
    }

    [SkippableFact]
    public void Every_AoF_hand_entry_text_matches_an_AoF_book()
    {
        var (books, hand, common) = Load();
        var texts = books.SelectMany(b => b.SpecialRules ?? []).Select(r => (r.Name, Text: (r.Description ?? "").Trim())).Concat(common.SelectMany(c => c.Select(t => (Name: c.Key, Text: t))))
            .ToLookup(r => r.Name, r => r.Text, StringComparer.Ordinal);       // a book's text, or the common rules' for a name no book describes
        var differing = hand.Entries.Where(e => texts.Contains(e.Name) && !texts[e.Name].Contains(e.RuleText)).Select(e => e.Name);
        Assert.Equal(AwaitingTheirAofText.Order(StringComparer.Ordinal), differing.Order(StringComparer.Ordinal));
    }

    [SkippableFact]
    public void No_hand_entry_names_a_rule_no_AoF_book_uses()
    {
        var (books, hand, _) = Load();
        var used = books.SelectMany(b => b.SpecialRules ?? []).Select(r => r.Name).Concat(books.SelectMany(b => RuleWriter.NamesInScope(b).Keys)).ToHashSet(StringComparer.Ordinal);
        Assert.Equal(NotYetRemoved.Order(StringComparer.Ordinal), hand.Entries.Select(e => e.Name).Where(n => !used.Contains(n)).Order(StringComparer.Ordinal));
    }
}

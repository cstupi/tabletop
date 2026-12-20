using System.Text.Json;
using Tabletop.Content;
using Tabletop.Engine.Properties;
using Tabletop.GameServer.Properties;
using Tabletop.Rules.Opr;
using Tabletop.Sim.Suite;

namespace Tabletop.Sim.Tests.Suite;

/// <summary>
/// The Age of Fantasy 3.6 army games (army:aof-3.6:&lt;uid&gt;): the kept 3.6 games, the split and pattern games, and the batches A, B, C, E, F, G, each
/// batch's rows in its own file (ArmyGamesTests.Aof&lt;X&gt;.cs): the games it adds (Games&lt;X&gt;, names with @aof-3.6) and the entries it covers that no
/// game covers yet (Pending&lt;X&gt;). A batch that adds a game names it in Games&lt;X&gt; and drops the entries it covers from Pending&lt;X&gt;.
/// </summary>
public partial class ArmyGamesTests
{
    static IReadOnlyList<TestGame> AofArmy => [.. Army.Where(g => g.Edition == RuleSets.Aof36.Id)];

    /// <summary>The AoF army games that are neither kept games nor a batch's: Mischievous and Unpredictable Shooter, which no AoF book prints together,
    /// each on its own; the pattern games Aura, Buff and Mark on AoF books (Debuff's is a kept game).</summary>
    static readonly string[] OwnAof =
        ["goblins-mischievous@aof-3.6", "dragon-empire-unpredictable-shooter@aof-3.6", "pattern-aura-stealth@aof-3.6", "pattern-buff-stealth@aof-3.6", "pattern-mark-quick-shot@aof-3.6", "beastmen-armor@aof-3.6"];

    /// <summary>Every game of the batches A–G, by name with @aof-3.6.</summary>
    internal static IEnumerable<string> BatchGamesAof => BatchesAof.SelectMany(b => b.Games);

    static IEnumerable<(string Batch, string[] Games, string[] Pending)> BatchesAof =>
    [
        ("A", GamesA, PendingA), ("B", GamesB, PendingB), ("C", GamesC, PendingC), ("E", GamesE, PendingE), ("F", GamesF, PendingF), ("G", GamesG, PendingG),
    ];

    /// <summary>The core entries no AoF game covers yet; empty: the 3.6 core and special games' AoF twins and SpecialAof cover them all.</summary>
    static readonly string[] PendingCoreAof = [];

    static readonly HashSet<string> AofBooks = Directory.GetFiles(Path.Combine(RepoRoot(), "server/rules/opr/Content/age-of-fantasy-3.6/army-books"), "*.book.json")
        .Select(f => Path.GetFileName(f)[..^".book.json".Length]).ToHashSet(StringComparer.Ordinal);

    static IReadOnlyDictionary<string, string> Texts(string rules) =>
        OprModule.Part(rules, "army-rules.part.json")!.Entries.ToDictionary(e => e.Name, e => e.RuleText, StringComparer.Ordinal);

    static string Requoted(string text, IReadOnlyList<(string Old, string New)> requote) =>
        requote.Aggregate(text, (t, r) => t.Replace(r.Old, r.New, StringComparison.Ordinal));

    /// <summary>The rule names each AoF book of the Army Forge dump prints (specialRules), by uid; null without the dump (git-ignored).</summary>
    static IReadOnlyDictionary<string, HashSet<string>>? PrintedAof()
    {
        for (var d = new DirectoryInfo(Directory.GetCurrentDirectory()); d is not null; d = d.Parent)
        {
            var books = Path.Combine(d.FullName, ".superpowers", "armyforge", "age-of-fantasy", "3.6", "books");
            if (!Directory.Exists(books)) continue;
            return Directory.GetFiles(books, "*.json").Select(f => JsonDocument.Parse(File.ReadAllText(f)).RootElement).ToDictionary(
                b => b.GetProperty("uid").GetString()!,
                b => b.TryGetProperty("specialRules", out var rules) ? rules.EnumerateArray().Select(r => r.GetProperty("name").GetString()!).ToHashSet(StringComparer.Ordinal) : [],
                StringComparer.Ordinal);
        }
        return null;
    }

    [Fact]
    public void Every_AoF_army_game_is_a_kept_own_or_batch_game_on_an_AoF_book_and_covers_what_its_army_carries()
    {
        IEnumerable<string> listed = [.. SuiteCatalog.KeptAofRows.Select(k => SuiteCatalog.KeptAofName(k.Name) + "@aof-3.6"), .. OwnAof, .. BatchesAof.SelectMany(b => b.Games)];
        Assert.Equal(listed.Order(StringComparer.Ordinal), AofArmy.Select(g => g.Name).Order(StringComparer.Ordinal));
        Assert.All(AofArmy, g => Assert.Contains(SuiteCatalog.BookOf(g.Group), AofBooks));
        Assert.All(AofArmy, g => Assert.Equal(SuiteCatalog.BookOf(g.Group), g.Scenario.Armies[0].ArmyBook));
        Assert.All(AofArmy, g => Assert.All(g.Covers, c => Assert.Contains(c, g.Scenario.Armies[0].Rules())));
    }

    [Fact]
    public void Every_kept_AoF_game_plays_on_a_book_that_prints_its_rule()
    {
        var (aof, gf) = (Texts(RuleSets.Aof36.Id), Texts(RuleSets.Gf360.Id));
        var printed = PrintedAof();
        var kept = SuiteCatalog.KeptAofRows;
        Assert.Equal(kept.Count, kept.Select(k => k.Name).Distinct().Count());
        Assert.All(kept, k =>
        {
            Assert.Contains(Army, g => g.Name == k.Name + "@3.6");                                              // the 3.6 game it replays
            var game = Assert.Single(AofArmy, g => g.Name == SuiteCatalog.KeptAofName(k.Name) + "@aof-3.6");
            Assert.Equal(SuiteCatalog.ArmyGroup(RuleSets.Aof36.Id, k.Uid), game.Group);
            Assert.Contains(k.Uid, AofBooks);
            var requote = SuiteCatalog.RequoteAofRows.GetValueOrDefault(k.Name) ?? [];
            Assert.All(game.Covers, c => Assert.Equal(aof[c], Requoted(gf[c], requote)));                         // the AoF text is the 3.6 text after RequoteAof
            if (printed is not null) Assert.All(game.Covers, c => Assert.Contains(c, printed[k.Uid]));
        });
        Assert.All(SuiteCatalog.RequoteAofRows, r => Assert.Contains(kept, k => k.Name == r.Key));
    }

    [Fact]
    public void Every_hand_rule_kept_word_for_word_has_a_kept_game()
    {
        var (aof, gf) = (Texts(RuleSets.Aof36.Id), Texts(RuleSets.Gf360.Id));
        var kept = aof.Where(e => gf.TryGetValue(e.Key, out var text) && text == e.Value).Select(e => e.Key).ToHashSet(StringComparer.Ordinal);
        var played = AofArmy.Where(g => SuiteCatalog.KeptAofRows.Any(k => SuiteCatalog.KeptAofName(k.Name) + "@aof-3.6" == g.Name) || OwnAof.Contains(g.Name)).SelectMany(g => g.Covers).ToHashSet();
        Assert.DoesNotContain(kept, n => !played.Contains(n));
    }

    [Fact]
    public void The_AoF_set_has_a_pattern_game_per_pattern_on_a_book_that_prints_its_wrapper()
    {
        var generated = OprModule.Part(RuleSets.Aof36.Id, PropertiesSeeder.GeneratedPartName)!.Entries.Where(e => e.Effects.Count > 0).ToDictionary(e => e.Name, StringComparer.Ordinal);
        var printed = PrintedAof();
        foreach (var pattern in new[] { "Aura", "Buff", "Mark", "Debuff" })
            Assert.Contains(AofArmy, g => g.Pattern == pattern);
        Assert.All(AofArmy.Where(g => g.Pattern is not null), g =>
        {
            if (printed is not null) Assert.All(g.Covers, c => Assert.Contains(c, printed[SuiteCatalog.BookOf(g.Group)]));
            Assert.All(g.Covers.Where(generated.ContainsKey), c => Assert.EndsWith(" " + g.Pattern, c));
        });
        // Every played wrapper's pattern has a game, so a wrapper is covered once its base is.
        Assert.All(generated.Values.Where(e => e.Played != false).Select(e => e.Name[(e.Name.LastIndexOf(' ') + 1)..]).Distinct(), p => Assert.Contains(AofArmy, g => g.Pattern == p));
    }

    /// <summary>The played AoF entries no AoF game covers (wrappers aside, which their pattern's game covers once their base is) are exactly the batches' pending ones.</summary>
    [Fact]
    public void The_AoF_entries_no_game_covers_are_the_batches_pending_ones()
    {
        string[] parts = ["core.properties.json", "army-rules.part.json", PropertiesSeeder.GeneratedPartName, "relic-wargear.part.json"];
        var generated = OprModule.Part(RuleSets.Aof36.Id, PropertiesSeeder.GeneratedPartName)!.Entries.Where(e => e.Effects.Count > 0).Select(e => e.Name).ToHashSet(StringComparer.Ordinal);
        var own = parts.SelectMany(p => OprModule.Part(RuleSets.Aof36.Id, p)!.Entries).Where(e => e.Played != false && !(generated.Contains(e.Name) && e.Effects.Count == 1)).Select(e => e.Name);
        var covered = SuiteCatalog.All.Where(g => g.Edition == RuleSets.Aof36.Id && !g.Group.StartsWith(SuiteCatalog.SpellsPrefix, StringComparison.Ordinal))
            .SelectMany(g => g.Covers).ToHashSet(StringComparer.Ordinal);
        var pending = BatchesAof.SelectMany(b => b.Pending).Concat(PendingCoreAof).ToList();
        Assert.Equal(pending.Count, pending.Distinct().Count());
        Assert.Equal(pending.Order(StringComparer.Ordinal), own.Where(n => !covered.Contains(n)).Distinct().Order(StringComparer.Ordinal));
    }
}

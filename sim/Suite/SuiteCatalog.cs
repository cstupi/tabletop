using Tabletop.Content;

namespace Tabletop.Sim.Suite;

/// <summary>
/// Every test game, one partial file per group: Core (core), Special (special), Army (army:&lt;edition&gt;:&lt;book uid&gt;), Spells
/// (spells:&lt;edition&gt;:&lt;book uid&gt;). The groups and game names are what --only selects by.
/// </summary>
public static partial class SuiteCatalog
{
    public const string CoreGroup = "core", SpecialGroup = "special", ArmyPrefix = "army:", SpellsPrefix = "spells:";

    // Declared before All: static initializers run in textual order and Expand reads it.
    /// <summary>The core and special 3.6 games with no Age of Fantasy twin: each casts a spell of the Grimdark Future 3.6 Human Defense
    /// Force book (z65fgu0l29i4lnlu), which the AoF set does not hold, gives a unit Aircraft, which the AoF core does not hold, or gives a model Bad Shot, which no AoF book describes.
    /// SpecialGames.AllAof plays each but the Aircraft game under AoF on its own terms.</summary>
    public static readonly IReadOnlySet<string> GrimdarkOnly = new HashSet<string>(StringComparer.Ordinal)
        { "special-command-squad", "special-cast-mid-move", "special-shred-and-amplifier", "special-aircraft-overhead", "special-long-range-gunline" };

    public static IReadOnlyList<TestGame> All { get; } = Expand([.. Core(), .. Special(), .. Army(), .. Spells()]);

    private static partial IEnumerable<TestGame> Core();
    private static partial IEnumerable<TestGame> Special();
    private static partial IEnumerable<TestGame> Army();
    private static partial IEnumerable<TestGame> Spells();

    /// <summary>
    /// One game per edition a game runs under (TestGame.Editions, else its Edition, a core or special game under 3.6 followed by its Age of
    /// Fantasy 3.6 twin), in order: the scenario plays under that edition, a game under another rule set than 3.5.1 is named
    /// &lt;name&gt;@&lt;label&gt; (@3.6, @aof-3.6) while the 3.5.1 one keeps the bare name, and a book group names the edition.
    /// </summary>
    public static IReadOnlyList<TestGame> Expand(IEnumerable<TestGame> games) =>
        [.. games.SelectMany(g => EditionsOf(g).Select(edition => g with
        {
            Name = edition == RuleSets.Gf351.Id ? g.Name : $"{g.Name}@{EditionLabel(edition)}",
            Group = InEdition(g.Group, edition),
            Scenario = g.Scenario with { Rules = edition },
            Edition = edition,
            Editions = null,
        }))];

    private static IReadOnlyList<string> EditionsOf(TestGame g)
    {
        var editions = g.Editions ?? [g.Edition];
        var book = g.Group.StartsWith(ArmyPrefix, StringComparison.Ordinal) || g.Group.StartsWith(SpellsPrefix, StringComparison.Ordinal);
        if (editions.Count > 1 && book)
            throw new InvalidOperationException($"'{g.Name}' is an army or spell game and runs under one edition: the books' uids differ between editions");
        // Age of Fantasy 3.6 plays the Grimdark Future 3.6 core rules, so a core or special 3.6 game runs under it too.
        return book || GrimdarkOnly.Contains(g.Name) ? editions
            : [.. editions.SelectMany(e => e == RuleSets.Gf360.Id ? new[] { e, RuleSets.Aof36.Id } : [e])];
    }

    /// <summary>The game runs under 3.5.1 and 3.6 (and, a core or special game, Age of Fantasy 3.6): its checks quote no rule the 3.6 set
    /// changes. Not for an army or spell game.</summary>
    public static TestGame BothEditions(this TestGame game) => game with { Editions = [RuleSets.Gf351.Id, RuleSets.Gf360.Id] };

    /// <summary>The game runs under Age of Fantasy 3.6.1 alone, with no Grimdark Future twin: named &lt;name&gt;@aof-3.6 (Expand).</summary>
    public static TestGame InAof(this TestGame game) => game with { Edition = RuleSets.Aof36.Id, Editions = null };

    /// <summary>A book's army group under an edition: army:3.5:&lt;uid&gt;.</summary>
    public static string ArmyGroup(string rulesId, string uid) => $"{ArmyPrefix}{EditionLabel(rulesId)}:{uid}";

    /// <summary>A book's spells group under an edition: spells:3.5:&lt;uid&gt;.</summary>
    public static string SpellsGroup(string rulesId, string uid) => $"{SpellsPrefix}{EditionLabel(rulesId)}:{uid}";

    /// <summary>The book uid an army or spells group names.</summary>
    public static string BookOf(string group) =>
        group.Split(':') is [_, _, var uid] ? uid : throw new ArgumentException($"'{group}' is not an army:<edition>:<uid> or spells:<edition>:<uid> group", nameof(group));

    /// <summary>A rule set's segment in suite ids and reports, never shown to players: its edition, after its system's Army Forge list code
    /// outside Grimdark Future (army:3.6:&lt;uid&gt;, army:aof-3.6:&lt;uid&gt;); the id itself when it is no shipped set.</summary>
    public static string EditionLabel(string rulesId) =>
        RuleSets.Find(rulesId) is not { } r ? rulesId
        : r.GameSystem == RuleSets.GrimdarkFuture.Id ? r.Edition : $"{RuleSets.SystemOf(r).ArmyForge.ListCode}-{r.Edition}";

    private static string InEdition(string group, string rulesId) =>
        group.StartsWith(ArmyPrefix, StringComparison.Ordinal) ? ArmyGroup(rulesId, BookOf(group))
        : group.StartsWith(SpellsPrefix, StringComparison.Ordinal) ? SpellsGroup(rulesId, BookOf(group))
        : group;

    /// <summary>
    /// The games --only names, each item a game name or a group, in the games' own order. No items is every game. An item that
    /// matches nothing is a usage error, so a misspelt selection never runs as an empty, passing suite.
    /// </summary>
    public static IReadOnlyList<TestGame> Select(IReadOnlyList<TestGame> games, IReadOnlyList<string> only)
    {
        if (only.Count == 0) return games;
        var unknown = only.Where(item => !games.Any(g => Matches(g, item))).ToList();
        if (unknown.Count > 0)
            throw new UsageException($"--only: no game or group '{string.Join("', '", unknown)}'; groups: {string.Join(", ", games.Select(g => g.Group).Distinct())}");
        return games.Where(g => only.Any(item => Matches(g, item))).ToList();
    }

    private static bool Matches(TestGame game, string item) => game.Name == item || game.Group == item;
}

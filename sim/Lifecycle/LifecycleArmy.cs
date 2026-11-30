using System.Text.Json.Nodes;
using Tabletop.Content;

namespace Tabletop.Sim.Lifecycle;

/// <summary>
/// The armies a lifecycle seat imports, one per army book, by the shape's rule set. Grimdark Future 3.5.1: book 0 is management's Army Forge
/// fixture (Wormhole Daemons of War, list c2-6YsWRH3py), embedded, cut to the first unit of each name that joins no other (Blood Warriors,
/// Blood Hounds, Beast Riders: 13 models), so four rounds stay quick; books 1..3 are export bodies of three units each cut from the official
/// books (sim/Lifecycle/Armies/): Human Defense Force, Battle Brothers, Orc Marauders. Grimdark Future 3.6.0 reads sim/Lifecycle/Armies/3.6/:
/// the same four books, three units each at their default loadout, cut from the 3.6 Army Forge dump (book 0 is Daemons of War: Blood
/// Warriors, Blood Hounds, Blood Beast Riders). Age of Fantasy 3.6 reads sim/Lifecycle/Armies/aof-3.6/: Dwarves and Orcs, about 750 points
/// each of unjoined units at their default loadout, cut from the AoF 3.6 Army Forge dump. A rule set's files are named by its Label.
/// </summary>
public static class LifecycleArmy
{
    /// <summary>What the army records as its source.</summary>
    public const string Source = "lifecycle";
    const string Resource = "lifecycle-army-forge-list.json";

    static readonly IReadOnlyList<string> GfBooks = ["prsajf5ot936qznk", "z65fgu0l29i4lnlu", "78qp9l5alslt6yj8", "1wj1ysgxpuuz9bc7"];
    static readonly IReadOnlyList<string> AofBooks = ["RJDq2ZD7wjlAcUVB", "AQSDPFVL1DiNNnSU"];

    /// <summary>The army book uid of each list of the rule set, by index.</summary>
    public static IReadOnlyList<string> Books(string ruleSet) =>
        RuleSets.Of(ruleSet).GameSystem == RuleSets.AgeOfFantasy.Id ? AofBooks : GfBooks;

    /// <summary>Book 0's unit an ambusher shape sets aside, by rule set; only the Grimdark Future books have one.</summary>
    public static string AmbushUnit(string ruleSet) =>
        ruleSet == RuleSets.Gf351.Id ? "Beast Riders"
        : ruleSet == RuleSets.Gf360.Id ? "Blood Beast Riders"
        : throw new ArgumentException($"rule set {ruleSet} has no ambushing riders", nameof(ruleSet));

    /// <summary>
    /// The export body of the book's list in the rule set; with `ambush` (a Grimdark Future book 0 only), its riders (AmbushUnit) also carry
    /// Ambush, as an Army Forge list names a rule.
    /// </summary>
    public static JsonObject List(int book = 0, bool ambush = false, string ruleSet = RuleSets.DefaultId)
    {
        if (ambush && book != 0) throw new ArgumentException("only book 0 has the ambushing riders", nameof(ambush));
        var uid = Books(ruleSet)[book];
        var list = ruleSet != RuleSets.Gf351.Id ? Read($"lifecycle-army-{Suite.SuiteCatalog.EditionLabel(ruleSet)}-{uid}.json")
            : book != 0 ? Read($"lifecycle-army-{uid}.json")
            : FirstOfEachName(Read(Resource));
        if (ambush)
        {
            var riders = AmbushUnit(ruleSet);
            foreach (var unit in list["units"]!.AsArray().Select(u => u!.AsObject()).Where(u => (string)u["name"]! == riders))
                unit["rules"]!.AsArray().Add(new JsonObject { ["id"] = "6mJw5IdqSqNC", ["name"] = "Ambush", ["label"] = "Ambush" });
        }
        return list;
    }

    /// <summary>
    /// Whole Army Forge lists of the rule set (export bodies, sim/Lifecycle/Armies/&lt;label&gt;/lists/, the label the rule set's
    /// SuiteCatalog.EditionLabel), 1000 points each, imported as they stand: joined Heroes, combined units, upgrades and all. By the name a
    /// Seat gives. Grimdark Future 3.6 and Age of Fantasy 3.6 hold lists; any other rule set none.
    /// </summary>
    public static IReadOnlyList<string> Lists(string ruleSetId) =>
        ruleSetId == RuleSets.Gf360.Id ? GfLists : ruleSetId == RuleSets.Aof36.Id ? AofLists : [];

    static readonly IReadOnlyList<string> GfLists = ["goblin-reclaimers", "war-disciples", "hdf-artillery-blob", "ratmen-clans"];
    static readonly IReadOnlyList<string> AofLists = ["vinci-wagons", "wood-elf-host"];

    /// <summary>The rule set's whole list by name; a name the rule set does not hold throws, naming the ones it does.</summary>
    public static JsonObject List(string ruleSetId, string name) =>
        Lists(ruleSetId).Contains(name) ? Read($"lifecycle-list-{Suite.SuiteCatalog.EditionLabel(ruleSetId)}-{name}.json")
        : throw new ArgumentException($"no lifecycle list {name} for {ruleSetId}; known: {string.Join(", ", Lists(ruleSetId))}", nameof(name));

    /// <summary>The export body a seat imports: its whole list of the rule set when it names one, else its book's cut (List).</summary>
    public static JsonObject For(Seat seat, bool ambush, string ruleSet)
    {
        if (seat.List is not { } name) return List(seat.Book, ambush, ruleSet);
        if (ambush) throw new ArgumentException("a whole list keeps its own rules", nameof(ambush));
        return List(ruleSet, name);
    }

    /// <summary>The units an import of the body holds besides reserve copies: one per entry that joins no other (a joined Hero and a
    /// combined unit's second half are one unit with the entry they join).</summary>
    public static int UnitsOf(JsonObject list) => list["units"]!.AsArray().Count(u => u!["joinToUnit"] is null);

    /// <summary>The list cut to the first unit of each name that joins no other.</summary>
    static JsonObject FirstOfEachName(JsonObject list)
    {
        var seen = new HashSet<string>();
        var kept = new JsonArray();
        foreach (var unit in list["units"]!.AsArray().Select(u => u!.AsObject()))
            if (unit["joinToUnit"] is null && seen.Add((string)unit["name"]!)) kept.Add(unit.DeepClone());
        list["units"] = kept;
        return list;
    }

    static JsonObject Read(string resource)
    {
        using var stream = typeof(LifecycleArmy).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"the embedded resource {resource} is missing");
        return JsonNode.Parse(stream)!.AsObject();
    }
}

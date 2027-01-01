using System.Text.RegularExpressions;
using Tabletop.Ai.Armies;
using Tabletop.Content;
using Tabletop.Engine.Properties;
using Tabletop.Geometry;
using Tabletop.Sim.Scenarios;

namespace Tabletop.Sim.Computer;

/// <summary>What the AI is matched against besides its own army: the imports of the lifecycle's Grimdark Future 3.6 lists (Computer/Armies/, written by
/// ComputerArmyTests), and three made here. Another is one more file.</summary>
public static partial class MatchArmies
{
    static readonly IReadOnlyDictionary<string, Func<Army>> Made = new Dictionary<string, Func<Army>> { ["horde"] = Horde, ["mixed"] = Mixed };
    /// <summary>The army that differs with the seed.</summary>
    const string EveryRule = "every-rule", EveryFantasyRule = "every-fantasy-rule";
    /// <summary>What a side brings that names none: the rule set's balanced army.</summary>
    public static Army Usual(string rules) => ComputerArmies.For(rules, ComputerArmies.All(rules)[0].Name);
    /// <summary>The rule set the army plays.</summary>
    public static string RulesOf(Army army) => RuleSets.All.First(r => r.GameSystem == army.GameSystem && r.Edition == army.Edition).Id;
    /// <summary>The AI's own, by name: orcs at the usual size, orcs-1500 at another.</summary>
    public static IReadOnlyDictionary<string, (string Rules, string Name, int Size)> Shipped { get; } =
        ComputerArmies.RuleSetsPlayed.SelectMany(r => ComputerArmies.Sizes(r.Id).SelectMany(s => ComputerArmies.All(r.Id, s).Select(a => (Rules: r.Id, a.Name, Size: s))))
            .ToDictionary(a => a.Name.ToLowerInvariant().Replace(' ', '-') + (a.Size == ComputerArmies.Sizes(a.Rules)[0] ? "" : $"-{a.Size}"));
    const string Resource = "computer-army-";

    public static IReadOnlyList<string> Names { get; } = [.. typeof(MatchArmies).Assembly.GetManifestResourceNames().Where(n => n.StartsWith(Resource)).Select(n => n[Resource.Length..^".json".Length]).Order(), .. Made.Keys, EveryRule, EveryFantasyRule, .. Shipped.Keys];

    public static Army Of(string name, ulong seed = 0)
    {
        if (name is EveryRule or EveryFantasyRule) return Drawn(seed, name == EveryRule ? RuleSets.Gf360 : RuleSets.Aof36);
        if (Made.TryGetValue(name, out var made)) return made();
        if (Shipped.TryGetValue(name, out var shipped)) return ComputerArmies.For(shipped.Rules, shipped.Name, shipped.Size);
        using var reader = new StreamReader(typeof(MatchArmies).Assembly.GetManifestResourceStream($"{Resource}{name}.json") ?? throw new ArgumentException($"no army {name}; known: {string.Join(", ", Names)}"));
        var ids = new Dictionary<string, string>();
        return ContentJson.Deserialize<Army>(Id().Replace(reader.ReadToEnd(), m =>
        {
            if (!ids.TryGetValue(m.Value, out var id)) ids[m.Value] = id = Guid.CreateVersion7().ToString();
            return $"\"{id}\"";
        }));
    }

    [GeneratedRegex("\"id\\d+\"")] private static partial Regex Id();

    /// <summary>1,000 points of cheap infantry, ten units of ten.</summary>
    static Army Horde() => Army("Horde", RuleSets.Gf360, [.. Enumerable.Range(0, 10).Select(u => Unit(u, "Conscripts", 5, 5, 10, 100, 32, [], [Gun("Rifle", 24, 1), Blade(1)]))]);

    /// <summary>What the AI's own army has none of: an Aircraft, a Transport and its passengers, a Caster, a unit of forty and one kept in Ambush.</summary>
    static Army Mixed() => Army("Mixed", RuleSets.Gf360, [
        Unit(0, "Gunship", 4, 3, 1, 250, 100, [new("Aircraft", null), new("Tough", 9)], [Gun("Autocannon", 36, 6, new PropertyInstance("AP", 2))]),
        Unit(1, "Carrier", 4, 2, 1, 200, 100, [new("Transport", 11), new("Tough", 9), new("Impact", 3)], [Gun("Machine Gun", 30, 4), Blade(2)]),
        Unit(2, "Riflemen", 4, 4, 5, 110, 32, [], [Gun("Rifle", 24, 1), Blade(1)]),
        Unit(3, "Psychic", 4, 4, 1, 90, 32, [new("Caster", 2), new("Tough", 3), new("Hero", null)], [Gun("Pistol", 12, 1), Blade(2)], "z65fgu0l29i4lnlu"),
        Unit(4, "Mob", 6, 6, 40, 200, 32, [], [Blade(1)]),
        Unit(5, "Stalkers", 4, 4, 5, 150, 32, [new("Ambush", null), new("Stealth", null)], [Gun("Carbine", 18, 2), Blade(2)]),
    ]);

    /// <summary>Eight units, each with two of the army books' rules drawn by the seed and one on its weapons: over some seeds, every rule a player may bring.</summary>
    static Army Drawn(ulong seed, RuleSet rules)
    {
        var random = new Random(unchecked((int)seed));
        var entries = ScenarioCompiler.CorePropertiesOf(rules.Id).Entries.Where(e => e.Played && !NeedsAnImport.Contains(e.Name)).OrderBy(e => e.Name, StringComparer.Ordinal).ToList();
        PropertyInstance[] Draw(CatalogKind[] kinds, int count) =>
            [.. random.GetItems(entries.Where(e => kinds.Contains(e.Kind)).ToArray(), count).DistinctBy(e => e.Name).Select(e => new PropertyInstance(e.Name, e.TakesParameter ? random.Next(1, 4) : null))];
        return Army($"Every rule {seed}", rules, [.. Enumerable.Range(0, 8).Select(u =>
        {
            var (own, gun, blade) = (Draw([CatalogKind.Model, CatalogKind.Unit], 2), Draw([CatalogKind.Weapon], 1), Draw([CatalogKind.Weapon], 1));
            // No book has an Aircraft of more than one model.
            var models = own.Any(r => r.Name == "Aircraft") ? 1 : random.GetItems([1, 3, 5, 10], 1)[0];
            PropertyInstance[] all = models == 1 && own.All(r => r.Name != "Tough") ? [.. own, new("Tough", 6)] : own;
            return Unit(u, $"{string.Join(", ", own.Select(r => r.Name))} {u + 1}", 4, 4, models, 125, models == 1 ? 60 : 32, all, [Gun("Rifle", 24, models == 1 ? 4 : 1, gun), Blade(models == 1 ? 4 : 1, blade)]);
        })]);
    }

    /// <summary>Rules that act through what an import adds to the list: the copies of a unit.</summary>
    static readonly HashSet<string> NeedsAnImport = ["Reinforcement", "Split"];

    static Army Army(string name, RuleSet rules, IReadOnlyList<Unit> units) => new(Guid.CreateVersion7(), name, rules.GameSystem, "", units) { Edition = rules.Edition };

    static Unit Unit(int ordinal, string name, int quality, int defense, int models, int points, double mm, PropertyInstance[] rules, Func<Weapon>[] weapons, string? book = null) =>
        new(Guid.CreateVersion7(), ordinal, name, new Dictionary<string, string> { ["Quality"] = $"{quality}+", ["Defense"] = $"{defense}+" }, [],
            [.. Enumerable.Range(0, models).Select(m => new ModelSlot(Guid.CreateVersion7(), m, $"{name} {m + 1}", new Dictionary<string, string>(), rules, Base.Circle(mm / 25.4), mm > 60 ? 3 : 1.2, null,
                [.. weapons.Select(w => w())], book))], Points: points);

    static Func<Weapon> Gun(string name, int range, int attacks, params PropertyInstance[] rules) =>
        () => new(Guid.CreateVersion7(), name, new Dictionary<string, string> { ["Attacks"] = $"{attacks}", ["Range"] = $"{range}\"" }, rules);

    static Func<Weapon> Blade(int attacks, params PropertyInstance[] rules) => () => new(Guid.CreateVersion7(), "Hand Weapon", new Dictionary<string, string> { ["Attacks"] = $"{attacks}" }, rules);
}

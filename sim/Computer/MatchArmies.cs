using System.Text.RegularExpressions;
using Tabletop.Ai.Armies;
using Tabletop.Content;
using Tabletop.Geometry;

namespace Tabletop.Sim.Computer;

/// <summary>What the AI is matched against besides its own army: the imports of the lifecycle's Grimdark Future 3.6 lists (Computer/Armies/, written by
/// ComputerArmyTests), and two made here. Another is one more file.</summary>
public static partial class MatchArmies
{
    static readonly IReadOnlyDictionary<string, Func<Army>> Made = new Dictionary<string, Func<Army>> { ["horde"] = Horde, ["mixed"] = Mixed };
    /// <summary>What a side brings that names none.</summary>
    public const string Usual = "battle-brothers";
    /// <summary>The AI's own, by name.</summary>
    public static IReadOnlyDictionary<string, string> Shipped { get; } = ComputerArmies.All(RuleSets.Gf360Id).ToDictionary(a => a.Name.ToLowerInvariant().Replace(' ', '-'), a => a.Name);
    const string Resource = "computer-army-";

    public static IReadOnlyList<string> Names { get; } = [.. typeof(MatchArmies).Assembly.GetManifestResourceNames().Where(n => n.StartsWith(Resource)).Select(n => n[Resource.Length..^".json".Length]).Order(), .. Made.Keys, .. Shipped.Keys];

    public static Army Of(string name)
    {
        if (Made.TryGetValue(name, out var made)) return made();
        if (Shipped.TryGetValue(name, out var shipped)) return ComputerArmies.For(RuleSets.Gf360Id, shipped);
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
    static Army Horde() => Army("Horde", [.. Enumerable.Range(0, 10).Select(u => Unit(u, "Conscripts", 5, 5, 10, 100, 32, [], [Gun("Rifle", 24, 1), Blade(1)]))]);

    /// <summary>What the AI's own army has none of: an Aircraft, a Transport and its passengers, a Caster, a unit of forty and one kept in Ambush.</summary>
    static Army Mixed() => Army("Mixed", [
        Unit(0, "Gunship", 4, 3, 1, 250, 100, [new("Aircraft", null), new("Tough", 9)], [Gun("Autocannon", 36, 6, new PropertyInstance("AP", 2))]),
        Unit(1, "Carrier", 4, 2, 1, 200, 100, [new("Transport", 11), new("Tough", 9), new("Impact", 3)], [Gun("Machine Gun", 30, 4), Blade(2)]),
        Unit(2, "Riflemen", 4, 4, 5, 110, 32, [], [Gun("Rifle", 24, 1), Blade(1)]),
        Unit(3, "Psychic", 4, 4, 1, 90, 32, [new("Caster", 2), new("Tough", 3), new("Hero", null)], [Gun("Pistol", 12, 1), Blade(2)], "z65fgu0l29i4lnlu"),
        Unit(4, "Mob", 6, 6, 40, 200, 32, [], [Blade(1)]),
        Unit(5, "Stalkers", 4, 4, 5, 150, 32, [new("Ambush", null), new("Stealth", null)], [Gun("Carbine", 18, 2), Blade(2)]),
    ]);

    static Army Army(string name, IReadOnlyList<Unit> units) => new(Guid.CreateVersion7(), name, RuleSets.Gf360.GameSystem, "", units) { Edition = ArmyEditions.V36 };

    static Unit Unit(int ordinal, string name, int quality, int defense, int models, int points, double mm, PropertyInstance[] rules, Func<Weapon>[] weapons, string? book = null) =>
        new(Guid.CreateVersion7(), ordinal, name, new Dictionary<string, string> { ["Quality"] = $"{quality}+", ["Defense"] = $"{defense}+" }, [],
            [.. Enumerable.Range(0, models).Select(m => new ModelSlot(Guid.CreateVersion7(), m, $"{name} {m + 1}", new Dictionary<string, string>(), rules, Base.Circle(mm / 25.4), mm > 60 ? 3 : 1.2, null,
                [.. weapons.Select(w => w())], book))], Points: points);

    static Func<Weapon> Gun(string name, int range, int attacks, params PropertyInstance[] rules) =>
        () => new(Guid.CreateVersion7(), name, new Dictionary<string, string> { ["Attacks"] = $"{attacks}", ["Range"] = $"{range}\"" }, rules);

    static Func<Weapon> Blade(int attacks) => () => new(Guid.CreateVersion7(), "Hand Weapon", new Dictionary<string, string> { ["Attacks"] = $"{attacks}" }, []);
}

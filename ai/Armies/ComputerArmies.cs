using System.Text.RegularExpressions;
using Tabletop.Content;

namespace Tabletop.Ai.Armies;

/// <summary>How an army is played: the army it brings, and what it cares about more or less than another (<see cref="Thinking.Weights.For"/>).</summary>
public enum ComputerStyle { Balanced, Aggressive, Fast, Ambush, Slow }

public sealed record ComputerArmyInfo(string Name, ComputerStyle Style, int Points);

/// <summary>The armies the AI brings, by game rules and size: each at the rule set's usual size, and again at its large one under the same name and style.
/// Another is an embedded file for each size and one more row.</summary>
public static partial class ComputerArmies
{
    static readonly IReadOnlyDictionary<string, IReadOnlyList<(string File, ComputerStyle Style)>> Files = new Dictionary<string, IReadOnlyList<(string, ComputerStyle)>>
    {
        [RuleSets.Gf360.Id] =
        [
            ("battle-brothers", ComputerStyle.Balanced), ("orc-marauders", ComputerStyle.Aggressive), ("dark-elf-raiders", ComputerStyle.Fast),
            ("alien-hives", ComputerStyle.Ambush), ("robot-legions", ComputerStyle.Slow),
        ],
        [RuleSets.Aof36.Id] =
        [
            ("human-empire", ComputerStyle.Balanced), ("orcs", ComputerStyle.Aggressive), ("chivalrous-kingdoms", ComputerStyle.Fast),
            ("shadow-stalkers", ComputerStyle.Ambush), ("dwarves", ComputerStyle.Slow),
        ],
    };
    /// <summary>The sizes in points, the usual one first. A file at any other size ends in it: orcs.json, orcs-1500.json.</summary>
    static readonly IReadOnlyDictionary<string, IReadOnlyList<int>> SizesOf = new Dictionary<string, IReadOnlyList<int>> { [RuleSets.Gf360.Id] = [1000, 2000], [RuleSets.Aof36.Id] = [750, 1500] };
    static readonly IReadOnlyDictionary<(string Rules, int Size), IReadOnlyList<ComputerArmyInfo>> Infos = Files.Keys.SelectMany(r => SizesOf[r].Select(s => (Rules: r, Size: s))).ToDictionary(k => k,
        k => (IReadOnlyList<ComputerArmyInfo>)[.. Files[k.Rules].Select(f => (Army: Read(FileOf(k.Rules, f.File, k.Size)), f.Style)).Select(x => new ComputerArmyInfo(x.Army.Name, x.Style, Points(x.Army)))]);

    /// <summary>The rule sets it plays, in the order they ship.</summary>
    public static IReadOnlyList<RuleSet> RuleSetsPlayed { get; } = [.. RuleSets.All.Where(r => Files.ContainsKey(r.Id))];

    public static bool Plays(string gameRules) => Files.ContainsKey(gameRules);

    /// <summary>The sizes it has armies of, in points, the usual one first. Throws for rules the AI does not play (<see cref="Plays"/>).</summary>
    public static IReadOnlyList<int> Sizes(string gameRules) => SizesOf[gameRules];

    /// <summary>The armies it may bring at that size, the usual one when none is said, always in one order. Throws for rules the AI does not play and
    /// for a size it has none of (<see cref="Sizes"/>).</summary>
    public static IReadOnlyList<ComputerArmyInfo> All(string gameRules, int? size = null) => Infos[(gameRules, size ?? SizesOf[gameRules][0])];

    /// <summary>A copy of the army named at that size, the usual one when none is said, with ids of its own, so both sides of a game may bring it.</summary>
    public static Army For(string gameRules, string name, int? size = null)
    {
        var points = size ?? SizesOf[gameRules][0];
        return Infos[(gameRules, points)].Index().FirstOrDefault(x => x.Item.Name == name) is { Item: not null } found
            ? Read(FileOf(gameRules, Files[gameRules][found.Index].File, points)) : throw new ArgumentException($"the AI has no army {name}");
    }

    /// <summary>How the army of that name is played, whatever its size: balanced when it is none of these. No two factions share a name, whatever they play.</summary>
    public static ComputerStyle StyleOf(string name) => Infos.Values.SelectMany(x => x).FirstOrDefault(x => x.Name == name)?.Style ?? ComputerStyle.Balanced;

    static string FileOf(string gameRules, string file, int size) => size == SizesOf[gameRules][0] ? file : $"{file}-{size}";

    static Army Read(string file)
    {
        using var stream = typeof(ComputerArmies).Assembly.GetManifestResourceStream($"Tabletop.Ai.Armies.{file}.json")
            ?? throw new InvalidOperationException($"the AI's army {file} is not embedded");
        var fresh = new Dictionary<string, string>();
        var json = Id().Replace(new StreamReader(stream).ReadToEnd(), m =>
        {
            if (!fresh.TryGetValue(m.Value, out var id)) fresh[m.Value] = id = Guid.CreateVersion7().ToString();
            return id;
        });
        return ContentJson.Deserialize<Army>(json);
    }

    public static int Points(Army army) => army.Units.Sum(u => u.Points ?? 0);

    [GeneratedRegex("[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}")] private static partial Regex Id();
}

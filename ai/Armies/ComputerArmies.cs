using System.Text.RegularExpressions;
using Tabletop.Content;

namespace Tabletop.Ai.Armies;

/// <summary>How an army is played: the army it brings, and what it cares about more or less than another (<see cref="Thinking.Weights.For"/>).</summary>
public enum ComputerStyle { Balanced, Aggressive, Fast, Ambush, Slow }

public sealed record ComputerArmyInfo(string Name, ComputerStyle Style, int Points);

/// <summary>The armies the AI brings, by game rules. Another is one more embedded file and one more row.</summary>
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
    static readonly IReadOnlyDictionary<string, IReadOnlyList<ComputerArmyInfo>> Infos = Files.ToDictionary(kv => kv.Key,
        kv => (IReadOnlyList<ComputerArmyInfo>)[.. kv.Value.Select(f => (Army: Read(f.File), f.Style)).Select(x => new ComputerArmyInfo(x.Army.Name, x.Style, Points(x.Army)))]);

    /// <summary>The rule sets it plays, in the order they ship.</summary>
    public static IReadOnlyList<RuleSet> RuleSetsPlayed { get; } = [.. RuleSets.All.Where(r => Files.ContainsKey(r.Id))];

    public static bool Plays(string gameRules) => Files.ContainsKey(gameRules);

    /// <summary>The armies it may bring, always in one order. Throws for rules the AI does not play (<see cref="Plays"/>).</summary>
    public static IReadOnlyList<ComputerArmyInfo> All(string gameRules) => Infos[gameRules];

    /// <summary>A copy of the army named, with ids of its own, so both sides of a game may bring it.</summary>
    public static Army For(string gameRules, string name) => Infos[gameRules].Index().FirstOrDefault(x => x.Item.Name == name) is { Item: not null } found
        ? Read(Files[gameRules][found.Index].File) : throw new ArgumentException($"the AI has no army {name}");

    /// <summary>How the army of that name is played: balanced when it is none of these. No two of its armies share a name, whatever they play.</summary>
    public static ComputerStyle StyleOf(string name) => Infos.Values.SelectMany(x => x).FirstOrDefault(x => x.Name == name)?.Style ?? ComputerStyle.Balanced;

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

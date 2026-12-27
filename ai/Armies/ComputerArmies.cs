using System.Text.RegularExpressions;
using Tabletop.Content;

namespace Tabletop.Ai.Armies;

/// <summary>The armies the AI brings, by game rules. Another is one more embedded file and one more row.</summary>
public static partial class ComputerArmies
{
    static readonly IReadOnlyDictionary<string, string> Files = new Dictionary<string, string> { [RuleSets.Gf360.Id] = "battle-brothers.json" };

    public static bool Plays(string gameRules) => Files.ContainsKey(gameRules);

    /// <summary>A copy with ids of its own, so both sides of a game may bring it. Throws for rules the AI does not play (<see cref="Plays"/>).</summary>
    public static Army For(string gameRules)
    {
        using var stream = typeof(ComputerArmies).Assembly.GetManifestResourceStream($"Tabletop.Ai.Armies.{Files[gameRules]}")
            ?? throw new InvalidOperationException($"the AI's army {Files[gameRules]} is not embedded");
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

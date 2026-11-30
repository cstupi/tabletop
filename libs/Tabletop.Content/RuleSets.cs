namespace Tabletop.Content;

/// <summary>A game system's entry in Army Forge: the list code its share links carry ("gf") and its game-system id. Its slug is the
/// system's <see cref="GameSystem.Id"/>.</summary>
public sealed record ArmyForgeSystem(string ListCode, int Id);

/// <summary>A game system armies are written for ("grimdark-future"): Id is what <c>army.game_system</c> stores; ImportsAs is the id of
/// the rule set an Army Forge import of its lists takes.</summary>
public sealed record GameSystem(string Id, string Name, ArmyForgeSystem ArmyForge, string ImportsAs);

/// <summary>A rule set a game plays: Id is what <c>game.game_rules</c> and <c>properties.game_rules</c> store; Edition is the army
/// edition (<see cref="ArmyEditions"/>) of GameSystem it takes.</summary>
public sealed record RuleSet(string Id, string GameSystem, string Edition);

/// <summary>What the API and the wire carry about a rule set: its id, game system, edition and player-visible name ("Grimdark Future 3.6").</summary>
public sealed record RuleSetFacts(string Id, string GameSystem, string Edition, string DisplayName);

/// <summary>The one declaration of the game systems and rule sets that ship.</summary>
public static class RuleSets
{
    /// <summary>The rule-set ids as constants, for attribute arguments and patterns.</summary>
    public static class Ids
    {
        public const string Gf351 = "grimdark-future";
        public const string Gf360 = "grimdark-future-3.6";
        public const string Aof36 = "age-of-fantasy-3.6";
    }

    public static readonly GameSystem GrimdarkFuture = new("grimdark-future", "Grimdark Future", new("gf", 2), Ids.Gf360);
    public static readonly GameSystem AgeOfFantasy = new("age-of-fantasy", "Age of Fantasy", new("aof", 4), Ids.Aof36);

    public static readonly RuleSet Gf351 = new(Ids.Gf351, GrimdarkFuture.Id, ArmyEditions.V35);
    public static readonly RuleSet Gf360 = new(Ids.Gf360, GrimdarkFuture.Id, ArmyEditions.V36);
    public static readonly RuleSet Aof36 = new(Ids.Aof36, AgeOfFantasy.Id, ArmyEditions.V36);

    /// <summary>The rule set a new game starts on.</summary>
    public static RuleSet Default => Gf360;

    public static IReadOnlyList<GameSystem> Systems { get; } = [GrimdarkFuture, AgeOfFantasy];
    public static IReadOnlyList<RuleSet> All { get; } = [Gf351, Gf360, Aof36];

    /// <summary>The rule set named ruleSetId; throws on an unknown id.</summary>
    public static RuleSet Of(string ruleSetId) =>
        Find(ruleSetId) ?? throw new ArgumentException($"No rule set named '{ruleSetId}'.", nameof(ruleSetId));

    /// <summary>The rule set named ruleSetId, or null.</summary>
    public static RuleSet? Find(string ruleSetId) => All.FirstOrDefault(r => r.Id == ruleSetId);

    public static GameSystem SystemOf(RuleSet ruleSet) => Systems.First(s => s.Id == ruleSet.GameSystem);

    /// <summary>The game system an Army Forge list code ("gf", "aof") names, or null.</summary>
    public static GameSystem? ByListCode(string listCode) => Systems.FirstOrDefault(s => s.ArmyForge.ListCode == listCode);

    /// <summary>The facts of the rule set named ruleSetId; null for an id outside <see cref="All"/>.</summary>
    public static RuleSetFacts? Facts(string ruleSetId) => Find(ruleSetId) is { } r ? new(r.Id, r.GameSystem, r.Edition, DisplayName(r)) : null;

    /// <summary>The player-visible name: "Grimdark Future 3.6".</summary>
    public static string DisplayName(RuleSet ruleSet) => DisplayName(ruleSet.GameSystem, ruleSet.Edition);

    /// <summary>The player-visible name of a game system and edition: the system's name (its id for an unknown system) and the edition.</summary>
    public static string DisplayName(string gameSystemId, string edition) => $"{Systems.FirstOrDefault(s => s.Id == gameSystemId)?.Name ?? gameSystemId} {edition}";

    /// <summary>Why an army of armySystem and armyEdition cannot be played in a game on <paramref name="game"/>; null when it plays it (game
    /// modules spec → Armies and editions). An army of the game's system whose edition is not the one its system imports as adds the re-import.</summary>
    public static string? Breach(string armySystem, string armyEdition, RuleSet game)
    {
        if (armySystem == game.GameSystem && armyEdition == game.Edition) return null;
        var why = $"{DisplayName(armySystem, armyEdition)} list; this game plays {DisplayName(game)}";
        return armySystem == game.GameSystem && Of(SystemOf(game).ImportsAs).Edition != armyEdition ? $"{why}; re-import it from Army Forge" : why;
    }
}

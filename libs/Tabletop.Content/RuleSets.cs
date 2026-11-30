namespace Tabletop.Content;

/// <summary>A game system's entry in Army Forge: the list code its share links carry ("gf"), its slug and its game-system id.</summary>
public sealed record ArmyForgeSystem(string ListCode, string Slug, int Id);

/// <summary>A game system armies are written for ("grimdark-future"): Id is what <c>army.game_system</c> stores.</summary>
public sealed record GameSystem(string Id, string Name, ArmyForgeSystem? ArmyForge);

/// <summary>A rule set a game plays: Id is what <c>game.game_rules</c> and <c>properties.game_rules</c> store; Edition is the army
/// edition (<see cref="ArmyEditions"/>) of GameSystem it takes; Label is the sim suite-id segment, never shown to players.</summary>
public sealed record RuleSet(string Id, string GameSystem, string Edition, string Label);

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

    public static readonly GameSystem GrimdarkFuture = new("grimdark-future", "Grimdark Future", new("gf", "grimdark-future", 2));
    public static readonly GameSystem AgeOfFantasy = new("age-of-fantasy", "Age of Fantasy", new("aof", "age-of-fantasy", 4));

    public static readonly RuleSet Gf351 = new(Ids.Gf351, GrimdarkFuture.Id, ArmyEditions.V35, "3.5");
    public static readonly RuleSet Gf360 = new(Ids.Gf360, GrimdarkFuture.Id, ArmyEditions.V36, "3.6");
    public static readonly RuleSet Aof36 = new(Ids.Aof36, AgeOfFantasy.Id, ArmyEditions.V36, "aof-3.6");

    /// <summary>The rule set a new game starts on.</summary>
    public static RuleSet Default => Gf360;

    public static IReadOnlyList<GameSystem> Systems { get; } = [GrimdarkFuture, AgeOfFantasy];
    public static IReadOnlyList<RuleSet> All { get; } = [Gf351, Gf360, Aof36];

    /// <summary>The rule set an import of each game system takes today; a system without one is not imported.</summary>
    static readonly IReadOnlyDictionary<string, RuleSet> ServedBySystem = new Dictionary<string, RuleSet> { [GrimdarkFuture.Id] = Gf360, [AgeOfFantasy.Id] = Aof36 };

    /// <summary>The rule set named ruleSetId; throws on an unknown id.</summary>
    public static RuleSet Of(string ruleSetId) =>
        Find(ruleSetId) ?? throw new ArgumentException($"No rule set named '{ruleSetId}'.", nameof(ruleSetId));

    /// <summary>The rule set named ruleSetId, or null.</summary>
    public static RuleSet? Find(string ruleSetId) => All.FirstOrDefault(r => r.Id == ruleSetId);

    public static GameSystem SystemOf(RuleSet ruleSet) => Systems.First(s => s.Id == ruleSet.GameSystem);

    /// <summary>The rule set an import of the game system takes today, or null when none is served.</summary>
    public static RuleSet? Served(string gameSystemId) => ServedBySystem.GetValueOrDefault(gameSystemId);

    /// <summary>The game system an Army Forge list code ("gf", "aof") names, or null.</summary>
    public static GameSystem? ByListCode(string listCode) => Systems.FirstOrDefault(s => s.ArmyForge?.ListCode == listCode);

    /// <summary>The rule set an army of the game system and edition plays, or null.</summary>
    public static RuleSet? For(string gameSystemId, string edition) =>
        All.FirstOrDefault(r => r.GameSystem == gameSystemId && r.Edition == edition);

    /// <summary>The player-visible name: "Grimdark Future 3.6".</summary>
    public static string DisplayName(RuleSet ruleSet) => $"{SystemOf(ruleSet).Name} {ruleSet.Edition}";

    /// <summary>The player-visible name of an army's game system and edition: its rule set's, else the system's name (or id) and the edition.</summary>
    public static string DisplayName(string gameSystemId, string edition) =>
        For(gameSystemId, edition) is { } r ? DisplayName(r) : $"{Systems.FirstOrDefault(s => s.Id == gameSystemId)?.Name ?? gameSystemId} {edition}";

    /// <summary>Whether ruleSet is the one its game system's imports take today.</summary>
    public static bool IsServed(RuleSet ruleSet) => Served(ruleSet.GameSystem) == ruleSet;
}

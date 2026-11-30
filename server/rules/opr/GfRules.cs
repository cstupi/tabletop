using Tabletop.Content;
using Tabletop.Engine.Rules;

namespace Tabletop.Rules.Opr;

/// <summary>
/// Only OPR's GameRules is built (architecture.md → Rules as data), one instance per OPR rule set. Partial: identity and the table of rule sets here
/// (OprModule derives from All); the scheduler plan's members in GfRules.Scheduling.cs and GfRules.Deployment.cs, the interpreter plan's in
/// GfRules.Sequences.cs, dispatch's answer judge in GfRules.Moves.cs.
/// </summary>
public sealed partial class GrimdarkFutureRules : IGameRules, IOprRules
{
    public static GrimdarkFutureRules V351 { get; } = new(RuleSets.Gf351, OprCore.V351, OprGame.GrimdarkFuture, "grimdark-future-3.5.1");
    public static GrimdarkFutureRules V360 { get; } = new(RuleSets.Gf360, OprCore.V36, OprGame.GrimdarkFuture, "grimdark-future-3.6");
    public static GrimdarkFutureRules Aof36 { get; } = new(RuleSets.Aof36, OprCore.V36, OprGame.AgeOfFantasy, "age-of-fantasy-3.6");

    /// <summary>Every OPR rule set's rules: the module's table.</summary>
    public static IReadOnlyList<GrimdarkFutureRules> All { get; } = [V351, V360, Aof36];

    /// <summary>The rules of the rule set named ruleSetId; UnknownGameRulesException for an id outside All.</summary>
    public static GrimdarkFutureRules Of(string ruleSetId) => All.FirstOrDefault(r => r.Id == ruleSetId) ?? throw new UnknownGameRulesException(ruleSetId);

    /// <summary>One row: the catalog's rule set, the core version it plays, its game (whose system must be the rule set's) and its folder under Content/.</summary>
    private GrimdarkFutureRules(RuleSet ruleSet, OprCore core, OprGame game, string contentFolder)
    {
        if (game.System.Id != ruleSet.GameSystem) throw new ArgumentException($"rule set {ruleSet.Id} is of {ruleSet.GameSystem}, not {game.System.Id}", nameof(game));
        (RuleSet, Core, Game, ContentFolder) = (ruleSet, core, game, contentFolder);
        _sequences = new(BuildSequences);
    }

    public RuleSet RuleSet { get; }
    public OprCore Core { get; }
    public OprGame Game { get; }
    public string ContentFolder { get; }
    public string Id => RuleSet.Id;
}

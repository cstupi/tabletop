using Tabletop.Content;

namespace Tabletop.Rules.Opr;

/// <summary>An OPR game (Grimdark Future, Age of Fantasy). Its game system alone: no rule differs by game yet.</summary>
public sealed record OprGame(GameSystem System);

/// <summary>One OPR rule set: its catalog record, the core version it plays, its game, and its folder under Content/.</summary>
public sealed record OprRuleSet(RuleSet RuleSet, OprCore Core, OprGame Game, string ContentFolder);

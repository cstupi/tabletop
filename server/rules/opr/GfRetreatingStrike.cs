using Tabletop.Engine.Effects;
using Tabletop.Engine.Interpreter;
using Tabletop.Engine.Rules;
using Tabletop.Protocol;

namespace Tabletop.Rules.Opr;

/// <summary>
/// Retreating Strike(X) (AoF army books): "Once per round, when this unit ends its move within 3” of enemy units after being in melee, pick one of them
/// and roll X dice for each model with this rule in this unit. For each 6+ the target takes one wound." The move is the one the melee ends with
/// (consolidation, or a rule's move in the after-melee window), so the rule is judged once per unit as that window closes, on where the unit then stands
/// (army-books spec → ruling 6). The melee's last step under OprGame.RetreatingStrike: the charger, then the defender; the unit's team picks one enemy
/// unit with a model within 3" (no pass, and unasked when there is one) and a `rule-wounds` frame rolls the X of each living holder. The melee is resolved, so the wounds count for
/// neither side's result. The text names no exception for a Shaken or Fatigued unit.
/// </summary>
public static class GfRetreatingStrike
{
    public const double Reach = 3;
    const string Phase = "retreating_strike";

    public sealed class Step : IStep
    {
        public string Name => "retreating-strike";
        public StepOutcome Run(StepContext ctx)
        {
            var units = new[] { ctx.Frame.Context.ActorUnitId!.Value, ctx.Frame.Context.TargetUnitIds[0] };
            if (ctx.History.Children is [.., var last])
            {
                if (!(last.Finished || last.Abandoned)) return new OpenAsks([]);
                var done = Array.IndexOf(units, last.Context.ActorUnitId!.Value) + 1;
                return new Complete([], new Dictionary<string, int> { [Phase] = done }, Repeat: done < units.Length);
            }
            if (ctx.Properties.Entry(GfNames.RetreatingStrike) is not { Played: true }) return new Complete([]);
            // A unit with nothing to do passes to the next in the same run; its judgement holds on a rerun, since an Ask changes no state.
            for (var i = ctx.Frame.Value(Phase); i < units.Length; i++)
            {
                var unit = units[i];
                var dice = Dice(ctx, unit);
                if (dice == 0 || GfStrikeRolls36.RolledThisRound(ctx.State, unit, GfNames.RetreatingStrike)) continue;
                var enemies = Enemies(ctx, unit);
                if (enemies.Count == 0) continue;
                var target = enemies.Count == 1 ? enemies[0] : ctx.History.LastClosed(GfNames.RuleTarget) is { } closed ? GfAnswers.Pieces(closed.Single, closed.Ask).FirstOrDefault(enemies.Contains) : Guid.Empty;
                if (target != Guid.Empty)
                    return new Push(GfNames.RuleWoundsSeq, new SequenceContext(unit, [target], [], GfRuleHits.Key(GfNames.RetreatingStrike, dice)));
                return new OpenAsks([ctx.Ask(GfNames.RuleTarget, $"{GfNames.RetreatingStrike}: pick an enemy unit within 3\"", ctx.TeamOf(unit)!.Value, new PieceSelection(enemies, 1, 1))]);
            }
            return new Complete([]);
        }

        /// <summary>X summed over the unit's living models holding the rule: "roll X dice for each model with this rule in this unit".</summary>
        static int Dice(StepContext ctx, Guid unit) =>
            (int)Math.Min(Lookup.LivingModels(ctx.State, unit).Sum(m => (long)(Lookup.ModelParameter(ctx.State, m, GfNames.RetreatingStrike) ?? 0)), GfRuleHits.MaxDealt);

        /// <summary>Enemy units with a living model within 3" of one of the unit's.</summary>
        static IReadOnlyList<Guid> Enemies(StepContext ctx, Guid unit)
        {
            var team = ctx.TeamOf(unit);
            return [.. ctx.Projection.Units.Keys.Where(u => ctx.TeamOf(u) is { } t && t != team && Battlefield.UnitDistance(ctx.State, unit, u) is { } d && d <= Reach)];
        }
    }
}

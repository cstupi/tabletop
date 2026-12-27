using Tabletop.Ai.Thinking;
using Tabletop.Protocol;

namespace Tabletop.Ai.Answers;

/// <summary>Who to shoot, charge or pick, among those the question allows.</summary>
static class Targets
{
    /// <summary>Each weapon group at the target it adds most to, over the best target or two that the groups may be split between.</summary>
    public static AskAnswer? Aim(Assignment a, Battle battle, Weights weights)
    {
        var shooters = battle.Mine.SelectMany(f => f.Bodies.Select(b => (Force: f, Body: b))).ToList();
        var groups = a.Items.Select(item => (item.Id, Arms: shooters.SelectMany(s => s.Body.Arms.Where(w => item.Pieces.Contains(w.Weapon)).Select(w => (s.Force, s.Body, Arm: w))).ToList())).ToList();
        var targets = a.Targets.Select(battle.Find).OfType<Force>().ToList();
        if (targets.Count == 0 || groups.All(g => g.Arms.Count == 0)) return null;
        double Wounds((string Id, List<(Force Force, Fighter Body, Arm Arm)> Arms) g, Force t) => !a.TargetsOf(g.Id).Contains(t.Id) ? 0 : g.Arms.Sum(x =>
            x.Arm.Range is { } range && t.AsTarget(battle.InCover.Contains(t.Id)) is var target && t.EdgeFrom(x.Body.At, x.Body.Radius) is var d && d <= target.Reach(range)
                ? Thinking.Wounds.Expect(x.Arm, target, distance: d, tired: x.Force.Shaken, held: x.Force.View.Actions.Contains(Actions.Hold)) : 0);
        var markers = new Markers(battle, weights);
        double Worth(Force t, double wounds) => Dealt(battle, weights, markers, groups.SelectMany(g => g.Arms).Select(x => x.Force).First(), t, wounds, melee: false);
        var (best, answer) = (-1.0, (Dictionary<string, Guid>?)null);
        foreach (var first in targets)
            foreach (var second in a.MaxDistinctTargets > 1 ? targets : [first])
            {
                var laid = new Dictionary<Guid, double> { [first.Id] = 0, [second.Id] = 0 };
                var aimed = new Dictionary<string, Guid>();
                foreach (var g in groups.OrderByDescending(g => Math.Max(Wounds(g, first), Wounds(g, second))))
                {
                    var to = new[] { first, second }.Where(t => a.TargetsOf(g.Id).Contains(t.Id)).MaxBy(t => Worth(t, laid[t.Id] + Wounds(g, t)) - Worth(t, laid[t.Id]));
                    if (to is null) continue;
                    aimed[g.Id] = to.Id;
                    laid[to.Id] += Wounds(g, to);
                }
                var worth = laid.Sum(kv => Worth(battle.Force(kv.Key), kv.Value));
                if (aimed.Count > 0 && worth > best) (best, answer) = (worth, aimed);
            }
        return answer is null ? null : new Assigned(answer);
    }

    /// <summary>What so many wounds on average on a unit are worth: its points, its turn still to come, and what it stands on.</summary>
    public static double Dealt(Battle battle, Weights weights, Markers markers, Force mine, Force target, double wounds, bool melee)
    {
        if (wounds <= 0) return 0;
        var (share, destroys) = Thinking.Wounds.Of(wounds, target.WoundsLeft);
        return target.WorthOf(share * target.WoundsLeft, weights, melee) * (target.Acted ? 1 : 1 + weights.ActsFirst) * (battle.LastRound ? weights.LastRoundDamage : 1)
            + markers.At(mine, mine.Places, (target.Id, destroys)).Worth - markers.At(mine, mine.Places).Worth;
    }

    /// <summary>One of several pieces: the unit the plan charges, else the enemy or, with none offered, the friend worth most.</summary>
    public static AskAnswer? Pick(Ask ask, PieceSelection p, Battle battle, Weights weights, Plan? plan)
    {
        if (p.Min > 1 || p.Eligible.Count == 0) return null;
        if (plan?.Target is { } planned && p.Eligible.Contains(planned.Id)) return new SelectedPieces([planned.Id]);
        var offered = p.Eligible.Select(id => (Id: id, Unit: battle.Find(battle.Situation.Models.TryGetValue(id, out var m) ? m.Unit : id))).Where(x => x.Unit is not null).ToList();
        if (offered.Count == 0) return null;
        var enemies = offered.Where(x => x.Unit!.Team != battle.Situation.Team).ToList();
        if (plan is not null && ask.Question == "charge_target" && enemies.Count > 0)
        {
            var markers = new Markers(battle, weights);
            var mine = battle.Find(plan.Unit.Id) ?? plan.Unit;
            return new SelectedPieces([enemies.MaxBy(x => Dealt(battle, weights, markers, mine, x.Unit!, Thinking.Wounds.Melee(mine, x.Unit!, charging: true), melee: true)
                - Thinking.Wounds.Melee(x.Unit!, mine, charging: false)).Id]);
        }
        return new SelectedPieces([(enemies.Count > 0 ? enemies : offered).MaxBy(x => x.Unit!.Points).Id]);
    }
}

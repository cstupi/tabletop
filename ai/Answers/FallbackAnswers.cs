using Tabletop.Ai.Thinking;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Ai.Answers;

/// <summary>An answer inside the legal set, read off its shape alone: it knows no rule and weighs nothing. The least it can do is what it does.</summary>
static class FallbackAnswers
{
    /// <summary>The command that pays what is owed; null when no answer is legal.</summary>
    public static Command? For(Situation s) => s.Owed switch
    {
        OwedAnswer { Ask: var ask } => Answer(ask, s) is { } answer ? new AnswerAsk(ask.Id, answer, s.Team) : null,
        OwedPlacement placement => Deploying.Place(s, placement) is { Count: > 0 } moves ? new MoveModels(moves) : null,
        _ => null,
    };

    public static AskAnswer? Answer(Ask ask, Situation s) => ask.Legal switch
    {
        Options o => Choose(ask, o, s),
        PieceSelection p => Pick(ask, p),
        Allocation a => a.Targets.Count == 0 ? PassOf(ask) : new Allocated(Lay(a, s)),
        Assignment a => PassOf(ask) ?? Aim(a),
        MoveRegion m => Moving.Least(ask, m, s),
        TokenSpend => new TokensSpent(new Dictionary<Guid, int>()),
        MarkerPlacement m => Drop(m, s),
        Confirmation => new Confirmed(),
        _ => PassOf(ask),
    };

    static AskAnswer? PassOf(Ask ask) => ask.AllowPass ? new Passed() : null;

    static AskAnswer? Choose(Ask ask, Options o, Situation s)
    {
        if (ask.Question == AskQuestions.GameOver) return new Chosen(s.Person ? GameOverChoices.Continue : GameOverChoices.End);
        if (ask.Question != AskQuestions.Activate && ask.AllowPass || o.Choices.Count == 0) return PassOf(ask);
        return new Chosen((o.Choices.FirstOrDefault(c => c.Id.EndsWith("/Hold")) ?? o.Choices[0]).Id);
    }

    static AskAnswer? Pick(Ask ask, PieceSelection p)
    {
        if (ask.Question is AskQuestions.Deploy or AskQuestions.DeployScouts && p.Eligible.Count > 0) return new SelectedPieces([p.Eligible[0]]);
        return PassOf(ask) ?? (p.Eligible.Count < p.Min ? null : new SelectedPieces([.. p.Eligible.Take(p.Min)]));
    }

    /// <summary>Every pick laid: on wounded models first, then in the order offered, each up to the wounds it has left; what is over goes on the last.</summary>
    public static IReadOnlyDictionary<Guid, int> Lay(Allocation a, Situation s, IEnumerable<Guid>? order = null)
    {
        var targets = (order ?? a.Targets.OrderByDescending(t => s.Models.GetValueOrDefault(t)?.Wounds ?? 0)).Take(a.MaxTargets ?? int.MaxValue).ToList();
        var counts = new Dictionary<Guid, int>();
        var left = a.Amount;
        foreach (var t in targets)
        {
            if (left <= 0) break;
            counts[t] = Math.Min(left, s.Models.GetValueOrDefault(t)?.WoundsLeft ?? 1);
            left -= counts[t];
        }
        if (left > 0) counts[targets[^1]] = counts.GetValueOrDefault(targets[^1]) + left;
        return counts;
    }

    /// <summary>Each target in turn that the most still unaimed items may take, up to the targets allowed; an item none of them suits holds.</summary>
    static Assigned Aim(Assignment a)
    {
        var aimed = new Dictionary<string, Guid>();
        for (var i = 0; i < Math.Max(1, a.MaxDistinctTargets); i++)
        {
            var open = a.Items.Where(x => !aimed.ContainsKey(x.Id)).ToList();
            var best = a.Targets.MaxBy(t => open.Count(x => a.TargetsOf(x.Id).Contains(t)));
            foreach (var item in open.Where(x => a.TargetsOf(x.Id).Contains(best))) aimed[item.Id] = best;
        }
        return new Assigned(aimed);
    }

    static MarkerPlaced Drop(MarkerPlacement m, Situation s)
    {
        foreach (var near in m.Near)
        {
            var at = near.Placement.Position.Horizontal;
            var on = new Point2(Math.Clamp(at.X, 0, s.Size.Width), Math.Clamp(at.Y, 0, s.Size.Length));
            if (m.Allows(on)) return new MarkerPlaced(new Point3(on.X, on.Y, 0));
        }
        return new MarkerPlaced(m.Near[0].Placement.Position);
    }
}

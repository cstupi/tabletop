using Tabletop.Ai.Thinking;
using Tabletop.Protocol;

namespace Tabletop.Ai.Answers;

/// <summary>Everything but the activation itself, answered in its light. Null: nothing better than the fallback's answer.</summary>
static class Answering
{
    public static Command? For(Situation s, Weights weights, Plan? plan, Deadline deadline)
    {
        if (deadline.Past) return null;
        if (s.Owed is OwedPlacement placement) return Deployment.Place(new Battle(s), placement);
        if (s.Owed is not OwedAnswer { Ask: var ask }) return null;
        var answer = ask.Legal switch
        {
            MoveRegion m => Moves.For(ask, m, new Battle(s), weights, plan, deadline),
            Assignment a => Targets.Aim(a, new Battle(s), weights),
            Allocation a => Reactions.Casualties(a, s),
            Options o => Reactions.Choice(ask, o),
            PieceSelection p => Deployment.Pick(ask, p, s) ?? (ask.Question.StartsWith("deploy") ? null : Targets.Pick(ask, p, new Battle(s), weights, plan)),
            _ => null,
        };
        return answer is null ? null : new AnswerAsk(ask.Id, answer, s.Team);
    }
}

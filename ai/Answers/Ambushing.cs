using Tabletop.Ai.Thinking;
using Tabletop.Content;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Ai.Answers;

/// <summary>Units held off the table: which are, before deployment, and where each comes in.</summary>
static class Ambushing
{
    const string Scout = "Scout";

    /// <summary>The next unit to set aside while units are being deployed, null when no more are: a Scout always, since it is only placed later and farther
    /// forward; the others, the dearest first, up to a share of the army.</summary>
    public static Command? SetAside(Situation s, Weights weights)
    {
        if (s.Owed is not OwedAnswer { Ask.Question: AskQuestions.Deploy } || s.Facts is not { MaySetAside: { Count: > 0 } may } facts) return null;
        var mine = s.Units.Values.Where(u => u.Team == s.Team).ToList();
        bool Scouts(UnitView u) => facts.SetAsideRules?.GetValueOrDefault(u.Id)?.Name == Scout;
        static int Points(UnitView u) => u.Definition.Points ?? 0;
        var room = weights.HoldBack * mine.Sum(Points) - mine.Where(u => Held(u) && !Scouts(u)).Sum(Points);
        var next = mine.Where(u => may.Contains(u.Id) && !Held(u) && (Scouts(u) || Points(u) <= room)).OrderByDescending(Points).ThenBy(u => u.Id).FirstOrDefault();
        return next is null ? null : new SetCondition(new Subject(SubjectKind.Unit, next.Id), Force.SetAsideCondition, true);
    }

    static bool Held(UnitView u) => u.Conditions.Contains(Force.SetAsideCondition);

    /// <summary>The unit that comes in now, the dearest that fits somewhere; a pass when none does.</summary>
    public static AskAnswer? Pick(Ask ask, PieceSelection p, Battle battle, Weights weights)
    {
        if (ask.Question is not (AskQuestions.DeployAmbusher or AskQuestions.DeployReinforcement)) return null;
        foreach (var id in p.Eligible.OrderByDescending(id => battle.Situation.Units[id].Definition.Points ?? 0))
            if (Moves(battle, weights, new OwedPlacement(id, ask.Question, p)) is { } moves && moves.Count == battle.Situation.Units[id].Models.Count) return new SelectedPieces([id]);
        return ask.AllowPass ? new Passed() : null;
    }

    public static Command? Place(Battle battle, Weights weights, OwedPlacement owed) => Moves(battle, weights, owed) is { Count: > 0 } moves ? new MoveModels(moves) : null;

    /// <summary>Where it does most: in reach of an enemy it hurts and of a marker, and out of the reach of what would hurt it.</summary>
    static IReadOnlyList<ModelRelocation> Moves(Battle battle, Weights weights, OwedPlacement owed)
    {
        var unit = Force.Waiting(battle.Situation.Units[owed.Unit], battle.Situation.Rules);
        var (danger, markers, next) = (new DangerMap(battle, weights), new Markers(battle, weights), new Prospects(battle, weights, now: true));
        double Worth(Point2 at)
        {
            var places = unit.Shifted(at);
            return next.From(unit, places).Worth + markers.At(unit, places).Worth - weights.Taken * danger.Over(unit, places, battle.Covered(unit, places))
                - (battle.OnBadGround(unit, places) ? weights.BadGround : 0);
        }
        return Deploying.Place(battle.Situation, owed, Worth);
    }
}

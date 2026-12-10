using Tabletop.Content;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Client.Core;

/// <summary>
/// The mover's objective preview (objective standing spec → Before a move is committed): the server's move Ask names each marker's round-end outcome
/// if any of the moving unit's models ends within range and if none does (MoveRegion.Objectives); this measures the ghosts against the rule set's
/// MarkerRange, base edge to the marker's centre with Distance.EdgeToEdge as GfObjectives does, and picks the outcome that applies. No rule here.
/// </summary>
public static class ObjectiveReach
{
    /// <summary>Tabletop.Geometry's distance tolerance, which GfObjectives adds to the range too.</summary>
    const double Epsilon = 1e-6;

    /// <summary>Whether any of these models' bases ends within range of the point.</summary>
    public static bool Reaches(IEnumerable<PlacedModel> models, Point2 centre, double range) =>
        models.Any(m => Distance.EdgeToEdge(m, centre) <= range + Epsilon);

    /// <summary>One marker after the move as placed: whether the moving unit reaches it, and the forecast that follows.</summary>
    public sealed record Preview(Guid MarkerId, bool Reached, ObjectiveForecast Forecast);

    /// <summary>
    /// Each marker the Ask names, after the move as placed: <paramref name="unitModels"/> is every model of the moving unit where it would stand (a ghost
    /// where it is drawn, the rest where they are). The contesting teams of a Contested outcome are the standing's other counting units' teams, with
    /// the mover's team when it reaches the marker. Empty when the Ask names none (no markers, or the unit may not seize or contest).
    /// </summary>
    public static IReadOnlyList<Preview> Of(Projection p, GameInfo game, MoveRegion legal, IReadOnlyList<PlacedModel> unitModels, double range,
        IReadOnlyList<ObjectiveStanding> standings)
    {
        if (legal.Objectives is not { Count: > 0 } outcomes) return [];
        var markers = ObjectiveView.Markers(p).ToDictionary(m => m.Id);
        var mover = legal.ModelIds.Select(id => p.Models.GetValueOrDefault(id)?.UnitId).OfType<Guid>().FirstOrDefault();
        var moverTeam = SheetFocus.TeamOf(p, game, mover)?.Id;
        var byMarker = standings.ToDictionary(s => s.MarkerId);
        var previews = new List<Preview>();
        foreach (var o in outcomes)
        {
            if (!markers.TryGetValue(o.MarkerId, out var marker)) continue;
            var reached = Reaches(unitModels, marker.Position.Horizontal, range);
            var (outcome, team) = reached ? (o.ReachedOutcome, o.ReachedTeamId) : (o.MissedOutcome, o.MissedTeamId);
            IReadOnlyList<Guid> contesting = [];
            if (outcome == ObjectiveOutcome.Contested)
            {
                var others = byMarker.TryGetValue(o.MarkerId, out var s) ? s.Counting.Select(c => c.UnitId).Where(u => u != mover) : [];
                var teams = others.Select(u => SheetFocus.TeamOf(p, game, u)?.Id).OfType<Guid>().ToList();
                if (reached && moverTeam is { } mt) teams.Add(mt);
                contesting = teams.Distinct().ToList();
            }
            previews.Add(new Preview(o.MarkerId, reached, new ObjectiveForecast(outcome, team, contesting)));
        }
        return previews;
    }

    /// <summary>The previews as the table draws them: marker id to forecast.</summary>
    public static IReadOnlyDictionary<Guid, ObjectiveForecast> Forecasts(IReadOnlyList<Preview> previews) =>
        previews.ToDictionary(x => x.MarkerId, x => x.Forecast);

    /// <summary>
    /// The decision box's lines: one per marker whose forecast this move changes from the server's standing ("Objective 2: Team 1 takes it at round end"),
    /// or, for a unit that may not seize or contest (<paramref name="cannotHold"/>) once any of its models ends within range of a marker,
    /// "Wolf Pack can't seize or contest objectives this round: Shaken".
    /// </summary>
    public static IReadOnlyList<string> Lines(Projection p, GameInfo game, MoveRegion legal, IReadOnlyList<Preview> previews,
        IReadOnlyList<ObjectiveStanding> standings, IReadOnlyList<PlacedModel> unitModels, double range)
    {
        var names = new Names(game, p);
        if (legal.CannotHoldReason is { } reason)
        {
            var mover = legal.ModelIds.Select(id => p.Models.GetValueOrDefault(id)?.UnitId).OfType<Guid>().FirstOrDefault();
            return ObjectiveView.Markers(p).Any(m => Reaches(unitModels, m.Position.Horizontal, range))
                ? [$"{names.Unit(mover)} can't seize or contest objectives this round: {reason}"] : [];
        }
        var byMarker = standings.ToDictionary(s => s.MarkerId);
        var lines = new List<string>();
        foreach (var x in previews)
        {
            var before = byMarker.GetValueOrDefault(x.MarkerId);
            if (before is not null && before.Outcome == x.Forecast.Outcome && before.TeamId == x.Forecast.TeamId) continue;
            Guid? holder = p.Control.TryGetValue(x.MarkerId, out var h) ? h : null;
            lines.Add($"{names.Marker(x.MarkerId)}: {ObjectiveView.Sentence(names, holder, x.Forecast.Outcome, x.Forecast.TeamId)}, {ObjectiveView.Caveat}");
        }
        return lines;
    }
}

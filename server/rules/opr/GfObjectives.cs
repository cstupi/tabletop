using Tabletop.Content;
using Tabletop.Engine.Effects;
using Tabletop.Engine.Interpreter;
using Tabletop.Engine.Properties;
using Tabletop.Engine.Rules;
using Tabletop.Engine.Scheduler;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Rules.Opr;

/// <summary>
/// p.6's mission: "At the end of each round, if a unit is within 3" of a marker whilst no enemies are, then it counts as being seized.
/// Markers stay under the player's control even if the unit moves away, but if units from both sides contest a marker at the end of a
/// round, then it becomes neutral again. After 4 rounds have been played, the game ends, and the player that controls most markers wins."
/// Shaken units (p.10), Aircraft (p.13) and units that deployed via Ambush this round (p.13) "can't seize or contest objectives".
/// "Both sides" is more than one team: p.50 plays a free-for-all by the regular rules, and every other team is an enemy.
/// "Within 3" of a marker" is from a model's base edge (p.5: "from/to the closest point of their bases") to the marker's centre (owner
/// ruling, 2026-10-25: "Within 3" of the CENTER of the marker"; 3.6.1 p.4: "All measurements are made from/to the centre of markers to ensure
/// consistency regardless of size"), whatever the marker's size.
/// </summary>
public static class GfObjectives
{
    public const double SeizeRange = 3;
    /// <summary>Tabletop.Geometry's own distance tolerance, which that library keeps internal.</summary>
    const double Epsilon = 1e-6;

    /// <summary>The objective markers: the setup rows not moved in play, then the moved ones' projection entries, without the destroyed and the carried.</summary>
    public static IReadOnlyList<Marker> Markers(GameState state) => state.Projection.MarkersOnTable;

    /// <summary>The markers a team may control: those on the table and those carried.</summary>
    public static IReadOnlySet<Guid> InPlay(GameState state) => Markers(state).Select(m => m.Id).Concat(state.Projection.CarriedMarkers.Keys).ToHashSet();

    /// <summary>One ObjectiveControlSet per marker whose controller changes at this round end, one ObjectiveDestroyed per marker destroyed; none when nothing changes. Read from
    /// <see cref="Standings"/>, so the round end and the forecast the clients show cannot disagree.</summary>
    public static IReadOnlyList<StateChange> Seize(GameState state, PropertySet props)
    {
        var changes = new List<StateChange>();
        foreach (var standing in Standings(state, props))
        {
            if (standing.Outcome == ObjectiveOutcome.Destroyed) { changes.Add(new ObjectiveDestroyed(standing.MarkerId)); continue; }
            // A marker several units seize was given to one of them before this (GfCarrying.RoundEnd).
            if (standing is { Outcome: ObjectiveOutcome.Taken, TeamId: { } team } && GfCarrying.On(state)) { changes.AddRange(GfCarrying.Taken(state, standing.MarkerId, team, standing.Counting[0].UnitId)); continue; }
            Guid? now = state.Projection.Control.TryGetValue(standing.MarkerId, out var held) ? held : null;
            var next = Next(standing.Outcome, standing.TeamId, now);
            if (next != now) changes.Add(new ObjectiveControlSet(standing.MarkerId, next));
        }
        return changes;
    }

    /// <summary>The controller an outcome leaves: Unreached keeps it ("Markers stay under the player's control even if the unit moves away"),
    /// Taken is that team, Contested is neutral ("it becomes neutral again").</summary>
    static Guid? Next(ObjectiveOutcome outcome, Guid? team, Guid? now) => outcome switch
    {
        ObjectiveOutcome.Taken => team,
        ObjectiveOutcome.Contested => null,
        _ => now,
    };

    /// <summary>
    /// Per marker, what the round end would decide now (objective standing spec): the units within range that may seize or contest and those
    /// that may not, with the reason, and the outcome. <paramref name="moving"/> replaces that unit's reach with <paramref name="movingReaches"/>,
    /// for a move Ask's two outcomes (MoveRegion.Objectives).
    /// </summary>
    public static IReadOnlyList<ObjectiveStanding> Standings(GameState state, PropertySet props, Guid? moving = null, bool movingReaches = false)
    {
        var markers = Markers(state);
        if (markers.Count == 0) return [];
        var arrived = ArrivedByAmbushThisRound(state);
        var owners = GfScoring.Owners(state);   // Sabotage and Demolition: a marker its owner's opponent seizes is destroyed
        var units = state.Info.Teams.SelectMany(t => TeamUnits.Of(state, t.Id).Select(u => (Team: t.Id, Unit: u)))
            .Select(x => (x.Team, x.Unit.Id, Reason: CannotHold(state, props, x.Unit, arrived),
                Placed: Lookup.LivingModels(state, x.Unit.Id).Select(m => Battlefield.Placed(state, m)).Where(p => p.HasValue).Select(p => p!.Value).ToList()))
            .Where(x => x.Placed.Count > 0 || x.Id == moving).ToList();
        var standings = new List<ObjectiveStanding>();
        foreach (var marker in markers)
        {
            var centre = marker.Position.Horizontal;
            var counting = new List<(Guid Team, UnitReach Reach)>();
            var notCounting = new List<UnitExcluded>();
            foreach (var u in units)
            {
                var inches = u.Placed.Count == 0 ? double.PositiveInfinity : u.Placed.Min(m => Distance.EdgeToEdge(m, centre));
                var within = u.Id == moving ? movingReaches : inches <= SeizeRange + Epsilon;
                if (!within) continue;
                if (u.Reason is { } reason) notCounting.Add(new UnitExcluded(u.Id, reason));
                else counting.Add((u.Team, new UnitReach(u.Id, Math.Round(Math.Min(inches, SeizeRange), 1))));
            }
            var teams = counting.Select(c => c.Team).Distinct().ToList();
            var (outcome, team) = teams.Count switch
            {
                0 => (ObjectiveOutcome.Unreached, (Guid?)null),
                1 => (owners.TryGetValue(marker.Id, out var owner) && owner != teams[0] ? ObjectiveOutcome.Destroyed : ObjectiveOutcome.Taken, teams[0]),
                _ => (ObjectiveOutcome.Contested, (Guid?)null),
            };
            standings.Add(new ObjectiveStanding(marker.Id, outcome, team, counting.Select(c => c.Reach).ToList(), notCounting));
        }
        return standings;
    }

    /// <summary>Why the unit may not seize or contest objectives now, in the rules' words, or null when it may: Shaken (p.10), Aircraft (p.13), or
    /// arrived this round (p.13 Ambush, Reinforcement, 3.6 Spawn / Split, and their passengers).</summary>
    public static string? CannotHold(GameState state, PropertySet props, Guid unit) => CannotHold(state, props, state.Projection.Units[unit], ArrivedByAmbushThisRound(state));

    static string? CannotHold(GameState state, PropertySet props, UnitInPlay unit, HashSet<Guid> arrived) =>
        unit.Conditions.Contains(GfNames.Shaken) ? "Shaken"
        : GfMoves.IsAircraft(state, props, unit.Id) ? GfNames.Aircraft
        : arrived.Contains(unit.Id) ? "Arrived this round"
        : null;

    /// <summary>A move Ask's objective outcomes for the moving unit (MoveRegion.Objectives): each marker's round end if any of its models ends within
    /// range and if none does. Null when the game has no markers or the unit may not seize or contest (then CannotHold says why).</summary>
    public static IReadOnlyList<ObjectiveIfMoved>? IfMoved(GameState state, PropertySet props, Guid unit)
    {
        if (Markers(state).Count == 0 || CannotHold(state, props, unit) is not null) return null;
        var missed = Standings(state, props, unit, movingReaches: false).ToDictionary(s => s.MarkerId);
        return Standings(state, props, unit, movingReaches: true)
            .Select(r => new ObjectiveIfMoved(r.MarkerId, r.Outcome, r.TeamId, missed[r.MarkerId].Outcome, missed[r.MarkerId].TeamId)).ToList();
    }

    /// <summary>The teams with the most controlled markers, in ordinal order: one is the winner, several are a tie.</summary>
    public static IReadOnlyList<Guid> Winners(GameState state)
    {
        var held = Held(state);
        if (held.Count == 0) return [];
        var most = held.Max(h => h.Count);
        return held.Where(h => h.Count == most).Select(h => h.Team.Id).ToList();
    }

    /// <summary>"Markers held: Team 1: 2, Team 2: 1." Teams by ordinal: the server holds no team names.</summary>
    public static string Standing(GameState state) =>
        $"Markers held: {string.Join(", ", Held(state).Select(h => $"Team {h.Team.Ordinal}: {h.Count}"))}.";

    internal static IReadOnlyList<(Team Team, int Count)> Held(GameState state)
    {
        var markers = InPlay(state);
        return state.Info.Teams.OrderBy(t => t.Ordinal)
            .Select(t => (t, state.Projection.Control.Count(kv => kv.Value == t.Id && markers.Contains(kv.Key)))).ToList();
    }

    /// <summary>Units named by a deploy_ambusher Ask closed since this round's round_started (the Asks RoundBoundaryStep reads); under 3.6 (OprCore.PlacedUnitsHoldNoObjectives)
    /// also the reserves a `place-reserve` started this round placed (Spawn / Split: "Units placed via Spawn can’t seize or contest objectives on the round they are placed");
    /// and the units that rode in with any of them (Passengers).</summary>
    static HashSet<Guid> ArrivedByAmbushThisRound(GameState state)
    {
        var since = SchedulerLog.Of(state).SinceRound.Select(e => e.Payload).ToList();
        // Reinforcement: "Units that deploy via Reinforcement can't seize or contest objectives on the round they deploy" (GfReserves).
        var asks = since.OfType<AskOpened>().Where(o => o.Ask.Question is AskQuestions.DeployAmbusher or AskQuestions.DeployReinforcement).Select(o => o.Ask.Id).ToHashSet();
        var arrived = since.OfType<AskClosed>().Where(c => asks.Contains(c.AskId))
            .SelectMany(c => c.Answers).Select(a => a.Answer).OfType<SelectedPieces>().SelectMany(s => s.PieceIds).ToHashSet();
        if (OprCore.Of(state).PlacedUnitsHoldNoObjectives)
            arrived.UnionWith(since.OfType<SequenceStarted>().Where(s => s.Sequence == GfReserves.PlaceReserveSeq && s.Context.TargetUnitIds.Count > 0).Select(s => s.Context.TargetUnitIds[0]));
        arrived.UnionWith(Passengers(state, arrived, since));
        return arrived;
    }

    /// <summary>p.15 Transport: "units inside Transports are deployed at the same time as the Transport", so a unit that rode in an arrived unit's model
    /// arrived with it, inside it still or disembarked since: a unit with a model inside one of those models now, or moved out of one this round, unless
    /// it boarded from the table this round.</summary>
    static IEnumerable<Guid> Passengers(GameState state, HashSet<Guid> arrived, IReadOnlyList<EventPayload> since)
    {
        if (arrived.Count == 0) return [];
        var p = state.Projection;
        var carriers = arrived.Where(p.Units.ContainsKey).SelectMany(u => p.Units[u].Definition.Models.Select(m => m.Id)).ToHashSet();
        var moves = since.SelectMany(e => e is StepCompleted sc ? sc.Changes.Cast<EventPayload>() : [e]).OfType<ModelsMoved>().SelectMany(m => m.Moves).ToList();
        var boarded = moves.Where(r => r.From is OnTable && r.To is Inside i && carriers.Contains(i.ContainerId)).Select(r => r.ModelId).ToHashSet();
        var rode = p.Models.Values.Where(m => m.Location is Inside i && carriers.Contains(i.ContainerId)).Select(m => m.Id)
            .Concat(moves.Where(r => r.From is Inside i && carriers.Contains(i.ContainerId)).Select(r => r.ModelId))
            .Where(m => !boarded.Contains(m)).ToHashSet();
        return rode.Where(p.Models.ContainsKey).Select(m => p.Models[m].UnitId).Distinct();
    }
}

using Tabletop.Content;
using Tabletop.Engine.Properties;
using Tabletop.Engine.Rules;
using Tabletop.Engine.Scheduler;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Rules.Opr;

/// <summary>
/// The game's scoring (GfOptions.Scoring; spec 2026-12-25-scoring-design.md): what a round end pays, who has won, and what the team tiles count.
/// 3.6.0 p.25: "At the end of each round players get X VP for each objective marker they control, where X is the current round number." 3.5.1 p.26
/// pays 1 VP, and 1 more for controlling more markers than the opponent: at the end of the game, or every round under Domination.
/// A hand-set score stands, and the next round end adds to it.
/// </summary>
public static class GfScoring
{
    /// <summary>The scorings whose markers belong to a team and are destroyed when its opponent seizes them.</summary>
    static bool Owned(GfScoringSystem s) => s is GfScoringSystem.Sabotage or GfScoringSystem.Demolition;
    /// <summary>"the player that controls most markers wins".</summary>
    static bool CountsMarkers(GfScoringSystem s) => s is GfScoringSystem.MostMarkers or GfScoringSystem.RelicHunt;
    static bool PaysVp(GfScoringSystem s) => !CountsMarkers(s) && s != GfScoringSystem.Sabotage;

    /// <summary>The round's seizures, then the VP they pay, as one event's changes.</summary>
    public static IReadOnlyList<StateChange> RoundEnd(GameState state, PropertySet props, int round)
    {
        var seized = GfObjectives.Seize(state, props);
        var scoring = GfOptions.Of(state).Scoring;
        if (!PaysVp(scoring)) return seized;
        var core = OprCore.Of(state);
        var x = core.RoundNumberVp ? round : 1;
        var gains = scoring == GfScoringSystem.Demolition ? Demolition(state, seized, core, x) : Markers(state, seized, scoring, core, round, x);
        return [.. seized, .. state.Info.Teams.OrderBy(t => t.Ordinal).Where(t => gains.GetValueOrDefault(t.Id) > 0)
            .Select(t => new ScoreSet(t.Id, state.Projection.Scores.GetValueOrDefault(t.Id) + gains[t.Id], gains[t.Id]))];
    }

    static Dictionary<Guid, int> Markers(GameState state, IReadOnlyList<StateChange> seized, GfScoringSystem scoring, OprCore core, int round, int x)
    {
        var markers = GfObjectives.InPlay(state);
        var control = state.Projection.Control.Where(kv => markers.Contains(kv.Key)).ToDictionary(kv => kv.Key, kv => kv.Value);
        foreach (var c in seized.OfType<ObjectiveControlSet>()) if (c.TeamId is { } team) control[c.MarkerId] = team; else control.Remove(c.MarkerId);
        var held = state.Info.Teams.ToDictionary(t => t.Id, t => control.Values.Count(v => v == t.Id));
        var gains = held.ToDictionary(h => h.Key, h => h.Value * x);
        if (scoring == GfScoringSystem.MoshPit)
            // "plus X VP if they were the first to seize it": every round from the first seize on, held or not (owner ruling, 2026-12-25).
            foreach (var team in FirstSeizers(state, seized, markers)) gains[team] = gains.GetValueOrDefault(team) + x;
        var bonus = !core.RoundNumberVp && (scoring == GfScoringSystem.Domination || scoring is GfScoringSystem.Progressive or GfScoringSystem.CaptureAndHold && round == GrimdarkFutureRules.FinalRound);
        if (bonus && held.Where(h => h.Value == held.Values.Max()).ToList() is [var most]) gains[most.Key] += 1;
        return gains;
    }

    /// <summary>Per marker, the team its first round-end seizure went to; a hand edit of control seizes nothing.</summary>
    static IEnumerable<Guid> FirstSeizers(GameState state, IReadOnlyList<StateChange> seized, IReadOnlySet<Guid> markers) =>
        SchedulerLog.Of(state).Effective.Select(e => e.Payload).OfType<RoundEnded>().SelectMany(r => r.Changes).Concat(seized)
            .OfType<ObjectiveControlSet>().Where(c => c.TeamId is not null && markers.Contains(c.MarkerId))
            .GroupBy(c => c.MarkerId).Select(g => g.First().TeamId!.Value);

    /// <summary>3.6.0 p.25: "X VP if their objective has not been destroyed, and X VP on the round in which they destroy the enemy objective".
    /// p.26: "1 VP if they destroy the enemy marker whilst their own marker was already destroyed".</summary>
    static Dictionary<Guid, int> Demolition(GameState state, IReadOnlyList<StateChange> seized, OprCore core, int x)
    {
        var before = state.Projection.DestroyedMarkers;
        var now = seized.OfType<ObjectiveDestroyed>().Select(r => r.MarkerId).ToHashSet();
        var gains = state.Info.Teams.ToDictionary(t => t.Id, _ => 0);
        foreach (var (marker, owner) in Owners(state))
        {
            if (!before.Contains(marker) && !now.Contains(marker)) gains[owner] += x;
            if (!now.Contains(marker)) continue;
            foreach (var enemy in state.Info.Teams.Where(t => t.Id != owner))
                if (core.RoundNumberVp || Owners(state).Any(o => o.Value == enemy.Id && before.Contains(o.Key))) gains[enemy.Id] += x;
        }
        return gains;
    }

    /// <summary>Each marker's owner under a scoring whose markers belong to a team, else empty. From the setup rows, so a marker moved by hand keeps its owner.</summary>
    public static IReadOnlyDictionary<Guid, Guid> Owners(GameState state) =>
        Owned(GfOptions.Of(state).Scoring) ? Owners(state.Info, state.Projection.Board.Table, OprCore.Of(state).Zones) : new Dictionary<Guid, Guid>();

    /// <summary>A marker belongs to the team whose deployment zone is nearest its centre; one as near to two zones to nobody.</summary>
    static Dictionary<Guid, Guid> Owners(GameInfo info, TableState table, ZoneLegs legs)
    {
        var zones = table.Zones.Select(z => (Team: info.Teams.FirstOrDefault(t => t.Ordinal == z.TeamOrdinal)?.Id, z.Shape)).Where(z => z.Team is not null).ToList();
        var owners = new Dictionary<Guid, Guid>();
        foreach (var m in table.Markers)
        {
            var near = zones.Select(z => (Team: z.Team!.Value, Inches: ZoneStyles.DistanceTo(z.Shape, table.Size, m.Position.Horizontal, legs))).OrderBy(z => z.Inches).ToList();
            if (near.Count == 1 || near.Count > 1 && near[1].Inches - near[0].Inches > 1e-6) owners[m.Id] = near[0].Team;
        }
        return owners;
    }

    /// <summary>Sabotage and Demolition: "The players must set up 1 objective marker each".</summary>
    public static string? SetupProblem(GameInfo info, TableState table, ZoneLegs legs)
    {
        var scoring = GfOptions.Parse(info.OptionalRules).Scoring;
        if (!Owned(scoring)) return null;
        if (info.Teams.Count != 2) return $"{scoring} is for two teams; this game has {info.Teams.Count}";
        if (table.Markers.Count != 2) return $"{scoring} needs two objective markers, one for each team; the table has {table.Markers.Count}";
        return Owners(info, table, legs).Values.Distinct().Count() == 2 ? null
            : $"{scoring} needs one objective marker nearer to each team's deployment zone";
    }

    /// <summary>The teams that have won: one is the winner, several are a tie.</summary>
    public static IReadOnlyList<Guid> Winners(GameState state)
    {
        var scoring = GfOptions.Of(state).Scoring;
        if (CountsMarkers(scoring)) return GfObjectives.Winners(state);
        var teams = state.Info.Teams.OrderBy(t => t.Ordinal).Select(t => t.Id).ToList();
        if (scoring == GfScoringSystem.Sabotage)
        {
            // "the player that managed to destroy the enemy marker whilst keeping their own marker intact wins"
            var destroyed = Destroyed(state);
            var lost = Owners(state).Where(o => state.Projection.DestroyedMarkers.Contains(o.Key)).Select(o => o.Value).ToHashSet();
            var won = teams.Where(t => destroyed[t] > 0 && !lost.Contains(t)).ToList();
            return won.Count > 0 ? won : teams;
        }
        var most = teams.Count == 0 ? 0 : teams.Max(t => state.Projection.Scores.GetValueOrDefault(t));
        return teams.Where(t => state.Projection.Scores.GetValueOrDefault(t) == most).ToList();
    }

    /// <summary>"Victory points: Team 1: 12, Team 2: 8." for the end of the game. Teams by ordinal: the server holds no team names.</summary>
    public static string Standing(GameState state)
    {
        var scoring = GfOptions.Of(state).Scoring;
        if (CountsMarkers(scoring)) return GfObjectives.Standing(state);
        var (head, numbers) = scoring == GfScoringSystem.Sabotage ? ("Markers destroyed", Destroyed(state)) : ("Victory points", state.Projection.Scores);
        return $"{head}: {string.Join(", ", state.Info.Teams.OrderBy(t => t.Ordinal).Select(t => $"Team {t.Ordinal}: {numbers.GetValueOrDefault(t.Id)}"))}.";
    }

    static IReadOnlyDictionary<Guid, int> Destroyed(GameState state)
    {
        var owners = Owners(state);
        return state.Info.Teams.ToDictionary(t => t.Id, t => state.Projection.DestroyedMarkers.Count(m => owners.TryGetValue(m, out var o) && o != t.Id));
    }

    /// <summary>What the team tiles count: VP where the scoring pays them or a player has set a score by hand, else the markers held or destroyed.</summary>
    public static ScoreLine Line(GameState state)
    {
        var scoring = GfOptions.Of(state).Scoring;
        if (PaysVp(scoring) || state.Projection.Scores.Values.Any(s => s != 0)) return new("VP", state.Info.Teams.ToDictionary(t => t.Id, t => state.Projection.Scores.GetValueOrDefault(t.Id)));
        return scoring == GfScoringSystem.Sabotage ? new("destroyed", Destroyed(state)) : new("held", GfObjectives.Held(state).ToDictionary(h => h.Team.Id, h => h.Count));
    }
}

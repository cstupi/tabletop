using Tabletop.Content;
using Tabletop.Protocol;

namespace Tabletop.Client.Core;

/// <summary>How an objective's ring is drawn (objective standing spec): Plain, today's thin ring in the holder's colour, when no unit that counts is
/// in range; Team, thicker in the one team's colour that takes or keeps it; Contested, dashed in the contesting teams' colours.</summary>
public enum ObjectiveRing { Plain, Team, Contested }

/// <summary>One objective's look on the table. RingTeams: the ordinals the ring is drawn in (one for Team, the contesting teams' for Contested,
/// none for Plain). ChipTeams: the ordinals of the chip's icon, empty when the marker keeps its holder and so shows no chip. ChipWords: what
/// hovering the chip says, null with no chip.</summary>
public sealed record ObjectiveLook(ObjectiveRing Ring, IReadOnlyList<int> RingTeams, IReadOnlyList<int> ChipTeams, string? ChipWords)
{
    public static readonly ObjectiveLook Plain = new(ObjectiveRing.Plain, [], [], null);
    public bool HasChip => ChipTeams.Count > 0;

    public bool Equals(ObjectiveLook? other) => other is not null && Ring == other.Ring && RingTeams.SequenceEqual(other.RingTeams)
        && ChipTeams.SequenceEqual(other.ChipTeams) && ChipWords == other.ChipWords;

    public override int GetHashCode() => HashCode.Combine(Ring, string.Join(",", RingTeams), string.Join(",", ChipTeams), ChipWords);
}

/// <summary>A round-end forecast for one marker: the outcome, the team for Taken, and the teams contesting it for Contested (their ids, in no order).</summary>
public sealed record ObjectiveForecast(ObjectiveOutcome Outcome, Guid? TeamId, IReadOnlyList<Guid> Contesting);

/// <summary>A line of the objective's hover panel, in a team's colour (0: none).</summary>
public sealed record ObjectiveHoverLine(string Text, int Ordinal);

/// <summary>The objective's hover panel: its title (the marker and its holder, TitleOrdinal the holder's colour or 0), the forecast and its caveat,
/// the units within range that count, and those within range that do not with the reason.</summary>
public sealed record ObjectiveHover(string Title, int TitleOrdinal, string Forecast, string Note, IReadOnlyList<ObjectiveHoverLine> Counting,
    IReadOnlyList<ObjectiveHoverLine> NotCounting);

/// <summary>
/// Every word and colour the objective standing shows (objective standing spec), from the server's ModelFacts.Objectives: the client decides no rule.
/// The disc is who holds the marker now (Projection.Control); the ring is who holds it at round end; the chip marks a marker that will change
/// hands, and hovering it says how.
/// </summary>
public static class ObjectiveView
{
    public const string Caveat = "if nothing else changes";

    /// <summary>The objective markers: the setup rows not moved in play, then the moved ones (GfObjectives.Markers, TableView's order).</summary>
    public static IReadOnlyList<Marker> Markers(Projection p) =>
        p.MarkersOnTable;

    /// <summary>A standing as a forecast: the contesting teams are the teams of its counting units.</summary>
    public static ObjectiveForecast Forecast(Projection p, GameInfo game, ObjectiveStanding s) =>
        new(s.Outcome, s.TeamId, s.Outcome == ObjectiveOutcome.Contested ? TeamsOf(p, game, s.Counting.Select(c => c.UnitId)) : []);

    static IReadOnlyList<Guid> TeamsOf(Projection p, GameInfo game, IEnumerable<Guid> units) =>
        units.Select(u => SheetFocus.TeamOf(p, game, u)?.Id).OfType<Guid>().Distinct().ToList();

    static int Ordinal(GameInfo game, Guid? team) => team is { } t ? game.Teams.FirstOrDefault(x => x.Id == t)?.Ordinal ?? 0 : 0;

    static Guid? Holder(Projection p, Guid marker) => p.Control.TryGetValue(marker, out var t) ? t : null;

    /// <summary>The marker's look for this forecast, given who holds it now.</summary>
    public static ObjectiveLook Look(GameInfo game, Names names, Guid? holder, ObjectiveForecast f)
    {
        switch (f.Outcome)
        {
            case ObjectiveOutcome.Taken when f.TeamId is { } team:
                var ordinal = Ordinal(game, team);
                return team == holder ? new(ObjectiveRing.Team, [ordinal], [], null)
                    : new(ObjectiveRing.Team, [ordinal], [ordinal], $"{names.Team(team)} takes it at round end");
            case ObjectiveOutcome.Destroyed when f.TeamId is { } team:
                var by = Ordinal(game, team);
                return new(ObjectiveRing.Team, [by], [by], $"{names.Team(team)} destroys it at round end");
            case ObjectiveOutcome.Contested:
                var teams = f.Contesting.Select(t => Ordinal(game, t)).Where(o => o > 0).Order().ToList();
                return holder is null ? new(ObjectiveRing.Contested, teams, [], null)
                    : new(ObjectiveRing.Contested, teams, teams, "Contested: goes neutral at round end");
            default:
                return ObjectiveLook.Plain;
        }
    }

    /// <summary>Each marker's look: the forecast in <paramref name="preview"/> where it names the marker (a move being placed), else the server's
    /// standing; Plain for a marker the server sent nothing for.</summary>
    public static IReadOnlyDictionary<Guid, ObjectiveLook> Looks(Projection p, GameInfo game, IReadOnlyList<ObjectiveStanding> standings,
        IReadOnlyDictionary<Guid, ObjectiveForecast>? preview = null)
    {
        var names = new Names(game, p);
        var byMarker = standings.ToDictionary(s => s.MarkerId);
        var looks = new Dictionary<Guid, ObjectiveLook>();
        foreach (var m in Markers(p))
        {
            var f = preview?.GetValueOrDefault(m.Id) ?? (byMarker.TryGetValue(m.Id, out var s) ? Forecast(p, game, s) : null);
            looks[m.Id] = f is null ? ObjectiveLook.Plain : Look(game, names, Holder(p, m.Id), f);
        }
        return looks;
    }

    /// <summary>The forecast as a sentence: "Team 2 takes it at round end", "Contested: goes neutral at round end", "Nobody in range: it stays with Team 1".</summary>
    public static string Sentence(Names names, Guid? holder, ObjectiveOutcome outcome, Guid? team) => outcome switch
    {
        ObjectiveOutcome.Taken when team is { } t => t == holder ? $"{names.Team(t)} keeps it at round end" : $"{names.Team(t)} takes it at round end",
        ObjectiveOutcome.Destroyed when team is { } t => $"{names.Team(t)} destroys it at round end",
        ObjectiveOutcome.Contested => holder is null ? "Contested: stays neutral at round end" : "Contested: goes neutral at round end",
        _ => holder is { } h ? $"Nobody in range: it stays with {names.Team(h)}" : "Nobody in range: it stays neutral",
    };

    /// <summary>The header chip's tooltip: "Objective 2 · Team 1 · at round end: Team 2 takes it".</summary>
    public static string HeaderTip(Projection p, GameInfo game, Guid marker, ObjectiveStanding? standing)
    {
        var names = new Names(game, p);
        var holder = Holder(p, marker);
        var head = holder is { } h ? $"{names.Marker(marker)} · {names.Team(h)}" : names.Marker(marker);
        if (p.CarriedMarkers.TryGetValue(marker, out var carrier)) return $"{head} · carried by {names.Unit(carrier)}";
        if (standing is null) return head;
        var tail = standing.Outcome switch
        {
            ObjectiveOutcome.Taken when standing.TeamId is { } t => t == holder ? $"{names.Team(t)} keeps it" : $"{names.Team(t)} takes it",
            ObjectiveOutcome.Destroyed when standing.TeamId is { } t => $"{names.Team(t)} destroys it",
            ObjectiveOutcome.Contested => holder is null ? "contested" : "contested → neutral",
            _ => "nobody in range",
        };
        return $"{head} · at round end: {tail}";
    }

    /// <summary>The hover panel for one marker, or null when the server sent no standing for it.</summary>
    public static ObjectiveHover? HoverOf(Projection p, GameInfo game, Guid marker, ObjectiveStanding? standing)
    {
        if (standing is null) return null;
        var names = new Names(game, p);
        var holder = Holder(p, marker);
        var title = holder is { } h ? $"{names.Marker(marker)} · {names.Team(h)}" : $"{names.Marker(marker)} · neutral";
        int UnitOrdinal(Guid unit) => SheetFocus.TeamOf(p, game, unit)?.Ordinal ?? 0;
        var counting = standing.Counting.Select(c => new ObjectiveHoverLine($"{names.Unit(c.UnitId)} · {c.Inches:0.0}\"", UnitOrdinal(c.UnitId))).ToList();
        var notCounting = standing.NotCounting.Select(x => new ObjectiveHoverLine($"{names.Unit(x.UnitId)} · {x.Reason}: can't seize or contest", UnitOrdinal(x.UnitId))).ToList();
        return new(title, Ordinal(game, holder), Sentence(names, holder, standing.Outcome, standing.TeamId), Caveat, counting, notCounting);
    }
}

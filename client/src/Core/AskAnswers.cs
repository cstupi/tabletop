using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Client.Core;

/// <summary>What a disembark's facing is judged against: the Ask's exit distance and the board's volumes and size. Move judges it against the
/// volumes the Ask names Impassable, as the region it drew does.</summary>
public sealed record ExitSite(double Within, IReadOnlyList<WorldVolume> Volumes, TableSize Size, IReadOnlyList<WorldVolume>? Surfaces = null);

/// <summary>The decision box's answers as messages: what the player's choice sends. The browser's decisionBox.ts builds the same.</summary>
public static class AskAnswers
{
    /// <summary>The wrapper: for the team the Ask was rendered for, not the acting team at send time.</summary>
    public static AnswerAsk Answer(Ask ask, AskAnswer answer, Guid? team) => new(ask.Id, answer, team);

    /// <summary>What a table click names in a legal set, which holds model ids or unit ids: the clicked id itself, its unit, or the set's model of the clicked unit.</summary>
    public static Guid? Resolve(Projection p, Guid clicked, IReadOnlyCollection<Guid> ids)
    {
        if (ids.Contains(clicked)) return clicked;
        if (p.Models.GetValueOrDefault(clicked)?.UnitId is { } unit && ids.Contains(unit)) return unit;
        if (p.Units.ContainsKey(clicked)) foreach (var id in ids) if (p.Models.GetValueOrDefault(id)?.UnitId == clicked) return id;
        return null;
    }

    /// <summary>A click on a piece of the other team's (a team the Ask does not address) that exactly one option names answers that option
    /// (a target pick). A click on a unit of a team the Ask addresses never answers: it selects the unit (DecisionView.ClickAnswers).</summary>
    public static Chosen? ChosenByClick(Ask ask, Projection p, GameInfo game, Guid clicked)
    {
        if (ask.Legal is not Options options || !DecisionView.OthersPiece(ask, p, game, clicked)) return null;
        var hits = options.Choices.Where(c => Resolve(p, clicked, c.Pieces) is not null).ToList();
        return hits.Count == 1 ? new Chosen(hits[0].Id) : null;
    }

    public static TokensSpent Spent(IReadOnlyDictionary<Guid, int> values) =>
        new(values.Where(kv => kv.Value > 0).ToDictionary(kv => kv.Key, kv => kv.Value));

    /// <summary>The facing the answer carries. A model on the table takes its ghost's facing. A disembarking model takes whatever fits at
    /// the point it was dropped (p.7), from the same search that drew the region; the container's facing is the fallback.</summary>
    public static Yaw FacingOf(Projection p, Guid modelId, Yaw? ghostYaw, Point3 dropped, ExitSite? exit) => p.Models[modelId].Location switch
    {
        OnTable on => ghostYaw ?? on.Placement.Yaw,
        Inside i when p.Models.GetValueOrDefault(i.ContainerId)?.Location is OnTable c =>
            exit is null ? c.Placement.Yaw
                : MoveRuler.ExitYawAt(BodyOf(p, modelId), new PlacedModel(BodyOf(p, i.ContainerId), c.Placement), exit.Within, dropped.Horizontal, exit.Volumes, exit.Size, exit.Surfaces, dropped.Z) ?? c.Placement.Yaw,
        OnShelf => ghostYaw ?? new Yaw(0),                                         // a reserve placed from the shelf faces as its ghost does (Q/E)
        _ => new Yaw(0),
    };

    /// <summary>One relocation per model of the region, in its order, from where it stands to its ghost, and where each that jumps does so on the path its ghost
    /// shows (`regions`, held to the cap as MoveRegions.Allowance has it).</summary>
    public static Destinations Move(Projection p, MoveRegion legal, IReadOnlyDictionary<Guid, Point3> proposed,
        IReadOnlyDictionary<Guid, Yaw> ghostYaws, bool continues, ExitSite? exit, MoveRegions? regions = null)
    {
        if (exit is not null) exit = exit with { Surfaces = exit.Surfaces ?? exit.Volumes, Volumes = exit.Volumes.Where(v => legal.ImpassableVolumeIds.Contains(v.Id)).ToList() };
        var moves = legal.ModelIds.Select(id => new ModelRelocation(id, p.Models[id].Location,
            new OnTable(new Placement(proposed[id], FacingOf(p, id, ghostYaws.TryGetValue(id, out var y) ? y : null, proposed[id], exit))))).ToList();
        return new Destinations(moves, continues, regions is null ? null : Jumps(legal, proposed, regions));
    }

    /// <summary>The jumps on the ghosts' paths; null when none jumps. The server rests each end on its open surface nearest the height given: over terrain with levels the
    /// route's, else the start's where it leaves and the ghost's where it lands.</summary>
    static IReadOnlyList<ModelJump>? Jumps(MoveRegion legal, IReadOnlyDictionary<Guid, Point3> proposed, MoveRegions regions)
    {
        if (!regions.Jumps(legal.ModelIds)) return null;
        var capped = regions.Allowance(proposed) < Math.Max(0, legal.Allowance);
        var jumps = new List<ModelJump>();
        foreach (var id in legal.ModelIds)
        {
            if (regions.Jump(id) is not { } offer || regions.Start(id) is not { } start || !regions.Moves(id, proposed[id])) continue;
            if (regions.Route(id, proposed[id], capped) is not { Jump: { } at } route) continue;
            Placement On(Point2 p, double z) => new(new Point3(p.X, p.Y, z), start.Yaw);
            var (leaves, lands) = route.Track is { Jump: { } leap } track ? (track.Points[leap].Z, track.Points[leap + 1].Z) : (start.Position.Z, proposed[id].Z);
            jumps.Add(new ModelJump(id, offer.Rule, On(route.Points[at], leaves), On(route.Points[at + 1], lands)));
        }
        return jumps.Count > 0 ? jumps : null;
    }

    /// <summary>p.15: every model of the region goes Inside the container.</summary>
    public static Destinations Embark(Projection p, MoveRegion legal, Guid container) =>
        new(legal.ModelIds.Select(id => new ModelRelocation(id, p.Models[id].Location, new Inside(container))).ToList());

    static ModelBody BodyOf(Projection p, Guid modelId) { var m = p.Models[modelId]; return new ModelBody(m.Slot.Base, m.Slot.Height); }
}

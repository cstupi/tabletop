using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Sim.Answers;

/// <summary>Moves with a jump in them (MoveRegion.Jumps: Teleport, Ethereal, each by the Ask's own terms): the paths are the clients' (MoveReach), and the
/// answer says where each model that jumps does so (Destinations.Jumps).</summary>
public sealed partial class AnswerPolicy
{
    /// <summary>How many of the lead's landings are formed up on before the move is walked instead.</summary>
    private const int LeapAttempts = 4;

    /// <summary>Move Asks that offered a jump so far. Every other one is answered by walking alone, so a game sees both by construction and not by its seed.</summary>
    private int _leapsOffered;

    /// <summary>
    /// A model that may jump put down as far as its walk and jump go together (nearest its goal, when it has one), and the rest of its unit formed up on it
    /// (UnitFormation.Follow, each with the jump it may take). Null when it is this Ask's turn to walk, the region offers none, or no landing tried leaves
    /// a move with a jump in it.
    /// </summary>
    private Destinations? Leapt(MoveRegion m, PolicyView view)
    {
        if (m.Jumps is not { Count: > 0 } || m.Containment?.ExitingId is not null || _leapsOffered++ % 2 != 0) return null;
        var movers = Movers(m, view);
        var terms = TermsOf(m, view);
        var leads = movers.Where(u => terms.Jumps!.ContainsKey(u.Id)).ToList();
        if (leads.Count == 0) return null;
        var lead = chooser.Pick(leads);
        var reach = ReachOf(lead.Id, lead.Start, m, view, terms);
        var impassable = view.Volumes.Where(v => v.Volume.Declarations.HasFlag(TerrainDeclarations.Impassable)).ToList();
        var landings = new List<Point2>();
        for (var i = 0; i < _o.MoveSamples; i++)
        {
            var (bearing, far) = (chooser.Double() * Math.Tau, chooser.Double() * reach.Farthest);
            var at = reach.Origin + new Point2(Math.Cos(bearing), Math.Sin(bearing)) * far;
            var there = Landing(lead.Id, lead.Start, at, view);
            if (reach.Reaches(at) && Table.ContainsBase(view.Table, there) && !Lands(lead.Start, at, impassable) && !terms.Standing.Any(o => Overlap.Bases(there, o))
                && (terms.Separation <= 0 || terms.Apart!.All(o => Distance.BodyToBody(there, o) >= terms.Separation + 1e-6))) landings.Add(at);
        }
        if (goal?.Invoke(lead.Id, view) is { } target) landings = [.. landings.OrderBy(p => p.DistanceTo(target))];
        var held = Held(m, view);
        foreach (var at in landings.Take(LeapAttempts))
            if (UnitFormation.Follow(movers, held, lead.Id, at, terms) is { } formed && JumpsOn(m, view, movers, formed, terms) is { } jumps)
                return new Destinations(MovesTo(m, view, formed), Jumps: jumps);
        return null;
    }

    /// <summary>The region's models on the table, where each stands.</summary>
    private static List<(Guid Id, PlacedModel Start)> Movers(MoveRegion m, PolicyView view) =>
        [.. m.ModelIds.Select(id => (Id: id, Start: view.PlacedOf(id))).Where(c => c.Start is not null).Select(c => (c.Id, Start: c.Start!.Value))];

    /// <summary>The models of the region's unit it does not move, which coherency counts where they stand.</summary>
    private static List<PlacedModel> Held(MoveRegion m, PolicyView view)
    {
        var units = m.ModelIds.Select(id => view.ModelOf(id).UnitId).ToHashSet();
        return [.. view.Projection.Models.Values.Where(x => units.Contains(x.UnitId) && !m.ModelIds.Contains(x.Id)).Select(x => view.PlacedOf(x.Id)).OfType<PlacedModel>()];
    }

    /// <summary>The region as a search for its unit's landings reads it, its jumps and what earlier ones took off the walk with it.</summary>
    private static FormationTerms TermsOf(MoveRegion m, PolicyView view)
    {
        var units = m.ModelIds.Select(id => view.ModelOf(id).UnitId).ToHashSet();
        var standing = view.Projection.Models.Keys.Where(x => !m.ModelIds.Contains(x)).Select(x => (Id: x, At: view.PlacedOf(x))).Where(x => x.At is not null).ToList();
        return new FormationTerms(m.Allowance, view.VolumesById(m.ImpassableVolumeIds), view.VolumesById(m.DifficultVolumeIds), m.DifficultCap,
            m.IgnoresTerrain ? [] : view.Volumes.Where(v => v.Volume.Declarations.HasFlag(TerrainDeclarations.Impassable)).ToList(), view.Volumes, view.Table,
            standing.Select(x => x.At!.Value).ToList(), m.PassesModels, CoherencyChain, CoherencyElevated, CoherencySpread, SteepOf(m, view),
            standing.Where(x => !units.Contains(view.ModelOf(x.Id).UnitId)).Select(x => x.At!.Value).ToList(), m.Separation ?? 0, m.ContactVertical,
            new MoveUnits([.. standing.Select(x => view.ModelOf(x.Id).UnitId)], units.First(),
                m.ContactWith is { Count: > 0 } c ? [.. c.Select(id => view.ModelOf(id).UnitId).Distinct()] : null),
            m.Jumps?.SelectMany(o => o.ModelIds.Select(id => (Id: id, Offer: o))).GroupBy(x => x.Id).ToDictionary(g => g.Key, g => TermsOf(OfferOf(m, g.Key)!, view)),
            m.Slowed, m.Climb is { } step ? new Climb(step) : null);
    }

    /// <summary>The jump a model takes when it is offered several: the one that carries it farthest, as the server's search and the clients read them.</summary>
    private static JumpOffer? OfferOf(MoveRegion m, Guid id) => m.Jumps?.Where(o => o.ModelIds.Contains(id)).MaxBy(o => o.Within - o.Less);

    private static JumpTerms TermsOf(JumpOffer offer, PolicyView view) => new(offer.Within, offer.Less, offer.WalkOver is not { Count: > 0 } over ? null
        : [.. over.Select(unit => (IReadOnlyList<PlacedModel>)[.. view.Projection.Models.Values.Where(x => x.UnitId == unit).Select(x => view.PlacedOf(x.Id)).OfType<PlacedModel>()])]);

    /// <summary>What a model of the region reaches, its jump with it, by the clients' own search (MoveRegions).</summary>
    private static MoveReach ReachOf(Guid id, PlacedModel start, MoveRegion m, PolicyView view, FormationTerms t) =>
        MoveReach.Build(start, Math.Max(0, m.Allowance - (m.Slowed?.GetValueOrDefault(id) ?? 0)), t.Impassable,
            SteepOf(m, view) is { } steep ? [.. t.Difficult, .. Movement.SteepEntering(start, steep)] : t.Difficult, m.DifficultCap, view.Table,
            m.PassesModels ? null : t.Standing, view.Volumes, view.VolumesById(m.DangerousVolumeIds ?? []), view.VolumesById(m.UnstableVolumeIds ?? []), m.UnstableOver ?? 0,
            m.PassesModels ? null : t.Units, t.Jumps?.GetValueOrDefault(id), t.Climb);

    /// <summary>Where each model that jumps on its way to its landing does so, the whole unit on its shortest paths once one goes in difficult ground (p.11);
    /// null when none jumps.</summary>
    private static IReadOnlyList<ModelJump>? JumpsOn(MoveRegion m, PolicyView view, IReadOnlyList<(Guid Id, PlacedModel Start)> movers, IReadOnlyDictionary<Guid, Point3> landings,
        FormationTerms t)
    {
        if (t.Jumps is not { Count: > 0 }) return null;
        var moved = movers.Where(u => landings.TryGetValue(u.Id, out var to) && to.Horizontal.DistanceTo(u.Start.Placement.Position.Horizontal) > 1e-6)
            .Select(u => (u.Id, u.Start, To: landings[u.Id], Reach: ReachOf(u.Id, u.Start, m, view, t))).ToList();
        var capped = m.DifficultCap is { } cap && cap < m.Allowance && moved.Any(u => u.Reach.Route(u.To.Horizontal, level: u.To.Z).EntersDifficult);
        var jumps = new List<ModelJump>();
        foreach (var u in moved)
            if (u.Reach.Route(u.To.Horizontal, capped, u.To.Z) is { Jump: { } at } route)
            {
                Placement On(Point2 p, double z) => new(new Point3(p.X, p.Y, z), u.Start.Placement.Yaw);
                jumps.Add(new ModelJump(u.Id, OfferOf(m, u.Id)!.Rule, On(route.Points[at], u.Start.Placement.Position.Z), On(route.Points[at + 1], u.To.Z)));
            }
        return jumps.Count > 0 ? jumps : null;
    }

    private static List<ModelRelocation> MovesTo(MoveRegion m, PolicyView view, IReadOnlyDictionary<Guid, Point3> formed) =>
        [.. m.ModelIds.Where(formed.ContainsKey).Select(id => new ModelRelocation(id, view.LocationOf(id), new OnTable(new Placement(formed[id], view.PlacedOf(id)?.Placement.Yaw ?? new Yaw(0)))))];
}

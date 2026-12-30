using Tabletop.Content;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Client.Core;

/// <summary>One held model: its body where it stands now, where the cursor puts it and the height it keeps to while lifted (the one it was picked up at;
/// null is the highest).</summary>
public sealed record HeldBody(Guid Id, PlacedModel At, Point2 To, double? Home = null);

/// <summary>Where a held piece is drawn and where it lands (held pieces lift over spec): apart only while it is lifted, hovering at its target.</summary>
public sealed record HeldEnd(Point3 Drawn, Point3 Lands);

/// <summary>What a drag collides with (client UX spec → Physical collision → Client; held pieces lift over spec). Alt places freely; the drop still rests.</summary>
public static class DragBodies
{
    /// <summary>Every model not held, where it stands: a ghost (a proposed placement, a disembark ghost) where it is drawn, any other model on the table.</summary>
    public static IReadOnlyList<PlacedModel> Stationary(Projection p, IReadOnlyCollection<Guid> held, IReadOnlyDictionary<Guid, Placement>? ghosts = null) =>
        p.Models.Values.Where(m => !held.Contains(m.Id))
            .Select(m => (m, At: ghosts is not null && ghosts.TryGetValue(m.Id, out var g) ? g : (m.Location as OnTable)?.Placement))
            .Where(x => x.At is not null)
            .Select(x => new PlacedModel(new ModelBody(x.m.Slot.Base, x.m.Slot.Height), x.At!.Value)).ToList();

    /// <summary>The unit of each of Stationary's models, in its order (MoveUnits.Of).</summary>
    public static IReadOnlyList<Guid> StationaryUnits(Projection p, IReadOnlyCollection<Guid> held, IReadOnlyDictionary<Guid, Placement>? ghosts = null) =>
        p.Models.Values.Where(m => !held.Contains(m.Id) && (ghosts?.ContainsKey(m.Id) == true || m.Location is OnTable)).Select(m => m.UnitId).ToList();

    /// <summary>p.7 as the server's GfMoves.Route holds a move Ask's paths (MoveUnits): the Ask's unit and its ContactWith models' units (a charge's
    /// target) as their models' bases, every other unit of `standingUnits` as its perimeter.</summary>
    public static MoveUnits Units(Projection p, MoveRegion legal, IReadOnlyList<Guid> standingUnits) =>
        new(standingUnits, legal.ModelIds.Select(id => p.Models.GetValueOrDefault(id)?.UnitId).OfType<Guid>().FirstOrDefault(),
            legal.ContactWith is { Count: > 0 } c ? [.. c.Select(id => p.Models.GetValueOrDefault(id)?.UnitId).OfType<Guid>().Distinct()] : null);

    /// <summary>Where each picked-up piece starts: a proposed model (a move step's or a placement's ghost) where it is drawn and facing the way it
    /// was turned, so picking it up again does not put it back; anything else, or a ghost with no node, where the projection has it.</summary>
    public static Dictionary<Guid, Placement> Grabs(IReadOnlyList<Guid> models, IReadOnlySet<Guid> proposing, Func<Guid, Placement?> drawn, Func<Guid, Placement> projected) =>
        models.ToDictionary(m => m, m => proposing.Contains(m) && drawn(m) is { } ghost ? ghost : projected(m));

    /// <summary>What a body slides along: inside a move Ask the volumes it lists as impassable, otherwise every volume declared Impassable. Collision keeps the Solid ones.</summary>
    public static IReadOnlyList<WorldVolume> Walls(IReadOnlyList<WorldVolume> volumes, MoveRegion? region) => region is not null
        ? volumes.Where(v => region.ImpassableVolumeIds.Contains(v.Id)).ToList()
        : volumes.Where(v => v.Volume.Declarations.HasFlag(TerrainDeclarations.Impassable)).ToList();

    /// <summary>What a lifted body may not land in: every volume declared Impassable, and inside a move Ask the ones it lists too, whatever it
    /// passes on the way (p.13 Flying "may move through units and terrain", so its Ask lists none; p.11 and p.7 still keep a landing out of one, as
    /// the server's LandsInImpassable does); nothing for an Ask that IgnoresTerrain (Aircraft, p.13 "when moving and stopping").</summary>
    public static IReadOnlyList<WorldVolume> LandingWalls(IReadOnlyList<WorldVolume> volumes, MoveRegion? region) => region switch
    {
        { IgnoresTerrain: true } => [],
        null => Walls(volumes, null),
        _ => volumes.Where(v => v.Volume.Declarations.HasFlag(TerrainDeclarations.Impassable) || region.ImpassableVolumeIds.Contains(v.Id)).ToList(),
    };

    /// <summary>A charge's landing pull (Collision.Abut): the Ask's ContactWith models where they stand, its ContactGrace and its ContactVertical (a
    /// landing resting farther above or below a model's base than that is not drawn against it); null for any other move (and a disembark, which the
    /// server reads as it is).</summary>
    public static Abutment? Abutment(Projection p, MoveRegion? region) =>
        region is { ContactWith: { Count: > 0 } contact, ContactGrace: { } grace } && region.Containment?.ExitingId is null
            ? new Abutment(contact.Where(p.Models.ContainsKey).Select(id => p.Models[id]).Where(m => m.Location is OnTable)
                .Select(m => new PlacedModel(new ModelBody(m.Slot.Base, m.Slot.Height), ((OnTable)m.Location).Placement)).ToList(), grace, region.ContactVertical)
            : null;

    /// <summary>What a move step's landings keep from other units (LandGap): the Ask's Separation, its other units where they stand, and where each held
    /// model began; null for an Ask with none (a charge, a move that may end close) or a held model the Ask does not move.</summary>
    public static LandGap? Gap(Projection p, MoveRegion? region, IReadOnlyList<Guid> held)
    {
        if (region?.Separation is not { } within || !held.All(id => region.ModelIds.Contains(id) && p.Models.ContainsKey(id))) return null;
        static PlacedModel? Standing(ModelInPlay m) => m.Location is OnTable t ? new PlacedModel(new ModelBody(m.Slot.Base, m.Slot.Height), t.Placement) : null;
        var own = held.Select(id => p.Models[id].UnitId).ToHashSet();
        return new LandGap(within, [.. held.Select(id => Standing(p.Models[id]))],
            [.. p.Models.Values.Where(m => !own.Contains(m.UnitId) && m.Location is OnTable).Select(m => new UnitBody(m.UnitId, Standing(m)!.Value))]);
    }

    /// <summary>
    /// Held pieces lift over spec → Held. Lifted (level null): each held model goes straight to its target, drawn <see cref="Collision.Lift"/> over
    /// the highest top under it, models included (Collision.Hover), and lands at the nearest spot where its base meets no other model's (the held
    /// ones already landed included; a landing on a base is never right, so a region that passes models still counts them) and enters no
    /// <see cref="LandingWalls"/> (a flyer goes over an impassable wall but never lands in it),
    /// inside a move step only where `within` takes it (Collision.Land); in a charge (`abut`, <see cref="Abutment"/>) a landing within the grace of a
    /// target model is drawn flush against it, as the server ends the charge; in any other move (`gap`, <see cref="Gap"/>) it lands
    /// outside the Ask's Separation of other units where a spot does. At a level: today's drag at that height (Collision.Separate). Alt
    /// (`free`): straight to the target, resting on the open surface nearest the level (its Home when lifted). A lifted model keeps to its Home: it lands on
    /// the open surface nearest it, and under a deck is drawn beneath the deck.
    /// </summary>
    public static IReadOnlyDictionary<Guid, HeldEnd> Models(IReadOnlyList<HeldBody> held, IReadOnlyList<PlacedModel> stationary, IReadOnlyList<WorldVolume> volumes, MoveRegion? region,
        bool free, double? level, Func<Guid, Point3, bool>? within = null, Abutment? abut = null, LandGap? gap = null)
    {
        static PlacedModel At(HeldBody h) => h.At with { Placement = h.At.Placement with { Position = new Point3(h.To.X, h.To.Y, 0) } };
        if (free)
            return held.ToDictionary(h => h.Id, h => { var end = new Point3(h.To.X, h.To.Y, Collision.RestNear(At(h), volumes, level ?? h.Home ?? double.PositiveInfinity)); return new HeldEnd(end, end); });
        if (level is { } l)
        {
            var ends = Collision.Separate(held.Select(h => (h.At, h.To)).ToList(), region is { PassesModels: true } ? [] : stationary, Walls(volumes, region), volumes, l);
            return held.Select((h, i) => (h.Id, End: ends[i])).ToDictionary(x => x.Id, x => new HeldEnd(x.End, x.End));
        }
        var lands = Collision.Land(held.Select(h => (h.At, h.To, within is null ? null : (Func<Point3, bool>)(p => within(h.Id, p)))).ToList(), stationary, LandingWalls(volumes, region), volumes, abut, gap,
            held.Select(h => h.Home).ToList());
        return held.Select((h, i) => (h, Lands: lands[i])).ToDictionary(x => x.h.Id, x => new HeldEnd(new Point3(x.h.To.X, x.h.To.Y, Collision.Hover(At(x.h), volumes, stationary, x.h.Home)), x.Lands));
    }

    /// <summary>
    /// A setup terrain drag from where the piece is held (at, its yaw included). Lifted (level null): straight to the cursor, drawn
    /// <see cref="Collision.Lift"/> over the highest top under it, landing where its footprint enters no piece declared Impassable, else at the
    /// nearest spot that does (Collision.Land). At a level: first moved clear of what its footprint meets there (a turn in hand), then straight
    /// to the cursor when that spot is free, else slid toward it (Collision.Follow), so it passes under a bridge with room. Alt places freely:
    /// straight, resting on the open surface nearest the level.
    /// </summary>
    public static HeldEnd Piece(IReadOnlyList<TerrainPlacement> terrain, Guid pieceId, Placement at, Point2 to, bool free, double? level)
    {
        var others = terrain.Where(t => t.Id != pieceId).SelectMany(t => t.WorldVolumes()).ToList();
        var held = terrain.Single(t => t.Id == pieceId) with { Position = at.Position, Yaw = at.Yaw };
        if (held.Volumes.Count == 0) { var flat = new Point3(to.X, to.Y, 0); return new HeldEnd(flat, flat); }   // nothing to collide or rest
        var there = held with { Position = new Point3(to.X, to.Y, 0) };
        if (free) { var end = new Point3(to.X, to.Y, Collision.RestNear(there.WorldVolumes(), others, level ?? double.PositiveInfinity)); return new HeldEnd(end, end); }
        var walls = Walls(others, null);
        if (level is { } l)
        {
            var clear = held with { Position = Collision.Clear(held.WorldVolumes(), walls, others, l).Position };
            var end = Collision.Follow(clear.WorldVolumes(), to, walls, others, l).Position;
            return new HeldEnd(end, end);
        }
        return new HeldEnd(new Point3(to.X, to.Y, Collision.Hover(there.WorldVolumes(), others)), Collision.Land(held.WorldVolumes(), to, walls, others).Position);
    }

    /// <summary>The held piece's open surfaces where it stands (Collision.Surfaces): what PageUp and PageDown step through (HoldLevel).</summary>
    public static IReadOnlyList<double> Surfaces(IReadOnlyList<TerrainPlacement> terrain, Guid pieceId, Placement at)
    {
        var held = terrain.Single(t => t.Id == pieceId) with { Position = at.Position, Yaw = at.Yaw };
        return held.Volumes.Count == 0 ? [0] : Collision.Surfaces(held.WorldVolumes(), terrain.Where(t => t.Id != pieceId).SelectMany(t => t.WorldVolumes()).ToList());
    }

    /// <summary>A piece turned in place to the yaw: where it stands, or the nearest spot clear of the pieces declared Impassable, rested.</summary>
    public static Point3 Turn(IReadOnlyList<TerrainPlacement> terrain, Guid pieceId, Yaw yaw)
    {
        var others = terrain.Where(t => t.Id != pieceId).SelectMany(t => t.WorldVolumes()).ToList();
        var turned = terrain.Single(t => t.Id == pieceId) with { Yaw = yaw };
        if (turned.Volumes.Count == 0) return turned.Position;
        return Collision.Clear(turned.WorldVolumes(), Walls(others, null), others).Position;
    }
}

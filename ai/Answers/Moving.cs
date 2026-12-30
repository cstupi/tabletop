using Tabletop.Ai.Thinking;
using Tabletop.Content;
using Tabletop.Geometry;
using Tabletop.Protocol;
using Levels = Tabletop.Geometry.Levels;

namespace Tabletop.Ai.Answers;

/// <summary>A move question answered with the geometry the server judges it by (UnitFormation): the unit's models, what stands round them, and the
/// question's own terms.</summary>
static class Moving
{
    /// <summary>The least the question takes: a charge its contact, a unit out of coherency its closing up, any other move a pass, or standing still.</summary>
    public static AskAnswer Least(Ask ask, MoveRegion m, Situation s) =>
        Contact(m, s) ?? Regrouped(m, s) ?? (AskAnswer)(ask.AllowPass ? new Passed() : Still(m, s));

    public static Destinations Still(MoveRegion m, Situation s) =>
        new([.. m.ModelIds.Where(id => s.Models[id].At is not null).Select(id => new ModelRelocation(id, s.Models[id].Location, s.Models[id].Location))]);

    /// <summary>The charge formed up on its target, with as many models at it as get there when it crowds; null for any other move, and when no formation reaches.</summary>
    public static Destinations? Contact(MoveRegion m, Situation s, bool crowds = false)
    {
        if (m.ContactWith is not { Count: > 0 } with) return null;
        var movers = Movers(m, s);
        var targets = with.Select(id => s.Models[id].At).OfType<PlacedModel>().ToList();
        return movers.Count == 0 || targets.Count == 0 ? null
            : (crowds ? UnitFormation.Engaged(movers, Held(m, s), targets, TermsOf(m, s)) : UnitFormation.InContact(movers, Held(m, s), targets, TermsOf(m, s))) is { } formed ? To(m, s, formed) : null;
    }

    /// <summary>The room it leaves round other units where the question asks for none: a move before the action that ends closer has to be walked out of.</summary>
    const double Room = 1;

    /// <summary>The unit with one model at a point and the rest formed up on it; null when the move does not reach it so.</summary>
    public static Destinations? Towards(MoveRegion m, Situation s, Guid lead, Point2 at)
    {
        var (movers, terms) = (Movers(m, s), TermsOf(m, s));
        terms = terms with { Separation = Math.Max(terms.Separation, Room) };
        return Lands(movers.First(x => x.Id == lead).Start, at, terms) && UnitFormation.Follow(movers, Held(m, s), lead, at, terms) is { } formed ? To(m, s, formed) : null;
    }

    /// <summary>The one model UnitFormation.Follow takes at its word: its landing on no base, in no wall, clear of the other units, by a way its move has.</summary>
    static bool Lands(PlacedModel start, Point2 at, FormationTerms t)
    {
        var there = start with { Placement = start.Placement with { Position = new Point3(at.X, at.Y, 0) } };
        there = there with { Placement = there.Placement with { Position = there.Placement.Position with { Z = UnitFormation.RestOf(start, at, t, start.Placement.Position.Z) } } };
        if (t.Standing.Any(o => Overlap.Bases(there, o)) || t.Apart!.Any(o => Distance.BodyToBody(there, o) < t.Separation)
            || !Levels.Supported(there, t.Volumes) || Levels.LandsIn(there, t.Landing, t.Volumes)) return false;
        var way = Movement.Check(start, at, t.Allowance, t.Impassable, t.Difficult, t.DifficultCap, t.Table, t.PassesModels ? null : t.Standing, t.Volumes, steep: t.Steep, units: t.PassesModels ? null : t.Units,
            climb: t.Climb is { } climb ? climb with { To = there.Placement.Position.Z } : null);
        return way is { WithinAllowance: true, CrossesImpassable: false, CrossesModels: false, LeavesTable: false };
    }

    /// <summary>A unit out of coherency brought back into it, or nearer to it; null when it is in coherency or cannot close.</summary>
    public static Destinations? Regrouped(MoveRegion m, Situation s)
    {
        var (movers, held, terms) = (Movers(m, s), Held(m, s), TermsOf(m, s));
        if (movers.Count == 0 || Coherency.Check([.. movers.Select(x => x.Start), .. held], terms.Chain, terms.Elevated, terms.Spread).Coherent) return null;
        if (UnitFormation.Regroup(movers, held, terms) is { } back)
            return To(m, s, back.ToDictionary(kv => kv.Key, kv => Rested(s, kv.Key, kv.Value, terms)));
        return UnitFormation.Closer(movers, held, terms) is var (id, at) ? To(m, s, new Dictionary<Guid, Point3> { [id] = Rested(s, id, at, terms) }) : null;
    }

    /// <summary>Every model of the move on the table: at its landing, or where it stands.</summary>
    static Destinations To(MoveRegion m, Situation s, IReadOnlyDictionary<Guid, Point3> landings) =>
        new([.. m.ModelIds.Select(id => s.Models[id]).Where(x => x.At is not null).Select(x => new ModelRelocation(x.Id, x.Location,
            landings.TryGetValue(x.Id, out var at) && Levels.Moves(x.At!.Value, at, s.Volumes, 1e-9)
                ? new OnTable(new Placement(at, x.At!.Value.Placement.Yaw)) : x.Location))]);

    /// <summary>On the level its move gets to nearest the one it stands on.</summary>
    static Point3 Rested(Situation s, Guid id, Point2 at, FormationTerms t)
    {
        var start = s.Models[id].At!.Value;
        return new Point3(at.X, at.Y, UnitFormation.RestOf(start, at, t, start.Placement.Position.Z));
    }

    public static IReadOnlyList<(Guid Id, PlacedModel Start)> Movers(MoveRegion m, Situation s) =>
        [.. m.ModelIds.Select(id => (Id: id, s.Models[id].At)).Where(x => x.At is not null).Select(x => (x.Id, x.At!.Value))];

    static IReadOnlyList<PlacedModel> Held(MoveRegion m, Situation s)
    {
        var units = m.ModelIds.Select(id => s.Models[id].Unit).ToHashSet();
        return [.. s.OnTable.Where(x => units.Contains(x.Unit) && !m.ModelIds.Contains(x.Id)).Select(x => x.At!.Value)];
    }

    /// <summary>The question's terms with everything that stands about the unit.</summary>
    public static FormationTerms TermsOf(MoveRegion m, Situation s)
    {
        var unit = m.ModelIds.Count > 0 ? s.Models[m.ModelIds[0]].Unit : Guid.Empty;
        var standing = s.OnTable.Where(x => !m.ModelIds.Contains(x.Id)).ToList();
        return new FormationTerms(m.Allowance, s.VolumesOf(m.ImpassableVolumeIds), s.VolumesOf(m.DifficultVolumeIds), m.DifficultCap,
            m.IgnoresTerrain ? [] : [.. s.Volumes.Where(v => v.Volume.Declarations.HasFlag(TerrainDeclarations.Impassable))], s.Volumes, s.Size,
            [.. standing.Select(x => x.At!.Value)], m.PassesModels, s.Coherency.Chain, s.Coherency.Elevated, s.Coherency.Spread, s.VolumesOf(m.SteepVolumeIds),
            [.. standing.Where(x => x.Unit != unit).Select(x => x.At!.Value)], m.Separation ?? 0, m.ContactVertical,
            new MoveUnits([.. standing.Select(x => x.Unit)], unit, m.ContactWith is { Count: > 0 } c ? [.. c.Select(id => s.Models[id].Unit).Distinct()] : null),
            Climb: m.Climb is { } step ? new Climb(step) : null);
    }
}

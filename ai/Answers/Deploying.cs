using Tabletop.Ai.Thinking;
using Tabletop.Geometry;
using Tabletop.Protocol;
using Levels = Tabletop.Geometry.Levels;


namespace Tabletop.Ai.Answers;

/// <summary>A picked unit's models from the shelf to the table: rows clear of every base and impassable piece, inside the zone the pick is held to.</summary>
static class Deploying
{
    const double Gap = 0.25, Step = 1, FineStep = 0.25;
    /// <summary>The widest row a block of the size starts from: five, and for a big unit as many as make it square, so that it is no deeper than it must be.</summary>
    public static int PerRow(int models) => Math.Max(5, (int)Math.Ceiling(Math.Sqrt(models)));

    /// <summary>The models placed at the best block by <paramref name="worth"/> (nearest the middle of the zone when null); when no block fits, one by one
    /// wherever each fits; empty when none does.</summary>
    public static IReadOnlyList<ModelRelocation> Place(Situation s, OwedPlacement owed, Func<Point2, double>? worth = null)
    {
        var models = s.Units[owed.Unit].Models.Where(m => m.Location is OnShelf).ToList();
        var ground = new Ground(s, owed);
        worth ??= p => -p.DistanceTo(ground.Middle);
        foreach (var step in new[] { Step, FineStep })
        {
            var points = ground.Points(step).OrderByDescending(worth).ToList();
            for (var columns = Math.Min(PerRow(models.Count), models.Count); columns >= 1; columns--)
            {
                var block = Block(models, columns, ground.Facing);
                if (points.Select(p => At(block, p, ground.Facing)).FirstOrDefault(b => b.All(ground.Takes)) is { } fits)
                    return [.. models.Zip(fits, (m, p) => ground.Moved(m, p))];
            }
        }
        var placed = new List<ModelRelocation>();
        var spots = ground.Points(FineStep).OrderByDescending(worth).ToList();
        foreach (var m in models)
            if (spots.Select(p => (PlacedModel?)Body(m, p, ground.Facing)).FirstOrDefault(b => ground.Takes(b!.Value)) is { } body)
            {
                ground.Stand(body);
                placed.Add(ground.Moved(m, body));
            }
        return placed;
    }

    /// <summary>Each model's place in the block about its middle, rows across the facing: an oval's length runs along it.</summary>
    static IReadOnlyList<(ModelView Model, Point2 Offset)> Block(IReadOnlyList<ModelView> models, int columns, Yaw facing)
    {
        var (across, along) = (models.Max(m => m.Slot.Base.B) + Gap, models.Max(m => m.Slot.Base.A) + Gap);
        var rows = (models.Count + columns - 1) / columns;
        var turn = facing.Degrees * Math.PI / 180;
        return [.. models.Select((m, i) =>
        {
            var (x, y) = ((i % columns - (columns - 1) / 2.0) * across, ((rows - 1) / 2.0 - i / columns) * along);
            return (m, new Point2(x * Math.Cos(turn) - y * Math.Sin(turn), x * Math.Sin(turn) + y * Math.Cos(turn)));
        })];
    }

    static List<PlacedModel> At(IReadOnlyList<(ModelView Model, Point2 Offset)> block, Point2 at, Yaw facing) => [.. block.Select(b => Body(b.Model, at + b.Offset, facing))];
    static PlacedModel Body(ModelView m, Point2 at, Yaw facing) => new(m.Body, new Placement(new Point3(at.X, at.Y, 0), facing));

    /// <summary>Where one pick may stand.</summary>
    sealed class Ground
    {
        readonly Situation _s;
        readonly string? _shape;
        readonly double _reach;
        readonly double? _edge;
        readonly List<PlacedModel> _standing;
        readonly IReadOnlyList<WorldVolume> _blocked;
        readonly IReadOnlyList<PlacedModel> _away;
        readonly IReadOnlyList<double> _over;
        readonly (Point2 Low, Point2 High) _bounds;

        public Point2 Middle { get; }
        public Yaw Facing { get; }

        public Ground(Situation s, OwedPlacement owed)
        {
            _s = s;
            // Round one on, what comes in is held by its distances alone.
            _shape = s.Round >= 1 ? null : s.Zones.FirstOrDefault(z => z.TeamOrdinal == s.TeamOrdinal)?.Shape;
            _reach = owed.Pick.ZoneReach?.GetValueOrDefault(owed.Unit) ?? 0;
            _edge = owed.Pick.EdgeReach?.TryGetValue(owed.Unit, out var edge) == true ? edge : null;
            _standing = [.. s.OnTable.Select(m => m.At!.Value)];
            _blocked = [.. s.Volumes.Where(v => v.Volume.Declarations.HasFlag(TerrainDeclarations.Impassable))];
            var away = (owed.Pick.KeepAway?.GetValueOrDefault(owed.Unit)?.Units ?? []).SelectMany(a => s.Units[a.UnitId].Standing.Select(m => (m.At!.Value, a.Over))).ToList();
            (_away, _over) = ([.. away.Select(a => a.Item1)], [.. away.Select(a => a.Over)]);
            var polygons = _shape is null ? [] : ZoneStyles.Resolve(_shape, s.Size, s.Legs);
            var corners = _shape is null ? [new Point2(0, 0), new Point2(s.Size.Width, s.Size.Length)] : polygons.SelectMany(p => p.Vertices).ToList();
            _bounds = (new Point2(Math.Max(0, corners.Min(c => c.X) - _reach), Math.Max(0, corners.Min(c => c.Y) - _reach)),
                new Point2(Math.Min(s.Size.Width, corners.Max(c => c.X) + _reach), Math.Min(s.Size.Length, corners.Max(c => c.Y) + _reach)));
            Middle = new Point2((_bounds.Low.X + _bounds.High.X) / 2, (_bounds.Low.Y + _bounds.High.Y) / 2);
            var toward = new Point2(s.Size.Width / 2, s.Size.Length / 2) - Middle;
            // Yaw 0 faces +Y and turns counter-clockwise; the block faces the middle of the table square on.
            Facing = new Yaw(Math.Abs(toward.Y) >= Math.Abs(toward.X) ? toward.Y >= 0 ? 0 : 180 : toward.X > 0 ? 270 : 90);
        }

        public IEnumerable<Point2> Points(double step)
        {
            for (var y = _bounds.Low.Y + step / 2; y < _bounds.High.Y; y += step)
                for (var x = _bounds.Low.X + step / 2; x < _bounds.High.X; x += step)
                    yield return new Point2(x, y);
        }

        public bool Takes(PlacedModel m) =>
            Table.ContainsBase(_s.Size, m) && InZone(m) && (_edge is not { } edge || Table.EdgeHoldsBase(_s.Size, m, edge))
            && _standing.All(o => Distance.EdgeToEdge(m, o) > Gap / 2)
            && Levels.Supported(Rested(m), _s.Volumes)
            && _blocked.All(v => Distance.EdgeToEdge(m, v) > 1e-3)
            && (_away.Count == 0 || Clearance.Breaks(m, _away, _over, [], 0) < 0);

        bool InZone(PlacedModel m) => _shape is null
            || (_reach > 0 ? ZoneStyles.BaseFullyWithin(_shape, _s.Size, m, _reach, _s.Legs) : ZoneStyles.BaseFullyWithin(_shape, _s.Size, m, _s.Legs));

        public void Stand(PlacedModel m) => _standing.Add(m);

        public ModelRelocation Moved(ModelView model, PlacedModel at) => new(model.Id, model.Location,
            new OnTable(Rested(at).Placement));

        /// <summary>On the highest level that holds its whole base.</summary>
        PlacedModel Rested(PlacedModel at) => at with { Placement = at.Placement with { Position = at.Placement.Position with { Z = Levels.StandAt(at, _s.Volumes) } } };
    }
}

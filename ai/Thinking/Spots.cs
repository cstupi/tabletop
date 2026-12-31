using Tabletop.Geometry;

namespace Tabletop.Ai.Thinking;

/// <summary>The places worth weighing for a unit's lead: a coarse grid, and the distances that matter — just inside its own range, just outside what the
/// enemy can reach, on a marker, in cover.</summary>
static class Spots
{
    public const double Grid = 2;
    const double Clear = 0.1;

    public static IReadOnlyList<Point2> For(Battle battle, Force unit, double inches)
    {
        var from = unit.Lead.At;
        var spots = new List<Point2>();
        for (var x = -Math.Floor(inches / Grid) * Grid; x <= inches; x += Grid)
            for (var y = -Math.Floor(inches / Grid) * Grid; y <= inches; y += Grid)
                if (x * x + y * y <= inches * inches) spots.Add(from + new Point2(x, y));
        void Round(Point2 centre, double distance, int bearings, double spread) => About(centre, _ => distance, bearings, spread);
        void About(Point2 centre, Func<Point2, double> distance, int bearings, double spread)
        {
            var toward = from - centre;
            var bearing = Math.Atan2(toward.Y, toward.X);
            for (var i = 0; i < bearings; i++)
            {
                var a = bearing + (bearings == 1 ? 0 : spread * (i / (bearings - 1.0) * 2 - 1));
                var way = new Point2(Math.Cos(a), Math.Sin(a));
                var at = centre + way * distance(way);
                if (at.DistanceTo(from) <= inches) spots.Add(at);
            }
        }
        foreach (var m in battle.Situation.Markers)
        {
            var at = m.Position.Horizontal;
            if (at.DistanceTo(from) <= inches) spots.Add(at);
            if (unit.Lead.Outline is null) Round(at, battle.Situation.MarkerRange + unit.Lead.Radius - Clear, 5, Math.PI / 2);
            else About(at, way => unit.Lead.Stands(way, battle.Situation.MarkerRange - Clear), 5, Math.PI / 2);
        }
        var ranges = unit.Bodies.SelectMany(b => b.Arms).Select(a => a.Range).OfType<double>().Distinct().ToList();
        foreach (var enemy in battle.Theirs)
        {
            foreach (var range in ranges) Round(enemy.Lead.At, range + enemy.Lead.Radius + unit.Lead.Radius - Clear, 3, Math.PI / 6);
            Round(enemy.Lead.At, enemy.Rush + enemy.Radius + unit.Radius + Clear, 3, Math.PI / 6);
            Round(enemy.Lead.At, enemy.Rush + enemy.Lead.Radius + unit.Lead.Radius + Clear, 3, Math.PI / 6);
            if (enemy.Longest > 0) Round(enemy.Lead.At, enemy.Advance + enemy.Longest + enemy.Radius + unit.Radius + Clear, 3, Math.PI / 6);
            if (enemy.Longest > 0) Round(enemy.Lead.At, enemy.Advance + enemy.Longest + enemy.Lead.Radius + unit.Lead.Radius + Clear, 3, Math.PI / 6);
        }
        foreach (var v in battle.Cover)
        {
            var at = v.WorldCentre();
            if (at.DistanceTo(from) <= inches) spots.Add(at);
        }
        var size = battle.Situation.Size;
        spots.RemoveAll(p => p.X < unit.Lead.Radius || p.Y < unit.Lead.Radius || p.X > size.Width - unit.Lead.Radius || p.Y > size.Length - unit.Lead.Radius);
        return spots;
    }
}

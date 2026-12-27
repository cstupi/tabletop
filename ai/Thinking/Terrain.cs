using Tabletop.Geometry;

namespace Tabletop.Ai.Thinking;

/// <summary>The table's ground read off once in one-inch squares, for estimates too many to measure: what blocks a way, what blocks sight, what covers and
/// what slows. Read only in part once the deadline has passed.</summary>
sealed class Terrain
{
    [Flags] enum Square : byte { Open = 0, Wall = 1, Blind = 2, SeeIn = 4, Cover = 8, Slow = 16 }
    readonly Square[] _squares;
    readonly int _width, _length;

    public Terrain(Battle battle, Deadline deadline)
    {
        var s = battle.Situation;
        (_width, _length) = (Math.Max(1, (int)Math.Ceiling(s.Size.Width)), Math.Max(1, (int)Math.Ceiling(s.Size.Length)));
        _squares = new Square[_width * _length];
        if (s.Volumes.Count == 0) return;
        var kinds = s.Volumes.ToDictionary(v => v.Id, v => v.Volume.Declarations);
        for (var y = 0; y < _length && !deadline.Past; y++)
            for (var x = 0; x < _width; x++)
                foreach (var id in Containment.VolumesContaining(Dot(x + 0.5, y + 0.5), s.Volumes))
                {
                    var d = kinds[id];
                    ref var q = ref _squares[y * _width + x];
                    if (d.HasFlag(TerrainDeclarations.Impassable)) q |= Square.Wall;
                    if (d.HasFlag(TerrainDeclarations.BlocksLineOfSight)) q |= d.HasFlag(TerrainDeclarations.SeeInAndOut) ? Square.SeeIn : Square.Blind;
                    if (d.HasFlag(TerrainDeclarations.Cover)) q |= Square.Cover;
                    if (d.HasFlag(TerrainDeclarations.Difficult)) q |= Square.Slow;
                }
    }

    static PlacedModel Dot(double x, double y) => new(new ModelBody(Base.Circle(0.3), 0.5), new Placement(new Point3(x, y, 0), new Yaw(0)));

    Square At(double x, double y) => _squares[Math.Clamp((int)y, 0, _length - 1) * _width + Math.Clamp((int)x, 0, _width - 1)];
    public bool Covers(Point2 at) => (At(at.X, at.Y) & Square.Cover) != 0;
    public bool Open(Point2 at) => at.X > 0 && at.Y > 0 && at.X < _width && at.Y < _length && (At(at.X, at.Y) & Square.Wall) == 0;

    /// <summary>A unit about one point sees one about another: no solid blocker between them, and no wood they both stand outside of.</summary>
    public bool Sees(Point2 from, Point2 to)
    {
        var way = to - from;
        var steps = (int)way.Length;
        var inside = ((At(from.X, from.Y) | At(to.X, to.Y)) & Square.SeeIn) != 0;
        for (var i = 1; i < steps; i++)
        {
            var q = At(from.X + way.X * i / steps, from.Y + way.Y * i / steps);
            if ((q & Square.Blind) != 0 || !inside && (q & Square.SeeIn) != 0) return false;
        }
        return true;
    }

    /// <summary>No wall stands on the straight way.</summary>
    public bool Clear(Point2 from, Point2 to)
    {
        var way = to - from;
        var steps = (int)(way.Length * 1.5);
        for (var i = 1; i <= steps; i++) if ((At(from.X + way.X * i / steps, from.Y + way.Y * i / steps) & Square.Wall) != 0) return false;
        return true;
    }

    /// <summary>How far every square is from a point by a way round the walls, difficult ground counting double.</summary>
    public Way To(Point2 goal, Deadline deadline)
    {
        var far = new float[_squares.Length];
        Array.Fill(far, float.MaxValue);
        var queue = new PriorityQueue<int, float>();
        var start = Math.Clamp((int)goal.Y, 0, _length - 1) * _width + Math.Clamp((int)goal.X, 0, _width - 1);
        far[start] = 0;
        queue.Enqueue(start, 0);
        while (queue.TryDequeue(out var at, out var come))
        {
            if (deadline.Past) break;
            if (come > far[at]) continue;
            var (x, y) = (at % _width, at / _width);
            for (var dy = -1; dy <= 1; dy++)
                for (var dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0 || x + dx < 0 || y + dy < 0 || x + dx >= _width || y + dy >= _length) continue;
                    var next = (y + dy) * _width + x + dx;
                    if ((_squares[next] & Square.Wall) != 0) continue;
                    var cost = come + (dx != 0 && dy != 0 ? 1.414f : 1f) * ((_squares[next] & Square.Slow) != 0 ? 2 : 1);
                    if (cost >= far[next]) continue;
                    far[next] = cost;
                    queue.Enqueue(next, cost);
                }
        }
        return new Way(this, goal, far);
    }

    /// <summary>The ways to one point.</summary>
    public sealed class Way(Terrain ground, Point2 goal, float[] far)
    {
        public Point2 Goal => goal;

        /// <summary>Where a move of so many inches toward the point ends, straight for one that flies.</summary>
        public Point2 Go(Point2 from, double inches, bool flying)
        {
            var straight = goal - from;
            var length = straight.Length;
            if (length <= 1e-6) return from;
            if (flying || length <= 1.5) return length <= inches ? goal : from + straight * (inches / length);
            var (x, y) = ((int)from.X, (int)from.Y);
            var left = inches;
            while (left > 0)
            {
                var (best, bx, by) = (Far(x, y), x, y);
                for (var dy = -1; dy <= 1; dy++)
                    for (var dx = -1; dx <= 1; dx++)
                        if (x + dx >= 0 && y + dy >= 0 && x + dx < ground._width && y + dy < ground._length && Far(x + dx, y + dy) is var f && f < best) (best, bx, by) = (f, x + dx, y + dy);
                if (bx == x && by == y) break;
                left -= Math.Max(1, Far(x, y) == float.MaxValue ? 1 : Far(x, y) - best);
                if (left < -0.5) break;
                (x, y) = (bx, by);
                if (best <= 0) return goal;
            }
            return new Point2(x + 0.5, y + 0.5);
        }

        /// <summary>The way's length from a point.</summary>
        public double From(Point2 at, bool flying) => flying ? at.DistanceTo(goal) : Math.Max(at.DistanceTo(goal), Math.Min(200, Far((int)at.X, (int)at.Y)));

        float Far(int x, int y) => far[Math.Clamp(y, 0, ground._length - 1) * ground._width + Math.Clamp(x, 0, ground._width - 1)];
    }
}

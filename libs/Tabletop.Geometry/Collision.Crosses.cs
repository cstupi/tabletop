namespace Tabletop.Geometry;

public static partial class Collision
{
    /// <summary>
    /// The moving body, swept in a straight line from its placement to `to`, meets another model's body: their true base outlines in plan and
    /// their heights, sampled every <see cref="Step"/> and at the end, the moving body rested at each sample on what is under its base
    /// (<see cref="RestHeight(PlacedModel, IReadOnlyList{WorldVolume})"/> over `volumes`). A body passing above or below another does not cross it.
    /// Given `end`, the height it ends at, over terrain with raised Solids it is judged at the surface nearest its start's height and at the one nearest `end`.
    /// A model whose body it already overlaps at the start is left out, so a body left on another can leave it. Touching is not crossing.
    /// </summary>
    public static bool Crosses(PlacedModel moving, Point2 to, IReadOnlyList<PlacedModel> models, IReadOnlyList<WorldVolume> volumes, double? end = null)
    {
        var levels = end is not null && volumes.Any(v => v.IsRaised());
        var start = moving.BaseOutline();
        var others = models.Where(m => !Overlap.Bases(moving, m)).Select(m => (Outline: m.BaseOutline(), Bottom: m.Bottom(), Top: m.Top())).ToList();
        if (others.Count == 0) return false;
        var d = to - moving.Placement.Position.Horizontal;
        var steps = Sampling.Steps(d.Length, Step);
        for (var k = 1; k <= steps; k++)
        {
            var at = start.Shift(d * ((double)k / steps));
            bool Meets(double bottom) =>
                others.Any(o => Overlap.IntervalsOverlap(bottom, bottom + moving.Body.Height, o.Bottom, o.Top) && Outline.InteriorsIntersect(at, o.Outline));
            if (!levels) { if (Meets(Rest([at], volumes, floors: true))) return true; continue; }
            var there = moving with { Placement = moving.Placement with { Position = new Point3(moving.Placement.Position.X + d.X * k / steps, moving.Placement.Position.Y + d.Y * k / steps, 0) } };
            var open = Surfaces(there, volumes);
            if (Meets(Nearest(open, moving.Bottom())) || Meets(Nearest(open, end!.Value))) return true;
        }
        return false;
    }
}

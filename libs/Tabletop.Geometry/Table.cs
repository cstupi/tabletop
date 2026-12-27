namespace Tabletop.Geometry;

/// <summary>The slab: a rectangle with its corner at the origin, X along Width (0..W), Y along Length (0..L), top face at Z = 0 — the wire frame.</summary>
public static class Table
{
    public static Polygon Bounds(TableSize size) =>
        new([new(0, 0), new(size.Width, 0), new(size.Width, size.Length), new(0, size.Length)]);

    /// <summary>Edge inclusive: 0 ≤ x ≤ width and 0 ≤ y ≤ length — the game server's OnSlab rule. A terrain origin failing this is off the slab (setup phase → Terrain).</summary>
    public static bool ContainsPoint(TableSize size, Point2 p) =>
        p.X >= -Tolerance.Distance && p.X <= size.Width + Tolerance.Distance && p.Y >= -Tolerance.Distance && p.Y <= size.Length + Tolerance.Distance;

    /// <summary>No part of the base off the battlefield (rulebook p.7).</summary>
    public static bool ContainsBase(TableSize size, PlacedModel model) => Outline(size).ContainsOutline(model.BaseOutline());

    /// <summary>The whole base inside a strip of that depth along one edge of the table.</summary>
    public static bool EdgeHoldsBase(TableSize size, PlacedModel model, double reach)
    {
        var (w, l) = (size.Width, size.Length);
        return Strip(0, 0, reach, l) || Strip(w - reach, 0, w, l) || Strip(0, 0, w, reach) || Strip(0, l - reach, w, l);

        bool Strip(double x0, double y0, double x1, double y1) =>
            new PolygonOutline([new(x0, y0), new(x1, y0), new(x1, y1), new(x0, y1)]).ContainsOutline(model.BaseOutline());
    }

    /// <summary>The footprint lies wholly on the slab, edges inclusive.</summary>
    public static bool ContainsVolume(TableSize size, WorldVolume volume) => Outline(size).ContainsOutline(volume.WorldOutline());

    internal static PolygonOutline Outline(TableSize size) => new(Bounds(size).Vertices);

    /// <summary>The longest edge a table may have, in inches: twice the 72" the rulebook's tables use (p.6), so every sweep and grid over
    /// a table stays bounded.</summary>
    public const double MaxEdge = 144;

    /// <summary>
    /// Every outline built from the table size can be built: both edges finite, above zero and at most MaxEdge, and the polygon constructor's own area
    /// test passes on the slab and on every built-in deployment zone's polygons, which are resolved against the size.
    /// </summary>
    public static bool IsValid(TableSize size)
    {
        static bool Positive(double v) => double.IsFinite(v) && v > 0 && v <= MaxEdge;
        return Positive(size.Width) && Positive(size.Length) && PolygonOutline.Builds(Bounds(size).Vertices)
            && ZoneStyles.All.SelectMany(ZoneStyles.ShapesOf).SelectMany(id => ZoneStyles.Resolve(id, size)).All(z => PolygonOutline.Builds(z.Vertices));
    }
}

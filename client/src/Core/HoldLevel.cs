namespace Tabletop.Client.Core;

/// <summary>
/// The level held pieces rest at (held pieces lift over spec → Held: lifted, or at a level). Null is lifted, every pick-up's start. PageDown
/// lowers the held pieces one surface, PageUp raises them one; above the highest open surface under them is lifted again. The surfaces are
/// the lead piece's where it stands (Collision.Surfaces), ascending. A lifted model keeps to a height, `home` (Start: the one it was picked up at), and steps from
/// the surface nearest it; a lifted terrain piece has none and steps down onto the highest.
/// </summary>
public static class HoldLevel
{
    const double Tolerance = 1e-6;

    /// <summary>The height a model picked up at `z` keeps to while lifted.</summary>
    public static double? Start(double z) => z;

    /// <summary>From lifted, the highest surface, or with a home the highest below the one nearest it; else the highest below the level, or the level when none is.</summary>
    public static double? Lower(double? level, IReadOnlyList<double> surfaces, double? home = null)
    {
        if (surfaces.Count == 0) return level;
        if ((level ?? Nearest(surfaces, home)) is not { } at) return surfaces[^1];
        return surfaces.Where(s => s < at - Tolerance).Select(s => (double?)s).LastOrDefault() ?? at;
    }

    /// <summary>The lowest surface above the level, or for a lifted piece above the one nearest its home; lifted when none is, as a lifted piece with no home stays.</summary>
    public static double? Raise(double? level, IReadOnlyList<double> surfaces, double? home = null) =>
        (level ?? Nearest(surfaces, home)) is { } at ? surfaces.Where(s => s > at + Tolerance).Select(s => (double?)s).FirstOrDefault() : null;

    /// <summary>The surface nearest the height, the higher on a tie.</summary>
    static double? Nearest(IReadOnlyList<double> surfaces, double? home) =>
        home is { } at && surfaces.Count > 0 ? surfaces.OrderBy(s => Math.Abs(s - at)).ThenByDescending(s => s).First() : null;
}

using System.Numerics;
using Tabletop.Geometry;

namespace Tabletop.Management.Content.Assets;

/// <summary>The best guess at the base a miniature stands on, from where its mesh meets the table: the server's copy of the web app's
/// `mesh/fit.ts` and `suggestUnit` (`mesh/size.ts`), for the library backfill. Inches, table frame Z up.</summary>
public static class BaseFit
{
    /// <summary>The web app's BASE_PRESETS (`web/src/lib/units/bases.ts`): every base One Page Rules publishes, and the vehicle hull.</summary>
    public static readonly IReadOnlyList<Base> Presets =
    [
        .. new[] { 25, 32, 40, 50, 60 }.Select(mm => Base.Circle(mm / 25.4)),
        .. new[] { (60, 35), (75, 46), (90, 52), (105, 70), (120, 92), (160, 122) }.Select(p => Base.Oval(p.Item1 / 25.4, p.Item2 / 25.4)),
        Base.Rect(120 / 25.4, 80 / 25.4),
    ];

    /// <summary>How far above its lowest point a mesh still counts as its base: a printed base is about 3 mm thick.</summary>
    public const double Slice = 3 / 25.4;
    private const double MinMm = 2, MaxMm = 1000, TypicalMm = 32;
    private static readonly double[] Units = [1 / 25.4, 10 / 25.4];   // mm, cm

    public sealed record Fitted(Base Base, double Scale, double Height);

    /// <summary>The guess for a mesh stored at this scale and orientation: the scale (a miniature-sized one when the stored scale makes it
    /// implausible), the base nearest its footprint, and its height.</summary>
    public static Fitted Fit(IReadOnlyList<Vector3> positions, (double Scale, double Pitch, double Yaw, double Roll) p)
    {
        var largest = Largest(positions);
        var scale = PlausibleScale(largest, p.Scale) ?? p.Scale;
        var f = Footprint(positions, p with { Scale = scale });
        return new Fitted(NearestBase(f.Width, f.Length), scale, f.Height);
    }

    /// <summary>When the mesh's largest mesh-space extent at `scale` is no miniature's (2 mm to 1 m), the mm or cm scale that makes it one,
    /// nearest a 32 mm miniature; null when `scale` is plausible or nothing is.</summary>
    public static double? PlausibleScale(double largest, double scale)
    {
        static bool Plausible(double mm) => mm >= MinMm && mm <= MaxMm;
        if (Plausible(largest * scale * 25.4)) return null;
        var fits = Units.Where(u => Plausible(largest * u * 25.4)).ToList();
        return fits.Count == 0 ? null : fits.MinBy(u => Math.Abs(Math.Log(largest * u * 25.4 / TypicalMm)));
    }

    /// <summary>The table-frame extent of the mesh's lowest Slice, and its full height.</summary>
    public static (double Width, double Length, double Height) Footprint(IReadOnlyList<Vector3> positions, (double Scale, double Pitch, double Yaw, double Roll) p)
    {
        if (positions.Count == 0) return (0, 0, 0);
        var world = positions.Select(v => ToWorld(v, p)).ToList();
        double low = world.Min(w => w.Z), high = world.Max(w => w.Z);
        var bottom = world.Where(w => w.Z <= low + Slice).ToList();
        return (bottom.Max(w => w.X) - bottom.Min(w => w.X), bottom.Max(w => w.Y) - bottom.Min(w => w.Y), high - low);
    }

    /// <summary>The preset closest in proportion to a footprint, longer side against longer side. A footprint over 60 mm long that no preset
    /// matches within 15% on both sides is a model without a base (a vehicle's hull): a rectangle of its own size, to the millimetre.</summary>
    public static Base NearestBase(double width, double length)
    {
        double lng = Math.Max(Math.Max(width, length), 1e-6), sht = Math.Max(Math.Min(width, length), 1e-6);
        var best = Presets.MinBy(b => Math.Abs(Math.Log(lng / b.A)) + Math.Abs(Math.Log(sht / b.B)))!;
        var worst = Math.Max(Math.Abs(lng / best.A - 1), Math.Abs(sht / best.B - 1));
        return lng * 25.4 > HullMinLengthMm && worst > HullTolerance ? Base.Rect(Math.Round(lng * 25.4) / 25.4, Math.Round(sht * 25.4) / 25.4) : best;
    }
    private const double HullMinLengthMm = 60, HullTolerance = 0.15;

    /// <summary>The web app's `toWorld`: pitch about X, then roll about Y, then yaw about Z (degrees), then scale.</summary>
    public static (double X, double Y, double Z) ToWorld(Vector3 v, (double Scale, double Pitch, double Yaw, double Roll) p)
    {
        static double R(double d) => d * Math.PI / 180;
        double cp = Math.Cos(R(p.Pitch)), sp = Math.Sin(R(p.Pitch)), cr = Math.Cos(R(p.Roll)), sr = Math.Sin(R(p.Roll)), cy = Math.Cos(R(p.Yaw)), sy = Math.Sin(R(p.Yaw));
        double x = v.X, y = v.Y * cp - v.Z * sp, z = v.Y * sp + v.Z * cp;
        (x, z) = (x * cr + z * sr, -x * sr + z * cr);
        (x, y) = (x * cy - y * sy, x * sy + y * cy);
        return (x * p.Scale, y * p.Scale, z * p.Scale);
    }

    private static double Largest(IReadOnlyList<Vector3> ps) => ps.Count == 0 ? 0 :
        Math.Max(ps.Max(v => v.X) - ps.Min(v => v.X), Math.Max(ps.Max(v => v.Y) - ps.Min(v => v.Y), ps.Max(v => v.Z) - ps.Min(v => v.Z)));
}

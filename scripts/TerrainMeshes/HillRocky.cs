using System.Numerics;
using static Tabletop.TerrainMeshes.Paint;

namespace Tabletop.TerrainMeshes;

/// <summary>The round hill's rocky look, over the same plateau as <see cref="Hill"/> (flat at y = 1 inside <see cref="Hill.Top"/>): two tall broken cliffs in place of three
/// low terraces, their line running in and out in buttresses, with grassy gullies up between them, bare rock along the brink, crags standing off the foot and
/// screes under them. Authored in inches at 8" × 2" and divided into the unit box.</summary>
public static class HillRocky
{
    const int Seed = 17;
    static readonly Vector3 Inches = new(8, 2, 8);
    const float Radius = 4;

    static float Around(float t, float turns, int salt) => Noise(MathF.Cos(t) * turns + salt * 3.1f, MathF.Sin(t) * turns + salt, salt, Seed);

    static float TopEdge(float t) => Hill.Top - 0.045f * Around(t, 3.2f, 1);
    /// <summary>1 where the cliffs stand, 0 up a gully.</summary>
    static float Cliff(float t) => Smooth(0.27f, 0.4f, Around(t, 1.9f, 2));
    /// <summary>The upper cliff's foot, the ledge's height there, and the lower cliff's foot, as fractions of the footprint and the height.</summary>
    static float Upper(float t) => 0.83f + 0.1f * (Around(t, 4.2f, 3) - 0.5f);
    static float Ledge(float t) => 0.5f + 0.3f * (Around(t, 1.4f, 4) - 0.5f);
    static float Lower(float t) => 0.93f + 0.1f * (Around(t, 3.6f, 5) - 0.5f);

    /// <summary>The turf's height at a fraction of the way out: behind the cliffs' faces it drops out of sight, and up a gully it runs down evenly.</summary>
    static float Height(float t, float f)
    {
        var (top, upper, ledge, lower) = (TopEdge(t), Upper(t), Ledge(t), Lower(t));
        var s = Math.Clamp((f - top) / (1 - top), 0, 1);
        var gully = 1 - s * (0.6f + 0.4f * s);
        var step = float.Lerp(ledge, ledge - 0.07f, Smooth(upper, lower, f)) * Smooth(lower - 0.07f, lower - 0.095f, f);
        var rocky = float.Lerp(step, 1, Smooth(top + 0.022f, top, f));
        rocky = MathF.Max(rocky, 0.8f * (1 - f));   // the talus, rising to the cliff's foot and on behind it
        var y = float.Lerp(gully, rocky, Cliff(t));
        return Math.Clamp(y + 0.05f * (Fbm(MathF.Cos(t) * f * 10, MathF.Sin(t) * f * 10, 0, Seed + 20) - 0.5f) * MathF.Sin(MathF.PI * s), 0, 0.995f);
    }

    static Vector3 At(float t, float f) => new(Radius * f * MathF.Cos(t), Height(t, f) * Inches.Y, Radius * f * MathF.Sin(t));

    public static Model Build()
    {
        var model = new Model("hill-rocky", round: true);
        var rng = new Random(Seed);
        float U() => (float)rng.NextDouble();
        var pen = new Pen(model[Hill.Stone], Inches);
        Hill.Turf(model, Hill.Circle, Inches, Seed, TopEdge, (t, s) => { var top = TopEdge(t); return Height(t, top + (1 - top) * s); }, q =>
        {
            // Bare rock: along the brink over the cliffs, and in patches on the plateau.
            var (r, t) = (new Vector2(q.X, q.Z).Length() / Radius, MathF.Atan2(q.Z, q.X));
            var patch = Fbm(q.X * 0.9f, q.Z * 0.9f, 3, Seed + 8);
            return MathF.Max(Smooth(0.48f, 0.56f, r + 0.5f * (patch - 0.5f)) * Smooth(0.84f, 0.8f, r) * Cliff(t), Smooth(0.54f, 0.6f, patch));
        });
        // The cliffs. Each face follows its own line, by angle; up a gully it sinks back under the turf.
        void Face(int k, float low, float high, Func<float, float, float> radius) => Crag.Stack(pen, new Crag.Strata
        {
            Outline = t => radius(t, 0) * Radius, Profile = _ => 1, Band = true, Base = low, Height = high, Radii = new(Radius * 0.85f),
            // No joint or chip bites through to the turf standing behind the face.
            Carve = (t, y, r) => MathF.Min(MathF.Max(r / (radius(t, 0) * Radius), 0.955f) * radius(t, Math.Clamp((y - low) / (high - low), 0, 1)), 0.995f) * Radius,
            Layers = 4, Cuts = 34, LayerCuts = 11, Cracks = 18, Chips = 44, ChipScale = 0.05f, CutDepth = 0.19f, Columns = 120, RowStep = 0.16f,
            Lumps = 0.012f, Wobble = 0.022f, Inset = 0.016f, Groove = 0.018f, Lip = 0.008f, Shift = 0.006f, Dip = 0.03f, DipToward = 1 + k, Seed = Seed * 10 + k,
        }, Hill.Rock(k));
        Face(0, 0.75f, 1.975f, (t, h) => float.Lerp(Upper(t) + 0.035f, TopEdge(t) + 0.07f, MathF.Pow(h, 1.3f)) - 0.13f * (1 - Cliff(t)));
        Face(1, -0.05f, 1.02f, (t, h) => float.Lerp(Lower(t) + 0.03f, Lower(t) - 0.02f, h) - 0.2f * (1 - Cliff(t)));
        // Crags standing off the cliffs, each lower than the ledge behind it or against the upper face.
        foreach (var (t, f, height, size) in new[] { (0.3f, 0.87f, 1.0f, 0.62f), (1.0f, 0.86f, 1.5f, 0.5f), (1.75f, 0.85f, 1.25f, 0.7f), (2.75f, 0.87f, 0.9f, 0.58f), (3.6f, 0.85f, 1.6f, 0.6f), (4.55f, 0.87f, 1.15f, 0.66f), (5.4f, 0.86f, 1.55f, 0.55f) })
            Crag.Stack(pen, new Crag.Strata
            {
                Centre = new(Radius * f * MathF.Cos(t), Radius * f * MathF.Sin(t)), Base = -0.3f, Height = height, Radii = new(size * 1.25f, size * 0.72f), Yaw = MathF.PI / 2 - t + 0.6f * (U() - 0.5f), Pitch = 0.2f * (U() - 0.5f), Roll = 0.24f * (U() - 0.5f),
                Layers = 3, Cuts = 6, Cracks = 2, Chips = 6, Columns = 36, RowStep = 0.15f, Taper = 0.3f, Seed = (int)(t * 100),
            }, Hill.Rock((int)(t * 10)));
        Vector4 Loose(Vector3 p, Vector3 _) => Hill.Loose(p, Seed);
        for (var k = 0; k < 16; k++)
        {
            var (t, size) = (MathF.Tau * (k + 0.7f * U()) / 16, 0.2f + 0.26f * U());
            Crag.Chunk(pen, rng, At(t, U() < 0.5f ? 0.93f : 0.83f) + Vector3.UnitY * size * 0.2f, new(size * 1.3f, size * 0.85f, size), U() * 6, 0.2f, 0.1f, Loose, 14);
        }
        // Screes: under the lower cliff, and down the gullies.
        Crag.Scree(pen, rng, 230, r =>
        {
            var t = (float)r.NextDouble() * MathF.Tau; var f = (float)r.NextDouble() < 0.6 ? 0.9f + 0.08f * (float)r.NextDouble() : 0.74f + 0.2f * (float)r.NextDouble();
            return (At(t, f), 0.05f + 0.17f * MathF.Pow((float)r.NextDouble(), 2.2f));
        }, Loose);
        Crag.Tufts(model[Hill.Grass], Inches, rng, 110, r => At((float)r.NextDouble() * MathF.Tau, 0.72f + 0.25f * (float)r.NextDouble()), 0.22f, Rgb(0.3f, 0.38f, 0.15f), Rgb(0.66f, 0.66f, 0.36f));
        return model;
    }
}

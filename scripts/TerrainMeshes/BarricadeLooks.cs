using System.Numerics;
using static Tabletop.TerrainMeshes.Paint;

namespace Tabletop.TerrainMeshes;

/// <summary>The barricade's other looks, each on the same strip of churned dirt (3" × 1", 1" high, Solid) and up to its top from end to end: <see cref="Scrap"/>
/// (plates, tyres and drums) and <see cref="Crates"/> (crates, barrels and sacks).</summary>
public static class BarricadeLooks
{
    static Model Strip(string name, Random rng)
    {
        var model = new Model(name, round: false, new Vector3(3, 1, 1));
        Barricade.Footing(model, rng);
        return model;
    }

    /// <summary>Scrap: a wall of dented and corrugated plate propped on girders, drums and stacked tyres piled against both its sides.</summary>
    public static Model Scrap()
    {
        var rng = new Random(471);
        var model = Strip("barricade-scrap", rng);
        // The plates, overlapping along the middle, each leaning its own way.
        foreach (var (x, z, w, h, yaw, lean, paint, flutes) in new[]
        {
            (-1.02f, -0.02f, 0.86f, 0.92f, 0.06f, 0.06f, Rgb(0.42f, 0.3f, 0.2f), 6), (-0.36f, 0.03f, 0.74f, 0.8f, -0.07f, -0.05f, Rgb(0.3f, 0.38f, 0.4f), 0),
            (0.32f, -0.02f, 0.84f, 0.98f, 0.05f, 0.05f, Rgb(0.6f, 0.45f, 0.16f), 0), (1.0f, 0.03f, 0.9f, 0.86f, -0.05f, -0.06f, Rgb(0.4f, 0.4f, 0.38f), 6),
        })
        {
            var turn = Masonry.Turn(yaw, lean, 0.05f * ((float)rng.NextDouble() - 0.5f));
            OrkTimber.Sheet(model, rng, new(new(x, h / 2 + 0.015f, z), Vector3.TransformNormal(Vector3.UnitX, turn), Vector3.TransformNormal(Vector3.UnitY, turn)), w, h, paint, 0.03f, flutes, ragged: 0.05f);
        }
        // Girders driven in behind and before the plates, two of them to the full height.
        Vector4 Metal(Vector3 p) => Mix(OrkTimber.Iron, OrkTimber.Rust, Smooth(0.4f, 0.62f, Fbm(p * 7, 473)));
        foreach (var (a, b) in new[] { (new Vector3(-0.68f, 0, -0.12f), new Vector3(-0.66f, 1.02f, -0.1f)), (new Vector3(0.7f, 0, -0.13f), new Vector3(0.68f, 1.02f, -0.1f)), (new Vector3(-0.02f, 0, 0.14f), new Vector3(0.0f, 0.93f, 0.12f)),
            (new Vector3(1.38f, 0, 0.36f), new Vector3(1.3f, 0.84f, 0.09f)), (new Vector3(-1.4f, 0, -0.4f), new Vector3(-1.36f, 0.86f, -0.08f)) })
            Masonry.Girder(model[Barricade.Steel], a, b, 0.09f, 0.1f, Metal);
        void Tyres(float x, float z, int count, float radius = 0.235f)
        {
            for (var k = 0; k < count; k++)
                Salvage.Tyre(model, rng, new(x + 0.05f * ((float)rng.NextDouble() - 0.5f), 0.035f + 0.148f * k, z + 0.03f * ((float)rng.NextDouble() - 0.5f)), new(0.05f * ((float)rng.NextDouble() - 0.5f), 1, 0), radius, 0.15f);
        }
        void Drum(float x, float z, Vector4 paint) => Salvage.Drum(model, rng, new(x, 0.03f, z), new(0.04f * ((float)rng.NextDouble() - 0.5f), 1, 0.02f), 0.18f, 0.6f, paint);
        var (olive, red, blue) = (Rgb(0.33f, 0.36f, 0.22f), Rgb(0.5f, 0.17f, 0.11f), Rgb(0.2f, 0.3f, 0.38f));
        // The front: tyres four high, two drums, one drum fallen, a tyre leaning on it.
        Tyres(-1.2f, 0.25f, 4); Drum(-0.74f, 0.28f, red); Drum(-0.35f, 0.29f, olive);
        Salvage.Drum(model, rng, new(0.32f, 0.21f, 0.3f), new(1, 0.02f, 0.05f), 0.18f, 0.6f, blue);
        Salvage.Tyre(model, rng, new(0.13f, 0.24f, 0.2f), new(-0.3f, 0.12f, 1), 0.235f, 0.15f);
        Tyres(1.2f, 0.25f, 2);
        // The back.
        Drum(1.2f, -0.27f, olive); Drum(0.4f, -0.29f, red); Tyres(-0.33f, -0.26f, 3); Drum(-1.06f, -0.28f, blue);
        Salvage.Tyre(model, rng, new(0.83f, 0.25f, -0.2f), new(0.2f, 0.25f, -1), 0.235f, 0.15f);
        // Pipes laid across the top of the plates, and scrap underfoot.
        foreach (var (a, b) in new[] { (new Vector3(-1.42f, 0.8f, 0.09f), new Vector3(-0.1f, 0.74f, 0.13f)), (new Vector3(0.1f, 0.62f, -0.12f), new Vector3(1.44f, 0.72f, -0.11f)) })
            Shapes.Limb(model[Barricade.Steel], a, b, 0.032f, 1, 8, Metal);
        for (var k = 0; k < 16; k++)
        {
            float R() => (float)rng.NextDouble();
            Masonry.Block(model[Barricade.Steel], new(-1.4f + 2.8f * R(), 0.06f, (R() < 0.5f ? -1 : 1) * (0.3f + 0.15f * R())), new(0.09f + 0.1f * R(), 0.02f, 0.06f + 0.05f * R()), Masonry.Turn(R() * 6, 0.5f * (R() - 0.5f), 0.5f * (R() - 0.5f)), 0.004f, Metal);
        }
        return model;
    }

    /// <summary>Crates: packing crates two high, barrels standing and lying between them, sacks filling the gaps and laid over the top.</summary>
    public static Model Crates()
    {
        var rng = new Random(481);
        var model = Strip("barricade-crates", rng);
        const float floor = 0.03f;
        void Crate(float x, float y, float z, float w, float h, float d, float yaw, float light = 1.1f) => Salvage.Crate(model, rng, new(x, y, z), new(w, h, d), yaw, light);
        void Sack(float x, float y, float z, float yaw, float size = 1) => Sandbags.Lay(model[Sandbags.Bag], rng, new(x, y, z), yaw, new Vector3(0.2f, 0.085f, 0.135f) * size);
        Crate(-1.13f, floor, 0.02f, 0.62f, 0.52f, 0.68f, 0.07f); Crate(-1.17f, floor + 0.52f, -0.02f, 0.46f, 0.45f, 0.5f, -0.16f, 1.25f);
        Crate(-0.47f, floor, -0.13f, 0.56f, 0.6f, 0.52f, -0.06f, 1.2f);
        Crate(0.56f, floor, 0.0f, 0.68f, 0.56f, 0.72f, -0.05f); Crate(0.6f, floor + 0.56f, 0.06f, 0.44f, 0.41f, 0.44f, 0.3f, 1.25f);
        Crate(1.2f, floor, -0.2f, 0.46f, 0.44f, 0.44f, 0.12f, 1.2f);
        Salvage.Barrel(model, rng, new(0.03f, floor, 0.24f), Vector3.UnitY, 0.21f, 0.64f);
        Salvage.Barrel(model, rng, new(0.02f, floor, -0.25f), new(0.03f, 1, 0), 0.21f, 0.64f);
        Salvage.Barrel(model, rng, new(0.97f, floor + 0.17f, 0.31f), new(1, 0, -0.08f), 0.17f, 0.48f);
        // Sacks: before the second crate, over it, on the barrels, and at the far end.
        foreach (var (x, y, z, yaw) in new[] { (-0.62f, floor, 0.31f, 0.1f), (-0.3f, floor, 0.33f, -0.15f), (-0.47f, floor + 0.15f, 0.29f, 0.05f), (-0.6f, floor + 0.6f, -0.12f, 1.4f), (-0.34f, floor + 0.6f, -0.14f, 1.7f), (-0.47f, floor + 0.75f, -0.13f, 0.12f),
            (0.03f, floor + 0.64f, 0.12f, 1.45f), (0.03f, floor + 0.64f, -0.2f, 0.2f), (1.19f, floor + 0.44f, -0.2f, 0.15f), (1.16f, floor + 0.59f, -0.19f, 1.2f), (1.3f, floor + 0.3f, 0.3f, 1.5f), (-0.75f, floor + 0.0f, -0.4f, 0.05f) })
            Sack(x, y, z, yaw);
        // A rope over the tall stack, and a crowbar and a plank left lying.
        var rope = Rgb(0.44f, 0.36f, 0.23f);
        Shapes.Chain(model[OrkTimber.Rope], [new(-1.06f, 0.05f, 0.42f), new(-1.08f, 0.57f, 0.39f), new(-1.1f, 0.62f, 0.27f), new(-1.12f, 0.985f, 0.25f), new(-1.18f, 0.99f, -0.27f), new(-1.17f, 0.58f, -0.31f), new(-1.17f, 0.1f, -0.4f)], 0.018f, 0.018f, 6, p => Shade(rope, 0.8f + 0.4f * Noise(p.X * 40, p.Y * 40, p.Z * 40, 3)));
        Timber.Plank(model[Timber.Wood], rng, new(0.3f, 0.075f, 0.44f), new(0.95f, 0.08f, 0.46f), Vector3.UnitY, 0.09f, 0.03f, Timber.Tone(rng), 0.05f);
        return model;
    }
}

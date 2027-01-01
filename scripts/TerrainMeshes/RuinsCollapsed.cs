using System.Numerics;
using static Tabletop.TerrainMeshes.Paint;
using static Tabletop.TerrainMeshes.Ruins;
using static Tabletop.TerrainMeshes.RuinPieces;

namespace Tabletop.TerrainMeshes;

/// <summary>The ruins' collapsed look, authored like <see cref="Ruins"/> at 6" × 6" × 4" and fitted into the unit box: one gable end still standing to 4" on the right with
/// a tall window in it, a cross wall out of it, and everything else down: the left wall lying in one piece on its rubble, the roof's beams fallen from the
/// gable to the floor, the back and front walls broken to stumps. The floor is at ground level (an Area).</summary>
public static class RuinsCollapsed
{
    public static Model Build() => Masonry.Unit(Author());

    static Model Author()
    {
        const int seed = 91;
        var model = new Model("ruins-collapsed", round: false, new Vector3(W, H, W));
        var c = new Ctx(model, new Random(seed), overgrown: false);
        FloorTiles(c, keep: p => Vector2.Distance(p, new(-1.6f, 0.5f)) > 0.75f);
        // The gable, along z on the right, its window's point under the peak.
        Ruins.Wall(c, new(2.7f, -2.9f), new(0, 1), 5.8f,
            s => s < 0.7f ? 1.5f + 0.5f * s + Jag(s, 1, 0.3f, seed) : s < 4.2f ? MathF.Min(3.98f, 4.25f - 1.0f * MathF.Abs(s - 2.35f)) + 0.6f * MathF.Min(0, Jag(s, 2, 0.35f, seed)) : 2.4f - 2.6f * (s - 4.2f) is var y && y > 0.65f ? y : 0.65f + Jag(s, 3, 0.35f, seed),
            [new(2.35f, 0.5f, 0.75f, 1.75f), new(2.35f, 0.2f, 3.0f, 3.2f), new(0.95f, 0.26f, 0.75f, 1.15f), new(3.75f, 0.26f, 0.75f, 1.15f)], corners: false);
        Pilaster(c, new(2.7f, -1.35f), 2.95f, along: false);
        Pilaster(c, new(2.7f, 0.3f), 2.85f, along: false);
        // The cross wall, running in from the gable past a doorway.
        Ruins.Wall(c, new(2.5f, 0.45f), new(-1, 0), 2.7f, s => s < 1.7f ? 2.35f - 0.35f * s + Jag(s, 4, 0.4f, seed) : 1.7f - 1.1f * (s - 1.7f) + Jag(s, 5, 0.3f, seed), [new(1.15f, 0.36f, 0, 0.95f)], corners: false);
        // Stumps: the back-left corner, and a run along the front.
        Ruins.Wall(c, new(-2.95f, -2.7f), new(1, 0), 3.4f, s => 1.75f - 0.55f * s + Jag(s, 6, 0.4f, seed), [new(1.0f, 0.28f, 0.55f, 0.85f)], corners: false);
        Ruins.Wall(c, new(-2.7f, -2.45f), new(0, 1), 1.7f, s => 1.55f - 0.6f * s + Jag(s, 7, 0.4f, seed), [], corners: false);
        Ruins.Wall(c, new(2.45f, 2.7f), new(-1, 0), 4.6f, s => 0.62f + 0.35f * MathF.Sin(s * 1.9f) + Jag(s, 8, 0.3f, seed), [], corners: false);
        Pilaster(c, new(-2.7f, -2.7f), 2.1f);
        Pilaster(c, new(2.7f, 2.7f), 1.05f);
        // The left wall, fallen inward in one piece: laid upright on its own, then tipped over onto the heap under it.
        Heap(c, new(-1.5f, 0.55f), new(1.05f, 1.15f), 0.42f, 46, 0.1f);
        var down = new Ctx(new Model("fallen-wall", round: false, new Vector3(20, 20, 20)), c.Rng, overgrown: false);
        Ruins.Wall(down, new(-1.35f, 0), new(1, 0), 2.7f, s => 2.35f - 0.3f * MathF.Abs(s - 1.2f) + Jag(s, 9, 0.45f, seed), [new(0.75f, 0.28f, 0.75f, 1.2f), new(1.95f, 0.28f, 0.75f, 1.2f)], corners: false);
        Masonry.Lay(down.Model, model, Matrix4x4.CreateTranslation(0, -0.2f, 0) * Matrix4x4.CreateRotationX(MathF.PI / 2 - 0.2f) * Matrix4x4.CreateRotationY(MathF.PI / 2 + 0.12f) * Matrix4x4.CreateTranslation(-2.5f, 0.3f, 0.6f));
        Heap(c, new(-0.2f, 0.9f), new(0.4f, 0.8f), 0.32f, 22, 0.2f);
        // The roof: charred beams down from the gable's shoulders to the floor, one across them, and the floor's girder.
        foreach (var (a, b) in new[]
        {
            (new Vector3(2.5f, 2.7f, -1.7f), new Vector3(-0.3f, 0.12f, -1.3f)), (new Vector3(2.5f, 3.35f, -1.05f), new Vector3(0.15f, 0.12f, -0.35f)),
            (new Vector3(1.55f, 1.95f, -1.95f), new Vector3(1.1f, 1.45f, -0.2f)), (new Vector3(2.5f, 1.9f, 1.55f), new Vector3(0.75f, 0.1f, 2.0f)),
        })
        {
            var along = Vector3.Normalize(b - a);
            Timber.Beam(model[Timber.Wood], c.Rng, a, b, Vector3.Normalize(Vector3.UnitY - along * along.Y), 0.17f, 0.2f, Mix(Timber.Tone(c.Rng, 0.75f), Rgb(0.14f, 0.12f, 0.11f), 0.55f), 0.12f);
        }
        Masonry.Girder(model[Iron], new(-0.9f, 0.12f, -1.95f), new(1.35f, 0.42f, -0.75f), 0.15f, 0.18f, IronPaint, 0.3f);
        // Rubble: at the gable's foot inside, under the cross wall's end, along the front.
        Heap(c, new(1.75f, -1.35f), new(0.7f, 0.85f), 0.5f, 42, 0.1f);
        Heap(c, new(-0.35f, -2.2f), new(0.75f, 0.45f), 0.38f, 26);
        Heap(c, new(1.8f, 2.05f), new(0.75f, 0.5f), 0.42f, 30, 0.2f);
        Heap(c, new(-2.2f, 2.25f), new(0.55f, 0.5f), 0.36f, 24, 0.5f);
        Fallen(c, new(0.6f, 0.42f), 0.14f, Matrix4x4.CreateRotationZ(0.4f) * Matrix4x4.CreateRotationY(-0.5f) * Matrix4x4.CreateTranslation(1.5f, 0.55f, 1.75f), 2);
        Loose(c, 20, new(-2.3f, -1.8f), new(2.3f, 2.3f));
        return model;
    }
}

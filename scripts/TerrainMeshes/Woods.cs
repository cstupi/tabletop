using System.Numerics;
using static Tabletop.TerrainMeshes.Paint;

namespace Tabletop.TerrainMeshes;

public enum Species { Broadleaf, Conifer, Birch, Dead, Snag, Cactus }

/// <summary>A tree of a wood: where it stands, its species and height; <paramref name="Radius"/> is a conifer's reach at the foot of its
/// crown and <paramref name="Start"/> how far up the trunk that is.</summary>
public sealed record Tree(Vector2 At, Species Species, float Height, float Radius = 1.3f, float Start = 0.16f);

/// <summary>A wood on a flocked area base (authored in inches at 6" across and 6" high, drawn in the unit box): trees spaced so models
/// stand between them, over undergrowth, stones, a fallen log and litter. Round. Each look is a <see cref="Look"/>, grown by the same
/// <see cref="Grow"/>: broadleaves and conifers, all pines, autumn broadleaves, dead trees, birches and cacti.</summary>
public static class Woods
{
    public static readonly Material Floor = new("forest-floor", 0.95f), Bark = new("bark", 0.9f), Leaves = new("leaves", 0.8f, DoubleSided: true),
        Needles = new("needles", 0.85f, DoubleSided: true), Fern = new("fern", 0.85f, DoubleSided: true), Stone = new("stone", 0.85f);

    /// <summary>What a wood is made of. <paramref name="Fine"/> gives the first look its denser foliage and base; the others spend about
    /// half the triangles.</summary>
    public sealed record Look(string Name, int Seed, Soil Soil, Tree[] Trees, Vector4 BarkDark, Vector4 BarkLight, Vector4[][] Canopies, Vector4 Yellow, Vector4 Dark,
        Vector4 GrassFoot, Vector4 GrassTip, Vector4[] Fallen, Vector2 LogFrom, Vector2 LogTo, Vector4 Moss,
        int Ferns = 9, int Bushes = 7, int Tufts = 140, int Stones = 14, int Litter = 200, float LitterSize = 0.09f, bool Fine = false);

    static readonly Vector4 Umber = Rgb(0.32f, 0.25f, 0.19f), Ash = Rgb(0.44f, 0.4f, 0.35f);

    public static readonly Look Mixed = new("woods", 21,
        new(Rgb(0.29f, 0.22f, 0.15f), Rgb(0.3f, 0.4f, 0.17f), Rgb(0.5f, 0.46f, 0.26f), Rgb(0.42f, 0.3f, 0.17f), Rgb(0.26f, 0.2f, 0.14f)),
        [
            new(new(-1.15f, -1.0f), Species.Broadleaf, 5.7f), new(new(1.35f, -1.05f), Species.Conifer, 5.9f, 1.3f + 0.12f), new(new(0.75f, 1.3f), Species.Broadleaf, 5.0f),
            new(new(-1.55f, 1.35f), Species.Conifer, 4.6f), new(new(-0.1f, 0.15f), Species.Broadleaf, 3.2f),
        ],
        Umber, Ash,
        [
            [Rgb(0.25f, 0.4f, 0.14f), Rgb(0.31f, 0.46f, 0.16f), Rgb(0.2f, 0.35f, 0.13f)],
            [Rgb(0.35f, 0.47f, 0.15f), Rgb(0.42f, 0.5f, 0.17f), Rgb(0.29f, 0.42f, 0.14f)],
            [Rgb(0.22f, 0.37f, 0.17f), Rgb(0.27f, 0.43f, 0.2f), Rgb(0.18f, 0.31f, 0.15f)],
            [Rgb(0.4f, 0.45f, 0.15f), Rgb(0.47f, 0.48f, 0.16f), Rgb(0.33f, 0.4f, 0.14f)],
        ],
        Rgb(0.56f, 0.52f, 0.2f), Rgb(0.13f, 0.22f, 0.09f), Rgb(0.32f, 0.38f, 0.16f), Rgb(0.62f, 0.6f, 0.32f),
        [Rgb(0.5f, 0.3f, 0.13f), Rgb(0.58f, 0.45f, 0.16f), Rgb(0.38f, 0.26f, 0.15f), Rgb(0.62f, 0.52f, 0.22f), Rgb(0.45f, 0.4f, 0.2f)],
        new(0.95f, 1.75f), new(2.35f, -0.05f), Rgb(0.32f, 0.4f, 0.17f), Fine: true);

    /// <summary>Seven conifers, the tall ones bare-trunked under a high crown, on a floor of rust-brown needles.</summary>
    public static readonly Look Pine = new("woods-pine", 41,
        new(Rgb(0.33f, 0.21f, 0.12f), Rgb(0.42f, 0.27f, 0.14f), Rgb(0.5f, 0.35f, 0.18f), Rgb(0.27f, 0.32f, 0.15f), Rgb(0.24f, 0.17f, 0.11f)),
        [
            new(new(0.25f, -0.2f), Species.Conifer, 5.9f, 1.15f, 0.45f), new(new(2.0f, 0.55f), Species.Conifer, 5.1f, 0.95f, 0.3f), new(new(0.75f, 1.75f), Species.Conifer, 3.5f, 1.0f, 0.14f),
            new(new(-1.0f, 1.35f), Species.Conifer, 5.6f, 1.05f, 0.5f), new(new(-2.05f, -0.1f), Species.Conifer, 4.3f, 0.95f, 0.2f), new(new(-1.15f, -1.65f), Species.Conifer, 5.3f, 1.05f, 0.4f),
            new(new(0.9f, -1.95f), Species.Conifer, 2.7f, 0.85f, 0.12f),
        ],
        Rgb(0.34f, 0.21f, 0.14f), Rgb(0.54f, 0.35f, 0.22f), [[Rgb(0.2f, 0.32f, 0.15f), Rgb(0.26f, 0.38f, 0.17f)]],
        Rgb(0.45f, 0.42f, 0.18f), Rgb(0.12f, 0.2f, 0.1f), Rgb(0.3f, 0.33f, 0.15f), Rgb(0.56f, 0.5f, 0.27f),
        [Rgb(0.55f, 0.33f, 0.15f), Rgb(0.45f, 0.26f, 0.13f), Rgb(0.62f, 0.42f, 0.2f)],
        new(-0.55f, 2.45f), new(-2.3f, 1.1f), Rgb(0.34f, 0.42f, 0.18f), Ferns: 6, Bushes: 0, Tufts: 45, Stones: 16);

    /// <summary>Three spreading broadleaves, one rust, one gold, one orange, and a sapling, over drifts of fallen leaves.</summary>
    public static readonly Look Autumn = new("woods-autumn", 63,
        new(Rgb(0.34f, 0.23f, 0.14f), Rgb(0.52f, 0.31f, 0.13f), Rgb(0.6f, 0.46f, 0.18f), Rgb(0.56f, 0.25f, 0.11f), Rgb(0.26f, 0.18f, 0.12f)),
        [
            new(new(1.25f, 0.95f), Species.Broadleaf, 6.2f), new(new(-1.45f, 0.5f), Species.Broadleaf, 5.0f), new(new(0.2f, -1.6f), Species.Broadleaf, 5.3f), new(new(-0.45f, 2.15f), Species.Broadleaf, 2.9f),
        ],
        Rgb(0.26f, 0.2f, 0.16f), Rgb(0.42f, 0.36f, 0.3f),
        [
            [Rgb(0.78f, 0.36f, 0.09f), Rgb(0.86f, 0.46f, 0.12f), Rgb(0.68f, 0.28f, 0.08f)],
            [Rgb(0.84f, 0.62f, 0.14f), Rgb(0.9f, 0.7f, 0.2f), Rgb(0.74f, 0.5f, 0.12f)],
            [Rgb(0.6f, 0.2f, 0.09f), Rgb(0.7f, 0.27f, 0.1f), Rgb(0.5f, 0.15f, 0.08f)],
            [Rgb(0.8f, 0.52f, 0.13f), Rgb(0.7f, 0.58f, 0.18f), Rgb(0.62f, 0.55f, 0.2f)],
        ],
        Rgb(0.92f, 0.74f, 0.26f), Rgb(0.42f, 0.17f, 0.08f), Rgb(0.4f, 0.38f, 0.17f), Rgb(0.68f, 0.58f, 0.28f),
        [Rgb(0.82f, 0.42f, 0.12f), Rgb(0.88f, 0.65f, 0.18f), Rgb(0.64f, 0.22f, 0.1f), Rgb(0.55f, 0.32f, 0.14f), Rgb(0.8f, 0.55f, 0.2f)],
        new(-2.45f, -1.1f), new(-0.95f, -2.35f), Rgb(0.4f, 0.4f, 0.17f), Ferns: 3, Bushes: 4, Tufts: 70, Stones: 10, Litter: 320, LitterSize: 0.13f);

    /// <summary>Bare grey trees with broken limbs, two of them snapped off, on ashen ground.</summary>
    public static readonly Look Dead = new("woods-dead", 85,
        new(Rgb(0.36f, 0.35f, 0.33f), Rgb(0.48f, 0.47f, 0.44f), Rgb(0.58f, 0.55f, 0.48f), Rgb(0.27f, 0.26f, 0.25f), Rgb(0.23f, 0.21f, 0.19f)),
        [
            new(new(-0.95f, -0.85f), Species.Dead, 5.9f), new(new(1.55f, -1.25f), Species.Dead, 4.5f), new(new(1.2f, 1.15f), Species.Dead, 5.3f), new(new(-1.8f, 1.15f), Species.Snag, 2.5f),
            new(new(-0.25f, 2.05f), Species.Snag, 1.3f),
        ],
        Rgb(0.35f, 0.35f, 0.35f), Rgb(0.66f, 0.66f, 0.64f), [[Rgb(0.4f, 0.37f, 0.3f)]],
        Rgb(0.5f, 0.46f, 0.36f), Rgb(0.2f, 0.18f, 0.15f), Rgb(0.36f, 0.33f, 0.26f), Rgb(0.62f, 0.57f, 0.44f),
        [Rgb(0.38f, 0.33f, 0.27f), Rgb(0.48f, 0.43f, 0.35f), Rgb(0.28f, 0.25f, 0.22f)],
        new(-0.35f, -2.6f), new(0.25f, 0.1f), Rgb(0.45f, 0.46f, 0.36f), Ferns: 0, Bushes: 0, Tufts: 90, Stones: 24, Litter: 90);

    /// <summary>Eight slim white trunks under small light crowns, on bright grass.</summary>
    public static readonly Look Birch = new("woods-birch", 107,
        new(Rgb(0.34f, 0.29f, 0.18f), Rgb(0.4f, 0.5f, 0.2f), Rgb(0.58f, 0.56f, 0.28f), Rgb(0.5f, 0.42f, 0.2f), Rgb(0.27f, 0.21f, 0.14f)),
        [
            new(new(-2.0f, -0.9f), Species.Birch, 5.0f), new(new(-0.65f, -1.5f), Species.Birch, 5.8f), new(new(1.0f, -1.9f), Species.Birch, 4.4f), new(new(2.05f, -0.45f), Species.Birch, 5.4f),
            new(new(0.5f, -0.2f), Species.Birch, 5.9f), new(new(1.45f, 1.3f), Species.Birch, 4.7f), new(new(-0.25f, 1.75f), Species.Birch, 5.5f), new(new(-1.45f, 0.55f), Species.Birch, 4.0f),
        ],
        Rgb(0.24f, 0.21f, 0.19f), Rgb(0.42f, 0.36f, 0.31f),
        [
            [Rgb(0.52f, 0.66f, 0.22f), Rgb(0.6f, 0.72f, 0.28f), Rgb(0.44f, 0.58f, 0.19f)],
            [Rgb(0.6f, 0.68f, 0.24f), Rgb(0.68f, 0.74f, 0.3f), Rgb(0.5f, 0.6f, 0.2f)],
        ],
        Rgb(0.8f, 0.74f, 0.28f), Rgb(0.32f, 0.45f, 0.15f), Rgb(0.36f, 0.45f, 0.17f), Rgb(0.68f, 0.7f, 0.34f),
        [Rgb(0.74f, 0.66f, 0.24f), Rgb(0.6f, 0.5f, 0.2f), Rgb(0.8f, 0.76f, 0.4f)],
        new(-2.3f, 1.35f), new(-1.1f, 2.5f), Rgb(0.4f, 0.5f, 0.2f), Ferns: 8, Bushes: 0, Tufts: 140, Stones: 10, Litter: 90, LitterSize: 0.06f);

    /// <summary>Six ribbed cacti, the tall ones with raised arms, on dry sandy ground strewn with stones.</summary>
    public static readonly Look Cactus = new("woods-cactus", 131,
        new(Rgb(0.6f, 0.44f, 0.27f), Rgb(0.68f, 0.52f, 0.33f), Rgb(0.74f, 0.6f, 0.38f), Rgb(0.52f, 0.38f, 0.25f), Rgb(0.42f, 0.3f, 0.19f)),
        [
            new(new(-0.55f, -0.75f), Species.Cactus, 5.95f), new(new(1.55f, 0.35f), Species.Cactus, 4.9f), new(new(-1.6f, 0.95f), Species.Cactus, 4.2f), new(new(0.25f, 1.85f), Species.Cactus, 2.9f),
            new(new(1.35f, -1.75f), Species.Cactus, 3.5f), new(new(-2.1f, -1.15f), Species.Cactus, 2.1f),
        ],
        Rgb(0.45f, 0.38f, 0.28f), Rgb(0.68f, 0.6f, 0.47f), [[Rgb(0.5f, 0.5f, 0.26f), Rgb(0.58f, 0.55f, 0.3f), Rgb(0.44f, 0.45f, 0.22f)]],
        Rgb(0.7f, 0.62f, 0.32f), Rgb(0.34f, 0.35f, 0.17f), Rgb(0.52f, 0.44f, 0.24f), Rgb(0.78f, 0.69f, 0.42f),
        [Rgb(0.6f, 0.47f, 0.29f), Rgb(0.7f, 0.58f, 0.37f), Rgb(0.45f, 0.35f, 0.23f)],
        new(-0.5f, 2.6f), new(-1.9f, 2.0f), Rgb(0.6f, 0.53f, 0.4f), Ferns: 0, Bushes: 7, Tufts: 70, Stones: 30, Litter: 60);

    public static Model Build() => Grow(Mixed);
    public static Model BuildPine() => Grow(Pine);
    public static Model BuildAutumn() => Grow(Autumn);
    public static Model BuildDead() => Grow(Dead);
    public static Model BuildBirch() => Grow(Birch);
    public static Model BuildCactus() => Grow(Cactus);

    static Model Grow(Look look)
    {
        var stand = look.Fine ? new Stand(new Model(look.Name, round: true), look.Seed, look.Soil, 16, 64) : new Stand(new Model(look.Name, round: true), look.Seed, look.Soil);
        stand.BarkTones(look.BarkDark, look.BarkLight);
        stand.Trunks.AddRange(look.Trees.Select(t => t.At));
        for (var k = 0; k < look.Trees.Length; k++) Plant(stand, look, look.Trees[k], k);
        stand.Ferns(look.Ferns, Rgb(0.18f, 0.32f, 0.12f), Rgb(0.4f, 0.56f, 0.2f));
        stand.Bushes(look.Bushes, look.Canopies, look.Yellow, look.Dark);
        stand.Grass(look.Tufts, look.GrassFoot, look.GrassTip);
        stand.Stones(look.Stones, Rgb(0.5f, 0.49f, 0.46f), Rgb(0.42f, 0.46f, 0.26f));
        stand.Litter(look.Litter, look.Fallen, look.LitterSize);
        stand.Log(look.LogFrom, look.LogTo, look.Moss);
        return stand.Model;
    }

    static void Plant(Stand stand, Look look, Tree tree, int k)
    {
        var (at, h, seed) = (tree.At, tree.Height, look.Seed + k * 17);
        var foot = new Vector3(at.X, stand.Ground(at.X, at.Y) - 0.02f, at.Y);
        var greens = look.Canopies[k % look.Canopies.Length];
        Vector4 Leaf(Vector3 p, Random r) => Shade(Foliage.LeafColour(r, greens, look.Yellow, look.Dark), 0.78f + 0.3f * Smooth(foot.Y + h * 0.35f, foot.Y + h, p.Y));
        switch (tree.Species)
        {
            case Species.Conifer when look.Fine:
                Foliage.Conifer(stand.Bark, stand.Needles, stand.Rng, foot, h, tree.Radius, 0.11f, stand.BarkPaint(k * 3), Rgb(0.16f, 0.3f, 0.17f), Rgb(0.32f, 0.48f, 0.24f), stand.Confine, seed, step: 0.24f);
                break;
            case Species.Conifer:
                Foliage.Conifer(stand.Bark, stand.Needles, stand.Rng, foot, h, tree.Radius, 0.12f, stand.BarkPaint(k * 3), Mix(Rgb(0.13f, 0.27f, 0.2f), Rgb(0.18f, 0.29f, 0.14f), k % 3 / 2f), Mix(Rgb(0.4f, 0.58f, 0.4f), Rgb(0.5f, 0.6f, 0.28f), k % 3 / 2f), stand.Confine, seed,
                    tree.Start, step: 0.27f, segments: 3, twigs: false, wide: 1.35f);
                break;
            case Species.Broadleaf when look.Fine:
                Foliage.Broadleaf(stand.Bark, stand.Leaves, stand.Rng, foot, h, 0.15f, stand.BarkPaint(k * 3), Leaf, stand.Confine, seed, depth: 3, clump: 0.38f, leaves: 44, leafSize: 0.13f);
                break;
            case Species.Broadleaf:
                Foliage.Broadleaf(stand.Bark, stand.Leaves, stand.Rng, foot, h, 0.05f + 0.026f * h, stand.BarkPaint(k * 3), Leaf, stand.Confine, seed, depth: 3, clump: 0.09f * h, leaves: 17, leafSize: 0.18f,
                    spread: 0.8f, reach: 0.18f, bole: 0.36f);
                break;
            case Species.Birch: WoodTrees.Birch(stand, foot, h, k, Leaf); break;
            case Species.Dead: WoodTrees.Dead(stand, foot, h, k); break;
            case Species.Cactus: WoodTrees.Cactus(stand, foot, h, k); break;
            case Species.Snag: WoodTrees.Snag(stand, foot, h, k); break;
        }
    }
}

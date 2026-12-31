using Tabletop.Content;
using Tabletop.Geometry;

namespace Tabletop.Content.Tests;

/// <summary>The catalog's pieces with levels (docs/superpowers/specs/2026-12-29-terrain-with-levels-design.md → Pieces): their sizes and
/// volumes, and that a unit of ten 32 mm bases fits where a piece invites it. The ruin's walls are compared with its mesh's in
/// Tabletop.TerrainMeshes.Tests.</summary>
public class LevelPiecesTests
{
    const TerrainDeclarations None = TerrainDeclarations.None, Cover = TerrainDeclarations.Cover, Sight = TerrainDeclarations.BlocksLineOfSight,
        Impassable = TerrainDeclarations.Impassable, Difficult = TerrainDeclarations.Difficult;

    static Volume Solid(double a, double b, double bottom, double top, TerrainDeclarations d, double x = 0, double y = 0) =>
        new(VolumeKind.Solid, Footprint.Rect(a, b), new Point2(x, y), new Yaw(0), bottom, top, d, null);
    static Volume Area(double a, double b, double bottom, double top, TerrainDeclarations d, double x = 0, double y = 0) =>
        Solid(a, b, bottom, top, d, x, y) with { Kind = VolumeKind.Area };

    static readonly Dictionary<string, (string Label, double A, double B, double Top, Volume[] Volumes)> Kit = new()
    {
        ["ork-walkway-short"] = ("Ork Walkway, Short", 3.5, 3.5, 3, [Solid(3.5, 3.5, 2.75, 3, Sight)]),
        ["ork-walkway"] = ("Ork Walkway, Long", 7, 3.5, 3, [Solid(7, 3.5, 2.75, 3, Sight)]),
        ["ork-platform"] = ("Ork Platform", 7, 7, 3, [Solid(7, 7, 2.75, 3, Sight)]),
        ["ork-ramp"] = ("Ork Ramp", 3, 6, 3, [.. Enumerable.Range(0, 12).Select(i => Solid(3, 0.5, 0, 0.25 * (i + 1), None, 0, -2.75 + 0.5 * i))]),
        ["ork-ladder"] = ("Ork Ladder", 1, 0.5, 3, [Area(1, 0.5, 0, 3, None)]),
        ["ork-railing"] = ("Ork Railing", 3.5, 0.25, 0.6, [Area(3.5, 0.25, 0, 0.6, Cover)]),
        ["ork-hut"] = ("Ork Hut", 4, 3, 3, [Solid(4, 3, 0, 3, Impassable | Sight)]),
        ["ork-watchtower"] = ("Ork Watchtower", 4.5, 6.5, 6.6,
        [
            Solid(4.5, 6.5, 2.75, 3, Sight), Solid(4.5, 4.5, 5.75, 6, Sight, 0, 1),
            Area(4.5, 0.25, 6, 6.6, Cover, 0, 3.125), Area(0.25, 4.25, 6, 6.6, Cover, -2.125, 0.875), Area(0.25, 4.25, 6, 6.6, Cover, 2.125, 0.875),
        ]),
        ["ork-palisade"] = ("Ork Palisade", 6, 0.5, 2, [Solid(6, 0.5, 0, 2, Cover | Difficult | Sight)]),
        ["ork-gate"] = ("Ork Gate", 6, 0.5, 4.5, [Solid(0.5, 0.5, 0, 4.5, Impassable | Sight, -2.75), Solid(0.5, 0.5, 0, 4.5, Impassable | Sight, 2.75), Solid(5, 0.5, 3.5, 4.5, Impassable | Sight)]),
    };

    public static TheoryData<string> KitNames => new(Kit.Keys);

    [Theory, MemberData(nameof(KitNames))]
    public void Each_kit_piece_is_in_the_ork_village_with_its_size_and_volumes(string id)
    {
        var (label, a, b, top, volumes) = Kit[id];
        var piece = RepoCatalog.Terrain[id];
        Assert.Equal((label, id, "Ork village"), (piece.Label, piece.Mesh, piece.Group));
        Assert.Equal(new TerrainSize(Footprint.Rect(a, b), top), piece.Size);
        Assert.Equal(volumes, piece.Volumes);
    }

    [Fact]
    public void The_ork_village_holds_only_the_kit() =>
        Assert.Equal(Kit.Keys.Order(), RepoCatalog.Terrain.Values.Where(t => t.Group == "Ork village").Select(t => t.Name).Order());

    static readonly Dictionary<string, (string Label, double A, double B, double Top, TerrainDeclarations Declarations)> Walls = new()
    {
        ["palisade"] = ("Palisade", 6, 0.5, 2, Cover | Difficult | Sight),
        ["palisade-long"] = ("Palisade, Long", 12, 0.5, 2, Cover | Difficult | Sight),
        ["sandbags-long"] = ("Sandbags, Long", 12, 1, 1, Cover | Difficult),
        ["low-wall-long"] = ("Low Wall, Long", 12, 0.5, 1, Cover | Difficult),
    };

    [Fact]
    public void The_fortifications_are_the_palisades_the_bunkers_and_the_long_walls()
    {
        var pieces = RepoCatalog.Terrain.Values.Where(t => t.Group == "Fortifications").ToDictionary(t => t.Name);
        Assert.Equal(Walls.Keys.Concat(["bunker", "bunker-long"]).Order(), pieces.Keys.Order());
        Assert.All(pieces.Values, p => Assert.Equal(p.Name, p.Mesh));
        foreach (var (id, (label, a, b, top, declarations)) in Walls)
        {
            Assert.Equal((label, new TerrainSize(Footprint.Rect(a, b), top)), (pieces[id].Label, pieces[id].Size));
            Assert.Equal(Solid(a, b, 0, top, declarations), Assert.Single(pieces[id].Volumes));
        }
    }

    [Theory, InlineData("bunker", "Bunker", 7), InlineData("bunker-long", "Bunker, Long", 12)]
    public void A_bunker_has_walls_a_roof_and_ground_that_gives_cover(string id, string label, double length)
    {
        var bunker = RepoCatalog.Terrain[id];
        Assert.Equal((label, new TerrainSize(Footprint.Rect(length, 4.5), 3)), (bunker.Label, bunker.Size));
        Assert.Equal(Area(length, 4.5, 0, 2.75, Cover), Assert.Single(bunker.Volumes, v => v.Kind == VolumeKind.Area));
        Assert.Equal(Solid(length, 4.5, 2.75, 3, Sight), Assert.Single(bunker.Volumes, v => v.Kind == VolumeKind.Solid && !v.Declarations.HasFlag(Impassable)));
        Assert.All(bunker.Volumes.Where(v => v.Declarations.HasFlag(Impassable)), v => Assert.Equal((VolumeKind.Solid, Impassable | Sight), (v.Kind, v.Declarations)));
    }

    [Fact]
    public void The_ruin_has_walls_a_floor_and_ground_that_gives_cover()
    {
        var ruin = RepoCatalog.Terrain["two-storey-ruin"];
        Assert.Equal(("Two-Storey Ruin", "two-storey-ruin", null), (ruin.Label, ruin.Mesh, ruin.Group));
        Assert.Equal(new TerrainSize(Footprint.Rect(8.5, 6.5), 7), ruin.Size);
        Assert.Equal(Area(8.5, 6.5, 0, 7, Cover | TerrainDeclarations.DangerousOnRushCharge), Assert.Single(ruin.Volumes, v => v.Kind == VolumeKind.Area));
        Assert.Equal(Solid(7, 3, 2.75, 3, Sight, -0.1, 1.1), Assert.Single(ruin.Volumes, v => v.Kind == VolumeKind.Solid && !v.Declarations.HasFlag(Impassable)));
        Assert.All(ruin.Volumes.Where(v => v.Declarations.HasFlag(Impassable)), v => Assert.Equal((VolumeKind.Solid, Impassable | Sight), (v.Kind, v.Declarations)));
    }

    /// <summary>No volume carries a note: a table holds only so many characters of them.</summary>
    [Fact]
    public void Their_volumes_carry_no_notes() => Assert.All(Kit.Keys.Concat(["two-storey-ruin", "bunker", "bunker-long", .. Walls.Keys]), id => Assert.All(RepoCatalog.Terrain[id].Volumes, v => Assert.Null(v.Notes)));

    [Theory]
    [InlineData("ork-walkway")]
    [InlineData("ork-platform")]
    [InlineData("two-storey-ruin")]
    [InlineData("bunker")]
    [InlineData("bunker-long")]
    public void Ten_32_mm_bases_fit_wholly_on_the_deck_in_coherency(string id)
    {
        const double radius = 0.63, gap = 0.02;
        var piece = RepoCatalog.Terrain[id];
        var deck = Assert.Single(piece.Volumes, v => v is { Kind: VolumeKind.Solid, Bottom: 2.75, Top: 3 } && !v.Declarations.HasFlag(Impassable));
        var unit = (from row in new[] { -0.5, 0.5 } from column in Enumerable.Range(-2, 5)
            select new PlacedModel(new ModelBody(Base.Circle(2 * radius), 1.25),
                new Placement(new Point3(deck.Offset.X + column * (2 * radius + gap), deck.Offset.Y + row * (2 * radius + gap), deck.Top), new Yaw(0)))).ToList();
        Assert.All(unit, m =>
        {
            var (x, y) = (m.Placement.Position.X, m.Placement.Position.Y);
            Assert.True(Math.Abs(x - deck.Offset.X) + radius <= deck.Footprint.A / 2 && Math.Abs(y - deck.Offset.Y) + radius <= deck.Footprint.B / 2, $"({x}, {y}) hangs over the edge");
            // Clear of every wall beside it.
            Assert.All(piece.Volumes.Where(v => v.Declarations.HasFlag(Impassable) && v.Top > 3 && v.Bottom < 4.25), v =>
                Assert.True(new Point2(Math.Max(0, Math.Abs(x - v.Offset.X) - v.Footprint.A / 2), Math.Max(0, Math.Abs(y - v.Offset.Y) - v.Footprint.B / 2)).Length >= radius, $"({x}, {y}) is in {v}"));
        });
        Assert.True(Coherency.Check(unit, 1, 3, 9).Coherent);
    }
}

using Tabletop.Client.Core;
using Tabletop.Content;
using Tabletop.Geometry;
using Xunit;

namespace Tabletop.Client.Tests;

/// <summary>Setup's copy, paste and duplicate (SetupEdits.Paste, SetupEdits.Duplicate).</summary>
public class CopyTerrainTests
{
    static TableState Table(params TerrainPlacement[] terrain) => TableUx.Board.Table with { Size = new TableSize(72, 48), Terrain = terrain };
    static TerrainPlacement Put(string name, double x, double y, double z = 0, double yaw = 0) => BuiltinContent.Place(name, new Point3(x, y, z), new Yaw(yaw));

    [Fact]
    public void A_paste_keeps_the_look_facing_scale_and_edited_volumes_under_new_ids()
    {
        var wall = Put("hill", 20, 20, yaw: 30) with { Scale = 1.5 };
        wall = wall with { Volumes = [.. wall.Volumes.Select(v => v with { Volume = v.Volume with { Top = 1.25, Notes = "mine" } })] };
        var copy = SetupEdits.Paste(wall, Table(wall), new Point2(50, 30)).Placement;
        Assert.Equal((wall.Mesh, wall.Yaw, wall.Scale), (copy.Mesh, copy.Yaw, copy.Scale));
        Assert.Equal(wall.Volumes.Select(v => v.Volume), copy.Volumes.Select(v => v.Volume));
        Assert.Equal(new Point3(50, 30, 0), copy.Position);
        Assert.NotEqual(wall.Id, copy.Id);
        Assert.Empty(wall.Volumes.Select(v => v.Id).Intersect(copy.Volumes.Select(v => v.Id)));
    }

    [Fact]
    public void A_paste_over_a_hill_rests_on_it()
    {
        var hill = Put("hill", 30, 24);
        Assert.Equal(hill.Volumes.Max(v => v.Volume.Top), SetupEdits.Paste(hill, Table(hill), new Point2(30, 24)).Placement.Position.Z, 6);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(90)]
    [InlineData(37)]
    public void Duplicates_run_on_from_each_other_edge_to_edge_along_the_piece(double yaw)
    {
        var first = Put("palisade-long", 25, 15, yaw: yaw);
        var second = SetupEdits.Duplicate(first, Table(first)).Placement;
        var third = SetupEdits.Duplicate(second, Table(first, second)).Placement;
        Assert.Equal(12, second.Position.Horizontal.DistanceTo(first.Position.Horizontal), 3);
        Assert.Equal(24, third.Position.Horizontal.DistanceTo(first.Position.Horizontal), 3);
        Assert.Equal((0.0, 0.0), (second.Position.Z, third.Position.Z));
    }

    [Fact]
    public void A_hillside_block_duplicates_into_a_joined_hill_on_either_tier()
    {
        var (low, high) = (Put("hillside", 20, 24), Put("hillside-half", 20, 24, 2));
        var right = SetupEdits.Duplicate(low, Table(low)).Placement;
        Assert.Equal(new Point3(44, 24, 0), right.Position);
        Assert.Equal(new Point3(32, 24, 2), SetupEdits.Duplicate(high, Table(low, right, high)).Placement.Position);
    }

    [Fact]
    public void A_duplicate_takes_the_next_free_side_on_the_table()
    {
        var forest = Put("forest", 66, 24);
        var width = TerrainSize.Around(forest.Volumes.Select(v => v.Volume).ToList()).Footprint.A;
        var edge = forest with { Position = new Point3(72 - width / 4, 24, 0) };
        var left = SetupEdits.Duplicate(edge, Table(edge)).Placement;
        Assert.Equal(edge.Position.X - width, left.Position.X, 3);
        var back = SetupEdits.Duplicate(edge, Table(edge, left)).Placement;
        Assert.Equal(edge.Position.X, back.Position.X, 3);
        Assert.True(back.Position.Y > 24);
    }

    [Fact]
    public void A_duplicate_of_a_raised_piece_with_nothing_under_any_side_still_lands_beside_it()
    {
        var hill = Put("hill", 30, 24);
        var crate = Put("barricade", 30, 24, hill.Volumes.Max(v => v.Volume.Top));
        var copy = SetupEdits.Duplicate(crate, Table(hill, crate)).Placement;
        Assert.NotEqual(crate.Position, copy.Position);
        Assert.InRange(copy.Position.Horizontal.DistanceTo(crate.Position.Horizontal), 0.5, 12);
    }
}

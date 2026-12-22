using System.Diagnostics;
using Xunit.Abstractions;

namespace Tabletop.Geometry.Tests;

/// <summary>
/// Oval bases among many bodies and surfaces (CavalryRushScene): each rider's reach area, and routes and clamps across the table, are what the
/// implementation before MoveShape's closed-form Interval and coarse bounds and MoveSpace's per-body rests answered, bit for bit; the area's triangles as ReachMesh walks
/// them now, which ReachMeshReferenceTests holds to the plain walk's area.
/// </summary>
[Collection(TimingCollection.Name)]
public class CavalryRushTests(ITestOutputHelper output)
{
    static readonly Dictionary<string, string> Expected = new()
    {
        ["0"] = "9300 6A4EABA8007E73932A563F2FEA57ABE5 FD3BFD5CF31173DD679E268EBFFA9F46 341DE16AB37A1E6939C781C484F56D7F",
        ["1"] = "9378 1223D0F9D579F0A6C7331B9CA4690D92 929AC6EFD53075978CBE2781DBA9879D 185CBCDFC788E3D398A0BFC132589559",
        ["2"] = "9435 1CF3867B8B37CEC6455BC5D22A34DF89 DA9B6791E8D047F27BBCB25AB39375B8 E6A0024906ADDFB5A4AFF6E4AF344463",
        ["3"] = "10077 63C4AF6273E40857F185D2B36075D514 4A918A445D9E8422C623D7D069CBA19A A5EB0AE1CAFFEB4440284195F5200038",
        ["4"] = "10899 C5C9AF2DEEF2678D38113AFE28F80D76 16BF97AD6DD0ADB2FBC3007496D7D86B 8D811B9DCD394CFF8C4201DC26F836ED",
    };

    static string Digest(IEnumerable<Point2> points) => ReferenceScene.Digest(points.SelectMany(p => new[] { p.X, p.Y }));

    static IEnumerable<Point2> Targets()
    {
        for (var x = 14.0; x <= 50; x += 3.1)
            for (var y = 1.0; y <= 24; y += 2.3)
                yield return new Point2(x, y);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void Each_riders_area_routes_and_clamps_are_what_they_were(int rider)
    {
        var reach = CavalryRushScene.Reach(rider);
        var triangles = reach.Triangles();
        var routes = Targets().SelectMany(t => reach.Route(t).Points.Append(new Point2(reach.Route(t).Distance, reach.Route(t).EntersDifficult ? 1 : 0)));
        var clamps = Targets().Select(t => reach.Clamp(t));
        var actual = $"{triangles.Count} {Digest(triangles)} {Digest(routes)} {Digest(clamps)}";
        output.WriteLine($"[\"{rider}\"] = \"{actual}\",");
        Assert.Equal(Expected[rider.ToString()], actual);
    }

    /// <summary>About 0.7 s in a debug build and 70 ms optimized; the budget leaves room for a loaded machine.</summary>
    [Fact]
    public void The_leads_area_builds_within_three_seconds_in_a_debug_build()
    {
        CavalryRushScene.Reach(1).Triangles();                                                  // warm
        var watch = Stopwatch.StartNew();
        var area = CavalryRushScene.Reach(0).Triangles();
        output.WriteLine($"{area.Count / 3} triangles, {watch.ElapsedMilliseconds} ms");
        Assert.InRange(watch.ElapsedMilliseconds, 0, 3000);
    }
}

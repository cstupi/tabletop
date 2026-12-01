using Tabletop.Geometry;
using Tabletop.Rules.Opr;

namespace Tabletop.GameServer.Tests;

/// <summary>The deployment styles are on pp.21-23 of both Age of Fantasy 3.6.1 and Grimdark Future 3.6.1, drawn alike (checked label by label on the 6" grid);
/// the styles built are p.21's. The Side Battle legs are the 3.6 edition's.</summary>
public class GfAofZonesTests
{
    static readonly TableSize Table = new(72, 48);

    [Fact]
    public void Aof_side_battle_legs_are_the_grimdark_future_3_6_legs() =>
        Assert.Equal(GrimdarkFutureRules.V360.Zones, GrimdarkFutureRules.Aof36.Zones);

    public static TheoryData<string> Styles() => new(ZoneStyles.All);

    [Theory]
    [MemberData(nameof(Styles))]
    public void Every_style_resolves_to_the_same_polygons(string style)
    {
        foreach (var shape in ZoneStyles.ShapesOf(style))
        {
            var aof = ZoneStyles.Resolve(shape, Table, GrimdarkFutureRules.Aof36.Zones);
            var gf = ZoneStyles.Resolve(shape, Table, GrimdarkFutureRules.V360.Zones);
            Assert.Equal(gf.Count, aof.Count);
            for (var i = 0; i < gf.Count; i++) Assert.Equal(gf[i].Vertices, aof[i].Vertices);
        }
    }
}

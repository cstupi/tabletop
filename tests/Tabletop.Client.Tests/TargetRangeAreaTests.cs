using Tabletop.Client.Core; using Tabletop.Geometry; using Tabletop.Protocol;
namespace Tabletop.Client.Tests;

/// <summary>A spell's or pick rule's range while its target is picked, from the target question's Range: Orcs (team 2) at (40, 30) on a 1" base.</summary>
public class TargetRangeAreaTests
{
    static TargetRange Hex => new("Hex", 18, TableUx.ModelOf(TableUx.Orcs));
    static Ask Pick(TargetRange? range) => new(Guid.NewGuid(), "spell_targets", "Hex: pick up to 1", [TableUx.T2], new PieceSelection([TableUx.Squad.Id], 1, 1, Range: range), false, false, null, null);

    [Fact]
    public void The_ring_is_the_range_from_the_measuring_models_base_edge_labelled_with_the_spell()
    {
        var ring = TargetRangeArea.Of(TableUx.After(TableUx.Deploy), Hex)!;
        Assert.Equal(RingKind.Spell, ring.Kind);
        Assert.Equal("Hex 18\"", ring.Label);
        Assert.All(ring.Segments.SelectMany(s => new[] { s.A, s.B }), q => Assert.Equal(18.5, q.DistanceTo(new Point2(40, 30)), 3));
    }

    [Fact]
    public void Only_a_target_pick_with_a_range_has_one()
    {
        Assert.Equal(Hex, TargetRangeArea.For(Pick(Hex)));
        Assert.Null(TargetRangeArea.For(Pick(null)));
        Assert.Null(TargetRangeArea.For(null));
    }

    [Fact]
    public void A_model_off_the_table_draws_nothing() => Assert.Null(TargetRangeArea.Of(TableUx.After(), Hex));

    [Fact]
    public void The_ring_follows_the_model_when_it_moves()
    {
        var orc = TableUx.ModelOf(TableUx.Orcs);
        static OnTable At(double x) => new(new Placement(new Point3(x, 30, 0), new Yaw(0)));
        var moved = TableUx.After(TableUx.Deploy, new ModelsMoved([new ModelRelocation(orc, At(40), At(50))]));
        Assert.NotEqual(TargetRangeArea.Stamp(TableUx.After(TableUx.Deploy), Hex), TargetRangeArea.Stamp(moved, Hex));
        Assert.All(TargetRangeArea.Of(moved, Hex)!.Segments, s => Assert.Equal(18.5, s.A.DistanceTo(new Point2(50, 30)), 3));
    }

    [Fact]
    public void The_spell_look_fills_lightly_with_the_cast_icon() => Assert.Equal(new RingLook(0.10f, 3f, "cast"), RingLook.Of(RingKind.Spell));
}

namespace Tabletop.Geometry.Tests;

public class UnitFormationTests
{
    static readonly TableSize Opr = new(72, 48);
    static FormationTerms Terms(double allowance, IReadOnlyList<WorldVolume>? impassable = null, IReadOnlyList<PlacedModel>? standing = null) =>
        new(allowance, impassable ?? [], [], 6, [], impassable ?? [], Opr, standing ?? [], false, 1, 3, 9);

    static readonly (Guid Id, PlacedModel Start)[] Pair = [(Guid.NewGuid(), Fx.Model(10, 10)), (Guid.NewGuid(), Fx.Model(10, 11.5))];

    [Fact]
    public void A_unit_in_reach_forms_up_with_one_model_in_base_contact_and_the_rest_in_coherency()
    {
        var target = Fx.Model(19, 10);
        var formed = UnitFormation.InContact(Pair, [], [target], Terms(12))!;
        var landed = Pair.Select(p => Fx.Model(formed[p.Id].X, formed[p.Id].Y)).ToList();
        Assert.Contains(landed, l => Distance.EdgeToEdge(l, target) <= 2 * UnitFormation.ContactGap);
        Assert.True(Coherency.Check(landed, 1, 3, 9).Coherent);
        Assert.All(Pair, p => Assert.True(p.Start.Placement.Position.Horizontal.DistanceTo(formed[p.Id].Horizontal) <= 12 + 1e-6));
    }

    /// <summary>InContact brings one model to the enemy and moves the rest as it moved; Engaged brings each to the enemy that has room there.</summary>
    [Fact]
    public void An_engaged_unit_brings_all_it_can_into_the_fight()
    {
        (Guid Id, PlacedModel Start)[] unit = [.. Enumerable.Range(0, 10).Select(i => (Guid.NewGuid(), Fx.Model(10 - i / 2 * 1.4, 10 + i % 2 * 1.4)))];     // a column, two wide
        PlacedModel[] targets = [Fx.Model(19, 9), Fx.Model(19, 10.4), Fx.Model(19, 11.8)];
        int Near(IReadOnlyDictionary<Guid, Point3> formed, double inches) => unit.Count(u => targets.Any(t => Distance.EdgeToEdge(Fx.Model(formed[u.Id].X, formed[u.Id].Y), t) <= inches));
        var (one, all) = (UnitFormation.InContact(unit, [], targets, Terms(14, standing: targets))!, UnitFormation.Engaged(unit, [], targets, Terms(14, standing: targets))!);
        Assert.True(Near(all, 2 * UnitFormation.ContactGap) >= 5, $"{Near(all, 0.1)} touch, {Near(one, 0.1)} without");
        Assert.True(Near(all, 3) >= 9 && Near(all, 3) > Near(one, 3), $"{Near(all, 3)} strike, {Near(one, 3)} without");
        var landed = unit.Select(u => Fx.Model(all[u.Id].X, all[u.Id].Y)).ToList();
        Assert.True(Coherency.Check(landed, 1, 3, 9).Coherent);
        Assert.All(landed, (a, i) => Assert.DoesNotContain(landed.Skip(i + 1).Concat(targets), b => Overlap.Bases(a, b)));
        Assert.All(unit, u => Assert.True(u.Start.Placement.Position.Horizontal.DistanceTo(all[u.Id].Horizontal) <= 14 + 1e-6));
    }

    [Fact]
    public void Contact_out_of_reach_or_behind_a_wall_with_no_way_round_gives_nothing()
    {
        var target = Fx.Model(19, 10);
        Assert.Null(UnitFormation.InContact(Pair, [], [target], Terms(5)));
        var wall = Fx.Box(15, 10, 1, 40, 0, 4, d: TerrainDeclarations.Impassable);
        Assert.Null(UnitFormation.InContact(Pair, [], [target], Terms(12, [wall])));
    }

    /// <summary>p.7: a model out of coherency "must use an action so that the model gets back into coherency". Regroup leaves the unit's largest
    /// chain where it stands and lands each model outside it beside the chain, inside its own move.</summary>
    [Fact]
    public void A_straggler_in_reach_rejoins_the_chain_and_the_chain_stays()
    {
        (Guid Id, PlacedModel Start)[] unit = [(Guid.NewGuid(), Fx.Model(10, 10)), (Guid.NewGuid(), Fx.Model(10, 11.5)), (Guid.NewGuid(), Fx.Model(10, 17))];
        Assert.False(Coherency.Check(unit.Select(u => u.Start).ToList(), 1, 3, 9).Coherent);
        var formed = UnitFormation.Regroup(unit, [], Terms(6))!;
        Assert.Equal((unit[0].Start.Placement.Position.Horizontal, unit[1].Start.Placement.Position.Horizontal), (formed[unit[0].Id], formed[unit[1].Id]));
        Assert.True(Coherency.Check(unit.Select(u => Fx.Model(formed[u.Id].X, formed[u.Id].Y)).ToList(), 1, 3, 9).Coherent);
        Assert.True(unit[2].Start.Placement.Position.Horizontal.DistanceTo(formed[unit[2].Id]) <= 6 + 1e-6);
        Assert.True(UnitFormation.CanClose(unit, [], Terms(6)));
    }

    [Fact]
    public void A_straggler_out_of_reach_cannot_regroup_but_can_close_the_gap()
    {
        (Guid Id, PlacedModel Start)[] unit = [(Guid.NewGuid(), Fx.Model(10, 10)), (Guid.NewGuid(), Fx.Model(10, 11.5)), (Guid.NewGuid(), Fx.Model(10, 30))];
        Assert.Null(UnitFormation.Regroup(unit, [], Terms(6)));
        Assert.True(UnitFormation.CanClose(unit, [], Terms(6)));
        Assert.False(UnitFormation.CanClose(unit, [], Terms(0)));                                // no move, no closing
        var before = Coherency.Shortfall(unit.Select(u => u.Start).ToList(), 1, 3, 9);
        var after = Coherency.Shortfall([unit[0].Start, unit[1].Start, Fx.Model(10, 25)], 1, 3, 9);
        Assert.True(after < before && before > 0);
        Assert.Equal(0, Coherency.Shortfall([unit[0].Start, unit[1].Start], 1, 3, 9));
    }

    /// <summary>A casualty from the middle leaves two pairs, one with a model that may not move: the pair that may joins it.</summary>
    [Fact]
    public void Regroup_brings_the_half_that_can_move_to_the_half_that_cannot()
    {
        (Guid Id, PlacedModel Start)[] movers = [(Guid.NewGuid(), Fx.Model(26.92, 30.67)), (Guid.NewGuid(), Fx.Model(25.41, 30.67)), (Guid.NewGuid(), Fx.Model(31.45, 32.18))];
        var held = Fx.Model(29.94, 30.67);
        var back = UnitFormation.Regroup(movers, [held], Terms(3));
        Assert.NotNull(back);
        Assert.True(Coherency.Check([held, .. movers.Select(m => Fx.Model(back[m.Id].X, back[m.Id].Y))], 1, 3, 9).Coherent);
        Assert.Null(UnitFormation.Regroup(movers, [held], Terms(0.5)));
    }

    /// <summary>Two halves of one size: which counts as the chain hangs on the order the models are listed in, how far the unit is from coherency
    /// does not, so the server and a player who list them differently agree on whether a move closes it up.</summary>
    [Fact]
    public void Shortfall_of_two_equal_halves_is_the_same_in_any_order()
    {
        PlacedModel[] left = [Fx.Model(26.92, 30.67), Fx.Model(25.41, 30.67)], right = [Fx.Model(31.45, 32.18), Fx.Model(29.94, 30.67)];
        PlacedModel[] nearer = [Fx.Model(30.74, 31.94), Fx.Model(29.94, 30.67)];
        Assert.Equal(Coherency.Shortfall([.. left, .. right], 1, 3, 9), Coherency.Shortfall([.. right, .. left], 1, 3, 9), 9);
        Assert.Equal(Coherency.Shortfall([.. left, .. nearer], 1, 3, 9), Coherency.Shortfall([.. nearer, .. left], 1, 3, 9), 9);
    }

    /// <summary>
    /// A move to rest with a 1" allowance, nine 25 mm models as a whole-list lifecycle game left Glade Guardians: the largest chain is three
    /// models, and the nearest-first landing for the first straggler joins it to a straggler beside it, making a second chain of three that
    /// the unit is then measured from, so the unit ends no closer to coherency (GfMoves.CoherencyBreach refused the answer). Closer's landing
    /// is one that lowers Coherency.Shortfall, or there is none.
    /// </summary>
    [Fact]
    public void The_closing_landing_lowers_the_shortfall_even_where_it_makes_a_rival_chain()
    {
        (double X, double Y)[] at = [(17.833, 27.688), (18.775, 28.428), (17.227, 32.295), (12.087, 30.772), (15.266, 27.801), (12.247, 33.539),
            (10.701, 31.288), (13.816, 30.701), (6.436, 27.758)];
        var unit = at.Select(p => (Guid.NewGuid(), Fx.Model(p.X, p.Y, diameter: 25 / 25.4))).ToList();
        var before = Coherency.Shortfall(unit.Select(u => u.Item2).ToList(), 1, 3, 9);
        Assert.True(UnitFormation.CanClose(unit, [], Terms(1)));
        var (id, to) = UnitFormation.Closer(unit, [], Terms(1))!.Value;
        var after = unit.Select(u => u.Item1 == id ? Fx.Model(to.X, to.Y, diameter: 25 / 25.4) : u.Item2).ToList();
        Assert.True(Coherency.Shortfall(after, 1, 3, 9) < before, $"{before} before, {Coherency.Shortfall(after, 1, 3, 9)} after");
    }
}

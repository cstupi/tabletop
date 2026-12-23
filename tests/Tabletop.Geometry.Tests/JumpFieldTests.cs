namespace Tabletop.Geometry.Tests;

/// <summary>
/// A move with one jump in it (Teleport, Ethereal: "place this model anywhere fully within" a distance, once, at any point of the move): what
/// MoveReach reaches with it, the route it draws and where the drag is held. Spec 2026-12-22-teleport-in-one-drag-design.md.
/// </summary>
public class JumpFieldTests
{
    static readonly TableSize Opr = new(72, 48);
    static readonly JumpTerms Teleport = new(6), Short = new(3), Ethereal = new(6, Less: 6);
    const double In = 1 / 25.4;

    static PlacedModel At(PlacedModel m, Point2 p) => m with { Placement = m.Placement with { Position = new Point3(p.X, p.Y, 0) } };
    static WorldVolume Wood(double x, double y, double width, double length) => Fx.Box(x, y, width, length, 0, 3, VolumeKind.Area, TerrainDeclarations.Difficult);
    static WorldVolume Pit(double x, double y, double width, double length) => Fx.Box(x, y, width, length, 0, 3, VolumeKind.Area, TerrainDeclarations.Dangerous);
    static WorldVolume Wall(double x, double y, double width, double length) => Fx.Box(x, y, width, length, 0, 3, VolumeKind.Area, TerrainDeclarations.Impassable);

    static MoveReach Reach(PlacedModel m, double walk, JumpTerms? jump, WorldVolume[]? walls = null, WorldVolume[]? woods = null, WorldVolume[]? pits = null,
        IReadOnlyList<PlacedModel>? models = null, MoveUnits? units = null) =>
        MoveReach.Build(m, walk, walls ?? [], woods ?? [], 6, Opr, models, [.. walls ?? [], .. woods ?? [], .. pits ?? []], pits, units: units, jump: jump);

    static (double Walk, double Jump) Lengths(MovePath path)
    {
        double walk = 0, jump = 0;
        for (var i = 0; i + 1 < path.Points.Count; i++)
            if (i == path.Jump) jump += path.Points[i].DistanceTo(path.Points[i + 1]); else walk += path.Points[i].DistanceTo(path.Points[i + 1]);
        return (walk, jump);
    }

    [Theory]
    [InlineData(12, 6, 0, 18)]      // Rush and Teleport
    [InlineData(6, 3, 0, 9)]        // Advance and Teleport
    [InlineData(12, 3, 0, 15)]      // Charge and Teleport
    [InlineData(12, 6, 6, 12)]      // Rush and Ethereal: nothing gained in the open
    [InlineData(6, 6, 6, 6)]        // Advance and Ethereal
    public void In_the_open_the_reach_is_walk_and_jump_together(double walk, double within, double less, double far)
    {
        var reach = Reach(Fx.Model(20, 24), walk, new JumpTerms(within, less));
        Assert.True(reach.Reaches(new Point2(20 + far - 0.01, 24)));
        Assert.False(reach.Reaches(new Point2(20 + far + 0.01, 24)));
        Assert.Equal(20 + far, reach.Clamp(new Point2(50, 24)).X, 3);
    }

    [Fact]
    public void A_move_within_the_walk_takes_no_jump()
    {
        var path = Reach(Fx.Model(20, 24), 12, Teleport).Route(new Point2(31, 24));
        Assert.Null(path.Jump);
        Assert.Equal(11, path.Distance, 6);
    }

    [Fact]
    public void In_the_open_the_jump_comes_last_and_is_no_longer_than_needed()
    {
        var path = Reach(Fx.Model(20, 24), 12, Teleport).Route(new Point2(35, 24));
        Assert.Equal((12.0, 3.0), (Math.Round(Lengths(path).Walk, 6), Math.Round(Lengths(path).Jump, 6)));
        Assert.Equal(path.Points.Count - 2, path.Jump);
        Assert.Equal(Lengths(path).Walk, path.Distance, 6);
    }

    /// <summary>The deepest strip across the whole table each base clears: spec → the jump must clear the ground and the whole base.</summary>
    [Theory]
    [InlineData(25, 6, 5.0)]
    [InlineData(32, 6, 4.7)]
    [InlineData(40, 6, 4.4)]
    [InlineData(50, 6, 4.0)]
    [InlineData(60, 6, 3.6)]
    [InlineData(100, 6, 2.05)]
    [InlineData(25, 3, 2.0)]
    [InlineData(32, 3, 1.7)]
    [InlineData(40, 3, 1.4)]
    [InlineData(50, 3, 1.0)]
    [InlineData(60, 3, 0.6)]
    public void A_jump_clears_a_strip_as_deep_as_it_is_long_less_the_base(double mm, double within, double deep)
    {
        var m = Fx.Model(24, 24, diameter: mm * In);
        bool Clean(double depth) => Reach(m, 12, new JumpTerms(within), woods: [Wood(30, 24, depth, 48)]).BandAt(new Point2(36, 24)) == MoveBand.Jump;
        Assert.True(Clean(deep));
        Assert.False(Clean(within - mm * In + 0.05));
    }

    [Fact]
    public void A_wood_in_the_way_of_a_normal_move_is_jumped_from_its_edge()
    {
        var m = Fx.Model(24, 24, diameter: 32 * In);
        var reach = Reach(m, 12, Teleport, woods: [Wood(30, 24, 3, 48)]);
        var path = reach.Route(new Point2(34, 24));
        Assert.False(path.EntersDifficult);
        var (from, to) = (path.Points[path.Jump!.Value], path.Points[path.Jump.Value + 1]);
        Assert.Equal(28.5 - 16 * In, from.X, 2);       // walks up to the wood
        Assert.Equal(31.5 + 16 * In, to.X, 2);         // and jumps no farther than past it
        Assert.Equal(10, Lengths(path).Walk + Lengths(path).Jump, 2);
    }

    [Fact]
    public void A_wood_too_deep_to_clear_holds_the_walk_to_the_cap_and_leaves_the_jump()
    {
        var m = Fx.Model(24, 24);
        var reach = Reach(m, 12, Teleport, woods: [Wood(34, 24, 12, 48)]);
        Assert.Equal(MoveBand.Difficult, reach.BandAt(new Point2(35.9, 24)));      // 6" and 6"
        Assert.Null(reach.BandAt(new Point2(36.1, 24)));
        var path = reach.Route(new Point2(35.9, 24));
        Assert.True(path.EntersDifficult);
        Assert.True(path.Distance <= 6 + 1e-6);
    }

    [Fact]
    public void A_landing_in_difficult_ground_enters_it_though_no_walk_follows()
    {
        var path = Reach(Fx.Model(24, 24), 12, Teleport, woods: [Wood(34, 24, 12, 48)]).Route(new Point2(33, 24));
        Assert.True(path.EntersDifficult);
        Assert.True(path.Distance <= 6 + 1e-6);
    }

    [Fact]
    public void Dangerous_ground_is_jumped_and_landing_in_it_is_the_last_choice()
    {
        var reach = Reach(Fx.Model(24, 24), 12, Teleport, pits: [Pit(30, 24, 3, 48)]);
        Assert.Equal(MoveBand.Jump, reach.BandAt(new Point2(35, 24)));
        Assert.Equal(MoveBand.Dangerous, reach.BandAt(new Point2(30, 24)));
        Assert.NotNull(reach.Route(new Point2(35, 24)).Jump);
    }

    [Fact]
    public void Ethereal_walks_twelve_or_walks_six_and_jumps_six()
    {
        var m = Fx.Model(24, 24);
        Assert.Null(Reach(m, 12, Ethereal).Route(new Point2(35.5, 24)).Jump);
        Assert.False(Reach(m, 12, Ethereal, walls: [Wall(30, 24, 5.5, 48)]).Reaches(new Point2(35.5, 24)));      // 6.76" from edge to edge
        Assert.True(Reach(m, 12, Ethereal, walls: [Wall(30, 24, 2, 48)]).Reaches(new Point2(35.5, 24)));
        Assert.False(Reach(m, 12, null, walls: [Wall(30, 24, 2, 48)]).Reaches(new Point2(35.5, 24)));
    }

    [Fact]
    public void Models_cross_one_by_one_where_there_is_room()
    {
        // A strip 6" deep but for a neck 3" deep: no model clears it but at the neck, and each of five in a line gets there.
        WorldVolume[] woods = [Wood(30, 11, 6, 22), Wood(30, 24, 3, 4), Wood(30, 37, 6, 22)];
        foreach (var y in new[] { 21.0, 22.5, 24, 25.5, 27 })
        {
            var reach = Reach(Fx.Model(25, y, diameter: 25 * In), 12, Teleport, woods: woods);
            Assert.Equal(MoveBand.Jump, reach.BandAt(new Point2(34, 24)));
        }
        Assert.Equal(MoveBand.Difficult, Reach(Fx.Model(25, 24, diameter: 25 * In), 12, Teleport, woods: [Wood(30, 24, 6, 48)]).BandAt(new Point2(34, 24)));
    }

    [Fact]
    public void A_jump_may_end_inside_a_units_outline_but_not_on_its_way_or_on_a_base()
    {
        var unit = Guid.NewGuid();
        // Three models of one unit round an empty middle.
        PlacedModel[] others = [Fx.Model(30, 20), Fx.Model(30, 28), Fx.Model(37, 24)];
        var units = new MoveUnits([unit, unit, unit], Guid.NewGuid());
        var reach = Reach(Fx.Model(25, 24), 12, Teleport, models: others, units: units);
        Assert.True(reach.Reaches(new Point2(32.5, 24)));
        Assert.False(Reach(Fx.Model(25, 24), 12, null, models: others, units: units).Reaches(new Point2(32.5, 24)));
        Assert.False(reach.Reaches(new Point2(36.5, 24)));
        Assert.Equal(reach.Route(new Point2(32.5, 24)).Points.Count - 2, reach.Route(new Point2(32.5, 24)).Jump);      // the jump is the last of it
    }

    [Fact]
    public void Without_a_jump_nothing_changes()
    {
        var walls = new[] { Wall(30, 24, 2, 10) }; var woods = new[] { Wood(28, 34, 4, 8) };
        var plain = MoveReach.Build(Fx.Model(24, 24), 12, walls, woods, 6, Opr, null, [.. walls, .. woods]);
        var none = Reach(Fx.Model(24, 24), 12, null, walls, woods);
        Assert.Equal(plain.Triangles(), none.Triangles());
        Assert.Equal(plain.Bands().Clear, none.Bands().Clear);
        Assert.Empty(none.Bands().Jump ?? []);
    }

    /// <summary>The walk's bands are the same with a jump to come: they are drawn first, as fast as ever.</summary>
    [Fact]
    public void The_walks_bands_do_not_wait_for_the_jump()
    {
        var walls = new[] { Wall(30, 24, 2, 10) }; var woods = new[] { Wood(28, 34, 4, 8) };
        var with = Reach(Fx.Model(24, 24), 12, Teleport, walls, woods).Bands(); var without = Reach(Fx.Model(24, 24), 12, null, walls, woods).Bands();
        Assert.Equal(without.Clear, with.Clear); Assert.Equal(without.Difficult, with.Difficult); Assert.Equal(without.Dangerous, with.Dangerous);
    }

    /// <summary>
    /// Over random tables and every size of base: each route is legal leg by leg (Movement.Check, the jump at most its length, no end of it in what
    /// holds the base), what the drag is held at is reached, and whatever a plain search over a grid of take-offs and landings reaches is reached,
    /// but for a sliver.
    /// </summary>
    [Fact]
    public void Every_route_is_legal_and_no_plain_search_finds_more()
    {
        var random = new Random(11);
        Base[] bases = [Base.Circle(25 * In), Base.Circle(40 * In), Base.Circle(60 * In), Base.Oval(60 * In, 35 * In), Base.Oval(120 * In, 92 * In), Base.Circle(160 * In)];
        int asked = 0, jumped = 0, plainFound = 0, missed = 0;
        for (var n = 0; n < 60; n++)
        {
            double Pick(double a, double b) => a + (b - a) * random.NextDouble();
            var m = Fx.Model(bases[n % bases.Length], 20, 24, yaw: Pick(0, 180));
            var walls = Enumerable.Range(0, 3).Select(_ => Wall(Pick(22, 34), Pick(14, 34), Pick(0.3, 2), Pick(4, 16))).Where(w => Distance.EdgeToEdge(m, w) > 0.01).ToArray();
            var woods = Enumerable.Range(0, 2).Select(_ => Wood(Pick(22, 34), Pick(14, 34), Pick(1, 4), Pick(4, 16))).Where(w => Distance.EdgeToEdge(m, w) > 0.01).ToArray();
            WorldVolume[] all = [.. walls, .. woods];
            var terms = n % 3 == 0 ? Ethereal : n % 3 == 1 ? Teleport : Short;
            var reach = Reach(m, 12, terms, walls, woods);
            MoveCheck Walk(Point2 a, Point2 b, double limit, WorldVolume[] round) => Movement.Check(At(m, a), b, limit, round, [], null, Opr);
            bool Free(Point2 p, WorldVolume[] of) => of.All(w => Distance.EdgeToEdge(At(m, p), w) > 0);
            for (var k = 0; k < 40; k++)
            {
                double angle = Pick(0, 2 * Math.PI), r = 20 * Math.Sqrt(random.NextDouble());
                var to = new Point2(20 + r * Math.Cos(angle), 24 + r * Math.Sin(angle));
                asked++;
                if (!reach.Reaches(to))
                {
                    var held = reach.Clamp(to);
                    Assert.True(reach.Reaches(held), $"table {n}: held at {held}, which is not reached");
                    if (Free(to, all) && Plain(to)) { plainFound++; missed++; }
                    continue;
                }
                var path = reach.Route(to);
                if (path.Jump is not { } j) continue;
                jumped++;
                var (walk, jump) = Lengths(path);
                Assert.Equal(walk, path.Distance, 6);
                Assert.True(jump <= terms.Within + 1e-6, $"table {n}: a jump of {jump}");
                Assert.True(walk <= (path.EntersDifficult ? Math.Min(6, 12 - terms.Less) : 12 - terms.Less) + 1e-6, $"table {n}: a walk of {walk}");
                foreach (var end in new[] { path.Points[j], path.Points[j + 1], to }) Assert.True(Free(end, walls), $"table {n}: an end of the jump in a wall");
                var round = path.EntersDifficult ? walls : all;
                var before = Walk(path.Points[0], path.Points[j], 12, round); var after = Walk(path.Points[j + 1], to, 12, round);
                Assert.True(before is { WithinAllowance: true, CrossesImpassable: false } && after is { WithinAllowance: true, CrossesImpassable: false }, $"table {n}: a walk that meets a wall");
                Assert.True(before.Distance + after.Distance <= walk + 1e-3, $"table {n}: the walk {walk}, by Check {before.Distance + after.Distance}");
                if (Plain(to)) plainFound++;
            }

            // Every take-off and landing on a 1" grid with a little to spare, so a sampling sliver is not counted a miss.
            bool Plain(Point2 to)
            {
                double limit = 12 - terms.Less - 0.1, within = terms.Within - 0.1; var o = new Point2(20, 24);
                for (var x = -12.0; x <= 12; x++) for (var y = -12.0; y <= 12; y++)
                {
                    var p = o + new Point2(x, y); var d = p.DistanceTo(to);
                    if (o.DistanceTo(p) + Math.Max(0, d - within) > limit || !Free(p, all)) continue;
                    var q = d <= within ? to : p + (to - p) * (within / d);
                    if (!Free(q, all)) continue;
                    if (Walk(o, p, limit, all) is not { WithinAllowance: true, CrossesImpassable: false } a || Walk(q, to, limit, all) is not { WithinAllowance: true, CrossesImpassable: false } b) continue;
                    if (a.Distance + b.Distance <= limit) return true;
                }
                return false;
            }
        }
        Assert.True(jumped > 200, $"{jumped} of {asked} by a jump");
        Assert.True(plainFound > 200, $"the plain search found {plainFound}");
        Assert.True(missed <= plainFound / 200, $"{missed} of {plainFound} missed");
    }

    [Fact]
    public void A_short_move_over_a_wood_jumps_it_though_the_cap_would_let_it_walk()
    {
        var path = Reach(Fx.Model(24, 24), 12, Teleport, woods: [Wood(27, 24, 2, 48)]).Route(new Point2(29.5, 24));
        Assert.NotNull(path.Jump);
        Assert.False(path.EntersDifficult);
    }

    [Fact]
    public void Jumping_out_of_a_wood_first_enters_none()
    {
        var path = Reach(Fx.Model(24, 24), 12, Teleport, woods: [Wood(24, 24, 3, 3)]).Route(new Point2(36, 24));
        Assert.Equal(0, path.Jump);
        Assert.False(path.EntersDifficult);
        Assert.True(path.Distance is > 6 and <= 12, $"walks {path.Distance}");
    }

    /// <summary>What a route says it enters is what its walked legs meet, so a server judging the legs alone agrees; none is too short to judge.</summary>
    [Fact]
    public void A_routes_legs_agree_with_what_it_says_it_enters()
    {
        var random = new Random(17); int jumped = 0, enters = 0;
        for (var n = 0; n < 400; n++)
        {
            double Pick(double a, double b) => a + (b - a) * random.NextDouble();
            PlacedModel a = Fx.Model(20, 24);
            WorldVolume[] walls = [.. Enumerable.Range(0, 2).Select(_ => Wall(Pick(22, 30), Pick(16, 32), Pick(0.3, 2), Pick(6, 24))).Where(w => Distance.EdgeToEdge(a, w) > 0.01)];
            WorldVolume[] woods = [.. Enumerable.Range(0, 2).Select(_ => Wood(Pick(22, 30), Pick(16, 32), Pick(0.5, 4), Pick(6, 24)))];
            var reach = Reach(a, 12, n % 2 == 0 ? Short : Ethereal, walls, woods);
            var space = new MoveSpace(a, 20, walls, woods, [], Opr, null, null);
            for (var k = 0; k < 12; k++)
            {
                var to = new Point2(Pick(20, 34), Pick(14, 34));
                if (!reach.Reaches(to) || reach.Route(to) is not { Jump: { } jump } path) continue;
                jumped++;
                if (path.EntersDifficult) enters++;
                var met = false;
                for (var i = 0; i + 1 < path.Points.Count; i++)
                {
                    Assert.True(path.Points[i].DistanceTo(path.Points[i + 1]) >= 1e-5, $"table {n}: leg {i} of no length");
                    if (i != jump) met |= !space.Clear(path.Points[i], path.Points[i + 1], MoveSpace.Difficult);
                }
                met |= space.Blocked(path.Points[jump + 1], MoveSpace.Difficult);
                Assert.True(met == path.EntersDifficult, $"table {n} to {to}: says {path.EntersDifficult}, its legs {met}");
            }
        }
        Assert.True(jumped > 500 && enters > 50, $"{jumped} jumped, {enters} entering");
    }

    [Fact]
    public void Nothing_in_the_way_and_nothing_gained_leaves_the_jump_alone()
    {
        // Ethereal in the open goes no farther than a walk, so no spot is a jump's.
        Assert.Empty(Reach(Fx.Model(24, 24), 12, Ethereal).JumpBands().Jump!);
        Assert.NotEmpty(Reach(Fx.Model(24, 24), 12, Teleport).JumpBands().Jump!);
    }

    /// <summary>The bands' triangles agree with BandAt a little inside each edge, and a unit's shares together are its whole area.</summary>
    [Fact]
    public void The_drawn_bands_are_what_each_spot_costs()
    {
        WorldVolume[] walls = [Wall(30, 24, 1.5, 14)], woods = [Wood(24, 31, 14, 3)], pits = [Pit(25, 17, 6, 2.5)];
        var reach = Reach(Fx.Model(24, 24), 12, Teleport, walls, woods, pits);
        var bands = reach.JumpBands();
        int inside = 0, wrong = 0;
        for (var x = 6.0; x <= 42; x += 0.7) for (var y = 6.0; y <= 42; y += 0.7)
        {
            var p = new Point2(x, y); var here = reach.BandAt(p);
            if (new[] { new Point2(0.15, 0), new(-0.15, 0), new(0, 0.15), new(0, -0.15) }.Any(d => reach.BandAt(p + d) != here)) continue;       // an edge
            MoveBand? drawn = In(bands.Clear, p) ? MoveBand.Clear : In(bands.Jump!, p) ? MoveBand.Jump : In(bands.Difficult, p) ? MoveBand.Difficult : In(bands.Dangerous, p) ? MoveBand.Dangerous : null;
            if (here is not null) inside++;
            if (drawn != here) wrong++;
        }
        Assert.True(inside > 500, $"{inside} spots");
        Assert.Equal(0, wrong);
        static bool In(IReadOnlyList<Point2> t, Point2 p)
        {
            for (var i = 0; i + 2 < t.Count; i += 3)
            {
                double a = (t[i + 1] - t[i]).Cross(p - t[i]), b = (t[i + 2] - t[i + 1]).Cross(p - t[i + 1]), c = (t[i] - t[i + 2]).Cross(p - t[i + 2]);
                if ((a >= 0 && b >= 0 && c >= 0) || (a <= 0 && b <= 0 && c <= 0)) return true;
            }
            return false;
        }
    }

    [Fact]
    public void The_shares_of_a_units_area_are_all_of_it()
    {
        var reaches = new[] { 22.0, 24, 26 }.Select((y, i) => Reach(Fx.Model(24, y), 12, i == 0 ? null : Teleport, [Wall(30, 24, 1.5, 14)], [Wood(24, 31, 14, 3)])).ToList();
        static HashSet<(Point2, Point2, Point2)> Set(IEnumerable<Point2> t) => [.. t.Chunk(3).Select(c => (c[0], c[1], c[2]))];
        var whole = MoveReach.JumpUnion(reaches); var shares = Enumerable.Range(0, 3).Select(k => MoveReach.JumpUnion(reaches, share: (k, 3))).ToList();
        foreach (var band in new Func<MoveBands, IReadOnlyList<Point2>>[] { b => b.Clear, b => b.Difficult, b => b.Dangerous, b => b.Jump! })
            Assert.Equal(Set(band(whole)), Set(shares.SelectMany(band)));
    }

    /// <summary>A charge offered can be made: wherever a target is in reach with a jump, the formation finds the contact, so no charge is one its
    /// player can neither finish nor pass.</summary>
    [Fact]
    public void Every_charge_offered_can_be_finished()
    {
        Guid own = Guid.NewGuid(), foe = Guid.NewGuid(); var units = new MoveUnits([foe], own, [foe]);
        var random = new Random(3); int offered = 0, only = 0;
        for (var n = 0; n < 600; n++)
        {
            double Pick(double a, double b) => a + (b - a) * random.NextDouble();
            var terms = n % 2 == 0 ? Short : Ethereal;
            PlacedModel a = Fx.Model(20, 24), t = Fx.Model(Pick(28, 36), Pick(16, 32));
            var walls = Enumerable.Range(0, 2).Select(_ => Wall(Pick(22, 30), Pick(16, 32), Pick(0.3, 2), Pick(6, 24))).Where(w => Distance.EdgeToEdge(a, w) > 0.01 && Distance.EdgeToEdge(t, w) > 0.01).ToList();
            var woods = Enumerable.Range(0, 2).Select(_ => Wood(Pick(22, 30), Pick(16, 32), Pick(0.5, 4), Pick(6, 24))).ToList();
            WorldVolume[] all = [.. walls, .. woods];
            if (!Movement.ContactInReach(a, t, 12, walls, Opr, all, 3, woods, 6, models: [t], units: units, jump: terms)) continue;
            offered++;
            if (!Movement.ContactInReach(a, t, 12, walls, Opr, all, 3, woods, 6, models: [t], units: units)) only++;
            var id = Guid.NewGuid();
            Assert.NotNull(UnitFormation.InContact([(id, a)], [], [t], new FormationTerms(12, walls, woods, 6, walls, all, Opr, [t], false, 1, 3, 9, ContactVertical: 3, Units: units,
                Jumps: new Dictionary<Guid, JumpTerms> { [id] = terms })));
        }
        Assert.True(offered > 200 && only > 100, $"{offered} offered, {only} only by a jump");
    }

    /// <summary>A flyer with Crossing Attack: the enemies its walk goes over are attacked, those its jump does are not.</summary>
    [Theory]
    [InlineData(35, 37)]            // the last stretch of the move would jump it
    [InlineData(33, 37)]            // it would take off among them, so the walk meets them
    [InlineData(25, 37)]            // walked over already
    public void The_jump_goes_over_the_fewest_enemies(double enemy, double to)
    {
        PlacedModel[] foes = [Fx.Model(enemy, 24)];
        MovePath Path(JumpTerms jump) => Reach(Fx.Model(20, 24), 12, jump).Route(new Point2(to, 24));
        bool Walked(MovePath path) => Enumerable.Range(0, path.Points.Count - 1).Where(i => i != path.Jump)
            .Any(i => Collision.Crosses(Fx.Model(path.Points[i].X, path.Points[i].Y), path.Points[i + 1], foes, []));
        var path = Path(Teleport with { Walked = [foes] });
        Assert.True(Walked(path));
        Assert.Equal(Lengths(Path(Teleport)), Lengths(path) is var l ? (Math.Round(l.Walk, 9), Math.Round(l.Jump, 9)) : default);
        Assert.Equal(enemy != 35, Walked(Path(Teleport)));
    }

    [Fact]
    public void The_jump_still_clears_a_wall_when_that_costs_an_enemy()
    {
        PlacedModel[] beyond = [Fx.Model(26, 24)];
        var path = Reach(Fx.Model(20, 24), 12, Teleport with { Walked = [beyond] }, walls: [Wall(26, 24, 3, 48)]).Route(new Point2(30, 24));
        var (from, landed) = (path.Points[path.Jump!.Value], path.Points[path.Jump.Value + 1]);
        Assert.True(from.X < 24 && landed.X > 28, $"{from} to {landed}");
    }

    [Fact]
    public void A_model_a_hand_move_left_in_a_wall_walks_out_and_jumps_on()
    {
        var reach = Reach(Fx.Model(24, 24), 12, Teleport, walls: [Wall(24, 24, 18, 40)]);      // 9.63" to its edge, more than a jump
        Assert.Equal(42, reach.Clamp(new Point2(60, 24)).X, 1);
        var path = reach.Route(new Point2(41, 24));
        Assert.True(path.Jump > 0 && path.Distance <= 12, $"walks {path.Distance}");
    }

    /// <summary>A drag past the reach is held at a spot the move reaches, and none of the reachable spots of a 0.5" grid is nearer the cursor to speak of.</summary>
    [Theory]
    [InlineData(6, 0, 0.025)]
    [InlineData(6, 6, 0.025)]
    [InlineData(0, 0, 0.17)]        // no jump: the walk's own search, which looks only straight toward the cursor from the start and each corner
    public void A_drag_past_the_reach_is_held_at_the_nearest_spot(double within, double less, double share)
    {
        var random = new Random(23); var asked = 0; var over = new List<double>();
        for (var n = 0; n < 60; n++)
        {
            double Pick(double a, double b) => a + (b - a) * random.NextDouble();
            var start = Fx.Model(24, 24);
            WorldVolume[] walls = [.. Enumerable.Range(0, 3).Select(_ => Wall(Pick(14, 34), Pick(14, 34), Pick(0.5, 5), Pick(3, 16))).Where(w => Distance.EdgeToEdge(start, w) > 0.01)];
            WorldVolume[] woods = [.. Enumerable.Range(0, 2).Select(_ => Wood(Pick(14, 34), Pick(14, 34), Pick(1, 6), Pick(3, 16)))];
            var reach = Reach(start, 12, within > 0 ? new JumpTerms(within, less) : null, walls, woods);
            var spots = new List<Point2>();
            for (var x = 5.0; x <= 43; x += 0.5) for (var y = 5.0; y <= 43; y += 0.5) if (reach.Reaches(new Point2(x, y))) spots.Add(new Point2(x, y));
            for (var k = 0; k < 24; k++)
            {
                var target = new Point2(Pick(4, 44), Pick(4, 44));
                if (reach.Reaches(target)) continue;
                asked++;
                var held = reach.Clamp(target);
                Assert.True(reach.Reaches(held), $"table {n}: held at {held}, which it does not reach");
                over.Add(held.DistanceTo(target) - spots.Min(p => p.DistanceTo(target)));
            }
        }
        Assert.True(asked > 500);
        Assert.True(over.Count(x => x > 0.1) <= share * asked, $"{over.Count(x => x > 0.1)} of {asked} held more than 0.1\" past the grid's best, the worst {over.Max():0.00}\"");
    }

    static IReadOnlyDictionary<Guid, Point3>? Charge(PlacedModel jumper, PlacedModel? hero, PlacedModel target, WorldVolume[] walls, WorldVolume[] woods)
    {
        Guid a = Guid.NewGuid(), b = Guid.NewGuid();
        List<(Guid, PlacedModel)> unit = [(a, jumper)];
        if (hero is { } h) unit.Add((b, h));
        return UnitFormation.InContact(unit, [], [target], new FormationTerms(12, walls, woods, 6, walls, [.. walls, .. woods], Opr, [target], false, 1, 3, 9, ContactVertical: 3,
            Jumps: new Dictionary<Guid, JumpTerms> { [a] = Ethereal }));
    }

    /// <summary>Owner ruling: "etherial is on the model and the rules apply. the total distance still matches normal move. its just some can jump and
    /// some cant." The Hero without it walks its whole move; the unit goes only where both can.</summary>
    [Fact]
    public void A_hero_who_cannot_jump_walks_its_whole_move_beside_those_who_can()
    {
        PlacedModel jumper = Fx.Model(20, 24), hero = Fx.Model(20, 25.6), target = Fx.Model(30, 24);
        WorldVolume whole = Wall(24, 24, 1, 48), open = Wall(24, 13.5, 1, 27);
        Assert.NotNull(Charge(jumper, null, target, [whole], []));
        Assert.Null(Charge(jumper, hero, target, [whole], []));
        var formed = Charge(jumper, hero, target, [open], []);
        Assert.NotNull(formed);
        Assert.True(formed!.Values.Max(p => new Point2(p.X, p.Y).DistanceTo(new Point2(20, 25.6))) > 6);
    }

    /// <summary>"If a hero needs to pass by difficult tho, it will get capped at 6"."</summary>
    [Fact]
    public void A_hero_who_has_to_cross_difficult_ground_is_held_to_the_cap()
    {
        PlacedModel jumper = Fx.Model(20, 24), hero = Fx.Model(20, 25.6);
        WorldVolume wood = Wood(23, 24, 1, 48);
        Assert.NotNull(Charge(jumper, null, Fx.Model(32, 24), [], [wood]));          // alone it jumps the wood
        Assert.Null(Charge(jumper, hero, Fx.Model(32, 24), [], [wood]));             // the Hero walks through it: 6" is not enough
        Assert.NotNull(Charge(jumper, hero, Fx.Model(27, 24), [], [wood]));
    }
}

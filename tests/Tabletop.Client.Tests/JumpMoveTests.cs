using Tabletop.Client.Core;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Client.Tests;

/// <summary>A jump taken inside a move (spec 2026-12-22-teleport-in-one-drag-design.md) as the client drags, draws, answers and logs it. The rule's name is the
/// Ask's: the client knows none.</summary>
public class JumpMoveTests
{
    const string Teleport = "Teleport", Ethereal = "Ethereal";
    static readonly TableSize Size = new(72, 48);
    static readonly Guid A = Guid.CreateVersion7(), B = Guid.CreateVersion7();
    static readonly Base Round = new(BaseShape.Circle, 32 / 25.4, 32 / 25.4);

    static PlacedModel At(double x, double y, Base? b = null) => new(new ModelBody(b ?? Round, 1.5), new Placement(new Point3(x, y, 0), new Yaw(0)));

    static WorldVolume Piece(double x, double y, double width, double length, TerrainDeclarations d, VolumeKind kind = VolumeKind.Area) =>
        new(Guid.CreateVersion7(), new Volume(kind, Footprint.Rect(width, length), new Point2(0, 0), new Yaw(0), 0, 3, d, null), new TerrainTransform(new Point3(x, y, 0), new Yaw(0), 1));

    static readonly WorldVolume Wall = Piece(20, 24, 1, 48, TerrainDeclarations.Impassable, VolumeKind.Solid),
        Wood = Piece(20, 24, 3, 48, TerrainDeclarations.Difficult), Smog = Piece(20, 24, 3, 48, TerrainDeclarations.Dangerous);

    static MoveRegion Legal(double allowance, string rule, double within, double less = 0, IReadOnlyList<Guid>? ids = null, IReadOnlyList<Guid>? jumping = null, params WorldVolume[] volumes)
    {
        List<Guid> Named(TerrainDeclarations d) => [.. volumes.Where(v => v.Volume.Declarations.HasFlag(d)).Select(v => v.Id)];
        return new(ids ?? [A], allowance, Named(TerrainDeclarations.Impassable), Named(TerrainDeclarations.Difficult), 6, DangerousVolumeIds: Named(TerrainDeclarations.Dangerous),
            Jumps: [new JumpOffer(rule, within, less, jumping ?? ids ?? [A])]);
    }

    static MoveRegions Regions(MoveRegion legal, WorldVolume[] volumes, params PlacedModel[] starts) =>
        new(legal.ModelIds.Zip(starts).ToDictionary(x => x.First, x => x.Second), legal, volumes, Size, []);

    // --- Where a ghost is held -------------------------------------------------------------------------------------

    [Fact]
    public void A_ghost_is_held_where_walk_and_jump_together_end()
    {
        var regions = Regions(Legal(12, Teleport, 6), [], At(10, 24));
        Assert.Equal(28, regions.Clamp(A, new Point2(40, 24)).X, 3);
        Assert.True(regions.Reaches(A, new Point2(28, 24)));
        Assert.False(regions.Reaches(A, new Point2(28.1, 24)));
        Assert.Equal(22, Regions(Legal(12, Ethereal, 6, 6), [], At(10, 24)).Clamp(A, new Point2(40, 24)).X, 3);   // its jump only takes the place of walking
    }

    [Fact]
    public void A_model_no_offer_names_is_held_to_its_walk()
    {
        var legal = Legal(12, Teleport, 6, ids: [A, B], jumping: [A]);
        var regions = Regions(legal, [], At(10, 24), At(10, 30));
        Assert.Equal(28, regions.Clamp(A, new Point2(40, 24)).X, 3);
        Assert.Equal(22, regions.Clamp(B, new Point2(40, 30)).X, 3);
        Assert.Null(regions.Jump(B));
        Assert.Equal(Teleport, regions.Jump(A)!.Rule);
        Assert.True(regions.Jumps([A, B])); Assert.False(regions.Jumps([B]));
    }

    [Fact]
    public void A_model_an_earlier_jump_slowed_walks_that_much_less()
    {
        var legal = Legal(12, Teleport, 6, ids: [A, B]) with { Jumps = null, Slowed = new Dictionary<Guid, double> { [A] = 5 } };
        var regions = Regions(legal, [], At(10, 24), At(10, 30));
        Assert.Equal(17, regions.Clamp(A, new Point2(40, 24)).X, 3);
        Assert.Equal(22, regions.Clamp(B, new Point2(40, 30)).X, 3);
        Assert.Equal((7.0, 0.0), (regions.Readout(A, new Point2(17, 24), 12).Own, Math.Round(regions.Readout(A, new Point2(17, 24), 12).Remaining!.Value, 6)));
        Assert.Null(regions.Readout(B, new Point2(17, 30), 12).Own);
    }

    // --- What it reads ----------------------------------------------------------------------------------------------

    [Fact]
    public void A_readout_has_the_walk_and_the_jump_apart()
    {
        var regions = Regions(Legal(12, Teleport, 6, volumes: Wall), [Wall], At(16, 24));
        var over = regions.Readout(A, new Point2(24, 24), 12);
        Assert.Equal(Teleport, over.Jump!.Rule);
        Assert.InRange(over.Jump.Length, 1 + Round.A, 6);                                  // over the wall with its whole base
        Assert.Equal(8, over.Distance + over.Jump.Length, 3);
        Assert.Equal(12 - over.Distance, over.Remaining!.Value, 6);
        Assert.Null(regions.Readout(A, new Point2(12, 24), 12).Jump);                      // a walk will do
        var ethereal = Regions(Legal(12, Ethereal, 6, 6, volumes: Wall), [Wall], At(16, 24)).Readout(A, new Point2(24, 24), 12);
        Assert.Equal(6, ethereal.Own);
        Assert.Equal(6 - ethereal.Distance, ethereal.Remaining!.Value, 6);
        Assert.False(ethereal.OverAllowance);
    }

    [Fact]
    public void A_ghost_not_moved_reads_nothing_and_builds_no_reach()
    {
        var regions = Regions(Legal(12, Teleport, 6), [], At(10, 24));
        Assert.Equal((0.0, 12.0), (regions.Readout(A, new Point2(10, 24), 12).Distance, regions.Readout(A, new Point2(10, 24), 12).Remaining!.Value));
        Assert.False(regions.Built(A));
    }

    [Fact]
    public void Passing_over_a_wood_leaves_the_unit_its_allowance_and_landing_in_it_does_not()
    {
        var regions = Regions(Legal(12, Teleport, 6, volumes: Wood), [Wood], At(16, 24));
        Assert.Equal(12, regions.Allowance(new Dictionary<Guid, Point2> { [A] = new(26, 24) }));
        Assert.Equal(6, regions.Allowance(new Dictionary<Guid, Point2> { [A] = new(20, 24) }));
    }

    /// <summary>Issue #167: A lands in the wood, so B, which has no wood in its reach, is held to 6" too and must answer with its jump.</summary>
    [Theory]
    [InlineData(Teleport, 0)]
    [InlineData(Ethereal, 6)]
    public void A_model_with_no_wood_in_reach_jumps_once_another_is_in_one(string rule, double less)
    {
        var wood = Piece(26, 24, 4, 4, TerrainDeclarations.Difficult);
        var regions = Regions(Legal(12, rule, 6, less, ids: [A, B], volumes: wood), [wood], At(15, 24), At(1, 24));
        var to = new Dictionary<Guid, Point2> { [A] = new(25, 24), [B] = new(11, 24) };
        Assert.Equal(6, regions.Allowance(to));
        Assert.True(regions.Reaches(B, to[B], 6));                 // the drag lets it down there
        var route = regions.Route(B, to[B], capped: true)!;
        Assert.True(route.Jump is not null && route.Distance <= 6 + 1e-6, $"jump {route.Jump}, walks {route.Distance}");
    }

    // --- The area ---------------------------------------------------------------------------------------------------

    static bool Holds(IReadOnlyList<Point2>? triangles, Point2 p)
    {
        for (var i = 0; triangles is not null && i + 2 < triangles.Count; i += 3)
        {
            double S(Point2 a, Point2 b) => (b - a).Cross(p - a);
            var (x, y, z) = (S(triangles[i], triangles[i + 1]), S(triangles[i + 1], triangles[i + 2]), S(triangles[i + 2], triangles[i]));
            if (x >= -1e-9 && y >= -1e-9 && z >= -1e-9 || x <= 1e-9 && y <= 1e-9 && z <= 1e-9) return true;
        }
        return false;
    }

    [Fact]
    public async Task The_walks_area_comes_without_the_jumps_and_the_jumps_adds_a_fourth_band()
    {
        var regions = Regions(Legal(6, Teleport, 3, volumes: Wall), [Wall], At(17, 24));
        var walk = (await regions.AreaAsync([A]))[0].Area;
        Assert.Null(walk.Jump);
        Assert.False(Holds(walk.Clear, new Point2(22, 24)));
        var whole = (await regions.JumpAreaAsync([A]))[0].Area;
        Assert.True(Holds(whole.Clear, new Point2(14, 24)));
        Assert.True(Holds(whole.Jump, new Point2(21.5, 24)));
        Assert.False(Holds(whole.Clear, new Point2(21.5, 24)));
        Assert.False(Holds(whole.Jump, new Point2(14, 24)));
        Assert.Same(whole, regions.JumpArea([A]));                                          // kept
    }

    // --- The answer --------------------------------------------------------------------------------------------------

    static readonly Guid M0 = TableUx.ModelOf(TableUx.Squad), M1 = TableUx.ModelOf(TableUx.Squad, 1);

    [Fact]
    public void The_answer_says_where_each_model_jumps_and_nothing_for_one_that_walks()
    {
        var p = TableUx.After(TableUx.Deploy);
        Point2 Stands(Guid id) => ((OnTable)p.Models[id].Location).Placement.Position.Horizontal;
        var legal = new MoveRegion([M0, M1], 6, [], [], null, Jumps: [new JumpOffer(Teleport, 3, 0, [M0, M1])]);
        var regions = MoveRegions.Of(p, legal, [], Size);
        var (far, near) = (Stands(M0) + new Point2(0, 8.5), Stands(M1) + new Point2(0, 2));
        var proposed = new Dictionary<Guid, Point3> { [M0] = new(far.X, far.Y, 0), [M1] = new(near.X, near.Y, 0) };
        var answer = AskAnswers.Move(p, legal, proposed, new Dictionary<Guid, Yaw>(), false, null, regions);
        var jump = Assert.Single(answer.Jumps!);
        var route = regions.Route(M0, far)!;
        Assert.Equal((M0, Teleport), (jump.ModelId, jump.Rule));
        Assert.Equal((route.Points[route.Jump!.Value], route.Points[route.Jump.Value + 1]), (jump.From.Position.Horizontal, jump.To.Position.Horizontal));
        Assert.Equal(2, answer.Moves.Count);
        Assert.Null(AskAnswers.Move(p, legal, new Dictionary<Guid, Point3>(proposed) { [M0] = new(Stands(M0).X, Stands(M0).Y + 3, 0) }, new Dictionary<Guid, Yaw>(), false, null, regions).Jumps);
    }

    // --- The path -----------------------------------------------------------------------------------------------------

    static ModelPath PathOf(MoveRegion legal, WorldVolume[] volumes, PlacedModel start, Point2 to) =>
        Assert.Single(MovePaths.Proposed(Regions(legal, volumes, start), new Dictionary<Guid, PlacedModel> { [A] = start }, legal, volumes, new Dictionary<Guid, Point3> { [A] = to.Flat() }));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Marks_run_along_the_walks_and_dashes_along_the_jump(bool vehicle)
    {
        var path = PathOf(Legal(12, Teleport, 6, volumes: Wall), [Wall], At(12, 24), new Point2(26, 24));
        var jump = path.Jump!;
        Assert.Equal((Teleport, $"Teleport {DecisionCard.Inches(jump.Length)}"), (jump.Rule, jump.Label));
        var marks = PathMarks.Of(path, vehicle);
        var dashes = marks.Where(m => m.Kind == MarkKind.Dash).ToList();
        Assert.True(dashes.Count >= 2);
        Assert.All(dashes, d => Assert.InRange(d.At.X, jump.From.X, jump.To.X));
        Assert.All(dashes, d => Assert.Equal(-90, d.Facing.Degrees, 6));                   // along the jump, eastwards
        var prints = marks.Where(m => m.Kind != MarkKind.Dash).ToList();
        Assert.NotEmpty(prints);
        Assert.All(prints, m => Assert.False(m.At.X > jump.From.X + 1e-6 && m.At.X < jump.To.X - (vehicle ? Round.A / 2 + 0.2 : 1e-6), $"a print at {m.At}"));
        Assert.Contains(prints, m => m.Station > jump.From.X - 12);                         // the second walk goes on from the first one's length
        Assert.Equal(prints.OrderBy(m => m.Station).Select(m => m.Station), prints.Select(m => m.Station).Order());
    }

    [Fact]
    public void Smog_jumped_over_owes_no_test_and_smog_landed_in_does()
    {
        var legal = Legal(12, Teleport, 6, volumes: Smog);
        Assert.Empty(PathOf(legal, [Smog], At(16, 24), new Point2(26, 24)).Dangerous);
        var into = PathOf(legal, [Smog], At(12, 24), new Point2(20, 24));
        Assert.Equal([Smog.Id], into.Dangerous);
        Assert.Contains(A, MovePaths.Marks([into]).Keys);
    }

    [Fact]
    public void A_ghost_that_stayed_put_keeps_its_path_with_its_jump()
    {
        var legal = Legal(12, Teleport, 6, volumes: Wall); var start = At(12, 24);
        var cache = new MovePathCache(Regions(legal, [Wall], start), new Dictionary<Guid, PlacedModel> { [A] = start }, legal, [Wall]);
        var to = new Dictionary<Guid, Point2> { [A] = new(26, 24) };
        var first = Assert.Single(cache.Proposed(to));
        Assert.NotNull(first.Jump);
        Assert.Same(first, Assert.Single(cache.Proposed(to)));
    }

    [Fact]
    public void One_label_a_rule_on_its_longest_jump()
    {
        PathJump J(string rule, double length) => new(rule, new Point2(0, 0), new Point2(length, 0));
        Assert.Equal([J(Teleport, 5), J(Ethereal, 1)], MovePaths.Labels([J(Teleport, 2), J(Ethereal, 1), J(Teleport, 5)]));
    }

    // --- After the move, from the log --------------------------------------------------------------------------------

    static Placement Spot(double x, double y) => new(new Point3(x, y, 0), new Yaw(0));
    static ModelRelocation Go(Guid m, double from, double to) => new(m, new OnTable(Spot(from, 24)), new OnTable(Spot(to, 24)));

    static IReadOnlyList<GameEvent> Log(MoveRegion legal, StepCompleted step) => [.. new EventPayload[]
    {
        new AskOpened(new Ask(Guid.CreateVersion7(), "move", "Move", [TableUx.T1], legal, false, false, null, null) with { FrameId = step.FrameId }), step,
    }.Select((x, i) => new GameEvent(i + 1, null, x, null))];

    [Fact]
    public void The_kept_path_shows_the_jump_the_server_recorded()
    {
        var legal = Legal(12, Teleport, 6, volumes: Wall); var frame = Guid.CreateVersion7();
        // The server drew the landing in: the record says where the model jumped and ended, not the answer.
        var step = new StepCompleted(frame, "move", new Destinations([Go(A, 12, 24.8)], false, [new ModelJump(A, Teleport, Spot(18.5, 24), Spot(22, 24))]), [],
            [new ModelsMoved([Go(A, 12, 18.5)]), new ModelsMoved([Go(A, 18.5, 22)], Teleport), new ModelsMoved([Go(A, 22, 25)])]);
        var segment = Assert.Single(MovePaths.Last(Log(legal, step)));
        Assert.Equal(25, ((OnTable)Assert.Single(segment.Moves).To).Placement.Position.X);
        var path = Assert.Single(MovePaths.Measured(segment, _ => new ModelBody(Round, 1.5), [Wall], Size, []));
        Assert.Equal((Teleport, new Point2(18.5, 24), new Point2(22, 24)), (path.Jump!.Rule, path.Jump.From, path.Jump.To));
        Assert.Equal([new Point2(12, 24), new Point2(18.5, 24), new Point2(22, 24), new Point2(25, 24)], path.Route);
    }

    [Fact]
    public void The_distance_a_model_has_used_leaves_its_jump_out()
    {
        var start = new SequenceStarted(Guid.CreateVersion7(), "rush", new SequenceContext(TableUx.Squad.Id, [], [], "Rush"));
        var frame = TableUx.After(TableUx.Deploy, start, new StepCompleted(start.FrameId, "move", null, [],
            [new ModelsMoved([Go(M0, 10, 13)]), new ModelsMoved([Go(M0, 13, 18)], Teleport), new ModelsMoved([Go(M0, 18, 20)])])).Stack.Single(f => f.Id == start.FrameId);
        Assert.Equal(5, MoveRuler.UsedInFrame(frame, M0), 6);
    }

    // --- The card ------------------------------------------------------------------------------------------------------

    static CardHead HeadOf(MoveRegion legal)
    {
        var start = new SequenceStarted(Guid.CreateVersion7(), "rush", new SequenceContext(TableUx.Squad.Id, [], [], "Rush"));
        var p = TableUx.After(TableUx.Deploy, start);
        return DecisionCard.Head(new Ask(Guid.CreateVersion7(), "move", "Move", [TableUx.T1], legal, false, false, null, null), p, new Names(TableUx.Game, p));
    }

    [Fact]
    public void The_card_is_titled_by_the_walk_and_the_jump_and_never_adds_them_up()
    {
        var head = HeadOf(Legal(12, Teleport, 6, ids: [M0, M1]));
        Assert.Equal(("Rush 12\" + Teleport 6\"", (string?)null), (head.Full, head.Prompt));
        Assert.Equal("Rush 6\" + Ethereal 6\"", HeadOf(Legal(12, Ethereal, 6, 6, ids: [M0, M1])).Full);
        var some = HeadOf(Legal(12, Ethereal, 6, 6, ids: [M0, M1], jumping: [M0]));
        Assert.Equal(("Rush", "1 of 2 models: 6\" + Ethereal 6\""), (some.Full, some.Prompt));
        Assert.Equal("Rush", HeadOf(Legal(12, Teleport, 6, ids: [M0, M1]) with { Jumps = null }).Full);
    }

    [Fact]
    public void Another_team_waits_on_the_action_alone()
    {
        var start = new SequenceStarted(Guid.CreateVersion7(), "rush", new SequenceContext(TableUx.Squad.Id, [], [], "Rush"));
        var p = TableUx.After(TableUx.Deploy, start);
        Assert.Equal("Rush", DecisionCard.Doing(new Ask(Guid.CreateVersion7(), "move", "Move", [TableUx.T1], Legal(12, Teleport, 6, ids: [M0, M1]), false, false, null, null), p, new Names(TableUx.Game, p)));
    }

    [Fact]
    public void The_bar_shows_walk_and_jump_apart()
    {
        var offer = new JumpOffer(Teleport, 6, 0, [A]);
        var none = DecisionCard.Bar([MoveRuler.Read(0, 12)], 12, null, offer);
        Assert.Equal(("0\" of 12\"", "0\" of 6\"", 0.0), (none.Text, none.Jump!.Text, none.Jump.Fraction));
        var bar = DecisionCard.Bar([MoveRuler.Read(9, 12), MoveRuler.Read(4, 12, jump: new RulerJump(Teleport, 3))], 12, null, offer);
        Assert.Equal(("9\" of 12\"", "3\" of 6\"", 0.75, 0.5, false), (bar.Text, bar.Jump!.Text, bar.Fraction, bar.Jump.Fraction, bar.Over));
        // Ethereal's walk is held to 6": the bar reads the farthest walker against what it may walk.
        var slowed = DecisionCard.Bar([MoveRuler.Read(5, 12, jump: new RulerJump(Ethereal, 6), own: 6)], 12, null, new JumpOffer(Ethereal, 6, 6, [A]));
        Assert.Equal(("5\" of 6\"", "6\" of 6\""), (slowed.Text, slowed.Jump!.Text));
        // Farther than it may go comes first, though another walked farther.
        Assert.True(DecisionCard.Bar([MoveRuler.Read(11, 12), MoveRuler.Read(8, 12, own: 6)], 12, null, offer).Over);
    }

    // --- By hand: which distance a drag spends -----------------------------------------------------------------------

    [Fact]
    public void A_drag_spends_the_walk_until_the_jump_is_picked()
    {
        var hand = new MoveHand(); var (ask, unit) = (Guid.CreateVersion7(), Guid.CreateVersion7());
        var legal = Legal(12, Teleport, 6);
        Assert.False(hand.Jump(ask, unit, legal));
        hand.Take(ask, jump: true);
        Assert.True(hand.Jump(ask, unit, legal));
        Assert.False(hand.Jump(ask, unit, legal with { Jumps = null }));
        hand.Take(ask, jump: false);
        Assert.False(hand.Jump(ask, unit, legal));
    }

    [Fact]
    public void The_jump_picked_with_a_drag_down_is_in_hand_on_the_units_next_Ask_alone()
    {
        var hand = new MoveHand(); var (first, next, later, unit) = (Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7());
        var legal = Legal(12, Teleport, 6);
        hand.Stopped(first, unit);
        Assert.False(hand.Jump(first, unit, legal));                                                         // the stop is on its way
        Assert.True(hand.Jump(next, unit, legal));
        Assert.True(hand.Jump(next, unit, legal));                                                           // drawn again
        Assert.False(hand.Jump(first, unit, legal));                                                         // an undo goes back to the walk
        Assert.False(hand.Jump(later, unit, legal));
        hand.Stopped(first, unit);
        Assert.False(hand.Jump(later, Guid.CreateVersion7(), legal));                                        // another unit's move
        Assert.False(hand.Jump(Guid.CreateVersion7(), unit, legal));
        hand.Stopped(first, unit); hand.Refused();
        Assert.False(hand.Jump(Guid.CreateVersion7(), unit, legal));
    }

    [Fact]
    public void With_the_jump_in_hand_a_ghost_goes_as_far_as_the_jump_alone()
    {
        foreach (var (rule, less) in new[] { (Teleport, 0.0), (Ethereal, 6.0) })
        {
            var regions = Regions(MoveHand.Alone(Legal(12, rule, 6, less, [A, B], [A], Wall)), [Wall], At(17, 24), At(17, 30));
            Assert.Equal(23, regions.Clamp(A, new Point2(40, 24)).X, 3);
            Assert.Equal(17, regions.Clamp(B, new Point2(40, 30)).X, 3);                                     // no jump: it stays
            var read = regions.Readout(A, new Point2(22, 24), 0);
            Assert.Equal((0.0, 5.0, false, ""), (read.Distance, read.Jump!.Length, read.OutOfRange, read.Text));
        }
    }

    [Fact]
    public void The_jump_cannot_be_picked_once_a_drag_has_spent_it()
    {
        var teleport = Legal(12, Teleport, 6, ids: [A, B]); var ethereal = Legal(12, Ethereal, 6, 6, [A, B]);
        Dictionary<Guid, RulerReadout> Read(RulerReadout a, RulerReadout b) => new() { [A] = a, [B] = b };
        var (still, jumped) = (MoveRuler.Read(0, 12), MoveRuler.Read(3, 12, jump: new RulerJump(Teleport, 5)));
        Assert.Null(MoveHand.Spent(teleport, Read(still, still)));
        Assert.Null(MoveHand.Spent(teleport, Read(MoveRuler.Read(12, 12), still)));
        Assert.Null(MoveHand.Spent(teleport, Read(jumped, still)));                                          // one model has its jump left
        Assert.Equal("This drag already uses Teleport", MoveHand.Spent(teleport, Read(jumped, jumped)));
        Assert.Null(MoveHand.Spent(ethereal, Read(MoveRuler.Read(6, 12), MoveRuler.Read(7, 12))));
        Assert.Equal("Ethereal needs 6\" of the move left", MoveHand.Spent(ethereal, Read(MoveRuler.Read(7, 12), MoveRuler.Read(7, 12))));
    }

    [Fact]
    public void With_the_jump_in_hand_the_walks_bar_keeps_what_is_left_of_it()
    {
        var legal = Legal(9.4, Ethereal, 6, 6); var offer = legal.Jumps![0];
        var none = MoveHand.Bar(legal, [MoveRuler.Read(0, 0)], offer);
        Assert.Equal(("0\" of 9.4\"", "0\" of 6\"", false), (none.Text, none.Jump!.Text, none.Over));
        var taken = MoveHand.Bar(legal, [MoveRuler.Read(0, 0), MoveRuler.Read(0, 0, jump: new RulerJump(Ethereal, 2.8))], offer);
        Assert.Equal(("0\" of 3.4\"", "2.8\" of 6\""), (taken.Text, taken.Jump!.Text));
    }

    [Fact]
    public void The_bars_jump_is_the_one_most_models_have()
    {
        var legal = new MoveRegion([A, B, M0], 12, [], [], null, Jumps: [new JumpOffer(Ethereal, 6, 6, [M0]), new JumpOffer(Teleport, 6, 0, [A, B])]);
        Assert.Equal(Teleport, DecisionCard.JumpOf(legal)!.Rule);
        Assert.Null(DecisionCard.JumpOf(legal with { Jumps = null }));
    }

    // --- The log ------------------------------------------------------------------------------------------------------

    static string HeaderAfter(params ModelsMoved[] moved)
    {
        var frame = Guid.CreateVersion7();
        IReadOnlyList<GameEvent> log = [.. new EventPayload[] { TableUx.Deploy,
            new SequenceStarted(frame, "rush", new SequenceContext(TableUx.Squad.Id, [], [], "Rush")), new ActionRecorded(TableUx.Squad.Id, "Rush"),
            new StepCompleted(frame, "move", null, [], moved), new SequenceFinished(frame) }.Select((x, i) => new GameEvent(i + 1, null, x, null))];
        var p = TableUx.After([.. log.Select(e => e.Payload)]);
        return CombatLog.Build(log, new Names(TableUx.Game, p)).OfType<ActivationBlock>().Single().Header;
    }

    [Fact]
    public void The_logs_header_names_walk_and_jump_and_never_adds_them_up()
    {
        Assert.EndsWith("· Rush · moved 12\" · Teleport 6\"", HeaderAfter(new([Go(M0, 10, 18)]), new([Go(M0, 18, 24)], Teleport), new([Go(M0, 24, 28)])));
        Assert.EndsWith("· Rush · Teleport 6\"", HeaderAfter(new ModelsMoved([Go(M0, 10, 16)], Teleport)));
        Assert.EndsWith("· Rush · moved 8\"", HeaderAfter(new ModelsMoved([Go(M0, 10, 18)])));
    }

    [Fact]
    public void A_line_names_the_rule_that_placed_the_models()
    {
        var p = TableUx.After(TableUx.Deploy);
        Assert.Equal($"the game moved {TableUx.Squad.Name} 6.0\" by Teleport", LogText.Describe(new GameEvent(1, null, new ModelsMoved([Go(M0, 10, 16)], Teleport), null), new Names(TableUx.Game, p)));
    }

    // --- The glide ----------------------------------------------------------------------------------------------------

    [Fact]
    public void A_walk_a_jump_and_a_walk_play_in_turn()
    {
        var plan = new GlidePlan(); var frame = Guid.CreateVersion7(); var unit = Guid.CreateVersion7();
        plan.Observe(new GameEvent(1, null, new SequenceStarted(frame, "charge", new SequenceContext(unit, [], [], "Charge")), null));
        var step = new GameEvent(2, null, new StepCompleted(frame, "move", null, [],
            [new ModelsMoved([Go(A, 0, 6), Go(B, 0, 3)]), new ModelsMoved([Go(A, 6, 9)], Teleport), new ModelsMoved([Go(A, 9, 12)])]), null);
        var glides = plan.Of(step, _ => unit);
        var mine = glides.Where(g => g.Move.ModelId == A).ToList();
        Assert.Equal([GlideKind.Walk, GlideKind.Jump, GlideKind.Charge], mine.Select(g => g.Kind));
        Assert.Equal([0, mine[0].Seconds, mine[0].Seconds + mine[1].Seconds], mine.Select(g => g.Delay));
        var other = Assert.Single(glides, g => g.Move.ModelId == B);
        Assert.Equal((GlideKind.Charge, 0.0), (other.Kind, other.Delay));                    // its only leg is the charge itself
    }

    [Fact]
    public void Along_its_legs_a_model_is_on_the_one_playing_and_a_jump_goes_through_the_air()
    {
        Glide[] legs = [new(Go(A, 0, 6), GlideKind.Walk, 6, 0.5), new(Go(A, 6, 9), GlideKind.Jump, 3, 0.4, 0.5), new(Go(A, 9, 12), GlideKind.Walk, 3, 0.5, 0.9)];
        Assert.Same(legs[0], GlideCurve.At(legs, 0.2).Leg);
        var (leg, middle) = GlideCurve.At(legs, 0.7);
        Assert.Same(legs[1], leg);
        Assert.Equal((0.5, GlideCurve.Hop), (Math.Round(middle.Along, 6), Math.Round(middle.Lift, 6)));
        Assert.Equal((legs[2], 1.0), (GlideCurve.At(legs, 5).Leg, GlideCurve.At(legs, 5).Point.Along));
        Assert.Equal(0, GlideCurve.At(legs[1], 0).Lift, 9); Assert.Equal(0, GlideCurve.At(legs[1], 1).Lift, 9);
    }
}

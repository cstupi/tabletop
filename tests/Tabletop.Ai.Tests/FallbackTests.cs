using Tabletop.Content;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Ai.Tests;

/// <summary>The answer the AI gives when it has no better one is always inside the legal set.</summary>
public class FallbackTests
{
    static AskAnswer Answer(TestGame g) => Assert.IsType<AnswerAsk>(g.Player.Fallback()!.Command).Answer;
    static AskOption Choice(string id) => new(id, id, []);

    [Fact]
    public void An_option_offered()
    {
        var g = new TestGame();
        g.Open("choose_effect", new Options([Choice("a"), Choice("b")]));
        Assert.Contains(Assert.IsType<Chosen>(Answer(g)).OptionId, new[] { "a", "b" });
    }

    [Fact]
    public void An_activation_is_never_passed()
    {
        var g = new TestGame();
        g.Open(AskQuestions.Activate, new Options([Choice($"{g.MyUnits[0].Id:N}/Advance"), Choice($"{g.MyUnits[0].Id:N}/Hold")]), pass: true);
        Assert.EndsWith("/Hold", Assert.IsType<Chosen>(Answer(g)).OptionId);
    }

    [Theory]
    [InlineData(true, GameOverChoices.Continue)]
    [InlineData(false, GameOverChoices.End)]
    public void The_end_of_the_game_is_the_persons_to_call(bool person, string choice)
    {
        var g = new TestGame(person);
        g.Open(AskQuestions.GameOver, new Options([Choice(GameOverChoices.End), Choice(GameOverChoices.Continue)]));
        Assert.Equal(choice, Assert.IsType<Chosen>(Answer(g)).OptionId);
    }

    [Theory]
    [InlineData(1, 1, 1)]
    [InlineData(0, 2, 0)]
    [InlineData(2, 3, 2)]
    public void As_many_pieces_as_it_must(int min, int max, int picked)
    {
        var g = new TestGame();
        var ids = g.TheirUnits.Take(3).Select(u => u.Id).ToList();
        g.Open("spell_targets", new PieceSelection(ids, min, max));
        var answer = Assert.IsType<SelectedPieces>(Answer(g)).PieceIds;
        Assert.Equal(picked, answer.Count);
        Assert.Subset(ids.ToHashSet(), answer.ToHashSet());
    }

    [Fact]
    public void Every_wound_laid_the_wounded_model_first()
    {
        var g = new TestGame();
        var bikes = g.MyUnits.Single(u => u.Name.Contains("Bikers"));
        g.Player.Receive(new ModelFacts(bikes.Models.ToDictionary(m => m.Id, _ => 3)));
        g.Play(new WoundsSet(bikes.Models[1].Id, 1));
        g.Open("remove_casualties", new Allocation([.. bikes.Models.Select(m => m.Id)], 3));
        var counts = Assert.IsType<Allocated>(Answer(g)).Counts;
        Assert.Equal(3, counts.Values.Sum());
        Assert.Equal(2, counts[bikes.Models[1].Id]);
    }

    [Fact]
    public void Each_weapon_at_a_target_it_may_take()
    {
        var g = new TestGame();
        var (a, b, c) = (g.TheirUnits[0].Id, g.TheirUnits[1].Id, g.TheirUnits[2].Id);
        g.Open("declare_targets", new Assignment([Choice("x"), Choice("y"), Choice("z")], [a, b, c], 1,
            new Dictionary<string, IReadOnlyList<Guid>> { ["x"] = [a, b], ["y"] = [b], ["z"] = [c] }));
        var targets = Assert.IsType<Assigned>(Answer(g)).Targets;
        Assert.Equal(new Dictionary<string, Guid> { ["x"] = b, ["y"] = b }, targets);
    }

    [Fact]
    public void No_tokens()
    {
        var g = new TestGame();
        g.Open(AskQuestions.SpendTokens, new TokenSpend(new Dictionary<Guid, int> { [g.MyUnits[0].Models[0].Id] = 2 }));
        Assert.Empty(Assert.IsType<TokensSpent>(Answer(g)).Counts);
    }

    [Fact]
    public void A_marker_where_it_may_be_dropped()
    {
        var g = new TestGame();
        var legal = new MarkerPlacement(Guid.NewGuid(), [new PlacedModel(new ModelBody(Base.Circle(1.26), 1.5), new Placement(new Point3(71.9, 0.2, 0), new Yaw(0)))], 1);
        g.Open("drop_marker", legal);
        var at = Assert.IsType<MarkerPlaced>(Answer(g)).Position;
        Assert.True(legal.Allows(at.Horizontal));
        Assert.InRange(at.X, 0, 72);
        Assert.InRange(at.Y, 0, 48);
    }

    [Fact]
    public void A_pass_when_a_move_may_be_passed()
    {
        var g = new TestGame();
        g.Stand(g.MyUnits[0], 10, 40);
        g.Open("move", TestGame.Region(g.MyUnits[0], 6), pass: true);
        Assert.IsType<Passed>(Answer(g));
    }

    [Fact]
    public void Standing_still_when_a_move_may_not_be_passed()
    {
        var g = new TestGame();
        g.Stand(g.MyUnits[0], 10, 40);
        g.Open("move", TestGame.Region(g.MyUnits[0], 6));
        Assert.All(Assert.IsType<Destinations>(Answer(g)).Moves, m => Assert.Equal(m.From, m.To));
    }

    [Fact]
    public void A_charge_ends_in_contact()
    {
        var g = new TestGame();
        var (mine, theirs) = (g.MyUnits[1], g.TheirUnits[1]);
        g.Stand(mine, 10, 20); g.Stand(theirs, 10, 26);
        g.Open("move", TestGame.Region(mine, 12) with { Separation = null, ContactWith = [.. theirs.Models.Select(m => m.Id)], ContactGrace = 0.5, ContactVertical = 3 });
        var ends = Ends(mine, Assert.IsType<Destinations>(Answer(g)));
        var targets = theirs.Models.Select((m, i) => Body(m, 10 + i * 1.6, 26)).ToList();
        Assert.True(ends.Min(e => targets.Min(t => Distance.EdgeToEdge(e, t))) <= 0.5);
        Assert.DoesNotContain(ends, e => targets.Any(t => Overlap.Bases(e, t)));
    }

    [Fact]
    public void A_unit_out_of_coherency_closes_up_even_when_it_may_pass()
    {
        var g = new TestGame();
        var unit = g.MyUnits[1];
        g.Stand(unit, 10, 40, step: 3.5);
        g.Open("move", TestGame.Region(unit, 12), pass: true);
        Assert.True(Coherency.Check(Ends(unit, Assert.IsType<Destinations>(Answer(g))), 1, 3, 9).Coherent);
    }

    [Fact]
    public void A_deploy_question_takes_a_unit()
    {
        var g = new TestGame(deploy: true);
        g.Open(AskQuestions.Deploy, new PieceSelection([.. g.MyUnits.Select(u => u.Id)], 1, 1), pass: true);
        Assert.Single(Assert.IsType<SelectedPieces>(Answer(g)).PieceIds);
    }

    [Fact]
    public void Every_unit_finds_room_in_the_zone()
    {
        var g = new TestGame(deploy: true);
        var placed = new List<PlacedModel>();
        foreach (var unit in g.MyUnits)
        {
            var ends = Deploy(g, unit);
            Assert.Equal(unit.Models.Count, ends.Count);
            Assert.All(ends, e => Assert.True(ZoneStyles.BaseFullyWithin(ZoneStyles.ShapesOf(ZoneStyles.Frontline)[1], new TableSize(72, 48), e)));
            Assert.DoesNotContain(ends, e => placed.Any(o => Overlap.Bases(e, o)));
            Assert.True(Coherency.Check(ends, 1, 3, 9).Coherent);
            placed.AddRange(ends);
        }
    }

    [Fact]
    public void A_zone_with_no_room_is_no_exception()
    {
        var wall = new TerrainPlacement(Guid.CreateVersion7(), VisualRef.OfBuiltin("wall"), new Point3(36, 6, 0), new Yaw(0), 1,
            [new TerrainVolume(Guid.CreateVersion7(), new Volume(VolumeKind.Solid, Footprint.Rect(72, 12), new Point2(0, 0), new Yaw(0), 0, 5, TerrainDeclarations.Impassable, null))]);
        var g = new TestGame(deploy: true, terrain: [wall]);
        var unit = g.MyUnits[0];
        g.Close(g.Open(AskQuestions.Deploy, new PieceSelection([unit.Id], 1, 1)), new SelectedPieces([unit.Id]));
        Assert.Null(g.Player.Fallback());
    }

    static List<PlacedModel> Deploy(TestGame g, Unit unit)
    {
        g.Close(g.Open(AskQuestions.Deploy, new PieceSelection([unit.Id], 1, 1)), new SelectedPieces([unit.Id]));
        var moves = Assert.IsType<MoveModels>(g.Player.Fallback()!.Command).Moves;
        g.Play(new ModelsMoved(moves));
        return [.. moves.Select(m => new PlacedModel(BodyOf(unit, m.ModelId), ((OnTable)m.To).Placement))];
    }

    static ModelBody BodyOf(Unit unit, Guid id) { var m = unit.Models.Single(x => x.Id == id); return new ModelBody(m.Base, m.Height); }
    static PlacedModel Body(ModelSlot m, double x, double y) => new(new ModelBody(m.Base, m.Height), new Placement(new Point3(x, y, 0), new Yaw(0)));
    static List<PlacedModel> Ends(Unit unit, Destinations d) => [.. d.Moves.Select(m => new PlacedModel(BodyOf(unit, m.ModelId), ((OnTable)m.To).Placement))];
}

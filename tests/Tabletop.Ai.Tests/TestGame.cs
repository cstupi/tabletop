using Tabletop.Ai.Armies;
using Tabletop.Ai.Thinking;
using Tabletop.Content;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Ai.Tests;

/// <summary>A game as the socket tells it: the AI on team 2, a person (or another computer) on team 1, both with the AI's army.</summary>
sealed class TestGame
{
    public readonly Guid Mine = Guid.CreateVersion7(), Theirs = Guid.CreateVersion7(), MyTeam = Guid.CreateVersion7(), TheirTeam = Guid.CreateVersion7();
    public readonly Board Board;
    public readonly GameInfo Game;
    public readonly ComputerPlayer Player;
    long _seq;

    public TestGame(bool person = true, IReadOnlyList<TerrainPlacement>? terrain = null, IReadOnlyList<Marker>? markers = null,
        ComputerLevel level = ComputerLevel.Medium, bool deploy = false, Func<Army, Army>? theirs = null, Func<Army, Army>? mine = null, Action<Decided>? watch = null, Weights? weights = null)
    {
        Game = new GameInfo(Guid.CreateVersion7(), "Test", GameStatus.Playing, Theirs, RuleSets.Gf360Id, "hash", SchedulerShape.AlternatingActivation, Enforcement.Strict,
            false, 0, [new Team(TheirTeam, 1), new Team(MyTeam, 2)],
            [new Participant(Theirs, person ? Guid.CreateVersion7() : null, "Ann", TheirTeam, null), new Participant(Mine, null, "AI · Medium", MyTeam, null)]);
        var zones = ZoneStyles.ShapesOf(ZoneStyles.Frontline).Select((s, i) => new DeploymentZone(Guid.CreateVersion7(), s, i + 1)).ToList();
        var own = ComputerArmies.For(RuleSets.Gf360Id, "Battle Brothers");
        var enemy = ComputerArmies.For(RuleSets.Gf360Id, "Battle Brothers");
        Board = new Board(new TableState(Guid.CreateVersion7(), "Table", new TableSize(72, 48), VisualRef.OfBuiltin("grass"), terrain ?? [], markers ?? [], zones),
        [
            new ArmyInPlay(Theirs, ArmySnapshot.Of(theirs?.Invoke(enemy) ?? enemy, Guid.CreateVersion7())),
            new ArmyInPlay(Mine, ArmySnapshot.Of(mine?.Invoke(own) ?? own, Guid.CreateVersion7())),
        ]);
        Player = new ComputerPlayer(level, 1, weights) { Watch = watch };
        Player.Receive(new Welcome(Mine, Game));
        Player.Receive(new BoardMessage(Board));
        if (deploy) Play(new PhaseStarted("deployment"));
    }

    public IReadOnlyList<Unit> MyUnits => Board.Armies[1].Snapshot.Units;
    public IReadOnlyList<Unit> TheirUnits => Board.Armies[0].Snapshot.Units;
    public long Seq => _seq;

    public void Play(params EventPayload[] events) =>
        Player.Receive(new EventsMessage([.. events.Select(e => new GameEvent(++_seq, null, e, null))]));

    public Ask Open(string question, LegalSet legal, bool pass = false, Guid? team = null)
    {
        var ask = new Ask(Guid.CreateVersion7(), question, question, [team ?? MyTeam], legal, pass, false, null, null);
        Play(new AskOpened(ask));
        return ask;
    }

    public void Close(Ask ask, AskAnswer answer) => Play(new AskAnswered(ask.Id, ask.Teams[0], answer, false), new AskClosed(ask.Id, [new TeamAnswer(ask.Teams[0], answer)]));

    /// <summary>A unit stood in a row from its first model's place.</summary>
    public void Stand(Unit unit, double x, double y, double step = 1.6) => Play(new ModelsMoved([.. unit.Models.Select((m, i) =>
        new ModelRelocation(m.Id, new OnShelf(), new OnTable(new Placement(new Point3(x + i * step, y, 0), new Yaw(0)))))]));

    /// <summary>The server's facts for the units on the table: a move of 6" and 12", a Fast unit's 8" and 16".</summary>
    public void Facts()
    {
        var threats = Board.Armies.SelectMany(a => a.Snapshot.Units).ToDictionary(u => u.Id, u => u.Models.Any(m => m.Properties.Any(p => p.Name == "Fast"))
            ? new UnitThreat(16, 8, new Dictionary<Guid, double>()) : new UnitThreat(12, 6, new Dictionary<Guid, double>()));
        Player.Receive(new ModelFacts(Board.Armies.SelectMany(a => a.Snapshot.Units).SelectMany(u => u.Models)
            .ToDictionary(m => m.Id, m => m.Properties.FirstOrDefault(p => p.Name == "Tough")?.Parameter ?? 1), Threats: threats));
    }

    /// <summary>The position as the AI's thinking reads it.</summary>
    public Battle Table() => new(Player.Position(new OwedAnswer(new Ask(Guid.CreateVersion7(), "", "", [MyTeam], new Confirmation(), false, false, null, null))));

    /// <summary>Every action of every unit named.</summary>
    public static IReadOnlyList<AskOption> Offers(IReadOnlyList<Unit> units) =>
        [.. units.SelectMany(u => new[] { "Hold", "Advance", "Rush", "Charge" }.Select(a => new AskOption($"{u.Id:N}/{a}", $"{u.Name}: {a}", [u.Id])))];

    public static MoveRegion Region(Unit unit, double inches) => new([.. unit.Models.Select(m => m.Id)], inches, [], [], null, Separation: 1);
}

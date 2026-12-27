using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Tabletop.Client.Core;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Client.Tests;

/// <summary>
/// Renders Godot's combat log, and its text (LogSheet, summary and detailed), into viewer/tests/fixtures/combatlog.json, which the viewer's
/// Vitest renders through its TypeScript port and compares line for line (browser play plan D3). `skirmish` and `terrain` are the viewer's
/// whole sim games with their welcome and board; `charge` is the owner's game 01a126db with no projection; `worked` a built attack with every
/// detailed-log field; `spears`, `gunline`, `indirect` and `spells` are 3.6 rules-suite games (viewer/tests/fixtures/log/, written by
/// tests/Tabletop.Viewer.Tests/CombatLogFixtureLogTests.cs): Impact and melee, faces that set off rules, cover applied and ignored, spell hits; `deadly` a 3.5.1 Deadly and Blast game; `jumps` a built Rush with a walk, a jump by a rule and a walk. Written only with
/// TABLETOP_WRITE_FIXTURES=1; a plain run fails when the checked-in file differs.
/// </summary>
public class CombatLogViewerFixtureTests
{
    sealed record Row(int Depth, string Kind, long Seq, bool Undone, string Text, string? Title = null, string? Result = null,
        string? Outcome = null, string? Chain = null, IReadOnlyList<string>? Details = null, IReadOnlyList<string>? Worked = null);

    sealed record Undo(long ToSeq, string Tooltip, IReadOnlyList<string> LostRolls);

    /// <summary>A LogSheet paragraph: its entry's seq, its depth, how many entries it draws and its lines.</summary>
    sealed record Paragraph(long Seq, int Depth, int Entries, IReadOnlyList<string> Lines);

    static IReadOnlyList<Paragraph> Sheet(IReadOnlyList<LogEntry> entries, bool detailed) =>
        LogSheet.Of(entries, detailed).Select(p => new Paragraph(p.Entry.Seq, p.Depth, p.Entries.Count, p.Lines)).ToList();

    static readonly JsonSerializerOptions RowOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    static string RepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "Tabletop.sln"))) return dir.FullName;
        throw new InvalidOperationException("Tabletop.sln not found above " + AppContext.BaseDirectory);
    }

    static string FixturePath => Path.Combine(RepoRoot(), "viewer", "tests", "fixtures", "combatlog.json");

    static IEnumerable<Row> Rows(IEnumerable<LogEntry> entries, int depth = 0)
    {
        foreach (var e in entries)
            switch (e)
            {
                case ActivationBlock b:
                    yield return new Row(depth, "block", b.Seq, b.Undone, b.Header, Chain: b.Chain);
                    foreach (var r in Rows(b.Entries, depth + 1)) yield return r;
                    break;
                case RollEntry r:
                    yield return new Row(depth, "roll", r.Seq, r.Undone, r.Collapsed(CombatLog.Pip), r.Title, r.Result, r.Outcome, r.Chain, [.. r.Details]);
                    break;
                case LineEntry l:
                    yield return new Row(depth, "line", l.Seq, l.Undone, l.Text, Worked: l.Worked);
                    break;
            }
    }

    static JsonObject CaseOf(string name, GameInfo game, Board? board, IReadOnlyList<GameEvent> events)
    {
        Projection? projection = null;
        if (board is not null)
        {
            var applier = new EventApplier(board, game);
            applier.ApplyAll(events);
            projection = applier.Projection;
        }
        var names = new Names(game, projection);
        var entries = CombatLog.Build(events, names);
        var latest = CombatLog.Latest(entries);
        var plan = UndoPlan.Of(events, names, () => entries);
        return new JsonObject
        {
            ["name"] = name,
            ["game"] = JsonNode.Parse(WireJson.Serialize(game)),
            ["board"] = board is null ? null : JsonNode.Parse(WireJson.Serialize(board)),
            ["events"] = JsonNode.Parse(JsonSerializer.Serialize(events.ToList(), WireJson.Options)),
            ["rows"] = JsonSerializer.SerializeToNode(Rows(entries).ToList(), RowOptions),
            ["latest"] = latest?.Collapsed(CombatLog.Pip),
            ["undo"] = plan is null ? null : JsonSerializer.SerializeToNode(new Undo(plan.ToSeq, plan.Tooltip, plan.LostRolls), RowOptions),
            ["sheet"] = JsonSerializer.SerializeToNode(Sheet(entries, false), RowOptions),
            ["sheetDetailed"] = JsonSerializer.SerializeToNode(Sheet(entries, true), RowOptions),
        };
    }

    static JsonObject Recorded(string name, string folder = "")
    {
        var dir = Path.Combine(RepoRoot(), "viewer", "tests", "fixtures", folder);
        var welcome = (Welcome)WireJson.Deserialize(File.ReadAllText(Path.Combine(dir, name + ".welcome.json")));
        var board = (BoardMessage)WireJson.Deserialize(File.ReadAllText(Path.Combine(dir, name + ".board.json")));
        var events = (EventsMessage)WireJson.Deserialize(File.ReadAllText(Path.Combine(dir, name + ".events.json")));
        return CaseOf(name, welcome.Game, board.Board, events.Events);
    }

    static JsonArray Cases() => [Recorded("skirmish"), Recorded("terrain"), CaseOf("charge", CombatLogFixtureTests.Game with { Id = Guid.Parse("01a126db-0000-7000-8000-000000000001"), CreatedBy = Guid.Parse("01a126db-1bb1-77b2-9c9e-cef42380f3c4") }, null, CombatLogFixtureTests.Log()), Worked(),
        .. new[] { "spears", "gunline", "indirect", "spells", "deadly" }.Select(n => Recorded(n, "log")), Jumps(), Reasons()];

    /// <summary>The skirmish game with two activations a computer chose built after it, the first undone (AI opponent spec → The reason in the log).</summary>
    static JsonObject Reasons()
    {
        var dir = Path.Combine(RepoRoot(), "viewer", "tests", "fixtures");
        var welcome = (Welcome)WireJson.Deserialize(File.ReadAllText(Path.Combine(dir, "skirmish.welcome.json")));
        var board = ((BoardMessage)WireJson.Deserialize(File.ReadAllText(Path.Combine(dir, "skirmish.board.json")))).Board;
        var recorded = ((EventsMessage)WireJson.Deserialize(File.ReadAllText(Path.Combine(dir, "skirmish.events.json")))).Events;
        var (unit, seq) = (board.Armies[0].Snapshot.Units[0], recorded[^1].Seq);
        static Guid G(int n) => Guid.Parse($"01a1213a-eeee-7000-8000-{n:D12}");
        var team = welcome.Game.Teams[0].Id;
        var attack = new SequenceContext(unit.Id, [board.Armies[1].Snapshot.Units[0].Id], [], "Hold");
        var block = new RollRecord(G(90), "defense", 4, [], [new(2, 2, false, null), new(5, 5, true, null)], null, new ThresholdBasis("Defense", 4, []), null);
        EventPayload[] Activation(int n, string action, string why, params EventPayload[] inside) =>
        [
            new AskOpened(new Ask(G(n), "activate", "Activate a unit", [team], new Options([new AskOption($"{unit.Id:N}/{action}", action, [unit.Id])]), false, false, null, null)),
            new AskAnswered(G(n), team, new Chosen($"{unit.Id:N}/{action}"), false) { Reason = why },
            new AskClosed(G(n), [new TeamAnswer(team, new Chosen($"{unit.Id:N}/{action}"))]),
            new SequenceStarted(G(n + 1), action.ToLowerInvariant(), new SequenceContext(unit.Id, [], [], action)), .. inside, new SequenceFinished(G(n + 1)),
        ];
        EventPayload[] built = [.. Activation(1, "Rush", $"{unit.Name} rush to objective 2: nobody holds it"), new Undone(seq), .. Activation(3, "Hold", $"{unit.Name} hold: nothing better in reach"),
            .. Activation(5, "Hold", $"{unit.Name} hold and shoot: the best target in range", new SequenceStarted(G(20), "resolve-hits", attack), new StepCompleted(G(20), "roll-to-block", null, [block], []), new SequenceFinished(G(20)))];
        return CaseOf("reasons", welcome.Game, board, [.. recorded, .. built.Select(p => new GameEvent(++seq, null, p, null))]);
    }

    /// <summary>The skirmish game with a Rush built after it: a model that walks, is placed by a rule and walks on, and another a second rule places.</summary>
    static JsonObject Jumps()
    {
        var dir = Path.Combine(RepoRoot(), "viewer", "tests", "fixtures");
        var welcome = (Welcome)WireJson.Deserialize(File.ReadAllText(Path.Combine(dir, "skirmish.welcome.json")));
        var board = ((BoardMessage)WireJson.Deserialize(File.ReadAllText(Path.Combine(dir, "skirmish.board.json")))).Board;
        var recorded = ((EventsMessage)WireJson.Deserialize(File.ReadAllText(Path.Combine(dir, "skirmish.events.json")))).Events;
        var unit = board.Armies[0].Snapshot.Units[0];
        var (first, second, frame) = (unit.Models[0].Id, unit.Models[1].Id, Guid.Parse("01a1213a-dddd-7000-8000-000000000001"));
        static ModelRelocation Go(Guid m, double from, double to) => new(m, new OnTable(new Placement(new Point3(from, 5, 0), new Yaw(0))), new OnTable(new Placement(new Point3(to, 5, 0), new Yaw(0))));
        EventPayload[] built =
        [
            new SequenceStarted(frame, "rush", new SequenceContext(unit.Id, [], [], "Rush")), new ActionRecorded(unit.Id, "Rush"),
            new StepCompleted(frame, "move", null, [],
                [new ModelsMoved([Go(first, 10, 18)]), new ModelsMoved([Go(first, 18, 23.8)], "Teleport"), new ModelsMoved([Go(second, 10, 13)], "Ethereal"), new ModelsMoved([Go(first, 23.8, 27)])]),
            new ModelsMoved([Go(first, 27, 30)], "Teleport"), new SequenceFinished(frame),
        ];
        var seq = recorded[^1].Seq;
        return CaseOf("jumps", welcome.Game, board, [.. recorded, .. built.Select(p => new GameEvent(++seq, null, p, null))]);
    }

    /// <summary>The skirmish game with one shooting attack built after it that carries every detailed-log field (detailed-log spec): a Bad Shot unit
    /// firing Unstoppable rifles, a block in cover with a forced reroll, Regeneration removed on the deal-wounds step, a model removed, a morale test.</summary>
    static JsonObject Worked()
    {
        var dir = Path.Combine(RepoRoot(), "viewer", "tests", "fixtures");
        var welcome = (Welcome)WireJson.Deserialize(File.ReadAllText(Path.Combine(dir, "skirmish.welcome.json")));
        var board = ((BoardMessage)WireJson.Deserialize(File.ReadAllText(Path.Combine(dir, "skirmish.board.json")))).Board;
        var recorded = ((EventsMessage)WireJson.Deserialize(File.ReadAllText(Path.Combine(dir, "skirmish.events.json")))).Events;
        var red = board.Armies[0].Snapshot.Units[0]; var blue = board.Armies[1].Snapshot.Units[0];
        var shooters = red with
        {
            Name = "Marksmen",
            Models = red.Models.Select(m => m with
            {
                Properties = [.. m.Properties, new Tabletop.Content.PropertyInstance("Bad Shot", null)],
                Weapons = m.Weapons.Select(w => w with { Name = "Plasma Rifle", Properties = [new Tabletop.Content.PropertyInstance("AP", 4), new Tabletop.Content.PropertyInstance("Unstoppable", null)] }).ToList(),
            }).ToList(),
        };
        board = board with { Armies = [board.Armies[0] with { Snapshot = board.Armies[0].Snapshot with { Units = [shooters, .. board.Armies[0].Snapshot.Units.Skip(1)] } }, .. board.Armies.Skip(1)] };
        var applier = new EventApplier(board, welcome.Game);
        applier.ApplyAll(recorded);
        var victim = blue.Models[0].Id;
        var at = applier.Projection.Models[victim].Location;
        Guid G(int n) => Guid.Parse($"01a1213a-ffff-7000-8000-{n:D12}");
        var weapons = shooters.Models.SelectMany(m => m.Weapons.Select(w => w.Id)).ToList();
        var attack = new SequenceContext(red.Id, [blue.Id], weapons, "Hold");
        Die D(int raw, int modified, bool success) => new(raw, modified, success);
        var hit = new RollRecord(G(11), "hit", 4, [], [D(2, 2, false), D(6, 6, true), D(4, 4, true)], null, new ThresholdBasis("Quality", 4, []),
            Ignored: [new IgnoredEffect("Bad Shot", "Unstoppable", -1)]);
        var block = new RollRecord(G(12), "defense", 4, [new RollModifier("cover", 1), new RollModifier("AP", -4)], [D(6, 3, true), D(1, -2, false)], null,
            new ThresholdBasis("Defense", 4, []), new CoverVerdict(true, 2, 3));
        var morale = new RollRecord(G(13), "morale", 4, [], [D(3, 3, false)], null, new ThresholdBasis("Quality", 4, []));
        EventPayload[] built =
        [
            new SequenceStarted(G(1), "hold", new SequenceContext(red.Id, [], [], "Hold")),
            new SequenceStarted(G(2), "attack-sequence", attack),
            new StepCompleted(G(2), "roll-to-hit", null, [hit], [], ["Unstoppable"]),
            new SequenceStarted(G(3), "resolve-hits", attack),
            new StepCompleted(G(3), "roll-to-block", null, [block], []),
            new DiceRerolled(G(3), block.Id, [new DieReplacement(0, D(6, 3, true), D(2, -1, false), "Bane")]),
            new SequenceStarted(G(4), "deal-wounds", attack),
            new StepCompleted(G(4), "assign", null, [], [new WoundsSet(victim, 1), new ModelsMoved([new ModelRelocation(victim, at, new OnShelf())]), new WoundsSet(blue.Models[1].Id, 1)])
                { Ignored = [new IgnoredEffect("Regeneration", "Unstoppable")] },
            new SequenceFinished(G(4)), new SequenceFinished(G(3)), new SequenceFinished(G(2)),
            new SequenceStarted(G(5), "morale-test", new SequenceContext(blue.Id, [], [], null)),
            new StepCompleted(G(5), "test", null, [morale], []),
            new StepCompleted(G(5), "consequence", null, [], [new ConditionSet(new Subject(SubjectKind.Unit, blue.Id), "shaken", true)]),
            new SequenceFinished(G(5)), new SequenceFinished(G(1)),
        ];
        var seq = recorded[^1].Seq;
        IReadOnlyList<GameEvent> events = [.. recorded, .. built.Select(p => new GameEvent(++seq, null, p, null))];
        return CaseOf("worked", welcome.Game, board, events);
    }

    [Fact]
    public void Combatlog_fixture_is_current()
    {
        var cases = Cases();
        var text = cases.ToJsonString() + "\n";
        if (Environment.GetEnvironmentVariable("TABLETOP_WRITE_FIXTURES") == "1") File.WriteAllText(FixturePath, text, new UTF8Encoding(false));
        Assert.True(File.Exists(FixturePath), "run TABLETOP_WRITE_FIXTURES=1 dotnet test tests/Tabletop.Client.Tests --filter CombatLogViewerFixture");
        var onDisk = File.ReadAllText(FixturePath);
        if (onDisk == text) return;
        var stored = JsonNode.Parse(onDisk)!.AsArray();
        var stale = cases.Select((c, i) => (Name: (string)c!["name"]!, Same: i < stored.Count && stored[i]!.ToJsonString() == c!.ToJsonString())).FirstOrDefault(x => !x.Same).Name;
        Assert.Fail($"viewer/tests/fixtures/combatlog.json is stale ({stale ?? "the case list"}): run TABLETOP_WRITE_FIXTURES=1 dotnet test tests/Tabletop.Client.Tests --filter CombatLogViewerFixture");
    }

    [Fact]
    public void Every_case_renders_rows()
    {
        foreach (var c in Cases()) Assert.NotEmpty(c["rows"]!.AsArray());
    }
}

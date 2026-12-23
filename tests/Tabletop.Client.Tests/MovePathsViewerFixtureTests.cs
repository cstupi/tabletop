using System.Text;
using System.Text.Json.Nodes;
using Tabletop.Client.Core;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Client.Tests;

/// <summary>
/// Writes viewer/tests/fixtures/movePaths.json: Godot's MovePaths over recorded logs, cut after each move step and at the next activation's start
/// (the kept segments, each moved model's route, footprints, dangerous volumes and stretches, the marks and gate lines), the marks a path is drawn with
/// (PathMarks: prints and treads), their shapes and colours; and moves with a jump in them (Jumped), read off the step's record, with their labels and dashes.
/// viewer/tests/movePaths.agreement.test.ts computes the same through the browser's port and the WebAssembly Geometry.
/// Written only with TABLETOP_WRITE_FIXTURES=1 (--filter MovePathsViewerFixture); a plain run fails when the checked-in file differs.
/// </summary>
public class MovePathsViewerFixtureTests
{
    static readonly string[] Logs = ["skirmish", "terrain"];
    const int CutsPerLog = 6;

    static string FixturePath => Path.Combine(CallCases.RepoRoot(), "viewer", "tests", "fixtures", "movePaths.json");

    static JsonArray Points(IEnumerable<Point2> points) => new(points.Select(p => (JsonNode?)new JsonArray(p.X, p.Y)).ToArray());

    static JsonArray PathsOf(IEnumerable<ModelPath> paths) => new(paths.Select(PathOf).ToArray());

    static JsonNode? PathOf(ModelPath x)
    {
        var path = new JsonObject
        {
            ["modelId"] = x.ModelId.ToString(), ["route"] = Points(x.Route),
            ["footprints"] = new JsonArray(x.Footprints.Select(f => (JsonNode?)new JsonObject { ["at"] = new JsonArray(f.At.X, f.At.Y), ["dangerous"] = f.Dangerous }).ToArray()),
            ["dangerous"] = new JsonArray(x.Dangerous.Select(d => (JsonNode?)d.ToString()).ToArray()),
            ["stretches"] = new JsonArray(x.Stretches.Select(t => (JsonNode?)new JsonArray(t.From, t.To)).ToArray()),
            ["end"] = x.End?.Degrees,
        };
        if (x.JumpAt is { } at) path["jump"] = new JsonObject { ["at"] = at, ["rule"] = x.Rule };
        return path;
    }

    /// <summary>A path's marks, each [x, y, facing, left, dangerous, station, size].</summary>
    static JsonArray PrintsOf(IEnumerable<PathMark> marks) =>
        new(marks.Select(m => (JsonNode?)new JsonArray(m.At.X, m.At.Y, m.Facing.Degrees, m.Left, m.Dangerous, m.Station, m.Size)).ToArray());

    static JsonObject MarksOf(IEnumerable<ModelPath> paths) => new(MovePaths.Marks(paths).Select(kv => KeyValuePair.Create(kv.Key.ToString(), (JsonNode?)kv.Value)));

    /// <summary>One move step on open ground and round nothing it need not be: over a wall and on through a smog; Ethereal's shorter walk beside a model that only
    /// walks and one that jumps from where it stands; and a jump back to where the model began. Each with the log it is read from.</summary>
    static JsonArray Jumped()
    {
        const string teleport = "Teleport", ethereal = "Ethereal";
        static Guid G(int n) => Guid.Parse($"01a1213a-eeee-7000-8000-{n:D12}");
        static Placement At(double x, double y, double yaw = 0) => new(new Point3(x, y, 0), new Yaw(yaw));
        static ModelRelocation Go(Guid m, Placement from, Placement to) => new(m, new OnTable(from), new OnTable(to));
        Tabletop.Content.TerrainPlacement Piece(int n, double x, double width, TerrainDeclarations d, VolumeKind kind) => new(G(100 + n), Tabletop.Content.VisualRef.OfBuiltin("crater"),
            new Point3(x, 24, 0), new Yaw(0), 1, [new Tabletop.Content.TerrainVolume(G(200 + n), new Volume(kind, Footprint.Rect(width, 48), new Point2(0, 0), new Yaw(0), 0, 3, d, null))]);
        Tabletop.Content.TerrainPlacement[] terrain = [Piece(1, 20, 1, TerrainDeclarations.Impassable, VolumeKind.Solid), Piece(2, 27, 2, TerrainDeclarations.Dangerous, VolumeKind.Area)];
        var size = new TableSize(72, 48);
        var body = new ModelBody(Base.Oval(60 / 25.4, 35 / 25.4), 1.5);
        var (a, b, c) = (G(1), G(2), G(3));
        MoveRegion Legal(string rule, double within, double less, params Guid[] ids) => new(ids, 12, [G(201)], [], null, DangerousVolumeIds: [G(202)],
            Jumps: [new JumpOffer(rule, within, less, [.. ids.Where(id => id != b)])]);
        JsonNode Case(string name, MoveRegion legal, ModelRelocation[] asked, ModelsMoved[] changes)
        {
            var frame = G(50);
            IReadOnlyList<GameEvent> log = [.. new EventPayload[]
            {
                new AskOpened(new Ask(G(51), "move", "Move", [G(52)], legal, false, false, null, null) with { FrameId = frame }),
                new StepCompleted(frame, "move", new Destinations(asked, false), [], changes),
            }.Select((x, i) => new GameEvent(i + 1, null, x, null))];
            var paths = MovePaths.Measured(MovePaths.Last(log).Single(), _ => body, terrain.SelectMany(t => t.WorldVolumes()).ToList(), size, []);
            JsonArray Kinds(bool vehicle) => new(paths.Select(x => (JsonNode?)new JsonArray(PathMarks.Of(x, vehicle).Select(m => (JsonNode?)m.Kind.ToString().ToLowerInvariant()).ToArray())).ToArray());
            return new JsonObject
            {
                ["name"] = name, ["terrain"] = CallCases.J(terrain), ["size"] = CallCases.J(size), ["body"] = CallCases.J(body), ["events"] = CallCases.J(log),
                ["paths"] = PathsOf(paths), ["marks"] = MarksOf(paths),
                ["prints"] = new JsonArray(paths.Select(x => (JsonNode?)PrintsOf(PathMarks.Of(x, false))).ToArray()), ["printKinds"] = Kinds(false),
                ["treads"] = new JsonArray(paths.Select(x => (JsonNode?)PrintsOf(PathMarks.Of(x, true))).ToArray()), ["treadKinds"] = Kinds(true),
                ["labels"] = new JsonArray(MovePaths.Labels(paths.Select(x => x.Jump).OfType<PathJump>()).Select(j => (JsonNode?)j.Label).ToArray()),
            };
        }
        return
        [
            Case("over a wall and on through a smog", Legal(teleport, 6, 0, a), [Go(a, At(12, 24), At(29, 26, -90))],
                [new([Go(a, At(12, 24), At(17.5, 24))]), new([Go(a, At(17.5, 24), At(22.5, 25))], teleport), new([Go(a, At(22.5, 25), At(29, 26, -90))])]),
            Case("a shorter walk, a walker and a jump from the start", Legal(ethereal, 6, 6, a, b, c),
                [Go(a, At(4, 10), At(13, 14)), Go(b, At(4, 16), At(4, 26)), Go(c, At(17, 40), At(22.75, 40))],
                [new([Go(a, At(4, 10), At(8, 10)), Go(b, At(4, 16), At(4, 26))]), new([Go(a, At(8, 10), At(12, 13)), Go(c, At(17, 40), At(22.75, 40))], ethereal), new([Go(a, At(12, 13), At(13, 14))])]),
            Case("a jump back to where it began", Legal(teleport, 6, 0, a), [Go(a, At(12, 24), At(12, 24, 45))],
                [new([Go(a, At(12, 24), At(16, 24))]), new([Go(a, At(16, 24), At(12, 24, 45))], teleport)]),
        ];
    }

    public static JsonObject Fixture()
    {
        var cases = new JsonArray();
        foreach (var name in Logs)
        {
            var log = CallCases.Log(name);
            var player = log.Game.Participants.Where(x => x.TeamId is not null).Select(x => x.Id).Order().First();
            var moves = log.Events.Where(e => e.Payload is StepCompleted { Answer: Destinations d } && d.Moves.Any(m => m.From is OnTable && m.To is OnTable))
                .Select(e => e.Seq).Take(CutsPerLog).ToList();
            var cuts = moves.SelectMany(seq => new[] { seq, log.Events.FirstOrDefault(e => e.Seq > seq && e.Payload is ActionRecorded)?.Seq ?? seq }).Distinct().ToList();
            foreach (var seq in cuts)
            {
                var s = CallState.Playing(log, seq, player);
                var p = s.P!;
                var segments = MovePaths.Last(s.Events);
                var paths = MovePaths.KeptLater(segments, p, p.Board.Table.Terrain.SelectMany(t => t.WorldVolumes()).ToList(), p.Board.Table.Size)();
                cases.Add(new JsonObject
                {
                    ["log"] = name, ["upTo"] = seq,
                    ["segments"] = new JsonArray(segments.Select(x => (JsonNode?)new JsonArray(x.Moves.Select(m => (JsonNode?)m.ModelId.ToString()).ToArray())).ToArray()),
                    ["paths"] = PathsOf(paths), ["marks"] = MarksOf(paths),
                    ["lines"] = new JsonArray(MovePaths.Lines(paths, id => p.Models[id].Slot.Name, v => MovePaths.VolumeName(p.Board.Table, v)).Select(l => (JsonNode?)l).ToArray()),
                });
            }
        }
        // The game "Test"'s Rush of five Flayer Cavalry past a toxic smog (MovePathsTests.FlayerRush): rider 1's base edge clips it.
        var flayer = MovePathsTests.FlayerRush.Volumes.Select(v => new Tabletop.Content.TerrainPlacement(new Guid("10" + v.Id.ToString()[2..]),
            Tabletop.Content.VisualRef.OfBuiltin(v == MovePathsTests.FlayerRush.Smog ? "toxic-smog" : "crater"), v.Transform.Position, v.Transform.Yaw, v.Transform.Scale,
            [new Tabletop.Content.TerrainVolume(v.Id, v.Volume)])).ToList();
        var rush = MovePathsTests.FlayerRush.Rush;
        var riders = rush.ModelIds.Select((id, i) => new ModelRelocation(id, new OnTable(MovePathsTests.FlayerRush.Starts[id].Placement),
            new OnTable(new Placement(new Point3(MovePathsTests.FlayerRush.Moves[i].To.X, MovePathsTests.FlayerRush.Moves[i].To.Y, 0), new Yaw(-50.78))))).ToList();
        var flayerPaths = MovePaths.Measured(new MoveSegment(rush, riders), id => MovePathsTests.FlayerRush.Starts[id].Body,
            flayer.SelectMany(t => t.WorldVolumes()).ToList(), MovePathsTests.FlayerRush.Table, []);
        var table = new Tabletop.Content.TableState(Guid.Empty, null, MovePathsTests.FlayerRush.Table, Tabletop.Content.VisualRef.OfBuiltin("desert"), flayer, [], []);
        string Rider(Guid id) => $"Flayer Cavalry {rush.ModelIds.ToList().IndexOf(id) + 1}";
        var flayerCase = new JsonObject
        {
            ["terrain"] = CallCases.J(flayer), ["size"] = CallCases.J(MovePathsTests.FlayerRush.Table), ["legal"] = CallCases.J<LegalSet>(rush),
            ["moves"] = CallCases.J(riders), ["body"] = CallCases.J(MovePathsTests.FlayerRush.Starts.Values.First().Body),
            ["names"] = new JsonObject(rush.ModelIds.Select(id => KeyValuePair.Create(id.ToString(), (JsonNode?)Rider(id)))),
            ["paths"] = PathsOf(flayerPaths), ["marks"] = MarksOf(flayerPaths),
            ["lines"] = new JsonArray(MovePaths.Lines(flayerPaths, Rider, v => MovePaths.VolumeName(table, v)).Select(l => (JsonNode?)l).ToArray()),
        };
        // Each rider's prints and, as a vehicle, its treads; and a cornered route of each base shape, pivoting at either end.
        flayerCase["prints"] = new JsonArray(flayerPaths.Select(x => (JsonNode?)PrintsOf(PathMarks.Of(x, false))).ToArray());
        flayerCase["treads"] = new JsonArray(flayerPaths.Select(x => (JsonNode?)PrintsOf(PathMarks.Of(x, true))).ToArray());
        var routes = new JsonArray();
        Point2[] corner = [new(10.5, 7.25), new(14, 9), new(14, 13.5), new(11, 15)];
        PathStretch[] stretch = [new(2, 4.25)];
        foreach (var (b, vehicle, start, end) in new (Base, bool, double?, double?)[] { (Base.Oval(2.362204724409449, 1.3779527559055118), false, 0, 90),
            (Base.Circle(1.26), false, 30, null), (Base.Rect(221 / 25.4, 119 / 25.4), true, 90, -120), (Base.Oval(3, 2), false, -50.78, -50.78),
            (Base.Circle(100 / 25.4), false, null, 180), (Base.Circle(0.98), true, null, null) })
            routes.Add(new JsonObject
            {
                ["base"] = CallCases.J(b), ["vehicle"] = vehicle, ["start"] = start, ["end"] = end, ["route"] = Points(corner),
                ["stretches"] = new JsonArray(stretch.Select(t => (JsonNode?)new JsonArray(t.From, t.To)).ToArray()),
                ["marks"] = PrintsOf(PathMarks.Of(corner, b, stretch, vehicle, start is { } s ? new Yaw(s) : null, end is { } e ? new Yaw(e) : null)),
            });
        // A vehicle's hairpin then a right angle: each turned on a curve, the hairpin's the tightest its legs leave room for.
        Point2[] hairpin = [new(30, 3), new(30, 14), new(26, 4), new(20, 4)];
        foreach (var (start, end) in new (double?, double?)[] { (0, 90), (null, null) })
            routes.Add(new JsonObject
            {
                ["base"] = CallCases.J(Base.Rect(221 / 25.4, 119 / 25.4)), ["vehicle"] = true, ["start"] = start, ["end"] = end, ["route"] = Points(hairpin),
                ["stretches"] = new JsonArray(stretch.Select(t => (JsonNode?)new JsonArray(t.From, t.To)).ToArray()),
                ["marks"] = PrintsOf(PathMarks.Of(hairpin, Base.Rect(221 / 25.4, 119 / 25.4), stretch, true, start is { } s ? new Yaw(s) : null, end is { } e ? new Yaw(e) : null)),
            });
        // A vehicle's trail into the back of the hull: driving sideways while keeping its facing, and backing up (the trail ends at its front).
        foreach (var (route, start, end) in new (Point2[], double, double)[] { ([new(30, 6), new(37, 14)], 0, 0), ([new(30, 20), new(30, 30)], 180, 180) })
            routes.Add(new JsonObject
            {
                ["base"] = CallCases.J(Base.Rect(221 / 25.4, 119 / 25.4)), ["vehicle"] = true, ["start"] = start, ["end"] = end, ["route"] = Points(route),
                ["stretches"] = new JsonArray(stretch.Select(t => (JsonNode?)new JsonArray(t.From, t.To)).ToArray()),
                ["marks"] = PrintsOf(PathMarks.Of(route, Base.Rect(221 / 25.4, 119 / 25.4), stretch, true, new Yaw(start), new Yaw(end))),
            });
        var team = new Rgba(0.2f, 0.4f, 0.9f);
        JsonNode Colour(Rgba c) => new JsonArray(c.R, c.G, c.B, c.A);
        var colours = new JsonArray();
        foreach (var dangerous in new[] { false, true })
            foreach (var ink in new[] { false, true })
                foreach (var keptPath in new[] { false, true })
                    colours.Add(new JsonObject
                    {
                        ["dangerous"] = dangerous, ["ink"] = ink, ["kept"] = keptPath,
                        ["colour"] = Colour(MovePaths.MarkColour(new PathMark(MarkKind.Foot, default, default, false, dangerous, 0), team, ink, keptPath)),
                    });
        return new JsonObject
        {
            ["cases"] = cases, ["flayer"] = flayerCase, ["routes"] = routes, ["jumps"] = Jumped(),
            ["shapes"] = new JsonObject
            {
                ["boot"] = new JsonArray(PathMarks.Boot.Select(o => (JsonNode?)Points(o)).ToArray()), ["tread"] = Points(PathMarks.TreadLink),
                ["dash"] = Points(PathMarks.Dash),
            },
            ["team"] = Colour(team), ["colours"] = colours,
            ["rims"] = new JsonArray(Colour(MovePaths.RimColour(false)), Colour(MovePaths.RimColour(true))), ["rimScale"] = MovePaths.RimScale,
        };
    }

    [Fact]
    public void Move_paths_fixture_is_current()
    {
        var text = Fixture().ToJsonString() + "\n";
        if (Environment.GetEnvironmentVariable("TABLETOP_WRITE_FIXTURES") == "1") File.WriteAllText(FixturePath, text, new UTF8Encoding(false));
        Assert.True(File.Exists(FixturePath), "run TABLETOP_WRITE_FIXTURES=1 dotnet test tests/Tabletop.Client.Tests --filter MovePathsViewerFixture");
        Assert.Equal(File.ReadAllText(FixturePath), text);
    }
}

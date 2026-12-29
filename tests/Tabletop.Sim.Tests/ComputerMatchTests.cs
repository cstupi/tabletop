using System.Text.Json.Nodes;
using Tabletop.Sim.Computer;
using Tabletop.Sim.Recording;

namespace Tabletop.Sim.Tests;

/// <summary>Whole games of the AI (sim/AGENTS.md → Computer matches): each ends by its rules with every answer its own and none refused.</summary>
public class ComputerMatchTests
{
    [Theory]
    [InlineData("medium", "random", null)]
    [InlineData("medium", "easy", null)]
    [InlineData("medium", "medium", "mixed")]
    [InlineData("easy", "medium", "alien-hives")]
    [InlineData("medium", "easy", "shadow-stalkers")]
    [InlineData("easy", "easy", "every-fantasy-rule")]
    public async Task A_game_ends_with_nothing_refused(string a, string b, string? army)
    {
        var r = await ComputerMatch.PlayAsync(1, a, b, CancellationToken.None, army is null ? null : () => MatchArmies.Of(army));
        Assert.Null(r.Failure);
        Assert.Empty(r.Refusals);
        Assert.Empty(r.Fallbacks);
        Assert.Equal(4, r.Rounds);
    }

    [Fact]
    public async Task A_recording_reads_back()
    {
        var directory = Directory.CreateTempSubdirectory("computer-match").FullName;
        try
        {
            await ComputerMatch.PlayAsync(2, "fallback", "random", CancellationToken.None, recordings: directory);
            var recording = await RecordingJson.ReadAsync(Assert.Single(Directory.GetFiles(directory)), CancellationToken.None);
            Assert.Equal("ended", recording.Meta.Outcome);
            Assert.Equal(4, recording.Meta.Rounds);
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    static readonly string[] Decided = ["seed", "armyA", "armyB", "seat", "team", "level", "round", "seq", "ranked", "tried", "place", "score", "bestScore", "action", "bestAction",
        "sameUnit", "sameMove", "taken", "best", "mine", "theirs", "eachRound"];
    static readonly string[] Side = ["markers", "points", "waiting", "units", "toAct", "score"];

    /// <summary>A is Medium, which looks ahead from round 2, and B the level first, which never does.</summary>
    [Fact]
    public async Task A_trace_tells_how_each_activation_was_decided_and_changes_no_game()
    {
        var plain = await ComputerMatch.PlayAsync(3, "medium", "first", CancellationToken.None);
        var written = new StringWriter();
        ComputerResult traced;
        using (var trace = new ComputerTrace(written, "usual", "usual")) traced = await ComputerMatch.PlayAsync(3, "medium", "first", CancellationToken.None, trace: trace);
        Assert.Null(traced.Failure);
        Assert.Equal((plain.Winner, plain.Margin, plain.Rounds, plain.Commands), (traced.Winner, traced.Margin, traced.Rounds, traced.Commands));

        var lines = written.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(l => JsonNode.Parse(l)!.AsObject()).ToList();
        Assert.Equal(["seed", "armyA", "armyB", "winner", "margin", "failed"], lines[^1].Select(p => p.Key));
        Assert.Equal((3, traced.Winner ?? "draw", traced.Margin, false), ((int)lines[^1]["seed"]!, (string)lines[^1]["winner"]!, (int)lines[^1]["margin"]!, (bool)lines[^1]["failed"]!));

        var decided = lines[..^1];
        Assert.All(decided, d => Assert.Equal(Decided, d.Select(p => p.Key)));
        Assert.All(decided, d => Assert.Equal(Side, d["mine"]!.AsObject().Select(p => p.Key)));
        Assert.All(decided, d => Assert.Equal(Side, d["theirs"]!.AsObject().Select(p => p.Key)));
        Assert.All(decided, d => Assert.Equal((3, "usual", "usual"), ((int)d["seed"]!, (string)d["armyA"]!, (string)d["armyB"]!)));
        // A line for each activation a seat decided, under its player's side.
        Assert.Equal(traced.Activations.ToDictionary(x => x.Key, x => x.Value.Count), decided.GroupBy(d => (string)d["seat"]!).ToDictionary(g => g.Key, g => g.Count()));
        Assert.Equal([("A", "medium"), ("B", "first")], decided.Select(d => ((string)d["seat"]!, (string)d["level"]!)).Distinct().Order());
        Assert.All(decided, d => Assert.Equal((string)d["seat"]! == "A" ? 0 : 1, (int)d["team"]!));       // on an odd seed A has the first seat
        Assert.Equal([1, 2, 3, 4], decided.Select(d => (int)d["round"]!).Distinct().Order());

        var looked = decided.Where(d => (int)d["tried"]! > 0).ToList();
        Assert.NotEmpty(looked);
        Assert.All(looked, d => Assert.True((string)d["level"]! == "medium" && (int)d["round"]! >= 2));
        Assert.All(looked, d => Assert.Equal(["plays", "mean", "won"], d["taken"]!.AsObject().Select(p => p.Key)));
        Assert.All(decided.Where(d => (int)d["tried"]! == 0), d => Assert.True(d["taken"] is null && d["best"] is null && (int)d["place"]! == 0));
        // The plan taken and the ranking's first are one where its place is 0, and where it is not the ranking's first scored no lower.
        Assert.All(decided, d => Assert.True((int)d["ranked"]! > (int)d["place"]! && (int)d["ranked"]! >= (int)d["tried"]! && (double)d["bestScore"]! >= (double)d["score"]!));
        Assert.All(decided.Where(d => (int)d["place"]! == 0), d => Assert.True((bool)d["sameUnit"]! && (bool)d["sameMove"]! && (double)d["score"]! == (double)d["bestScore"]!
            && (string)d["action"]! == (string)d["bestAction"]! && JsonNode.DeepEquals(d["taken"], d["best"])));
        // The share of its plays a plan won, a draw a half: the mean is that and a little for how clearly.
        Assert.All(looked.SelectMany(d => new[] { d["taken"]!, d["best"]! }), g => Assert.True((double)g["won"]! is >= 0 and <= 1 && Math.Abs((double)g["mean"]! - (double)g["won"]!) <= 0.25));
        Assert.Contains(looked, d => (double)d["taken"]!["won"]! is > 0 and < 1);
        Assert.All(looked, d => Assert.True((int)d["taken"]!["plays"]! >= (int)d["best"]!["plays"]!));       // the plan taken went as far as any
    }

    [Fact]
    public void A_trace_is_named_for_its_armies_and_seeds() =>
        Assert.Equal(("out/trace.orcs__usual__5-8.jsonl", "t.usual__mixed__1-10.jsonl"),
            (ComputerTrace.PathOf("out/trace.", ComputerArguments.Parse(["--seeds", "5..8", "--army-a", "orcs"])), ComputerTrace.PathOf("t.", ComputerArguments.Parse(["--army", "mixed"]))));

    [Fact]
    public void Every_army_reads_and_two_of_one_share_no_id()
    {
        Assert.Contains("horde", MatchArmies.Names);
        Assert.Contains("war-disciples", MatchArmies.Names);
        Assert.All(MatchArmies.Names, n => Assert.Empty(MatchArmies.Of(n).Units.Select(u => u.Id).Intersect(MatchArmies.Of(n).Units.Select(u => u.Id))));
    }

    [Fact]
    public void An_unknown_army_or_player_is_a_usage_error()
    {
        Assert.Throws<UsageException>(() => ComputerArguments.Parse(["--army", "nobody"]));
        Assert.Throws<UsageException>(() => ComputerArguments.Parse(["--b", "nobody"]));
        Assert.Equal(("random", "mixed"), (ComputerArguments.Parse(["--b", "random", "--army", "mixed"]).B, ComputerArguments.Parse(["--army", "mixed"]).Army));
    }
}

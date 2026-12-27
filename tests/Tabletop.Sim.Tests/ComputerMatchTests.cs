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

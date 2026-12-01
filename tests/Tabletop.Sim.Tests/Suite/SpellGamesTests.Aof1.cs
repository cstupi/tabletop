using Tabletop.Content;
using Tabletop.Sim.Suite;

namespace Tabletop.Sim.Tests.Suite;

/// <summary>AoF spell table 1 (SuiteCatalog.SpellsAof1.cs): its ten books' games check every spell they cast exactly.</summary>
public class SpellGamesAof1Tests
{
    public static TheoryData<string> Books() =>
    [
        "-MrGWaleoZR7pxIn", "05ICj2EFntjZAPD9", "0EXXlzFwAk3q1n5e", "8siLk9I6-H8lk78b", "AQSDPFVL1DiNNnSU",
        "AcDXPPXmWrgHChlS", "BubhE1kUpgYbqZvW", "CNOmkR5Q2C7Dc4Nm", "CuyCCyZTIHo5rc0Z", "EiBIYQlLB0-9V8W8",
    ];

    [Theory]
    [MemberData(nameof(Books))]
    public void The_books_game_has_one_exact_check_per_spell_it_casts(string uid)
    {
        var game = SuiteCatalog.All.Single(g => g.Group == SuiteCatalog.SpellsGroup(RuleSets.Aof36.Id, uid) && !SuiteCatalog.RepeatedSpellGamesAof.Any(n => g.Name == n + "@aof-3.6"));
        var exact = game.Checks.Where(c => c.Entries is { Count: > 0 }).ToList();
        Assert.Equal(6, game.Covers.Count);
        Assert.Equal(game.Covers.Order(), exact.SelectMany(c => c.Entries!).Order());
        Assert.All(exact, c => Assert.Single(c.Entries!));
    }
}

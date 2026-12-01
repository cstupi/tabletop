using Tabletop.Content;
using Tabletop.Sim.Suite;

namespace Tabletop.Sim.Tests.Suite;

/// <summary>AoF spell table 4 (SuiteCatalog.SpellsAof4.cs): its ten books' games check every spell they cast exactly.</summary>
public class SpellGamesAof4Tests
{
    public static TheoryData<string> Books() =>
    [
        "mdT4HVzHUmxGevc_", "q9BQlBp583ZuuOnQ", "qABIfXYbYxmA75yL", "qtuyeoRfXKlNflK0", "t-sIke2snonFSL6Q",
        "tOWt5fgqK2nfpoBN", "upWNWC9UIXtQP2o_", "vJuokTQpJWj3_MrJ", "yxVDySKYQYRhdEgA", "zZ3RNHVtFJIZqzzN",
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

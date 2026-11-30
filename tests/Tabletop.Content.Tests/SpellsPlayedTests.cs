using System.Text.Json;

namespace Tabletop.Content.Tests;

public class SpellsPlayedTests
{
    /// <summary>
    /// No catalog entry of kind spell in the Grimdark Future 3.5.1 and 3.6 content (core, army rules, army-book rules, every book) is
    /// `played: false`. A text-only spell cannot be cast (PropertySet.SpellsOf leaves it out), and scripts/ArmyBooks writes a spell it cannot
    /// translate text-only instead of failing, so this test is what catches a Grimdark Future spell lost that way. Age of Fantasy is left out:
    /// its books carry text-only spells by design.
    /// </summary>
    [Fact]
    public void Every_grimdark_future_spell_is_played()
    {
        var content = Path.Combine(RepoCatalog.Root, "server", "rules", "opr", "Content");
        var folders = new[] { "grimdark-future-3.5.1", "grimdark-future-3.6" }.Select(f => Path.Combine(content, f)).ToList();
        Assert.All(folders, f => Assert.True(Directory.Exists(f), $"{f} is missing"));
        var files = folders.SelectMany(d => Directory.GetFiles(d, "*.json", SearchOption.AllDirectories)).ToList();
        Assert.NotEmpty(files);
        var unplayed = new List<string>();
        foreach (var file in files)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(file));
            Walk(doc.RootElement, e => unplayed.Add($"{Path.GetRelativePath(content, file)}: {e.GetProperty("name").GetString()}"));
        }
        Assert.Empty(unplayed);
    }

    static void Walk(JsonElement e, Action<JsonElement> found)
    {
        if (e.ValueKind == JsonValueKind.Array) foreach (var x in e.EnumerateArray()) Walk(x, found);
        else if (e.ValueKind == JsonValueKind.Object)
        {
            if (e.TryGetProperty("kind", out var k) && k.ValueKind == JsonValueKind.String && k.GetString() == "spell"
                && e.TryGetProperty("played", out var p) && p.ValueKind == JsonValueKind.False && e.TryGetProperty("name", out _)) found(e);
            foreach (var x in e.EnumerateObject()) Walk(x.Value, found);
        }
    }
}

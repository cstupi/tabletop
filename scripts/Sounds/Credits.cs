namespace Tabletop.Sounds;

/// <summary>The shipped sounds' sources, written beside them: every one is a CC0 recording, so no credit is owed, but each names where it
/// came from.</summary>
public static class Credits
{
    public const string FileName = "LICENSES.md";

    public static string Of(IEnumerable<Recording> all) =>
        "# Sound effects\n\nEvery file is cut from a recording released under CC0 1.0 (https://creativecommons.org/publicdomain/zero/1.0/) " +
        "and mastered by `scripts/sounds`.\n\n| File | Recording | Author |\n| --- | --- | --- |\n" +
        string.Concat(all.Select(r => $"| `{r.Name}.wav` | {r.Page}{(r.Member is null ? "" : $" (`{r.Member}`)")} | {r.Author} |\n"));
}

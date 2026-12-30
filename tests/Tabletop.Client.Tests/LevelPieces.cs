using System.Text.Json.Nodes;
using Tabletop.Client.Core;

namespace Tabletop.Client.Tests;

/// <summary>The test catalog of a piece of several volumes in a named group (tests/Tabletop.Content.Tests/level-pieces.json).</summary>
static class LevelPieces
{
    public static BuiltinCatalog Catalog { get; } = Read();

    static BuiltinCatalog Read()
    {
        using var stream = typeof(LevelPieces).Assembly.GetManifestResourceStream("level-pieces.json")!;
        return BuiltinCatalog.Parse(JsonNode.Parse(stream)!["catalog"]!.ToJsonString());
    }
}

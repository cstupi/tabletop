namespace Tabletop.Management.Games;

/// <summary>A game out to one file and back in as a replay (game export spec). GameArchive is the Postgres implementation.</summary>
public interface IGameArchive
{
    /// <summary>The game as a file; null for an unknown game, or one with no table yet (lobby, setup).</summary>
    Task<GameExport?> Export(Guid id);
    /// <summary>The file as a new ended game created by the importer, its seats without accounts. Throws InvalidGameExportException.</summary>
    Task<GameImportResult> Import(Guid importer, GameExport? file);
}

using System.Security.Claims;
using System.Text.Json;
using Tabletop.Management.Http;
using Tabletop.Protocol;

namespace Tabletop.Management.Games;

/// <summary>Admin only (game export spec): GET /v1/games/{id}/export downloads a game as a file; POST /v1/games/import makes one a replay.</summary>
public static class GameArchiveEndpoints
{
    public const string ImportPath = "/v1/games/import";

    public static void MapGameArchive(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/v1/games").RequireAuthorization();
        g.MapGet("/{id:guid}/export", async (ClaimsPrincipal u, Guid id, IGameRepository games, IGameArchive archive, HttpResponse response) =>
        {
            if (!CurrentAccount.IsAdmin(u)) return Problems.Forbidden();
            if (await games.Get(id) is not { } game) return Problems.NotFound();
            if (game.Status is GameStatus.Lobby or GameStatus.Setup) return Problems.Conflict("The game has not started: there is nothing to replay.");
            if (await archive.Export(id) is not { } file) return Problems.NotFound();
            response.Headers.ContentDisposition = $"attachment; filename=\"{FileName(game.Name, id)}\"";
            return Results.Ok(file);
        });
        // The body is read only after the admin check: the route takes up to BodySizeLimit.ImportMaxBytes.
        g.MapPost("/import", async (ClaimsPrincipal u, HttpRequest request, IGameArchive archive) =>
        {
            if (!CurrentAccount.IsAdmin(u)) return Problems.Forbidden();
            try
            {
                GameExport? file;
                try { file = await request.ReadFromJsonAsync<GameExport>(); }
                catch (Exception ex) when (ex is JsonException or InvalidOperationException) { return Problems.Unprocessable($"The file does not read as a game export: {ex.Message}"); }
                var result = await archive.Import(CurrentAccount.Id(u), file);
                return Results.Created($"/v1/games/{result.Id}", result);
            }
            catch (InvalidGameExportException ex) { return Problems.Unprocessable(ex.Message); }
        });
    }

    /// <summary>"friday-night-0196….tabletop.json": the name's letters and digits, then the id, so two games of one name never collide.</summary>
    public static string FileName(string name, Guid id)
    {
        var slug = new string(name.ToLowerInvariant().Select(ch => char.IsAsciiLetterOrDigit(ch) ? ch : '-').ToArray()).Trim('-');
        while (slug.Contains("--")) slug = slug.Replace("--", "-");
        return $"{(slug.Length == 0 ? "game" : slug)}-{id}.tabletop.json";
    }
}

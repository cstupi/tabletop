using System.Security.Claims;
using System.Text.Json;
using Tabletop.Content;
using Tabletop.Management.Content.Assets;
using Tabletop.Management.Http;

namespace Tabletop.Management.Content.Armies;

public static class ArmyEndpoints
{
    // Fixed problem details: what Army Forge or the network said goes to the log, never to the caller.
    public const string NoSuchList = "Army Forge did not return that list.";
    public const string Unreachable = "Army Forge could not be reached.";
    public const string MalformedExport = "Army Forge's export of that list could not be read.";

    public static void MapArmies(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/v1/armies").RequireAuthorization();

        g.MapPost("/import", async (ClaimsPrincipal u, ImportRequest r, ArmyForgeClient forge, ICatalogKinds kinds, IArmyRepository armies, ILogger<ArmyForgeClient> log) =>
        {
            if (Limits.Text(r.Source, "source", Limits.Source) is { } badSource) return Problems.Unprocessable(badSource);
            var listId = ArmyForgeClient.ListId(r.Source);
            if (listId is null) return Problems.Unprocessable("source must be an Army Forge share link or list id");
            return await ImportAsync(CurrentAccount.Id(u), r.Source, listId, () => forge.Fetch(listId), kinds, armies, log);
        });

        g.MapGet("", async (ClaimsPrincipal u, IArmyRepository armies, int? limit, Guid? after, string? gameRules) =>
        {
            RuleSet? game = null;
            if (gameRules is not null && (game = RuleSets.Find(gameRules)) is null) return Problems.Unprocessable($"gameRules must be one of {string.Join(", ", RuleSets.All.Select(r => r.Id))}.");
            var page = Keyset.Parse(limit, after);
            var listed = (await armies.List(CurrentAccount.Id(u), page))
                .Select(a => game is null ? a : a with { DisabledReason = RuleSets.Breach(a.GameSystem, a.Edition, game) }).ToList();
            return Results.Ok(Page<ArmySummary>.Of(listed, page.Limit, a => a.Id));
        });
        g.MapGet("/meshes", async (ClaimsPrincipal u, IArmyRepository armies) => Results.Ok(await armies.MeshUses(CurrentAccount.Id(u))));
        g.MapGet("/{id:guid}", async (ClaimsPrincipal u, Guid id, IArmyRepository armies) => await armies.GetStored(CurrentAccount.Id(u), id) is { } a ? Results.Ok(ArmyView.Of(a.Army, a.Recipes)) : Problems.NotFound());
        g.MapPatch("/{id:guid}", async (ClaimsPrincipal u, Guid id, PatchArmyRequest p, IArmyRepository armies, IAssetRepository assets) =>
        {
            if (ArmyLimits.Patch(p) is { } bad) return Problems.Unprocessable(bad);
            var owner = CurrentAccount.Id(u);
            var refs = (p.Units ?? []).Where(x => x.AssetId is not null).Select(x => (x.AssetId!.Value, AssetReferences.Miniature))
                .Concat((p.Slots ?? []).Where(x => !x.ClearAsset && x.AssetId is not null).Select(x => (x.AssetId!.Value, AssetReferences.Miniature)))
                .ToList();
            if (await AssetReferences.Check(assets, owner, refs) is { } badAsset) return Problems.Unprocessable(badAsset);
            return await armies.Patch(owner, id, p) is not null && await armies.GetStored(owner, id) is { } a ? Results.Ok(ArmyView.Of(a.Army, a.Recipes)) : Problems.NotFound();
        });
        // Moves one upgrade to another model of its unit (spec 2026-12-10-move-upgrade-design.md): 404 for another owner's army or an upgrade
        // or slot outside it, 422 with the reason the model may not take it.
        g.MapPost("/{id:guid}/upgrades/{upgradeId:guid}/move", async (ClaimsPrincipal u, Guid id, Guid upgradeId, MoveUpgradeRequest r, IArmyRepository armies) =>
        {
            var result = await armies.MoveUpgrade(CurrentAccount.Id(u), id, upgradeId, r.ToSlotId);
            if (result.NotFound) return Problems.NotFound();
            if (result.Refused is { } refused) return Problems.Unprocessable(refused);
            return Results.Ok(ArmyView.Of(result.Moved!.Army, result.Moved.Recipes));
        });
        g.MapDelete("/{id:guid}", async (ClaimsPrincipal u, Guid id, IArmyRepository armies) => await armies.Delete(CurrentAccount.Id(u), id) ? Results.NoContent() : Problems.NotFound());
    }

    /// <summary>
    /// An import once the source is known good: the account's cap, the list (Army Forge's fetch, or the dev route's body), its game
    /// system, the mapping, the insert. Every problem is the fixed text above or the mapping's own. ruleSet is the dev route's; null takes the
    /// list's import rule set (<see cref="ArmyForgeImport.ImportRuleSet"/>).
    /// </summary>
    internal static async Task<IResult> ImportAsync(Guid owner, string source, string listId, Func<Task<AfList>> read,
        ICatalogKinds kinds, IArmyRepository armies, ILogger log, RuleSet? ruleSet = null)
    {
        if (await armies.Count(owner) >= Limits.PerAccount) return Problems.Unprocessable($"An account keeps at most {Limits.PerAccount} armies.");
        StoredArmy stored;
        try
        {
            var list = await read();
            ruleSet ??= ArmyForgeImport.ImportRuleSet(list);
            stored = ArmyForgeImport.ToStored(list, source, await kinds.For(ruleSet.Id), ruleSet);
        }
        catch (UnsupportedGameSystemException e) { return Problems.Unprocessable(UnsupportedGameSystemException.Refusal(Printable(e.GameSystem))); }
        catch (ArmyForgeException e)
        {
            log.LogWarning(e, "Army Forge fetch of list {ListId} failed", listId);
            return Problems.BadGateway(e.Status is null ? Unreachable : NoSuchList);
        }
        catch (InvalidArmyException e) { return Problems.Unprocessable(e.Message); }
        catch (JsonException e)
        {
            log.LogWarning(e, "Army Forge export of list {ListId} is malformed", listId);
            return Problems.Unprocessable(MalformedExport);
        }
        await armies.Insert(owner, stored.Army, stored.Recipes);
        return Results.Created($"/v1/armies/{stored.Army.Id}", ArmyView.Of(stored.Army, stored.Recipes));
    }

    /// <summary>Army Forge's game-system code, quoted back only when it would pass as a name.</summary>
    private static string Printable(string? s) => Limits.Text(s, "game system", 16) is null ? s! : "(unprintable)";
}

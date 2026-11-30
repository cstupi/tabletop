using Tabletop.Management.Content.Assets;

namespace Tabletop.Management.Identity;

/// <summary>
/// The Stytch user goes first: a failure there (but 404, already gone) deletes nothing, so no login can come back to a half-deleted account.
/// Then the account's rows in one transaction (IAccountRepository.Delete: its seats in play stay without it, the games it created pass on or
/// go), then the S3 objects of its blobs that no other account's blob row (a copy of a shared asset) still names.
/// </summary>
public sealed class AccountDeleter(IAccountRepository accounts, IAssetRepository assets, IBlobStore blobs, StytchClient stytch, ILogger<AccountDeleter> log)
{
    public async Task<bool> Delete(Guid accountId)
    {
        if (await accounts.Get(accountId) is null) return false;
        var keys = await accounts.BlobKeys(accountId);
        try { await stytch.DeleteUser(accountId.ToString()); }
        catch (StytchException e) when (e.Status == 404) { log.LogWarning("Stytch had no user for account {AccountId}", accountId); }
        await accounts.Delete(accountId);
        keys = await assets.Unreferenced(keys);
        if (keys.Count > 0) await blobs.Delete(keys);
        return true;
    }
}

namespace Tabletop.Management.Identity;

public enum UsernameResult { Set, Taken, Missing }

/// <summary>The account row. AccountRepository is the Postgres implementation.</summary>
public interface IAccountRepository
{
    Task<AccountRow?> Get(Guid id);
    /// <summary>A no-op when the row exists.</summary>
    Task Insert(Guid id, string name);
    Task<bool> Rename(Guid id, string name);
    /// <summary>Sets or (null) clears the username. Taken when another account holds it in any case; Missing for no such account.</summary>
    Task<UsernameResult> SetUsername(Guid id, string? username);
    /// <summary>The S3 keys of every blob the account owns.</summary>
    Task<IReadOnlyList<string>> BlobKeys(Guid accountId);
    /// <summary>Deletes the account in one transaction, the games aside: a game it created passes to the other participant whose seat joined
    /// first (one still in before one who left), or is deleted with its log when it has none; its seats with an army in play stay, named as
    /// the account was, marked left and with no account; its other seats go; a game it leaves with no one in it ends. Its own rows cascade:
    /// armies, assets, blobs, folders, layouts, offers.</summary>
    Task Delete(Guid accountId);
}

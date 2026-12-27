using Dapper;
using Tabletop.Management.Persistence;

namespace Tabletop.Management.Identity;

/// <summary>An account as its owner sees it. <c>Username</c>: the lookup key for the account's Shared folder, null until set.</summary>
public sealed record AccountRow(Guid Id, string Name, string? Username = null);

public sealed class AccountRepository(Database db) : IAccountRepository
{
    public async Task<AccountRow?> Get(Guid id)
    {
        await using var c = await db.Open();
        return await c.QuerySingleOrDefaultAsync<AccountRow>("select id as Id, name as Name, username as Username from account where id = @id", new { id });
    }

    public async Task Insert(Guid id, string name)
    {
        await using var c = await db.Open();
        await c.ExecuteAsync("insert into account (id, name) values (@id, @name) on conflict (id) do nothing", new { id, name });
    }

    public async Task<bool> Rename(Guid id, string name)
    {
        await using var c = await db.Open();
        return await c.ExecuteAsync("update account set name = @name where id = @id", new { id, name }) == 1;
    }

    public async Task<UsernameResult> SetUsername(Guid id, string? username)
    {
        await using var c = await db.Open();
        try { return await c.ExecuteAsync("update account set username = @username where id = @id", new { id, username }) == 1 ? UsernameResult.Set : UsernameResult.Missing; }
        catch (Npgsql.PostgresException e) when (e.SqlState == Npgsql.PostgresErrorCodes.UniqueViolation) { return UsernameResult.Taken; }
    }

    public async Task<IReadOnlyList<string>> BlobKeys(Guid accountId)
    {
        await using var c = await db.Open();
        return (await c.QueryAsync<string>(@"select s3_key from blob where owner_id = @accountId
            union all select distinct thumbnail_key from asset where owner_id = @accountId and thumbnail_key is not null", new { accountId })).ToList();
    }

    /// <summary>
    /// One transaction. The games the account touches are locked first (as Leave locks its game). A game it created passes to the other
    /// account whose seat joined first, a seat not left before a left one; a game with no other account is deleted with its log. Its seats
    /// with an army in play take its name and are marked left; its other seats go, as Leave deletes them; a game it leaves with no one in
    /// it ends. Deleting the row then clears participant.account_id (on delete set null) and cascades the rest.
    /// </summary>
    public async Task Delete(Guid accountId)
    {
        await using var c = await db.Open();
        await using var tx = await c.BeginTransactionAsync();
        var touched = (await c.QueryAsync<Guid>(@"select id from game where created_by = @accountId or id in (select game_id from participant where account_id = @accountId)
            order by id for update", new { accountId }, tx)).ToArray();
        await c.ExecuteAsync(@"update game g set created_by = heir.account_id
            from (select distinct on (p.game_id) p.game_id, p.account_id from participant p join game h on h.id = p.game_id
                  where h.created_by = @accountId and p.account_id <> @accountId order by p.game_id, p.left_at is not null, p.id) heir
            where g.id = heir.game_id", new { accountId }, tx);
        var alone = (await c.QueryAsync<Guid>("select id from game where created_by = @accountId", new { accountId }, tx)).ToArray();
        await c.ExecuteAsync("delete from game.game_event where game_id = any(@alone); delete from game where id = any(@alone)", new { alone }, tx);
        await c.ExecuteAsync(@"update participant p set name = a.name, left_at = coalesce(p.left_at, now()) from account a
            where a.id = p.account_id and p.account_id = @accountId and p.army_snapshot is not null", new { accountId }, tx);
        await c.ExecuteAsync("delete from participant where account_id = @accountId and army_snapshot is null", new { accountId }, tx);
        await c.ExecuteAsync(@"update game g set status = 'ended', ended_at = coalesce(g.ended_at, now()) where g.id = any(@touched)
            and not exists (select 1 from participant p where p.game_id = g.id and p.left_at is null and p.computer is null)", new { touched }, tx);
        await c.ExecuteAsync("delete from account where id = @accountId", new { accountId }, tx);
        await tx.CommitAsync();
    }
}

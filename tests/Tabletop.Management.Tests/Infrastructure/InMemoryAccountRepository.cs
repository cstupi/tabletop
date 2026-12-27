using Tabletop.Management.Identity;
using Tabletop.Protocol;

namespace Tabletop.Management.Tests;

public sealed class InMemoryAccountRepository(InMemoryRows rows) : IAccountRepository
{
    public Task<AccountRow?> Get(Guid id)
    {
        lock (rows.Gate) return Task.FromResult(rows.Accounts.TryGetValue(id, out var a) ? new AccountRow(id, a.Name, a.Username) : null);
    }

    public Task Insert(Guid id, string name)
    {
        lock (rows.Gate) rows.Accounts.TryAdd(id, new InMemoryRows.AccountRow { Name = name });
        return Task.CompletedTask;
    }

    public Task<bool> Rename(Guid id, string name)
    {
        lock (rows.Gate)
        {
            if (!rows.Accounts.TryGetValue(id, out var a)) return Task.FromResult(false);
            a.Name = name;
            return Task.FromResult(true);
        }
    }

    public Task<UsernameResult> SetUsername(Guid id, string? username)
    {
        lock (rows.Gate)
        {
            if (!rows.Accounts.TryGetValue(id, out var a)) return Task.FromResult(UsernameResult.Missing);
            if (username is not null && rows.Accounts.Any(x => x.Key != id && string.Equals(x.Value.Username, username, StringComparison.OrdinalIgnoreCase)))
                return Task.FromResult(UsernameResult.Taken);
            a.Username = username;
            return Task.FromResult(UsernameResult.Set);
        }
    }

    public Task<IReadOnlyList<string>> BlobKeys(Guid accountId)
    {
        lock (rows.Gate) return Task.FromResult<IReadOnlyList<string>>(rows.Blobs.Where(b => b.Key.Owner == accountId).Select(b => b.Value.Key)
            .Concat(rows.Assets.Values.Where(a => a.Owner == accountId && a.ThumbnailKey is not null).Select(a => a.ThumbnailKey!).Distinct()).ToList());
    }

    public Task Delete(Guid accountId)
    {
        lock (rows.Gate)
        {
            if (!rows.Accounts.TryGetValue(accountId, out var account)) return Task.CompletedTask;
            var touched = rows.Games.Keys.Where(g => rows.Games[g].CreatedBy == accountId || rows.Participants.Any(p => p.GameId == g && p.AccountId == accountId)).ToList();
            foreach (var (id, game) in rows.Games.Where(g => g.Value.CreatedBy == accountId).ToList())
            {
                var heir = rows.Participants.Where(p => p.GameId == id && p.AccountId is { } a && a != accountId).OrderBy(p => p.Left).ThenBy(p => p.Id).FirstOrDefault();
                if (heir is not null) { game.CreatedBy = heir.AccountId!.Value; continue; }
                rows.RemoveGameEvents(id);
                rows.RemoveGame(id);
            }
            foreach (var p in rows.Participants.Where(p => p.AccountId == accountId && p.Snapshot is not null)) { p.Name = account.Name; p.Left = true; }
            rows.Participants.RemoveAll(p => p.AccountId == accountId && p.Snapshot is null);
            foreach (var g in touched)
                if (rows.Games.TryGetValue(g, out var game) && !rows.Participants.Any(p => p.GameId == g && !p.Left && p.Computer is null)) { game.Status = GameStatus.Ended; game.EndedAt ??= DateTimeOffset.UtcNow; }
            rows.RemoveAccount(accountId);
        }
        return Task.CompletedTask;
    }
}

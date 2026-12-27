using Tabletop.Content;
using Tabletop.Management.Content.Armies;
using Tabletop.Management.Http;

namespace Tabletop.Management.Tests;

public sealed class InMemoryArmyRepository(InMemoryRows rows) : IArmyRepository
{
    /// <summary>The army tables' keys: unique ordinals per army and per unit, one property row per name.</summary>
    private static void Check(Army army)
    {
        static void Unique<T>(IEnumerable<T> keys, string what) { if (keys.GroupBy(k => k).Any(g => g.Count() > 1)) throw new InvalidOperationException($"duplicate key: {what}"); }
        Unique(army.Units.Select(u => u.Ordinal), "unit ordinal");
        foreach (var u in army.Units)
        {
            Unique(u.Models.Select(m => m.Ordinal), "slot ordinal");
            Unique(u.Properties.Select(p => p.Name), "unit property");
            foreach (var m in u.Models)
            {
                Unique(m.Properties.Select(p => p.Name), "slot property");
                foreach (var w in m.Weapons) Unique(w.Properties.Select(p => p.Name), "weapon property");
            }
        }
    }

    private static Army Ordered(Army a) => a with { Units = a.Units.OrderBy(u => u.Ordinal).Select(u => u with { Models = u.Models.OrderBy(m => m.Ordinal).ToList() }).ToList() };

    public Task Insert(Guid ownerId, Army army, IReadOnlyDictionary<Guid, SlotRecipe>? recipes = null)
    {
        lock (rows.Gate)
        {
            rows.RequireAccount(ownerId);
            Check(army);
            var slots = army.Units.SelectMany(u => u.Models).Select(m => m.Id).ToHashSet();
            rows.Armies.Add(army.Id, new InMemoryRows.ArmyRow
            {
                Owner = ownerId, Army = army,
                Recipes = (recipes ?? new Dictionary<Guid, SlotRecipe>()).Where(r => slots.Contains(r.Key)).ToDictionary(r => r.Key, r => Roundtrip(r.Value)),
            });
        }
        return Task.CompletedTask;
    }

    /// <summary>A recipe as the jsonb column gives it back.</summary>
    private static SlotRecipe Roundtrip(SlotRecipe r) => ArmyUpgrades.Deserialize(ArmyUpgrades.Serialize(r))!;

    public Task<StoredArmy?> GetStored(Guid ownerId, Guid id)
    {
        lock (rows.Gate)
            return Task.FromResult(rows.Armies.TryGetValue(id, out var a) && a.Owner == ownerId
                ? new StoredArmy(Ordered(a.Army), a.Recipes.ToDictionary(r => r.Key, r => Roundtrip(r.Value))) : null);
    }

    public Task<MoveResult> MoveUpgrade(Guid ownerId, Guid id, Guid upgradeId, Guid toSlotId)
    {
        lock (rows.Gate)
        {
            if (!rows.Armies.TryGetValue(id, out var row) || row.Owner != ownerId) return Task.FromResult(MoveResult.Missing);
            var result = ArmyUpgrades.Move(new StoredArmy(Ordered(row.Army), row.Recipes.ToDictionary(r => r.Key, r => Roundtrip(r.Value))), upgradeId, toSlotId);
            if (result.Moved is not { } moved) return Task.FromResult(result);
            Check(moved.Army);
            row.Army = moved.Army;
            row.Recipes = moved.Recipes.ToDictionary(r => r.Key, r => Roundtrip(r.Value));
            return Task.FromResult(result with { Moved = new StoredArmy(Ordered(row.Army), row.Recipes.ToDictionary(r => r.Key, r => Roundtrip(r.Value))) });
        }
    }

    public Task<Army?> Get(Guid ownerId, Guid id)
    {
        lock (rows.Gate) return Task.FromResult(rows.Armies.TryGetValue(id, out var a) && a.Owner == ownerId ? Ordered(a.Army) : null);
    }

    public Task<IReadOnlyList<ArmySummary>> List(Guid ownerId, Keyset page)
    {
        lock (rows.Gate)
            return Task.FromResult<IReadOnlyList<ArmySummary>>(rows.Armies
                .Where(a => a.Value.Owner == ownerId && (page.After is null || a.Key.CompareTo(page.After.Value) > 0))
                .OrderBy(a => a.Key).Take(page.Limit)
                .Select(a => (a.Key, a.Value.Army, Units: a.Value.Army.Units.Where(u => u.Reserve?.Property != ArmyBookReserves.Reinforcement).ToList()))
                .Select(a => new ArmySummary(a.Key, a.Army.Name, a.Army.GameSystem, a.Army.Source, a.Units.Count, a.Units.Sum(u => u.Models.Count), a.Army.Edition,
                    a.Units.Sum(u => u.Models.Count(m => m.AssetId is not null))))
                .ToList());
    }

    public Task<IReadOnlyList<ArmyMeshUse>> MeshUses(Guid ownerId)
    {
        lock (rows.Gate)
            return Task.FromResult<IReadOnlyList<ArmyMeshUse>>(rows.Armies.Values.Where(a => a.Owner == ownerId)
                .SelectMany(a => a.Army.Units.SelectMany(u => u.Models.Where(m => m.AssetId is not null).Select(m => (Unit: u.Name, Model: System.Text.RegularExpressions.Regex.Replace(m.Name, @"\s+[0-9]+$", ""), Asset: m.AssetId!.Value))))
                .GroupBy(x => x).Select(g => new ArmyMeshUse(g.Key.Unit, g.Key.Model, g.Key.Asset, g.Count()))
                .OrderByDescending(x => x.Slots).ThenBy(x => x.UnitName, StringComparer.Ordinal).ThenBy(x => x.ModelName, StringComparer.Ordinal).ThenBy(x => x.AssetId)
                .ToList());
    }

    public Task<int> Count(Guid ownerId)
    {
        lock (rows.Gate) return Task.FromResult(rows.Armies.Values.Count(a => a.Owner == ownerId));
    }

    public Task<Army?> Patch(Guid ownerId, Guid id, PatchArmyRequest p)
    {
        lock (rows.Gate)
        {
            if (!rows.Armies.TryGetValue(id, out var row) || row.Owner != ownerId) return Task.FromResult<Army?>(null);
            var army = row.Army with { Name = p.Name ?? row.Army.Name };
            foreach (var u in p.Units ?? [])
                army = army with { Units = army.Units.Select(x => x with
                {
                    Name = u.Name is { } name && (x.Id == u.UnitId || x.Reserve == new UnitReserve(ArmyBookReserves.Reinforcement, u.UnitId)) ? name : x.Name,
                    Models = x.Id == u.UnitId && u.SetsMesh ? x.Models.Select(m => m with { AssetId = u.AssetId }).ToList() : x.Models,
                }).ToList() };
            foreach (var s in p.Slots ?? [])
                army = army with { Units = army.Units.Select(x => x with { Models = x.Models.Select(m => m.Id != s.SlotId ? m : m with
                {
                    AssetId = s.ClearAsset ? null : s.AssetId ?? m.AssetId,
                    Base = s.Base ?? m.Base,
                    Height = s.Height ?? m.Height,
                }).ToList() }).ToList() };
            row.Army = army;
            return Task.FromResult<Army?>(Ordered(army));
        }
    }

    public Task<bool> Delete(Guid ownerId, Guid id)
    {
        lock (rows.Gate)
        {
            if (!rows.Armies.TryGetValue(id, out var a) || a.Owner != ownerId) return Task.FromResult(false);
            rows.RemoveArmy(id);
            return Task.FromResult(true);
        }
    }
}

public sealed class InMemoryCatalogKinds(InMemoryRows rows) : ICatalogKinds
{
    public Task<IReadOnlyDictionary<string, PropertyLevel>> For(string gameRules)
    {
        lock (rows.Gate)
            return Task.FromResult<IReadOnlyDictionary<string, PropertyLevel>>(rows.CatalogEntries
                .Where(e => e.Kind is "unit" or "model" && rows.Properties.TryGetValue(e.Hash, out var p) && p.GameRules == gameRules)
                .Select(e => (e.Name, e.Kind)).Distinct()
                .ToDictionary(e => e.Name, e => e.Kind == "model" ? PropertyLevel.Model : PropertyLevel.Unit));
    }
}

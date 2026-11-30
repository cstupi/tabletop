using Dapper;
using Npgsql;
using Tabletop.Content;
using Tabletop.Geometry;
using Tabletop.Management.Persistence;

namespace Tabletop.Management.Content.Armies;

/// <summary><c>Meshes</c>: the model slots with a mesh set. A Reinforcement copy counts in none of the three: it stands on its original's miniatures.
/// <c>DisplayName</c>: the player-visible name of its game system and edition ("Grimdark Future 3.6"). <c>DisabledReason</c>: why it cannot be
/// played in a game on the rule set <c>GET /v1/armies?gameRules=</c> names (<see cref="RuleSets.Breach"/>); null when it can or none is named.</summary>
public sealed record ArmySummary(Guid Id, string Name, string GameSystem, string Source, int Units, int Models, string Edition = ArmyEditions.V35, int Meshes = 0)
{
    public string DisplayName => RuleSets.DisplayName(GameSystem, Edition);
    public string? DisabledReason { get; init; }
}
public sealed record ImportRequest(string Source);
public sealed record UnitPatch(Guid UnitId, Guid? AssetId);
public sealed record SlotPatch(Guid SlotId, Guid? AssetId, bool ClearAsset, Base? Base, double? Height);
/// <summary>How many of the owner's slots, across all armies, hold this mesh under this unit and model name (the slot's name without its ordinal).</summary>
public sealed record ArmyMeshUse(string UnitName, string ModelName, Guid AssetId, int Slots);
public sealed record PatchArmyRequest(string? Name, IReadOnlyList<UnitPatch>? Units, IReadOnlyList<SlotPatch>? Slots);

/// <summary>The army tree: army → unit → model_slot → weapon, each level with its stat and property rows.</summary>
public sealed class ArmyRepository(Database db) : IArmyRepository
{
    /// <summary>Settable members, not a constructor: Dapper reads a `text[]` column as System.Array and matches no constructor taking string[].</summary>
    private sealed class UnitRow
    {
        public Guid Id { get; init; }
        public int Ordinal { get; init; }
        public string Name { get; init; } = "";
        public string? ReserveProperty { get; init; }
        public Guid? ReserveOf { get; init; }
        public int? Points { get; init; }
        public string[]? ProductNames { get; init; }
    }
    private sealed record SlotRow(Guid Id, Guid UnitId, int Ordinal, string Name, string BaseShape, double BaseA, double BaseB, double Height, Guid? AssetId, string? ArmyBook, bool Vehicle);
    private sealed record WeaponRow(Guid Id, Guid SlotId, string Name);
    private sealed record KV(Guid Owner, string Key, string Value);
    private sealed record Prop(Guid Owner, string Name, int? Parameter);

    public async Task Insert(Guid ownerId, Army army)
    {
        await using var c = await db.Open();
        await using var tx = await c.BeginTransactionAsync();
        await c.ExecuteAsync("insert into army (id, owner_id, name, game_system, source, edition) values (@Id, @ownerId, @Name, @GameSystem, @Source, @Edition)", new { army.Id, ownerId, army.Name, army.GameSystem, army.Source, army.Edition }, tx);
        foreach (var u in army.Units)
        {
            await c.ExecuteAsync("insert into unit (id, army_id, ordinal, name, reserve_property, reserve_of, points, product_names) values (@Id, @armyId, @Ordinal, @Name, @reserveProperty, @reserveOf, @Points, @productNames)",
                new { u.Id, armyId = army.Id, u.Ordinal, u.Name, reserveProperty = u.Reserve?.Property, reserveOf = u.Reserve?.Of, u.Points, productNames = u.ProductNames?.ToArray() }, tx);
            await c.ExecuteAsync("insert into unit_stat (unit_id, stat, value) values (@id, @k, @v)", u.Stats.Select(s => new { id = u.Id, k = s.Key, v = s.Value }), tx);
            await c.ExecuteAsync("insert into unit_property (unit_id, name, parameter) values (@id, @Name, @Parameter)", u.Properties.Select(p => new { id = u.Id, p.Name, p.Parameter }), tx);
            foreach (var m in u.Models)
            {
                await c.ExecuteAsync("insert into model_slot (id, unit_id, ordinal, name, base_shape, base_a, base_b, height, asset_id, army_book, vehicle) values (@Id, @unitId, @Ordinal, @Name, @shape, @a, @b, @Height, @AssetId, @ArmyBook, @Vehicle)",
                    new { m.Id, unitId = u.Id, m.Ordinal, m.Name, shape = m.Base.Shape.ToString().ToLowerInvariant(), a = m.Base.A, b = m.Base.B, m.Height, m.AssetId, m.ArmyBook, m.Vehicle }, tx);
                await c.ExecuteAsync("insert into slot_stat (slot_id, stat, value) values (@id, @k, @v)", m.Stats.Select(s => new { id = m.Id, k = s.Key, v = s.Value }), tx);
                await c.ExecuteAsync("insert into slot_property (slot_id, name, parameter) values (@id, @Name, @Parameter)", m.Properties.Select(p => new { id = m.Id, p.Name, p.Parameter }), tx);
                foreach (var w in m.Weapons)
                {
                    await c.ExecuteAsync("insert into weapon (id, slot_id, name) values (@Id, @slotId, @Name)", new { w.Id, slotId = m.Id, w.Name }, tx);
                    await c.ExecuteAsync("insert into weapon_stat (weapon_id, stat, value) values (@id, @k, @v)", w.Stats.Select(s => new { id = w.Id, k = s.Key, v = s.Value }), tx);
                    await c.ExecuteAsync("insert into weapon_property (weapon_id, name, parameter) values (@id, @Name, @Parameter)", w.Properties.Select(p => new { id = w.Id, p.Name, p.Parameter }), tx);
                }
            }
        }
        await tx.CommitAsync();
    }

    public async Task<Army?> Get(Guid ownerId, Guid id)
    {
        await using var c = await db.Open();
        var head = await c.QuerySingleOrDefaultAsync<(string Name, string GameSystem, string Source, string Edition)>("select name, game_system, source, edition from army where id = @id and owner_id = @ownerId", new { id, ownerId });
        if (head == default) return null;
        var units = (await c.QueryAsync<UnitRow>("select id as Id, ordinal as Ordinal, name as Name, reserve_property as ReserveProperty, reserve_of as ReserveOf, points as Points, product_names as ProductNames from unit where army_id = @id order by ordinal", new { id })).ToList();
        var slots = (await c.QueryAsync<SlotRow>(@"select s.id as Id, s.unit_id as UnitId, s.ordinal as Ordinal, s.name as Name, s.base_shape as BaseShape, s.base_a::float8 as BaseA, s.base_b::float8 as BaseB, s.height::float8 as Height, s.asset_id as AssetId, s.army_book as ArmyBook, s.vehicle as Vehicle
            from model_slot s join unit u on u.id = s.unit_id where u.army_id = @id order by s.ordinal", new { id })).ToLookup(s => s.UnitId);
        // Stat, property and weapon rows are written once at import and never updated (Patch touches only model_slot
        // columns), so `ctid` — physical row order — is stable and equals insertion order for as long as the army
        // exists. It stands in for an ordinal column these tables don't have; if a future patch ever writes these
        // tables in place, an explicit ordinal must replace it.
        var weapons = (await c.QueryAsync<WeaponRow>("select w.id as Id, w.slot_id as SlotId, w.name as Name from weapon w join model_slot s on s.id = w.slot_id join unit u on u.id = s.unit_id where u.army_id = @id order by w.ctid", new { id })).ToLookup(w => w.SlotId);
        var unitStats = (await c.QueryAsync<KV>("select us.unit_id as Owner, us.stat as Key, us.value as Value from unit_stat us join unit u on u.id = us.unit_id where u.army_id = @id order by us.ctid", new { id })).ToLookup(x => x.Owner);
        var unitProps = (await c.QueryAsync<Prop>("select up.unit_id as Owner, up.name as Name, up.parameter as Parameter from unit_property up join unit u on u.id = up.unit_id where u.army_id = @id order by up.ctid", new { id })).ToLookup(x => x.Owner);
        var slotStats = (await c.QueryAsync<KV>("select ss.slot_id as Owner, ss.stat as Key, ss.value as Value from slot_stat ss join model_slot s on s.id = ss.slot_id join unit u on u.id = s.unit_id where u.army_id = @id order by ss.ctid", new { id })).ToLookup(x => x.Owner);
        var slotProps = (await c.QueryAsync<Prop>("select sp.slot_id as Owner, sp.name as Name, sp.parameter as Parameter from slot_property sp join model_slot s on s.id = sp.slot_id join unit u on u.id = s.unit_id where u.army_id = @id order by sp.ctid", new { id })).ToLookup(x => x.Owner);
        var weaponStats = (await c.QueryAsync<KV>("select ws.weapon_id as Owner, ws.stat as Key, ws.value as Value from weapon_stat ws join weapon w on w.id = ws.weapon_id join model_slot s on s.id = w.slot_id join unit u on u.id = s.unit_id where u.army_id = @id order by ws.ctid", new { id })).ToLookup(x => x.Owner);
        var weaponProps = (await c.QueryAsync<Prop>("select wp.weapon_id as Owner, wp.name as Name, wp.parameter as Parameter from weapon_property wp join weapon w on w.id = wp.weapon_id join model_slot s on s.id = w.slot_id join unit u on u.id = s.unit_id where u.army_id = @id order by wp.ctid", new { id })).ToLookup(x => x.Owner);

        IReadOnlyDictionary<string, string> Stats(ILookup<Guid, KV> l, Guid owner) => l[owner].ToDictionary(x => x.Key, x => x.Value);
        IReadOnlyList<PropertyInstance> Props(ILookup<Guid, Prop> l, Guid owner) => l[owner].Select(p => new PropertyInstance(p.Name, p.Parameter)).ToList();

        return new Army(id, head.Name, head.GameSystem, head.Source, units.Select(u => new Unit(u.Id, u.Ordinal, u.Name, Stats(unitStats, u.Id), Props(unitProps, u.Id),
            slots[u.Id].Select(s => new ModelSlot(s.Id, s.Ordinal, s.Name, Stats(slotStats, s.Id), Props(slotProps, s.Id),
                new Base(Enum.Parse<BaseShape>(s.BaseShape, true), s.BaseA, s.BaseB), s.Height, s.AssetId,
                weapons[s.Id].Select(w => new Weapon(w.Id, w.Name, Stats(weaponStats, w.Id), Props(weaponProps, w.Id))).ToList(), s.ArmyBook) { Vehicle = s.Vehicle }).ToList(),
            u.ReserveProperty is { } rule && u.ReserveOf is { } of ? new UnitReserve(rule, of) : null, u.Points) { ProductNames = u.ProductNames }).ToList()) { Edition = head.Edition };
    }

    public async Task<IReadOnlyList<ArmySummary>> List(Guid ownerId, Http.Keyset page)
    {
        await using var c = await db.Open();
        return (await c.QueryAsync<ArmySummary>(@"select a.id as Id, a.name as Name, a.game_system as GameSystem, a.source as Source,
            (select count(*) from unit u where u.army_id = a.id and u.reserve_property is distinct from @copy)::int as Units,
            (select count(*) from model_slot s join unit u on u.id = s.unit_id where u.army_id = a.id and u.reserve_property is distinct from @copy)::int as Models, a.edition as Edition,
            (select count(*) from model_slot s join unit u on u.id = s.unit_id where u.army_id = a.id and u.reserve_property is distinct from @copy and s.asset_id is not null)::int as Meshes
            from army a where a.owner_id = @ownerId and (@after::uuid is null or a.id > @after::uuid) order by a.id limit @limit", new { ownerId, after = page.After, limit = page.Limit, copy = ArmyBookReserves.Reinforcement })).ToList();
    }

    public async Task<IReadOnlyList<ArmyMeshUse>> MeshUses(Guid ownerId)
    {
        await using var c = await db.Open();
        return (await c.QueryAsync<ArmyMeshUse>(@"select u.name as UnitName, regexp_replace(s.name, '\s+[0-9]+$', '') as ModelName, s.asset_id as AssetId, count(*)::int as Slots
            from model_slot s join unit u on u.id = s.unit_id join army a on a.id = u.army_id
            where a.owner_id = @ownerId and s.asset_id is not null
            group by 1, 2, 3 order by count(*) desc, u.name collate ""C"", regexp_replace(s.name, '\s+[0-9]+$', '') collate ""C"", s.asset_id", new { ownerId })).ToList();
    }

    public async Task<int> Count(Guid ownerId)
    {
        await using var c = await db.Open();
        return await c.ExecuteScalarAsync<int>("select count(*)::int from army where owner_id = @ownerId", new { ownerId });
    }

    public async Task<Army?> Patch(Guid ownerId, Guid id, PatchArmyRequest p)
    {
        await using var c = await db.Open();
        await using var tx = await c.BeginTransactionAsync();
        if (await c.ExecuteAsync("update army set name = coalesce(@name, name) where id = @id and owner_id = @ownerId", new { id, ownerId, name = p.Name }, tx) == 0) return null;
        foreach (var u in p.Units ?? [])
            await c.ExecuteAsync("update model_slot set asset_id = @asset where unit_id = @unitId and unit_id in (select id from unit where army_id = @id)", new { id, unitId = u.UnitId, asset = u.AssetId }, tx);
        foreach (var s in p.Slots ?? [])
            await c.ExecuteAsync(@"update model_slot set asset_id = case when @clear then null else coalesce(@asset, asset_id) end,
                base_shape = coalesce(@shape, base_shape), base_a = coalesce(@a, base_a), base_b = coalesce(@b, base_b), height = coalesce(@height, height)
                where id = @slotId and unit_id in (select id from unit where army_id = @id)",
                new { id, slotId = s.SlotId, clear = s.ClearAsset, asset = s.AssetId, shape = s.Base?.Shape.ToString().ToLowerInvariant(), a = s.Base?.A, b = s.Base?.B, height = s.Height }, tx);
        await tx.CommitAsync();
        return await Get(ownerId, id);
    }

    public async Task<bool> Delete(Guid ownerId, Guid id)
    {
        await using var c = await db.Open();
        return await c.ExecuteAsync("delete from army where id = @id and owner_id = @ownerId", new { id, ownerId }) == 1;
    }
}

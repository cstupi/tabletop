using System.Globalization;
using System.Text.Json;
using Tabletop.Content;
using Tabletop.Geometry;
using Tabletop.Management.Http;

namespace Tabletop.Management.Content.Armies;

public enum PropertyLevel { Unit, Model }

public sealed class UnsupportedGameSystemException(string gameSystem) : Exception(Refusal(gameSystem))
{
    public string GameSystem { get; } = gameSystem;

    /// <summary>"Only Grimdark Future and Age of Fantasy lists import; this list is 'ftl'.": the systems an import serves, then the list's code.</summary>
    public static string Refusal(string gameSystem) =>
        $"Only {string.Join(" and ", RuleSets.Systems.Select(s => s.Name))} lists import; this list is '{gameSystem}'.";
}

/// <summary>Army Forge's list → a self-contained Army. Expansion to one slot per model happens here and nowhere else.</summary>
public static class ArmyForgeImport
{
    /// <summary>What an entry with no published base gets: a vehicle hull, 120 x 80 x 60 mm (a troop carrier's). Army Forge publishes
    /// bases.round reliably for infantry, so a missing base means a vehicle or monster in practice, and a 32 mm circle would be wrong
    /// for exactly those models — a tank measured from a 1.26" circle at its hull centre. The player corrects it per slot, and
    /// the height comes with the hull, which no base preset describes.</summary>
    public static readonly ModelBody DefaultBody = new(Base.Rect(120 / 25.4, 80 / 25.4), 60 / 25.4);

    /// <summary>The rulebook's pre-set heights for volumetric line of sight (GF v3.6.1 p.58), base size in mm → height in inches.</summary>
    public static readonly IReadOnlyList<(double Mm, double Height)> PresetHeights = [(25, 1), (32, 1.25), (40, 1.5), (50, 2), (60, 3), (100, 4)];

    /// <summary>An oval's heights: a bike is 40 mm tall on a 60 mm oval (GF v3.6.1 p.4), rising evenly to a large walker's 4" (100 mm) at 120 mm.</summary>
    private static readonly (double Mm, double Height) BikeOval = (60, 1.6), WalkerOval = (120, 4);

    /// <summary>A starting height for a base that *was* published: the rulebook's preset for the base's larger dimension, linear
    /// between presets, in proportion to 25 mm's 1" below it and 100 mm's 4" above it. An oval is long for its height, so it takes
    /// <see cref="OvalHeight"/>. The player corrects it per slot.</summary>
    public static double HeightFromBase(Base b)
    {
        var mm = Math.Max(b.A, b.B) * 25.4;
        return b.Shape == BaseShape.Oval ? OvalHeight(mm) : PresetHeight(mm);
    }

    /// <summary>Linear from BikeOval to WalkerOval and level above it; below BikeOval the preset, never over a bike's height.</summary>
    private static double OvalHeight(double mm) =>
        mm <= BikeOval.Mm ? Math.Min(PresetHeight(mm), BikeOval.Height)
        : BikeOval.Height + (WalkerOval.Height - BikeOval.Height) * (Math.Min(mm, WalkerOval.Mm) - BikeOval.Mm) / (WalkerOval.Mm - BikeOval.Mm);

    private static double PresetHeight(double mm)
    {
        var (first, last) = (PresetHeights[0], PresetHeights[^1]);
        if (mm <= first.Mm) return first.Height * mm / first.Mm;
        if (mm >= last.Mm) return last.Height;
        var hi = PresetHeights.First(p => p.Mm >= mm);
        var lo = PresetHeights.Last(p => p.Mm <= mm);
        return hi.Mm == lo.Mm ? lo.Height : lo.Height + (hi.Height - lo.Height) * (mm - lo.Mm) / (hi.Mm - lo.Mm);
    }

    /// <summary>The game system the list's Army Forge code names (<see cref="RuleSets.ByListCode"/>); throws UnsupportedGameSystemException
    /// for a code no system carries.</summary>
    public static GameSystem SystemOf(AfList list) =>
        RuleSets.ByListCode(list.GameSystem ?? "") ?? throw new UnsupportedGameSystemException(list.GameSystem ?? "");

    /// <summary>The rule set an import of the list takes: its system's (<see cref="GameSystem.ImportsAs"/>).</summary>
    public static RuleSet ImportRuleSet(AfList list) => RuleSets.Of(SystemOf(list).ImportsAs);

    /// <summary>The army of the list under ruleSet (its system and edition). A rule set of another system than the list's is refused.</summary>
    public static Army ToArmy(AfList list, string source, IReadOnlyDictionary<string, PropertyLevel> catalog, RuleSet ruleSet) =>
        ToStored(list, source, catalog, ruleSet).Army;

    /// <summary>The army and each slot's recipe (what it holds and where each piece came from: the move-upgrade spec).</summary>
    public static StoredArmy ToStored(AfList list, string source, IReadOnlyDictionary<string, PropertyLevel> catalog, RuleSet ruleSet)
    {
        var system = SystemOf(list);
        if (ruleSet.GameSystem != system.Id) throw new InvalidArmyException($"This list is {system.Name}; {RuleSets.DisplayName(ruleSet)} takes {RuleSets.SystemOf(ruleSet).Name} lists.");
        Validate(list, source);
        var merged = Merge(list.Units);
        if (merged.Count > ArmyLimits.MaxUnits) throw new InvalidArmyException($"The list has {merged.Count} units; at most {ArmyLimits.MaxUnits} import.");
        // Named before the reserves are added, so a Reinforcement copy takes its original's told-apart name (issue #88).
        var recipes = new Dictionary<Guid, SlotRecipe>();
        var units = UnitNames.Distinguish(merged.Select((m, i) => Unit(m, i + 1, catalog, recipes)).ToList()).ToList();
        units = ArmyBookReserves.Add(units, merged.Select(m => (IReadOnlyList<AfUnit>)[m.Host, .. m.Combined, .. m.Joined]).ToList(), (entry, ordinal) => Unit(new Merged(entry, [], []), ordinal, catalog, recipes), ruleSet.Id);
        CopyRecipes(units, recipes);
        return new StoredArmy(new Army(Guid.CreateVersion7(), list.Name, ruleSet.GameSystem, source, units) { Edition = ruleSet.Edition }, recipes);
    }

    /// <summary>A Reinforcement copy's slots take their originals' recipes, slot for slot: fresh upgrade ids, the copy's weapon ids, and
    /// without Reinforcement, as the copy is (ArmyBookReserves.Copy).</summary>
    private static void CopyRecipes(List<Unit> units, Dictionary<Guid, SlotRecipe> recipes)
    {
        foreach (var copy in units.Where(u => u.Reserve?.Property == ArmyBookReserves.Reinforcement))
        {
            if (units.FirstOrDefault(u => u.Id == copy.Reserve!.Of) is not { } of || of.Models.Count != copy.Models.Count) continue;
            for (var i = 0; i < copy.Models.Count; i++)
            {
                if (!recipes.TryGetValue(of.Models[i].Id, out var r)) continue;
                var weapons = of.Models[i].Weapons.Zip(copy.Models[i].Weapons).ToDictionary(p => p.First.Id, p => p.Second.Id);
                var ids = r.Upgrades.ToDictionary(x => x.Id, _ => Guid.CreateVersion7());
                recipes[copy.Models[i].Id] = r with
                {
                    Parts = [.. r.Parts.Select(p => p with
                    {
                        Upgrade = p.Upgrade is { } id ? ids[id] : null,
                        Props = [.. p.Props.Where(x => x.Name != ArmyBookReserves.Reinforcement)],
                        Weapons = [.. p.Weapons.Select(w => w with { Id = weapons.GetValueOrDefault(w.Id, Guid.CreateVersion7()) })],
                    })],
                    Upgrades = [.. r.Upgrades.Select(x => x with { Id = ids[x.Id] })],
                };
            }
        }
    }

    /// <summary>Every entry against ArmyLimits, before anything is built. A name is checked before a message quotes it.</summary>
    private static void Validate(AfList list, string source)
    {
        static void Check(string? problem) { if (problem is not null) throw new InvalidArmyException(problem); }
        Check(Limits.Text(source, "source", Limits.Source));
        Check(Limits.Text(list.Name, "Army name", Limits.Name));
        if (list.Units is not { Count: > 0 }) throw new InvalidArmyException("The list has no units.");
        var ids = new HashSet<string>();
        foreach (var u in list.Units)
        {
            if (string.IsNullOrEmpty(u.SelectionId)) throw new InvalidArmyException("Every entry needs a selectionId.");
            Check(Limits.Text(u.Name, "Unit name", Limits.Name));
            if (!string.IsNullOrWhiteSpace(u.CustomName)) Check(Limits.Text(u.CustomName.Trim(), "Unit custom name", Limits.Name));
            var unit = $"Unit '{u.Name}': ";
            if (!ids.Add(u.SelectionId)) throw new InvalidArmyException($"The list names entry '{Quoted(u.SelectionId)}' twice.");
            if (u.Size is < 1 or > ArmyLimits.MaxEntrySize) throw new InvalidArmyException($"{unit}size {u.Size} is outside 1–{ArmyLimits.MaxEntrySize}.");
            TargetNumber(u.Quality, unit, "quality");
            TargetNumber(u.Defense, unit, "defense");
            void Rules(List<AfRule>? rules)
            {
                foreach (var r in rules ?? [])
                {
                    Check(Prefixed(unit, Limits.Text(r.Name, "rule name", Limits.Name)));
                    if (Rating(r.Rating) is { } n and (< 0 or > ArmyLimits.MaxRating)) throw new InvalidArmyException($"{unit}rule '{r.Name}' rating {n} is outside 0–{ArmyLimits.MaxRating}.");
                }
            }
            string Weapon(string name, int? attacksOrNull, JsonElement? range, List<AfRule>? rules)
            {
                Check(Prefixed(unit, Limits.Text(name, "weapon name", Limits.Name)));
                var weapon = $"{unit}weapon '{name}' ";
                var attacks = attacksOrNull ?? 1;
                if (attacks is < ArmyLimits.MinAttacks or > ArmyLimits.MaxAttacks) throw new InvalidArmyException($"{weapon}has {attacks} attacks; the range is {ArmyLimits.MinAttacks}–{ArmyLimits.MaxAttacks}.");
                Range(range, weapon);
                Rules(rules);
                return weapon;
            }
            Rules(u.Rules);
            Rules(ArmyForgeModels.GainedRules(u));
            foreach (var item in u.Loadout ?? [])
            {
                if (item.Type == "ArmyBookWeapon")
                {
                    var weapon = Weapon(item.Name, item.Attacks, item.Range, item.SpecialRules);
                    var maxCount = u.Size * ArmyLimits.WeaponsPerModel;
                    if (item.Count < 0 || item.Count > maxCount) throw new InvalidArmyException($"{weapon}count {item.Count} is outside 0–{maxCount}.");
                }
                else if (item.Type == "ArmyBookItem")
                {
                    Check(Prefixed(unit, Limits.Text(item.Name, "item name", Limits.Name)));
                    if (ParseBase(item.Bases) is { } ib && ArmyLimits.Base(ib) is not null)
                        throw new InvalidArmyException($"{unit}item '{item.Name}' base {Mm(ib)} mm is outside {ArmyLimits.MinBase}–{ArmyLimits.MaxBase} inches.");
                    var content = item.Content ?? [];
                    Rules(content.Where(r => !r.IsWeapon).ToList());
                    foreach (var w in content.Where(r => r.IsWeapon)) Weapon(w.Name, w.Attacks, w.Range, w.SpecialRules);
                }
            }
            if (ParseBase(u.Bases) is { } b && ArmyLimits.Base(b) is not null)
                throw new InvalidArmyException($"{unit}base {Mm(b)} mm is outside {ArmyLimits.MinBase}–{ArmyLimits.MaxBase} inches.");
        }
        var models = list.Units.Sum(u => u.Size);
        if (models > ArmyLimits.MaxModels) throw new InvalidArmyException($"The list has {models} models; at most {ArmyLimits.MaxModels} import.");
    }

    private static string? Prefixed(string prefix, string? problem) => problem is null ? null : prefix + problem;

    /// <summary>A selectionId is never checked text, so a message quotes it only when it would pass as a name.</summary>
    private static string Quoted(string id) => Limits.Text(id, "id", Limits.Name) is null ? id : "(unprintable)";

    private static string Mm(Base b)
    {
        static string F(double inches) => (inches * 25.4).ToString("G4", CultureInfo.InvariantCulture);
        return b.Shape == BaseShape.Circle ? F(b.A) : $"{F(b.A)}x{F(b.B)}";
    }

    /// <summary>A unit as it will be built: the host entry, the entry combined with it, then the entries whose models join it.</summary>
    private sealed record Merged(AfUnit Host, List<AfUnit> Combined, List<AfUnit> Joined);

    /// <summary>Two combined entries are one unit: the partner's models follow the host's, each entry's loadout on its own models. Then a
    /// joining entry becomes a section of the entry it names, an absorbed partner's id resolving to the entry that absorbed it. A name nothing
    /// answers, and a name whose entry itself joins, leave the joining entry as its own unit — which is also what breaks a cycle without
    /// walking one.</summary>
    private static List<Merged> Merge(List<AfUnit> units)
    {
        var survivors = new List<(AfUnit Host, List<AfUnit> Combined)>();
        var absorbed = new Dictionary<string, string>();          // a combined partner's selectionId → the id that absorbed it
        foreach (var u in units)
        {
            if (absorbed.ContainsKey(u.SelectionId)) continue;
            var partner = u.Combined ? units.FirstOrDefault(o => o.Combined && o.SelectionId != u.SelectionId && !absorbed.ContainsKey(o.SelectionId) && (o.JoinToUnit == u.SelectionId || u.JoinToUnit == o.SelectionId)) : null;
            if (partner is null) { survivors.Add((u, [])); continue; }
            absorbed[partner.SelectionId] = u.SelectionId;
            survivors.Add((u with { JoinToUnit = null }, [partner]));
        }

        var byId = survivors.ToDictionary(s => s.Host.SelectionId, s => s.Host);
        AfUnit? Host(string id) => byId.GetValueOrDefault(absorbed.GetValueOrDefault(id, id));
        bool Joins(AfUnit u) => u.JoinToUnit is not null && Host(u.JoinToUnit) is { JoinToUnit: null };

        var result = survivors.Where(s => !Joins(s.Host)).Select(s => new Merged(s.Host, s.Combined, [])).ToList();
        var hosts = result.ToDictionary(m => m.Host.SelectionId);
        foreach (var j in survivors.Where(s => Joins(s.Host))) hosts[Host(j.Host.JoinToUnit!)!.SelectionId].Joined.Add(j.Host);
        return result;
    }

    private static Unit Unit(Merged m, int ordinal, IReadOnlyDictionary<string, PropertyLevel> catalog, Dictionary<Guid, SlotRecipe> recipes)
    {
        var host = m.Host;
        var stats = new Dictionary<string, string> { ["Quality"] = Target(host.Quality), ["Defense"] = Target(host.Defense) };
        var unitProps = new List<PropertyInstance>();
        var models = new List<ModelSlot>();
        Section([host, .. m.Combined], catalog, unitProps, models, 0, recipes);
        for (var j = 0; j < m.Joined.Count; j++) Section([m.Joined[j]], catalog, null, models, j + 1, recipes);
        return new Unit(Guid.CreateVersion7(), ordinal, host.DisplayName, stats, Stacked(unitProps), models, Points: Points([host, .. m.Combined, .. m.Joined]))
            { ProductNames = ProductNames([host, .. m.Combined, .. m.Joined]) };
    }

    /// <summary>The names of the products Army Forge lists for a unit's entries (each store link's label), trimmed, once each ignoring case, in
    /// the list's order, at most ArmyLimits.MaxProductNames. A label that is no name (empty, over 64 characters, control characters, a web
    /// address) is dropped. Null when none is left.</summary>
    private static IReadOnlyList<string>? ProductNames(IReadOnlyList<AfUnit> entries)
    {
        var names = entries.SelectMany(e => (e.Product?.StoreLinksDigital ?? []).Concat(e.Product?.StoreLinksPhysical ?? []))
            .Select(l => l?.Label?.Trim() ?? "")
            .Where(l => Limits.Text(l, "product", Limits.Name) is null && !l.Contains("http", StringComparison.OrdinalIgnoreCase)
                && !l.Contains("://", StringComparison.Ordinal) && !l.StartsWith("www.", StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase).Take(ArmyLimits.MaxProductNames).ToList();
        return names.Count > 0 ? names : null;
    }

    /// <summary>What the list says a unit cost: each of its entries' `cost` and, per selected upgrade, the option's cost for that entry (its
    /// `costs` row naming the entry's `id`, else its plain `cost`). Null when no entry carries a cost; kept within ArmyLimits.MaxPoints.</summary>
    private static int? Points(IReadOnlyList<AfUnit> entries)
    {
        long total = 0; var any = false;
        foreach (var u in entries)
        {
            if (u.Cost is not { ValueKind: JsonValueKind.Number } cost || !cost.TryGetInt32(out var own)) continue;
            any = true; total += own;
            if (u.SelectedUpgrades is not { ValueKind: JsonValueKind.Array } selected) continue;
            foreach (var s in selected.EnumerateArray())
            {
                if (s.ValueKind != JsonValueKind.Object || !s.TryGetProperty("option", out var option) || option.ValueKind != JsonValueKind.Object) continue;
                int? price = null;
                if (u.Id is not null && option.TryGetProperty("costs", out var costs) && costs.ValueKind == JsonValueKind.Array)
                    foreach (var row in costs.EnumerateArray())
                        if (row.ValueKind == JsonValueKind.Object && row.TryGetProperty("unitId", out var id) && id.ValueKind == JsonValueKind.String && id.GetString() == u.Id
                            && row.TryGetProperty("cost", out var c) && c.ValueKind == JsonValueKind.Number && c.TryGetInt32(out var n)) { price = n; break; }
                if (price is null && option.TryGetProperty("cost", out var plain) && plain.ValueKind == JsonValueKind.Number && plain.TryGetInt32(out var p)) price = p;
                total += price ?? 0;
            }
        }
        return any ? (int)Math.Clamp(total, 0, ArmyLimits.MaxPoints) : null;
    }

    /// <summary>One section's slots, appended to the unit being built: an entry and the entry combined with it, or a joined entry.
    /// `unitProps` is null for a joined entry: every rule of it goes on its own slots whatever level the catalog gives the name, and its
    /// Quality and Defense become slot stats, because the unit's own stats and properties stay the host's. Which models hold which loadout
    /// line is ArmyForgeModels' reading of each entry alone, so a joined hero's loadout never reaches a host slot, nor one combined
    /// entry's another's.</summary>
    private static void Section(IReadOnlyList<AfUnit> entries, IReadOnlyDictionary<string, PropertyLevel> catalog, List<PropertyInstance>? unitProps, List<ModelSlot> into,
        int section, Dictionary<Guid, SlotRecipe> recipes)
    {
        var u = entries[0];
        var size = entries.Sum(e => e.Size);
        var slotProps = Enumerable.Range(0, size).Select(_ => new List<PropertyInstance>()).ToList();
        var slotWeapons = Enumerable.Range(0, size).Select(_ => new List<Weapon>()).ToList();
        var slotBodies = entries.SelectMany(e => Enumerable.Repeat(Body(e.Bases), e.Size)).ToList();
        var slotVehicle = entries.SelectMany(e => Enumerable.Repeat(ParseBase(e.Bases) is null, e.Size)).ToList();   // no published base: on its hull
        var slotBooks = entries.SelectMany(e => Enumerable.Repeat(e.ArmyId, e.Size)).ToList();
        var slotGear = Enumerable.Range(0, size).Select(_ => new List<string>()).ToList();   // the upgrades only some models carry, by name
        // The recipe: each slot's parts in placement order, the upgrades it holds, the upgrades a unit-level rule pins.
        var entryBodies = slotBodies.ToList();
        var entryVehicles = slotVehicle.ToList();
        var slotEntry = entries.SelectMany((e, k) => Enumerable.Repeat(section * 16 + k, e.Size)).ToList();
        var parts = Enumerable.Range(0, size).Select(_ => new List<RecipePart>()).ToList();
        var upgrades = Enumerable.Range(0, size).Select(_ => new List<(Guid Id, ArmyForgeModels.Instance Instance)>()).ToList();
        var pinned = new HashSet<Guid>();
        var seq = 0;

        // A rule every model of the section carries alike is the unit's (unless the catalog says model), once per copy; anything else is
        // its carriers'. True when it went to the unit.
        bool Place(PropertyInstance p, List<int> carriers)
        {
            if (unitProps is not null && carriers.Count % size == 0 && carriers.Distinct().Count() == size && catalog.GetValueOrDefault(p.Name) != PropertyLevel.Model)
            {
                for (var k = 0; k < carriers.Count / size; k++) unitProps.Add(p);
                return true;
            }
            foreach (var i in carriers) slotProps[i].Add(p);
            return false;
        }

        // The weapons made, one per carrier, in the carriers' order.
        List<Weapon> Arm(List<int> carriers, string name, int? attacks, JsonElement? rangeValue, List<AfRule>? rules)
        {
            var wstats = new Dictionary<string, string> { ["Attacks"] = (attacks ?? 1).ToString(CultureInfo.InvariantCulture) };
            // Melee is `"range": 0` on some entries and `"range": null` on others in the same export; `is { } range and > 0` excludes both.
            if (Range(rangeValue, "") is { } range and > 0) wstats["Range"] = $"{range.ToString(CultureInfo.InvariantCulture)}\"";
            var props = Stacked((rules ?? []).Select(r => new PropertyInstance(r.Name, Rating(r.Rating))));
            var made = new List<Weapon>();
            foreach (var i in carriers)
            {
                var w = new Weapon(Guid.CreateVersion7(), name, new Dictionary<string, string>(wstats), props);
                slotWeapons[i].Add(w);
                made.Add(w);
            }
            return made;
        }

        foreach (var r in u.Rules ?? [])
        {
            var p = new PropertyInstance(r.Name, Rating(r.Rating));
            if (!Place(p, Enumerable.Range(0, size).ToList())) foreach (var i in Enumerable.Range(0, size)) parts[i].Add(new(seq, null, null, null, null, [p], []));
            seq++;
        }
        var offset = 0;
        foreach (var entry in entries)
        {
            var lines = entry.Loadout ?? [];
            var placement = ArmyForgeModels.Place(entry);
            var carriersOf = placement.Lines;
            var ids = placement.Instances.Select(_ => Guid.CreateVersion7()).ToList();
            Guid? Up(int origin) => origin < 0 ? null : ids[origin];
            for (var k = 0; k < ids.Count; k++) upgrades[placement.Instances[k].Model + offset].Add((ids[k], placement.Instances[k]));
            for (var l = 0; l < lines.Count; l++)
            {
                var item = lines[l];
                var carriers = carriersOf[l].Select(i => i + offset).ToList();
                var origins = placement.Origins[l];
                if (item.Type == "ArmyBookWeapon")
                {
                    var made = Arm(carriers, item.Name, item.Attacks, item.Range, item.SpecialRules);
                    for (var j = 0; j < carriers.Count; j++) parts[carriers[j]].Add(new(seq, Up(origins[j]), item.Name, null, null, [], [made[j]]));
                }
                else if (item.Type == "ArmyBookItem")
                {
                    // One upgrade's rules and weapons go to the same models.
                    foreach (var i in carriers) if (!slotGear[i].Contains(item.Name)) slotGear[i].Add(item.Name);
                    ModelBody? mounted = ParseBase(item.Bases) is { } mount ? new ModelBody(mount, HeightFromBase(mount)) : null;
                    if (mounted is { } mb) foreach (var i in carriers) (slotBodies[i], slotVehicle[i]) = (mb, false);
                    var props = carriers.Select(_ => new List<PropertyInstance>()).ToList();
                    var weapons = carriers.Select(_ => new List<Weapon>()).ToList();
                    foreach (var content in item.Content ?? [])
                        if (content.IsWeapon)
                        {
                            var made = Arm(carriers, content.Name, content.Attacks, content.Range, content.SpecialRules);
                            for (var j = 0; j < carriers.Count; j++) weapons[j].Add(made[j]);
                        }
                        else
                        {
                            var p = new PropertyInstance(content.Name, Rating(content.Rating));
                            if (Place(p, carriers)) foreach (var o in origins) { if (Up(o) is { } g) pinned.Add(g); }
                            else for (var j = 0; j < carriers.Count; j++) props[j].Add(p);
                        }
                    for (var j = 0; j < carriers.Count; j++) parts[carriers[j]].Add(new(seq, Up(origins[j]), item.Name, item.Name, mounted, props[j], weapons[j]));
                }
                seq++;
            }
            // A rule an option gains (Sergeant, Musician, Banner) is its models'.
            for (var ri = 0; ri < placement.Rules.Count; ri++)
            {
                var (rule, models) = placement.Rules[ri];
                var origins = placement.RuleOrigins[ri];
                var carriers = models.Select(i => i + offset).ToList();
                var p = new PropertyInstance(rule.Name, Rating(rule.Rating));
                if (Place(p, carriers)) foreach (var o in origins) { if (Up(o) is { } g) pinned.Add(g); }
                else for (var j = 0; j < carriers.Count; j++) parts[carriers[j]].Add(new(seq, Up(origins[j]), null, null, null, [p], []));
                seq++;
            }
            offset += entry.Size;
        }

        // An upgrade every model carries (in one line or several) names no one.
        foreach (var everyone in slotGear.SelectMany(g => g).Distinct().Where(g => slotGear.All(x => x.Contains(g))).ToList())
            foreach (var g in slotGear) g.Remove(everyone);

        for (var i = 0; i < size; i++)
        {
            var e = entries[0];
            for (int at = 0, sum = 0; at < entries.Count; sum += entries[at].Size, at++) if (i >= sum) e = entries[at];
            var slotStats = unitProps is null
                ? new Dictionary<string, string> { ["Quality"] = Target(e.Quality), ["Defense"] = Target(e.Defense) }
                : new Dictionary<string, string>();
            slotWeapons[i].AddRange(ArmyBookAdditions.Weapons(slotProps[i].Concat(unitProps ?? []), slotWeapons[i]));
            // A model carrying an upgrade the rest of its unit does not (a banner, a weapon team) is named for it, so it can be told apart
            // when a mesh is picked: "Infantry Squad (Company Standard) 2".
            var named = slotGear[i].Count > 0 ? $"{u.Name} ({string.Join(", ", slotGear[i])}) {i + 1}" : null;
            var slotName = named is { Length: <= Limits.Name } ? named : $"{u.Name} {i + 1}";
            var slot = new ModelSlot(Guid.CreateVersion7(), into.Count + 1, slotName, slotStats,
                Stacked(slotProps[i]), slotBodies[i].Base, slotBodies[i].Height, null, slotWeapons[i], slotBooks[i]) { Vehicle = slotVehicle[i] };
            into.Add(slot);
            var held = upgrades[i].Select(x =>
            {
                var gave = parts.SelectMany(ps => ps).Where(p => p.Upgrade == x.Id).ToList();
                var inst = x.Instance;
                return new SlotUpgrade(x.Id, inst.Selection, inst.SectionUid, inst.SectionLabel, inst.OptionLabel, inst.Variant,
                    [.. inst.Takes.Select(t => new UpgradeTake(t.Name, t.Copies))], inst.Attaches,
                    [.. gave.Select(p => p.Line).OfType<string>().Concat(gave.SelectMany(p => p.Props.Select(r => r.Name))).Distinct()],
                    !inst.Fixed && !pinned.Contains(x.Id) && !ArmyUpgrades.PlacesReserve(gave.SelectMany(p => p.Props)), inst.Multi,
                    [.. inst.Gains.Select(g => new UpgradeGain(g.Name, g.Label))]);
            }).ToList();
            recipes[slot.Id] = new SlotRecipe(slotEntry[i], section, u.Name, i + 1, unitProps is not null, entryBodies[i], entryVehicles[i], parts[i], held);
        }
    }

    /// <summary>One property per rule name, in first-seen order (an army's tables key properties by name). p.13: "Effects from multiple
    /// instances of the same special rule or spell don't stack, unless it is a rule with (X) in its name", so rated instances add
    /// (Tough(3) and a mount's Tough(12) are Tough(15)) and unrated ones are one.</summary>
    internal static List<PropertyInstance> Stacked(IEnumerable<PropertyInstance> props) =>
        props.GroupBy(p => p.Name)
            .Select(g => g.Any(p => p.Parameter is not null) ? new PropertyInstance(g.Key, g.Sum(p => p.Parameter ?? 0)) : g.First())
            .ToList();

    /// <summary>The published base with HeightFromBase of that base, or DefaultBody when the entry publishes none.</summary>
    private static ModelBody Body(AfBases? bases) =>
        ParseBase(bases) is { } chosen ? new ModelBody(chosen, HeightFromBase(chosen)) : DefaultBody;

    /// <summary>`bases.round` when present: "32" → circle 32 mm, "60x35" → oval 60×35 mm. Otherwise `bases.square`:
    /// "30" → rect 30×30 mm, "50x25" → rect 50×25 mm. Unparseable or absent → null. Inches out.</summary>
    public static Base? ParseBase(AfBases? bases) => Parse(bases?.Round, round: true) ?? Parse(bases?.Square, round: false);

    private static Base? Parse(string? text, bool round)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var parts = text.ToLowerInvariant().Split('x');
        if (parts.Length == 1 && double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var d))
            return round ? Base.Circle(d / 25.4) : Base.Rect(d / 25.4, d / 25.4);
        if (parts.Length == 2 && double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var l) && double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var w))
            return round ? Base.Oval(l / 25.4, w / 25.4) : Base.Rect(l / 25.4, w / 25.4);
        return null;
    }

    /// <summary>A validated quality or defense as its stat value: "4+".</summary>
    private static string Target(JsonElement e) => $"{TargetNumber(e, "", "")}+";

    /// <summary>A number (4) or a string ("4+", "4"), 2 to 6.</summary>
    private static int TargetNumber(JsonElement e, string unit, string field)
    {
        int? n = e.ValueKind switch
        {
            JsonValueKind.Number when e.TryGetInt32(out var v) => v,
            JsonValueKind.String when int.TryParse(e.GetString()!.TrimEnd('+'), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) => v,
            _ => null,
        };
        if (n is not { } t) throw new InvalidArmyException($"{unit}{field} must be a number from {ArmyLimits.MinTarget} to {ArmyLimits.MaxTarget}.");
        if (t is < ArmyLimits.MinTarget or > ArmyLimits.MaxTarget) throw new InvalidArmyException($"{unit}{field} {t} is outside {ArmyLimits.MinTarget}–{ArmyLimits.MaxTarget}.");
        return t;
    }

    private static int? Rating(JsonElement? e) => e switch
    {
        { ValueKind: JsonValueKind.Number } r when r.TryGetInt32(out var n) => n,
        { ValueKind: JsonValueKind.String } r when int.TryParse(r.GetString(), out var n) => n,
        _ => null,
    };

    /// <summary>Null for an absent or null range, else a whole number of inches, 0 to 120.</summary>
    private static int? Range(JsonElement? e, string weapon)
    {
        if (e is not { } r || r.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined) return null;
        if (r.ValueKind != JsonValueKind.Number || !r.TryGetInt32(out var n)) throw new InvalidArmyException($"{weapon}range must be a whole number of inches.");
        if (n is < 0 or > ArmyLimits.MaxRange) throw new InvalidArmyException($"{weapon}range {n} is outside 0–{ArmyLimits.MaxRange}.");
        return n;
    }
}

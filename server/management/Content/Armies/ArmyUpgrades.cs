using System.Text.Json;
using System.Text.Json.Serialization;
using Tabletop.Content;
using Tabletop.Geometry;
using Tabletop.Management.Http;

namespace Tabletop.Management.Content.Armies;

/// <summary>What a slot holds and where each piece came from, written at import beside the slot (column `model_slot.recipe`): the
/// rebuild reads it after a move (spec `2026-12-10-move-upgrade-design.md`). Entry: the Army Forge entry within the unit. Section: the
/// slots named together (an entry and its combined partner, or a joined entry). BaseName and Number: the slot name's parts. UnitRules:
/// the section's unit-level rules count for its Takedown weapons (false for a joined entry). EntryBody, EntryVehicle: what the entry
/// stands on without a mount. Parts: in import order. Upgrades: the upgrades the slot holds.</summary>
public sealed record SlotRecipe(int Entry, int Section, string BaseName, int Number, bool UnitRules, ModelBody EntryBody, bool EntryVehicle,
    List<RecipePart> Parts, List<SlotUpgrade> Upgrades);

/// <summary>One copy of one loadout line on a slot, or one rule the slot holds. Seq orders parts as the import placed them. Upgrade: the
/// upgrade that gave it (null for the book's). Line: the loadout line's name (a replace takes it by name). Item: an upgrade item's name (it
/// names the slot). Mount: the base an item publishes. Props: the rules it puts on the slot (an item's content rules, a gained rule, a
/// model-level book rule); Weapons: its weapons, as imported.</summary>
public sealed record RecipePart(int Seq, Guid? Upgrade, string? Line, string? Item, ModelBody? Mount, List<PropertyInstance> Props, List<Weapon> Weapons);

/// <summary>One selection's gains on one model. Selection: its index in the entry's `selectedUpgrades`. Gave: the names of what it gave
/// that the slot still holds (the page drops them from the slot's marks). Movable: false when the import ruled it out (every model, a
/// split replace, a later selection depending on it, a rule that went to the unit, a reserve-placing rule). Gains: what the option gains,
/// each with Army Forge's label; null for a recipe written before it was kept.</summary>
public sealed record SlotUpgrade(Guid Id, int Selection, string SectionUid, string Section, string Label, string Variant,
    List<UpgradeTake> Takes, List<string> Attaches, List<string> Gave, bool Movable, bool Multi, List<UpgradeGain>? Gains = null);

public sealed record UpgradeGain(string Name, string Label);

public sealed record UpgradeTake(string Name, int Copies);

/// <summary>An upgrade as the army page draws it: MoveTo lists every other slot of its unit, Refused null where it may go.</summary>
public sealed record UpgradeView(Guid Id, Guid SlotId, string Section, string Label, IReadOnlyList<string> Gave, IReadOnlyList<MoveTarget> MoveTo);
public sealed record MoveTarget(Guid SlotId, string? Refused);

/// <summary>`GET /v1/armies/{id}` and every answer carrying a whole army: the Army's fields and its upgrades.</summary>
public sealed record ArmyView(Guid Id, string Name, string GameSystem, string Source, IReadOnlyList<Unit> Units, string Edition, string DisplayName,
    IReadOnlyList<UpgradeView> Upgrades)
{
    public static ArmyView Of(Army a, IReadOnlyDictionary<Guid, SlotRecipe> recipes) =>
        new(a.Id, a.Name, a.GameSystem, a.Source, a.Units, a.Edition, a.DisplayName, ArmyUpgrades.Views(a, recipes));
}

/// <summary>The army and its slots' recipes, as stored.</summary>
public sealed record StoredArmy(Army Army, IReadOnlyDictionary<Guid, SlotRecipe> Recipes);

/// <summary>A move's outcome: the army after it and the slots it rewrote, or why not (NotFound: no such upgrade or slot in the army).</summary>
public sealed record MoveResult(StoredArmy? Moved, IReadOnlyList<Guid> Changed, string? Refused, bool NotFound)
{
    public static MoveResult Missing => new(null, [], null, true);
}

/// <summary>Moving an upgrade from one model to another of its unit: who may take it, and the slots rebuilt after (spec
/// `2026-12-10-move-upgrade-design.md`). Pure: the SQL repository and the in-memory fake both run it.</summary>
public static class ArmyUpgrades
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public static string Serialize(SlotRecipe r) => JsonSerializer.Serialize(r, Json);
    public static SlotRecipe? Deserialize(string? json) => json is null ? null : JsonSerializer.Deserialize<SlotRecipe>(json, Json);

    static readonly string[] ReserveRules = [ArmyBookReserves.Spawn, ArmyBookReserves.Split, ArmyBookReserves.Reinforcement];

    /// <summary>An upgrade carrying a rule that places a reserve unit never moves: the reserve stands on its carrier.</summary>
    internal static bool PlacesReserve(IEnumerable<PropertyInstance> props) => props.Any(p => ReserveRules.Contains(p.Name));

    public static IReadOnlyList<UpgradeView> Views(Army army, IReadOnlyDictionary<Guid, SlotRecipe> recipes)
    {
        var views = new List<UpgradeView>();
        foreach (var unit in army.Units)
            foreach (var slot in unit.Models)
            {
                if (!recipes.TryGetValue(slot.Id, out var recipe)) continue;
                foreach (var up in recipe.Upgrades)
                {
                    var targets = up.Movable && unit.Reserve is null
                        ? unit.Models.Where(m => m.Id != slot.Id && recipes.ContainsKey(m.Id)).Select(m => new MoveTarget(m.Id, Refusal(recipes, recipe, up, m, recipes[m.Id]))).ToList()
                        : [];
                    views.Add(new UpgradeView(up.Id, slot.Id, up.Section, ChipLabel(up), up.Gave, targets));
                }
            }
        return views;
    }

    /// <summary>What the page names an upgrade: its option's label, or, when a later replace took some of its gains from this model (one
    /// Seeker Bow of "Seeker Bow, Strike" for a Splinter-Barb Bow), the labels of the gains it still holds there: "Strike (A1)" (issue #106).</summary>
    internal static string ChipLabel(SlotUpgrade up)
    {
        if (up.Gains is not { Count: > 0 } gains) return up.Label;
        var held = gains.Where(g => up.Gave.Contains(g.Name)).ToList();
        return held.Count == gains.Count || held.Count == 0 ? up.Label : string.Join(", ", held.Select(g => g.Label));
    }

    /// <summary>A part a replace may take from a slot for a target: a book line, or a line an upgrade gave that cannot move itself (a
    /// "replace all" a later selection replaced one of: issue #107), when the giving slot holds that upgrade too, so the line goes back
    /// to it. Book lines first.</summary>
    static IEnumerable<RecipePart> Takeable(SlotRecipe from, SlotRecipe to, string target) =>
        from.Parts.Where(p => p.Line is { } l && Names(l, target) && (p.Upgrade is null || (from.Upgrades.FirstOrDefault(u => u.Id == p.Upgrade) is { Movable: false } gave
                && to.Upgrades.Any(u => u.Selection == gave.Selection && u.SectionUid == gave.SectionUid))))
            .OrderBy(p => p.Upgrade is null ? 0 : 1).ThenBy(p => p.Line == target ? 0 : 1);

    static bool Names(string held, string target) =>
        held == target || Singular(held) == Singular(target);

    static string Singular(string s)
    {
        s = s.Trim().ToLowerInvariant();
        return s.EndsWith('s') ? s[..^1] : s;
    }

    /// <summary>Why `to` may not take the upgrade, as one sentence; null when it may.</summary>
    static string? Refusal(IReadOnlyDictionary<Guid, SlotRecipe> recipes, SlotRecipe source, SlotUpgrade up, ModelSlot to, SlotRecipe target)
    {
        if (target.Entry != source.Entry) return $"{to.Name} is another Army Forge entry of the unit.";
        if (!up.Multi && target.Upgrades.FirstOrDefault(o => o.SectionUid == up.SectionUid && up.SectionUid != "") is { } same)
            return $"{to.Name} already has {same.Label} from the same upgrade.";
        foreach (var t in up.Takes)
            if (Takeable(target, source, t.Name).Count() < t.Copies)
                return $"{to.Name} has no {t.Name} to give up.";
        foreach (var a in up.Attaches)
        {
            var holds = target.Parts.Count(p => p.Line is { } l && Names(l, a));
            var attached = target.Upgrades.Count(o => o.SectionUid == up.SectionUid && o.Label == up.Label);
            if (holds <= attached) return $"{to.Name} has no free {a} to attach it to.";
        }
        return null;
    }

    /// <summary>Moves the upgrade to `toSlot`; a Reinforcement copy of its unit takes the same move, slot for slot.</summary>
    public static MoveResult Move(StoredArmy stored, Guid upgradeId, Guid toSlot)
    {
        var recipes = stored.Recipes.ToDictionary(r => r.Key, r => r.Value);
        var unit = stored.Army.Units.FirstOrDefault(u => u.Models.Any(m => recipes.TryGetValue(m.Id, out var r) && r.Upgrades.Any(x => x.Id == upgradeId)));
        if (unit is null) return MoveResult.Missing;
        var source = unit.Models.First(m => recipes[m.Id].Upgrades.Any(x => x.Id == upgradeId));
        var to = unit.Models.FirstOrDefault(m => m.Id == toSlot);
        if (to is null || to.Id == source.Id || !recipes.TryGetValue(to.Id, out var target)) return MoveResult.Missing;
        var up = recipes[source.Id].Upgrades.First(x => x.Id == upgradeId);
        if (unit.Reserve is not null || !up.Movable) return new(null, [], $"{up.Label} can't move to another model.", false);
        if (Refusal(recipes, recipes[source.Id], up, to, target) is { } refused) return new(null, [], refused, false);

        var army = stored.Army;
        var changed = new List<Guid>();
        Apply(ref army, recipes, unit.Id, source.Id, up.Id, to.Id, changed);
        var copy = army.Units.FirstOrDefault(u => u.Reserve is { Property: ArmyBookReserves.Reinforcement } r && r.Of == unit.Id && army.CopiedBy(u) is not null);
        if (copy is not null)
        {
            var fromAt = unit.Models.ToList().FindIndex(m => m.Id == source.Id);
            var toAt = unit.Models.ToList().FindIndex(m => m.Id == to.Id);
            var (cf, ct) = (copy.Models[fromAt], copy.Models[toAt]);
            if (recipes.TryGetValue(cf.Id, out var cr) && recipes.ContainsKey(ct.Id) && cr.Upgrades.FirstOrDefault(x => x.Selection == up.Selection && x.SectionUid == up.SectionUid) is { } twin)
                Apply(ref army, recipes, copy.Id, cf.Id, twin.Id, ct.Id, changed);
        }
        return new(new StoredArmy(army, recipes), changed.Distinct().ToList(), null, false);
    }

    static void Apply(ref Army army, Dictionary<Guid, SlotRecipe> recipes, Guid unitId, Guid fromId, Guid upgradeId, Guid toId, List<Guid> changed)
    {
        var source = recipes[fromId];
        var to = recipes[toId];
        var up = source.Upgrades.First(x => x.Id == upgradeId);
        var moving = source.Parts.Where(p => p.Upgrade == upgradeId).ToList();
        var fromParts = source.Parts.Except(moving).ToList();
        var toParts = to.Parts.Concat(moving).ToList();
        // A replace: the new holder gives the lines it took back to the old. A line an earlier upgrade gave goes back as the old holder's
        // own copy of that upgrade's.
        foreach (var t in up.Takes)
            for (var k = 0; k < t.Copies; k++)
            {
                var back = Takeable(to with { Parts = toParts }, source, t.Name).First();
                toParts.Remove(back);
                if (back.Upgrade is { } gaveId && to.Upgrades.First(u => u.Id == gaveId) is var gave)
                    back = back with { Upgrade = source.Upgrades.First(u => u.Selection == gave.Selection && u.SectionUid == gave.SectionUid).Id };
                fromParts.Add(back);
            }
        recipes[fromId] = source with { Parts = [.. fromParts.OrderBy(p => p.Seq)], Upgrades = Gave(source.Upgrades.Where(x => x.Id != upgradeId), fromParts) };
        recipes[toId] = to with { Parts = [.. toParts.OrderBy(p => p.Seq)], Upgrades = Gave(to.Upgrades.Append(up).OrderBy(x => x.Selection), toParts) };

        var unit = army.Units.First(u => u.Id == unitId);
        var mount = moving.Select(p => p.Mount).FirstOrDefault(m => m is not null);
        var models = unit.Models.Select(m =>
        {
            if (m.Id != fromId && m.Id != toId) return m;
            var r = recipes[m.Id];
            var rebuilt = Rebuild(m, r, unit);
            if (mount is { } mb)
            {
                if (m.Id == fromId && Same(m, mb))
                {
                    var still = r.Parts.Select(p => p.Mount).FirstOrDefault(x => x is not null);
                    rebuilt = still is { } other ? rebuilt with { Base = other.Base, Height = other.Height, Vehicle = false }
                        : rebuilt with { Base = r.EntryBody.Base, Height = r.EntryBody.Height, Vehicle = r.EntryVehicle };
                }
                if (m.Id == toId && Same(m, r.EntryBody)) rebuilt = rebuilt with { Base = mb.Base, Height = mb.Height, Vehicle = false };
            }
            changed.Add(m.Id);
            return rebuilt;
        }).ToList();
        models = Named(models, recipes, unit, changed);
        army = army with { Units = army.Units.Select(u => u.Id == unitId ? u with { Models = models } : u).ToList() };
    }

    /// <summary>Each upgrade's Gave again from the slot's parts, as the import writes it: lines, then rules, once each.</summary>
    static List<SlotUpgrade> Gave(IEnumerable<SlotUpgrade> upgrades, List<RecipePart> parts) =>
        [.. upgrades.Select(u =>
        {
            var gave = parts.Where(p => p.Upgrade == u.Id).ToList();
            return u with { Gave = [.. gave.Select(p => p.Line).OfType<string>().Concat(gave.SelectMany(p => p.Props.Select(r => r.Name))).Distinct()] };
        })];

    static bool Same(ModelSlot m, ModelBody b) =>
        m.Base.Shape == b.Base.Shape && Math.Abs(m.Base.A - b.Base.A) < 1e-9 && Math.Abs(m.Base.B - b.Base.B) < 1e-9 && Math.Abs(m.Height - b.Height) < 1e-9;

    /// <summary>The slot's rules and weapons from its parts, as the import writes them: rules stacked, weapons in order, then the Takedown
    /// weapons its rules give.</summary>
    internal static ModelSlot Rebuild(ModelSlot slot, SlotRecipe r, Unit unit)
    {
        var props = r.Parts.SelectMany(p => p.Props).ToList();
        var weapons = r.Parts.SelectMany(p => p.Weapons).ToList();
        weapons.AddRange(ArmyBookAdditions.Weapons(props.Concat(r.UnitRules ? unit.Properties : []), weapons));
        return slot with { Properties = ArmyForgeImport.Stacked(props), Weapons = weapons };
    }

    /// <summary>Each slot of a rebuilt slot's section named again: for the upgrade items it holds that not every slot of the section holds.</summary>
    static List<ModelSlot> Named(List<ModelSlot> models, Dictionary<Guid, SlotRecipe> recipes, Unit unit, List<Guid> changed)
    {
        var sections = changed.Where(recipes.ContainsKey).Select(id => recipes[id].Section).ToHashSet();
        var result = models.ToList();
        foreach (var section in sections)
        {
            var slots = models.Where(m => recipes.TryGetValue(m.Id, out var r) && r.Section == section).ToList();
            var gear = slots.ToDictionary(m => m.Id, m => recipes[m.Id].Parts.Where(p => p.Item is not null).Select(p => p.Item!).Distinct().ToList());
            var everyone = gear.Values.SelectMany(g => g).Distinct().Where(g => gear.Values.All(x => x.Contains(g))).ToHashSet();
            foreach (var m in slots)
            {
                var r = recipes[m.Id];
                var own = gear[m.Id].Where(g => !everyone.Contains(g)).ToList();
                var name = SlotName(r.BaseName, own, r.Number);
                if (name == m.Name) continue;
                result[result.FindIndex(x => x.Id == m.Id)] = m with { Name = name };
                changed.Add(m.Id);
            }
        }
        return result;
    }

    /// <summary>The import's slot name: "Infantry Squad (Company Standard) 2", the plain name past 64 characters.</summary>
    internal static string SlotName(string baseName, IReadOnlyList<string> gear, int number)
    {
        var named = gear.Count > 0 ? $"{baseName} ({string.Join(", ", gear)}) {number}" : null;
        return named is { Length: <= Limits.Name } ? named : $"{baseName} {number}";
    }
}

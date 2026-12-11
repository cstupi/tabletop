using System.Text.Json;

namespace Tabletop.Management.Content.Armies;

// The subset of Army Forge's TTS export this project reads. Field names are the export's.
// `weapons` and `items` (the book's loadout) and `selectedUpgrades` are read only by ArmyForgeModels, which falls back when they do not parse.
// Only `name`, `type` and `count` are present on every loadout entry, and `rating` is absent (not null) on a rule that takes no
// parameter, so every optional member is nullable and nothing is `required`. A required-field model throws on the real export.
public sealed record AfList(string Id, string Name, string GameSystem, List<AfUnit> Units);
public sealed record AfUnit(string SelectionId, string Name, int Size, JsonElement Quality, JsonElement Defense,
    List<AfRule>? Rules, List<AfLoadoutItem>? Loadout, AfBases? Bases, bool Combined, string? JoinToUnit, string? ArmyId = null,
    JsonElement? Weapons = null, JsonElement? Items = null, JsonElement? SelectedUpgrades = null, JsonElement? Cost = null, string? Id = null, AfProduct? Product = null,
    string? CustomName = null)
{
    /// <summary>The name the unit takes: the player's custom name from Army Forge when they gave one (issue #88), else the entry's.</summary>
    public string DisplayName => string.IsNullOrWhiteSpace(CustomName) ? Name : CustomName.Trim();
}
/// <summary>The official products Army Forge lists for an entry, read for their labels alone. The owner, 2026-11-22: "Don't store army forge links or
/// images or use them as I don't own them." So a store link's `url` and the product's `imageUrls`, `avatarImageUrl` and `description` are never read.</summary>
public sealed record AfProduct(List<AfStoreLink?>? StoreLinksDigital, List<AfStoreLink?>? StoreLinksPhysical);
public sealed record AfStoreLink(string? Label);
/// <summary>A rule, or (`type` "ArmyBookWeapon", inside an upgrade's `content`) a weapon the upgrade gives, with the weapon's fields.</summary>
public sealed record AfRule(string Name, JsonElement? Rating, string? Type = null, JsonElement? Range = null, int? Attacks = null, List<AfRule>? SpecialRules = null)
{
    public bool IsWeapon => Type == "ArmyBookWeapon";
}
/// <summary>A weapon, or an upgrade (`ArmyBookItem`) whose `content` holds rules and weapons and whose `bases`, on a mount, are its carriers'.</summary>
/// `rating` is read on a rule gain (`type` "ArmyBookRule") of a selected upgrade.
public sealed record AfLoadoutItem(string Name, string Type, int Count, JsonElement? Range, int? Attacks, List<AfRule>? SpecialRules, List<AfRule>? Content, AfBases? Bases = null, JsonElement? Rating = null, string? Label = null);
public sealed record AfBases(string? Round, string? Square);

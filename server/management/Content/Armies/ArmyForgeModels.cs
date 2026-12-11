using System.Text.Json;

namespace Tabletop.Management.Content.Armies;

/// <summary>Which models of an export entry hold which loadout line. Army Forge's loadout is flat lines with counts; the entry also carries
/// the book's `weapons` and `items` and its `selectedUpgrades` in the order they were taken, which say what each model holds: every model
/// starts with the book's loadout, a "replace" takes its targets from models that hold them all and gives those models its gains (one model
/// per replacement; "all" and an unstated count take every model still holding them), an "upgrade" gives its gains to that many models, an
/// "attachment" to models holding its targets. Where Army Forge does not say which model (any one of the squad), the choice is the model
/// least changed so far, the last of those: a banner, a sergeant and two special weapons go to four different models. A rule an option
/// gains (a Command Group's Sergeant, Musician or Banner) is in `selectedUpgrades` alone, never in the entry's `rules` or `loadout`, and
/// goes to the models its selection chose. `Deal` is used when an entry has no selections, or they do not reproduce its loadout's counts.</summary>
public static class ArmyForgeModels
{
    public const int MaxSelections = 200;
    /// <summary>The most gains or targets one selection may name, and the most entries a model may come to hold, before the replay gives
    /// way to the deal: an export past these is no Army Forge selection, and the bounds keep every scan of the replay small.</summary>
    public const int MaxPerSelection = 16, MaxHeldPerModel = 32;
    const string Weapon = "ArmyBookWeapon", Item = "ArmyBookItem", Rule = "ArmyBookRule";

    public sealed record Selection(Section? Upgrade, Option? Option);
    public sealed record Section(string? Variant, Affects? Affects, List<string>? Targets, string? Uid = null, string? Label = null, Affects? Select = null);
    public sealed record Affects(string? Type, JsonElement? Value);
    public sealed record Option(List<AfLoadoutItem>? Gains, string? Label = null);

    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true };

    /// <summary>Lines: for each loadout line, the indices of the models holding it, a model once per copy it holds (a hero's "2x Hammer"
    /// is its index twice). Rules: each rule a selected option gains, with the models holding it. Origins and RuleOrigins: beside each
    /// carrier, the index in Instances of the upgrade that gave that copy (-1 for the book's own lines, and everything `Deal` places).
    /// Instances: one per selection per model it chose, in selection order (the move-upgrade spec: an upgrade is one selection's gains on
    /// one model); empty when the lines are dealt.</summary>
    public sealed record Placement(List<List<int>> Lines, List<(AfRule Rule, List<int> Models)> Rules, List<List<int>> Origins,
        List<List<int>> RuleOrigins, List<Instance> Instances);

    /// <summary>One selection's gains on one model. Takes: a replace's targets, the lines that model gave up. Attaches: an attachment's
    /// targets. Fixed: the import knows it can't move: it reached every model, its targets came from several models (Split), or a later
    /// selection took or attached to what it gave (Depended). Multi: its section lets one model take several of its options. Gains: each
    /// thing the option gains, by name with Army Forge's label for it ("Strike (A1)").</summary>
    public sealed record Instance(int Selection, int Model, string SectionUid, string SectionLabel, string OptionLabel, string Variant,
        List<(string Name, int Copies)> Takes, List<string> Attaches, bool Fixed, bool Multi, List<(string Name, string Label)> Gains);

    public static Placement Place(AfUnit u)
    {
        if (FromSelections(u) is { } placed) return placed;
        var lines = Deal(u);
        var rules = DealRules(u);
        return new(lines, rules, [.. lines.Select(l => l.Select(_ => -1).ToList())], [.. rules.Select(r => r.Models.Select(_ => -1).ToList())], []);
    }

    public static List<List<int>> Carriers(AfUnit u) => Place(u).Lines;

    /// <summary>The rules the entry's selected options gain, once per selection; empty when `selectedUpgrades` does not parse.</summary>
    public static List<AfRule> GainedRules(AfUnit u) => [.. (Selections(u) ?? []).SelectMany(RuleGains)];

    /// <summary>A selection's rule gains, less Spawn and Split: their reserve unit is built from the entry's rules and items alone
    /// (ArmyBookReserves), so an upgrade's would show on a model and never act.</summary>
    static List<AfRule> RuleGains(Selection s) =>
        [.. (s.Option?.Gains ?? []).Where(g => g.Type == Rule && g.Name is not null and not (ArmyBookReserves.Spawn or ArmyBookReserves.Split))
            .Select(g => new AfRule(g.Name, g.Rating))];

    /// <summary>The section's `affects` value, 1 to the unit's size (1 when absent).</summary>
    static int Value(Selection s, int n) => s.Upgrade?.Affects?.Value is { ValueKind: JsonValueKind.Number } v && v.TryGetInt32(out var x) ? Math.Clamp(x, 1, n) : 1;

    /// <summary>How many models an "upgrade" selection gives its gains: "all" every model, "exactly" that many, else one.</summary>
    static int Upgraded(Selection s, int n) => s.Upgrade?.Affects?.Type switch { "all" => n, "exactly" => Value(s, n), _ => 1 };

    static List<Selection>? Selections(AfUnit u)
    {
        if (u.SelectedUpgrades is not { ValueKind: JsonValueKind.Array } raw || raw.GetArrayLength() > MaxSelections) return null;
        try { return raw.Deserialize<List<Selection>>(Json) ?? []; }
        catch (JsonException) { return null; }
    }

    /// <summary>Rule gains without a replay: each selection's go to the models it affects ("all" every model, "exactly" that many, else
    /// one), taken from the last model down, one cursor for all of them, so a sergeant, a musician and a banner are three models.</summary>
    static List<(AfRule Rule, List<int> Models)> DealRules(AfUnit u)
    {
        var n = u.Size;
        var cursor = 0;
        var result = new List<(AfRule, List<int>)>();
        foreach (var s in Selections(u) ?? [])
        {
            var rules = RuleGains(s);
            if (rules.Count == 0 || rules.Count > MaxPerSelection) continue;
            var count = Upgraded(s, n);
            var models = count == n ? Enumerable.Range(0, n).ToList() : Enumerable.Range(cursor, count).Select(i => n - 1 - i % n).ToList();
            if (count < n) cursor += count;
            foreach (var r in rules) result.Add((r, models));
        }
        return result;
    }

    /// <summary>Lines dealt out without selections: a line of `count` gives every model count / size copies, and the rest go to the next
    /// models from a cursor, one for the guns and one for the melee weapons (a model holds one line of each: a sergeant's Pistol 1 and Sword 1
    /// land on one model); an upgrade holding no weapon (a banner, a medic) goes to the next from a cursor of its own, so its carrier keeps
    /// its weapon.</summary>
    public static List<List<int>> Deal(AfUnit u)
    {
        var n = u.Size;
        int ranged = 0, melee = 0, unarmed = 0;
        var result = new List<List<int>>();
        foreach (var item in u.Loadout ?? [])
        {
            var carriers = new List<int>();
            if (item.Type is not (Weapon or Item)) { result.Add(carriers); continue; }
            List<JsonElement?> weapons = item.Type == Weapon ? [item.Range] : [.. (item.Content ?? []).Where(e => e.IsWeapon).Select(e => e.Range)];
            var isRanged = weapons.Any(IsRanged);
            var count = Math.Max(0, item.Count);
            for (var k = 0; k < count / n; k++) carriers.AddRange(Enumerable.Range(0, n));
            var rest = count % n;
            ref var cursor = ref weapons.Count == 0 ? ref unarmed : ref (isRanged ? ref ranged : ref melee);
            carriers.AddRange(Enumerable.Range(cursor, rest).Select(i => i % n));
            cursor += rest;
            result.Add(carriers);
        }
        return result;
    }

    static bool IsRanged(JsonElement? range) => range is { ValueKind: JsonValueKind.Number } r && r.TryGetDouble(out var d) && d > 0;

    /// <summary>Army Forge names a target in the singular or the plural ("Battle Rifles", "CCWS" for "CCW"), with "2x " for two copies.</summary>
    static (string Name, int Copies) Target(string target)
    {
        var x = target.IndexOf("x ", StringComparison.Ordinal);
        return x > 0 && int.TryParse(target[..x], out var copies) && copies is >= 1 and <= ArmyLimits.WeaponsPerModel ? (target[(x + 2)..], copies) : (target, 1);
    }

    static string Singular(string s)
    {
        s = s.Trim().ToLowerInvariant();
        return s.EndsWith('s') ? s[..^1] : s;
    }

    static Placement? FromSelections(AfUnit u)
    {
        if (Selections(u) is not { } selections) return null;
        List<AfLoadoutItem> book;
        try { book = [.. Read(u.Weapons), .. Read(u.Items)]; }
        catch (JsonException) { return null; }
        var ruleCarriers = new List<(AfRule Rule, List<int> Models)>();
        var ruleOrigins = new List<List<int>>();
        var instances = new List<Instance>();

        var n = u.Size;
        var held = Enumerable.Range(0, n).Select(_ => new List<(string Name, string Key, bool? Ranged, int Origin)>()).ToList();
        var changed = new int[n];
        foreach (var line in book.Where(l => l.Type is Weapon or Item && l.Name is not null))
        {
            if (line.Count < 0 || line.Count > n * ArmyLimits.WeaponsPerModel) return null;
            var entry = (line.Name, Key(line), Kind(line), -1);
            for (var i = 0; i < n; i++) for (var k = 0; k < line.Count / n + (i < line.Count % n ? 1 : 0); k++) held[i].Add(entry);
        }

        for (var si = 0; si < selections.Count; si++)
        {
            var s = selections[si];
            var gains = (s.Option?.Gains ?? []).Where(g => g.Type is Weapon or Item && g.Name is not null).ToList();
            var gainKeys = gains.Select(Key).ToList();
            var rules = RuleGains(s);
            if (rules.Count > MaxPerSelection) return null;
            if (gains.Count > MaxPerSelection || gains.Any(g => g.Count > ArmyLimits.WeaponsPerModel)) return null;
            if ((s.Upgrade?.Targets?.Count ?? 0) > MaxPerSelection) return null;
            var targets = (s.Upgrade?.Targets ?? []).Where(t => t is not null).Select(Target).ToList();
            var affects = s.Upgrade?.Affects?.Type;
            var value = Value(s, n);
            var chosen = new List<int>();
            var split = new Dictionary<int, List<int>>();     // an instance whose targets came from several models: each gain's model
            int Holds(int i, string target) =>
                held[i].Count(h => h.Name == target) is var exact and > 0 ? exact : held[i].Count(h => Singular(h.Name) == Singular(target));
            bool HoldsAll(int i) => targets.All(t => Holds(i, t.Name) >= t.Copies);
            bool? Take(int i, (string Name, int Copies) t)
            {
                bool? kind = null;
                for (var k = 0; k < t.Copies; k++)
                {
                    var at = held[i].FindIndex(h => h.Name == t.Name);
                    if (at < 0) at = held[i].FindIndex(h => Singular(h.Name) == Singular(t.Name));
                    kind = held[i][at].Ranged;
                    held[i].RemoveAt(at);
                }
                return kind;
            }
            // The model least changed so far, the last of those; `distinct` keeps one selection to one instance per model.
            int Pick(Func<int, bool> eligible, bool distinct) => Enumerable.Range(0, n).Where(i => eligible(i) && !(distinct && chosen.Contains(i)))
                .OrderBy(i => changed[i]).ThenByDescending(i => i).DefaultIfEmpty(-1).First();

            switch (s.Upgrade?.Variant)
            {
                case "replace":
                    if (targets.Count == 0) return null;
                    var want = affects switch { "exactly" => value, "any" or "up to" => 1, _ => n * ArmyLimits.WeaponsPerModel };
                    while (chosen.Count < want)
                    {
                        // Army Forge counts targets over the unit, so when no one model holds them all (a pistol already traded on the
                        // model that holds the sword), each comes from a model that holds it, and each gain goes to the model that gave up a
                        // target of its kind (the new pistol where the pistol was), else with the first.
                        if (Pick(HoldsAll, distinct: false) is var i and >= 0) foreach (var t in targets) Take(i, t);
                        else
                        {
                            var from = targets.Select(t => Pick(m => Holds(m, t.Name) >= t.Copies, distinct: false)).ToList();
                            if (from.Any(m => m < 0)) break;
                            i = from[0];
                            var kinds = targets.Zip(from).Select(p => Take(p.Second, p.First)).ToList();
                            split[chosen.Count] = gains.Select(g => from[Math.Max(0, kinds.IndexOf(Kind(g)))]).ToList();
                        }
                        chosen.Add(i);
                    }
                    if (chosen.Count == 0 || (affects is "exactly" or "any" or "up to" && chosen.Count < want)) return null;
                    break;
                case "attachment":
                    if (targets.Count == 0) return null;
                    var attach = affects switch { "exactly" => value, "all" => n, _ => 1 };
                    // One attachment per target weapon: a model already holding as many of these gains as targets takes no more.
                    bool Free(int i) => HoldsAll(i) && gainKeys.All(g => held[i].Count(h => h.Key == g) < Holds(i, targets[0].Name) / targets[0].Copies);
                    while (chosen.Count < attach)
                    {
                        var a = Pick(Free, distinct: true);
                        if (a < 0) a = Pick(HoldsAll, distinct: true);
                        if (a < 0) break;
                        chosen.Add(a);
                    }
                    if (chosen.Count == 0) return null;
                    break;
                default:
                    var upgrade = Upgraded(s, n);
                    while (chosen.Count < upgrade && Pick(i => !gainKeys.Any(g => held[i].Any(h => h.Key == g)) || upgrade == n, distinct: true) is var m and >= 0) chosen.Add(m);
                    if (chosen.Count < upgrade) return null;
                    break;
            }
            var everyModel = chosen.Distinct().Count() == n;
            var multi = s.Upgrade?.Select is { Type: var st } sel && (st == "any" || (st == "up to" && Value(new Selection(new Section(null, sel, null), null), int.MaxValue) > 1));
            var ids = new List<int>();
            for (var c = 0; c < chosen.Count; c++)
            {
                var to = split.GetValueOrDefault(c) ?? [.. gains.Select(_ => chosen[c])];
                var id = instances.Count;
                ids.Add(id);
                instances.Add(new Instance(si, chosen[c], s.Upgrade?.Uid ?? "", s.Upgrade?.Label ?? "", s.Option?.Label ?? string.Join(", ", gains.Select(g => g.Name).Concat(rules.Select(r => r.Name))),
                    s.Upgrade?.Variant ?? "upgrade", s.Upgrade?.Variant == "replace" ? targets : [], s.Upgrade?.Variant == "attachment" ? [.. targets.Select(t => t.Name)] : [],
                    everyModel || split.ContainsKey(c), multi,
                    [.. (s.Option?.Gains ?? []).Where(g => g.Name is not null).Select(g => (g.Name, GainLabel(g)))]));
                foreach (var m in to.Count > 0 ? to.Distinct() : rules.Count > 0 ? [chosen[c]] : []) changed[m]++;
                for (var gi = 0; gi < gains.Count; gi++) for (var k = 0; k < Math.Max(1, gains[gi].Count); k++) held[to[gi]].Add((gains[gi].Name, gainKeys[gi], Kind(gains[gi]), id));
            }
            foreach (var r in rules) { ruleCarriers.Add((r, [.. chosen])); ruleOrigins.Add(ids); }
            if (held.Any(h => h.Count > MaxHeldPerModel)) return null;
        }

        // The selections must give exactly the loadout's lines; each line then takes its copies from the models holding them, in order.
        var lines = u.Loadout ?? [];
        var wanted = lines.Where(l => l.Type is Weapon or Item).GroupBy(Key).ToDictionary(g => g.Key, g => g.Sum(l => l.Count));
        var have = held.SelectMany(h => h).GroupBy(h => h.Key).ToDictionary(g => g.Key, g => g.Count());
        if (wanted.Count != have.Count || wanted.Any(w => have.GetValueOrDefault(w.Key) != w.Value)) return null;
        var result = new List<List<int>>();
        var origins = new List<List<int>>();
        foreach (var l in lines)
        {
            var carriers = new List<int>();
            var from = new List<int>();
            var key = Key(l);
            if (l.Type is Weapon or Item)
                for (var i = 0; i < n && carriers.Count < l.Count; i++)
                    while (carriers.Count < l.Count && held[i].FindIndex(h => h.Key == key) is var at and >= 0) { from.Add(held[i][at].Origin); held[i].RemoveAt(at); carriers.Add(i); }
            result.Add(carriers);
            origins.Add(from);
        }

        // An upgrade a later selection took from or attached to can't move: the later one stands on what it gave.
        var gained = selections.Select(s => (s.Option?.Gains ?? []).Where(g => g.Name is not null).Select(g => g.Name!).ToList()).ToList();
        for (var i = 0; i < instances.Count; i++)
        {
            var s = instances[i].Selection;
            if (selections.Skip(s + 1).Any(later => (later.Upgrade?.Targets ?? []).Where(t => t is not null).Select(Target)
                    .Any(t => gained[s].Any(g => g == t.Name || Singular(g) == Singular(t.Name)))))
                instances[i] = instances[i] with { Fixed = true };
        }
        return new(result, ruleCarriers, origins, ruleOrigins, instances);
    }

    /// <summary>Army Forge's label for a gain ("Strike (A1)"), trimmed, when it passes as text of at most Limits.Notes characters; else its name.</summary>
    static string GainLabel(AfLoadoutItem g) =>
        g.Label?.Trim() is { Length: > 0 } l && Http.Limits.Text(l, "label", Http.Limits.Notes) is null ? l : g.Name;

    /// <summary>What tells two lines apart: type and name, and for an upgrade its content (a book's Combat Shield with Bash and a gained
    /// Combat Shield with Shielded only are different things).</summary>
    static string Key(AfLoadoutItem l) =>
        l.Type == Item ? $"{l.Type}|{l.Name}|{string.Join(",", (l.Content ?? []).Select(c => c.Name).Order(StringComparer.Ordinal))}" : $"{l.Type}|{l.Name}";

    /// <summary>A gun (true), a melee weapon (false), or an upgrade arming no one (null); an upgrade arming its carrier is a gun if any
    /// of its weapons is.</summary>
    static bool? Kind(AfLoadoutItem l)
    {
        List<JsonElement?> ranges = l.Type == Weapon ? [l.Range] : [.. (l.Content ?? []).Where(c => c.IsWeapon).Select(c => c.Range)];
        return ranges.Count == 0 ? null : ranges.Any(IsRanged);
    }

    static List<AfLoadoutItem> Read(JsonElement? e) => e is { ValueKind: JsonValueKind.Array } a ? a.Deserialize<List<AfLoadoutItem>>(Json) ?? [] : [];
}

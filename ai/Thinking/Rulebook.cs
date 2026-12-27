using Tabletop.Content;

namespace Tabletop.Ai.Thinking;

/// <summary>
/// The rules of the game being played: every unit of both armies has its rules read once, as the board arrives, into what they do. After that a unit is read
/// again only when it has lost a model, once for each set of models left.
/// </summary>
sealed class Rulebook
{
    readonly Dictionary<(Unit Unit, ulong Standing), Profile> _profiles = new(ByUnit.Instance);

    public Rulebook(IEnumerable<Unit>? units = null)
    {
        foreach (var unit in units ?? []) Of(unit, unit.Models);
    }

    /// <summary>How many times a unit's rules have been read.</summary>
    public int Reads { get; private set; }

    public Profile Of(Unit unit, IReadOnlyList<ModelSlot> standing)
    {
        // One bit a model; a unit too large for that is read each time.
        if (unit.Models.Count > 64) return Read();
        var bits = 0UL;
        for (var i = 0; i < unit.Models.Count; i++)
            foreach (var m in standing) if (m.Id == unit.Models[i].Id) { bits |= 1UL << i; break; }
        if (!_profiles.TryGetValue((unit, bits), out var profile)) _profiles[(unit, bits)] = profile = Read();
        return profile;

        Profile Read() { Reads++; return new Profile(unit, standing); }
    }

    /// <summary>A unit is known by what it is, not by comparing every model of it.</summary>
    sealed class ByUnit : IEqualityComparer<(Unit Unit, ulong Standing)>
    {
        public static readonly ByUnit Instance = new();
        public bool Equals((Unit Unit, ulong Standing) a, (Unit Unit, ulong Standing) b) => ReferenceEquals(a.Unit, b.Unit) && a.Standing == b.Standing;
        public int GetHashCode((Unit Unit, ulong Standing) x) => HashCode.Combine(System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(x.Unit), x.Standing);
    }
}

/// <summary>What the rules of a unit's standing models come to: what each model attacks with, and what the unit has because most of its models do.</summary>
sealed class Profile
{
    readonly Dictionary<Guid, IReadOnlyList<Arm>> _arms = [];
    readonly Dictionary<(Guid, double), IReadOnlyList<Arm>> _longer = [];

    public Profile(Unit unit, IReadOnlyList<ModelSlot> standing)
    {
        var count = Math.Max(1, standing.Count);
        // An aura is its bearer's to give, to every model of the unit, for as long as the bearer stands.
        var auras = standing.SelectMany(m => m.Properties).Concat(unit.Properties).Where(p => p.Name.EndsWith(RuleTable.Aura))
            .Select(p => p with { Name = p.Name[..^RuleTable.Aura.Length] }).ToList();
        var carried = standing.Select(m => (Slot: m, Rules: (IReadOnlyList<PropertyInstance>)[.. m.Properties, .. unit.Properties, .. auras])).ToList();
        foreach (var (slot, rules) in carried) _arms[slot.Id] = ArmsOf(slot, Stat(slot, unit, "Quality", 4), rules);

        var most = RuleTable.Settled(carried.SelectMany(c => c.Rules.Select(p => p.Name).Distinct()).GroupBy(n => n).Where(g => g.Count() * 2 > count).Select(g => g.Key));
        Guards = [.. RuleTable.GuardsOf(most)];
        Nerves = [.. RuleTable.NervesOf(most)];
        foreach (var pace in RuleTable.PacesOf(most)) Pace = new(Pace.Advance + pace.Advance, Pace.Rush + pace.Rush, Pace.Free + pace.Free);
        Flying = most.Contains("Flying");
        Strider = most.Contains("Strider");
        // What each model wears counts as its Defense; the unit is read at what most of its models have.
        Defense = Common(m => Math.Min(Stat(m.Slot, unit, "Defense", 4), m.Rules.Where(p => p.Name is "Defense" or "Armor").Select(p => p.Parameter ?? 6).DefaultIfEmpty(6).Min()));
        Quality = Common(m => Stat(m.Slot, unit, "Quality", 4));
        Dread = carried.Select(c => X(c.Rules, "Fear") + (c.Slot.Weapons.SelectMany(w => w.Properties).Concat(c.Rules).Any(p => p.Name == "Scourge") ? 1 : 0)).DefaultIfEmpty(0).Max();
        Retaliates = carried.Sum(c => X(c.Rules, "Retaliate")) / (double)count;
        Bursts = carried.Sum(c => X(c.Rules, "Self-Destruct") + X(c.Rules, "Deathstrike")) / (double)count;

        int Common(Func<(ModelSlot Slot, IReadOnlyList<PropertyInstance> Rules), int> of) => carried.Select(of).GroupBy(n => n).MaxBy(g => g.Count())?.Key ?? 4;
    }

    public IReadOnlyList<Guard> Guards { get; }
    public IReadOnlyList<Nerve> Nerves { get; }
    public Pace Pace { get; }
    public bool Flying { get; }
    public bool Strider { get; }
    public int Defense { get; }
    public int Quality { get; }
    /// <summary>Wounds an enemy counts as having taken more when a melee is judged.</summary>
    public int Dread { get; }
    /// <summary>Hits an attacker in melee takes for each wound it deals, and for each model it kills.</summary>
    public double Retaliates { get; }
    public double Bursts { get; }

    /// <summary>What a model attacks with, its ranges longer by so many inches than its weapons say.</summary>
    public IReadOnlyList<Arm> Arms(Guid model, double longer = 0)
    {
        if (longer == 0) return _arms[model];
        if (!_longer.TryGetValue((model, longer), out var arms))
            _longer[(model, longer)] = arms = [.. _arms[model].Select(a => a.Range is { } r ? a with { Range = Math.Max(0, r + longer) } : a)];
        return arms;
    }

    static IReadOnlyList<Arm> ArmsOf(ModelSlot slot, int quality, IReadOnlyList<PropertyInstance> rules)
    {
        // A weapon used only on what it flies over is no use from where a unit stands.
        var arms = slot.Weapons.Where(w => !w.Properties.Any(p => p.Name is "Crossing Strike" or "Strafing")).Select(w => Arm.Of(w, quality, rules)).ToList();
        if (X(rules, "Impact") is > 0 and var impact) arms.Add(Arm.Impact(impact));
        if (X(rules, "Heavy Impact") is > 0 and var heavy) arms.Add(Arm.Impact(heavy, ap: 1));
        if (X(rules, "Ravage") is > 0 and var ravage) arms.Add(Arm.Ravage(ravage));
        if (X(rules, "Takedown Strike") is > 0 and var strike) arms.Add(Arm.Once("Takedown Strike", strike, null));
        if (X(rules, "Takedown Shot") is > 0 and var shot && arms.Max(a => a.Range) is { } range) arms.Add(Arm.Once("Takedown Shot", shot, range));
        return arms;
    }

    static int X(IReadOnlyList<PropertyInstance> rules, string name)
    {
        var most = 0;
        foreach (var p in rules) if (p.Name == name) most = Math.Max(most, p.Parameter ?? 1);
        return most;
    }

    static int Stat(ModelSlot slot, Unit unit, string name, int none) =>
        (slot.Stats.GetValueOrDefault(name) ?? unit.Stats.GetValueOrDefault(name)) is { } text && int.TryParse(text.TrimEnd('+', ' '), out var n) ? n : none;
}

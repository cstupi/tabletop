using System.Collections.Frozen;

namespace Tabletop.Ai.Thinking;

/// <summary>What must hold for a rule's effect on an attack. Still, Rested and Grounded are the target's: it has not moved this round, it is not
/// fatigued, it stands in or by terrain (read as cover).</summary>
[Flags]
enum When
{
    Always = 0, Shooting = 1, Melee = 1 << 1, Charging = 1 << 2, Held = 1 << 3,
    /// <summary>Over 9", over 12", within 12", over half the weapon's range.</summary>
    Far = 1 << 4, Farther = 1 << 5, Near = 1 << 6, Half = 1 << 7,
    Tough3 = 1 << 8, Tough9 = 1 << 9, Strong = 1 << 10, Soft = 1 << 11, Weak = 1 << 12, Whole = 1 << 13,
    Still = 1 << 14, Rested = 1 << 15, Grounded = 1 << 16,
}

/// <summary>What a rule adds to an attack. Hits and Attacks count the faces, from 6 down, that add a hit or an attack; Again those of a successful block
/// that are rolled again; Wounds those, from 1 up, that take a wound more. Less: the share of its attacks it goes without.</summary>
readonly record struct Edge(When When = When.Always, double Hit = 0, double Ap = 0, double Hits = 0, double Attacks = 0, double SixAp = 0, double Again = 0, double Wounds = 0,
    double Less = 0, bool NoCover = false, bool NoRegeneration = false, bool Straight = false, bool Single = false);

/// <summary>What a rule does for the unit attacked. Regenerates and Ignores count the faces, from 6 down, a wound is ignored on; only the first is what
/// "ignores Regeneration" is about. Shroud and Shy: inches off an enemy's range and off its charge.</summary>
readonly record struct Guard(When When = When.Always, double Hit = 0, double Defense = 0, double Ap = 0, double Regenerates = 0, double Ignores = 0, double Shroud = 0, double Shy = 0);

/// <summary>What a rule does to a unit's morale tests: added to the roll, and the share of a failure that is left.</summary>
readonly record struct Nerve(double Bonus = 0, double Left = 1, bool Still = false);

/// <summary>Inches a rule adds to an Advance and to a Rush or Charge. Free: moved beside the action, which the server's facts leave out.</summary>
readonly record struct Pace(double Advance = 0, double Rush = 0, double Free = 0);

/// <summary>
/// The core and army-book rules that change how hard a unit hits, how well it stands and how far it goes, by the name the unit carries. It is read to
/// estimate with and judges nothing: the server plays every rule, named here or not. A choice of two effects is read as half of each. "Enhanced X" and
/// "X Boost" say the whole effect and stand in for X. "X in Melee" and "X when Shooting" are X under that condition, "X Aura" is X for the whole unit.
/// </summary>
static class RuleTable
{
    const When Shooting = When.Shooting, Melee = When.Melee, Charging = When.Charging, Far = When.Far, Still = When.Still;

    static readonly Edge Six = new(Hits: 1), More = new(Attacks: 1), MoreOften = new(Attacks: 2), Harder = new(Ap: 1), Truer = new(Hit: 1), Either = new(Hit: 0.5, Ap: 0.5),
        Reroll = new(Again: 1), Bleeds = new(Wounds: 1), Closes = new(NoCover: true), Festers = new(NoRegeneration: true), Misses = new(Hit: -1);

    static readonly FrozenDictionary<string, Edge[]> Edges = Table<Edge[]>(
        ([Six], ["Surge", "Ferocious", "Devout", "Lucky", "Enhanced Ferocious", "Enhanced Devout", "Enhanced Lucky"]),
        ([Six with { When = Shooting }], ["Targeting Visor", "Buccaneer", "Enhanced Targeting Visor", "Enhanced Buccaneer"]),
        ([Six with { When = Charging }], ["Furious"]),
        ([Six with { When = Melee }], ["Brutal Fighter"]),
        ([Six with { When = Shooting | Far }], ["Relentless"]),
        ([Six with { When = Shooting | When.Near }], ["Point-Blank Surge"]),
        ([Six, Six with { When = Far }], ["Devout Boost", "Ferocious Boost"]),
        ([More], ["Bloodborn", "Clan Warrior", "Primal", "Predator", "Royal Warrior"]),
        ([MoreOften], ["Enhanced Bloodborn", "Enhanced Clan Warrior", "Clan Warrior Boost", "Enhanced Primal", "Primal Boost", "Enhanced Royal Warrior"]),
        ([More with { When = Melee }], ["Predator Fighter"]),
        ([More with { When = Shooting }], ["Predator Shooter"]),
        ([new(Melee, Attacks: 0.6)], ["Bloodthirsty Fighter"]),
        ([Truer], ["Precise", "Instinctive", "Precision Growth"]),
        ([Truer with { When = Shooting }], ["Good Shot", "Precision Shooter", "Targeting Visor Boost"]),
        ([Truer with { When = Melee }], ["Good Fighter", "Precision Fighter"]),
        ([Truer with { When = Charging }], ["Precision Charge"]),
        ([Truer with { When = Shooting | When.Held | When.Farther }], ["Artillery", "Mobile Artillery"]),
        ([Misses], ["Imprecise"]),
        ([Misses with { When = Shooting }], ["Bad Shot"]),
        ([Either], ["Versatile Expert", "Versatile Warrior", "Versatile Attack", "Watchborn", "Enhanced Watchborn", "Vinci Tech", "Enhanced Vinci Tech", "Unpredictable"]),
        ([Either with { When = Melee }], ["Unpredictable Fighter"]),
        ([Either with { When = Shooting }], ["Unpredictable Shooter"]),
        ([Harder], ["Sergeant", "Havocbound", "Enhanced Havocbound", "Havocbound Boost", "Piercing Growth"]),
        ([new(Ap: 0.8)], ["Reckless Piercing"]),
        ([new(Ap: 2)], ["Great Sergeant"]),
        ([Harder with { When = Melee }], ["Piercing Fighter"]),
        ([Harder with { When = Shooting }], ["Piercing Shooter"]),
        ([Harder with { When = Charging }], ["Piercing Charge", "Piercing Assault"]),
        ([Harder with { When = Shooting | Far }], ["Piercing Hunter", "Piercing Marksman"]),
        ([Harder with { When = Shooting | When.Near }], ["Point-Blank Piercing"]),
        ([new(Charging, Hit: 1, Ap: 1)], ["Thrust"]),
        ([new(Ap: 4)], ["Hazardous"]),
        ([new(SixAp: 4, NoRegeneration: true)], ["Rending"]),
        ([new(SixAp: 2)], ["Fracture", "Crack"]),
        ([new(SixAp: 3)], ["Shatter"]),
        ([new(Charging | When.Tough3, Ap: 2)], ["Melee Slayer"]),
        ([new(Shooting | When.Held | When.Tough3, Ap: 2)], ["Ranged Slayer"]),
        ([new(Charging | When.Tough3, Ap: 2), new(Shooting | When.Held | When.Tough3, Ap: 2)], ["Slayer"]),
        ([Festers, new(When.Tough3, Ap: 2)], ["Disintegrate"]),
        ([Festers, new(When.Strong, Ap: 2)], ["Puncture"]),
        ([Festers, new(When.Tough3, Again: 3)], ["Obliterate"]),
        ([new(When.Soft, Again: 3)], ["Fragment"]),
        ([new(When.Weak, Again: 3)], ["Reap"]),
        ([new(When.Weak, Ap: 2)], ["Purge"]),
        ([new(When.Whole, Ap: 1)], ["Destructive"]),
        ([new(When.Whole, Again: 1)], ["Decimate"]),
        ([new(When.Tough9, Ap: 4)], ["Tear"]),
        ([Closes, new(Shooting | When.Half, Ap: 1)], ["Pierce"]),
        ([new(Shooting | When.Half, Again: 1)], ["Smash"]),
        ([Closes, new(When.Grounded, Ap: 1)], ["Demolish"]),
        ([Reroll with { NoRegeneration = true }], ["Bane"]),
        ([Reroll], ["Lacerate", "Mischievous", "Scrapper", "Bestial"]),
        ([new(Again: 2)], ["Enhanced Mischievous", "Enhanced Scrapper", "Enhanced Bestial"]),
        ([Reroll, new(Far, Again: 2)], ["Mischievous Boost", "Scrapper Boost"]),
        ([Bleeds], ["Shred", "Warbound", "Infected", "Destroyer", "Enhanced Warbound", "Enhanced Infected", "Enhanced Destroyer"]),
        ([Bleeds, Bleeds with { When = Far }], ["Warbound Boost", "Infected Boost"]),
        ([Closes], ["Blast", "Indirect", "Ignores Cover", "Anti-Cover"]),
        ([Festers], ["Ignores Regeneration", "Anti-Regen"]),
        ([new(NoCover: true, NoRegeneration: true, Straight: true)], ["Unstoppable"]),
        ([new(Single: true)], ["Takedown"]),
        ([new(Less: 0.5)], ["Limited"]),
        ([new(Charging, Less: 0.3)], ["Unwieldy"]));

    static readonly Guard Dim = new(Hit: 1), Firm = new(Defense: 1), Plate = new(Ap: 1), Spared = new(Ignores: 1), Veil = new(Still, Shroud: 4, Shy: 2);

    static readonly FrozenDictionary<string, Guard> Guards = Table<Guard>(
        (Dim with { When = Shooting | Far }, ["Stealth"]),
        (Dim with { When = Shooting | When.Farther | Still }, ["Entrenched", "Artillery"]),
        (new(Shooting | Far, Hit: 2), ["Mobile Artillery"]),
        (Dim, ["Evasive", "Enhanced Changebound", "Changebound Boost", "Enhanced Machine-Fog", "Machine-Fog Boost", "Enhanced Empyrean Spirit"]),
        (Dim with { When = Still }, ["Changebound", "Machine-Fog", "Empyrean Spirit", "Screened"]),
        (Dim with { When = Melee }, ["Melee Evasion"]),
        (Dim with { When = Melee | When.Rested }, ["Dodge"]),
        (Dim with { When = When.Grounded }, ["Grounded Evasion", "Grounded Stealth"]),
        (new(Shooting, Hit: 1, Shroud: 12), ["Aircraft"]),
        (Firm, ["Shielded", "Enhanced Sturdy", "Sturdy Boost", "Defensive Growth"]),
        (Firm with { When = Still }, ["Sturdy", "Guarded", "Versatile Defense"]),
        (Firm with { When = When.Grounded }, ["Grounded Defense", "Grounded Reinforcement"]),
        (Plate, ["Fortified", "Guardian", "Guardian Boost", "Primeborn", "Warden", "Ossified", "Fortified Growth"]),
        (new(Ap: 2), ["Enhanced Guardian", "Enhanced Warden", "Enhanced Ossified"]),
        (new(Regenerates: 2), ["Regeneration"]),
        (Spared, ["Protected", "Self-Repair", "Plaguebound", "Cursed Undead", "Spell Resistance", "Resistance", "Enhanced Knightborn", "Enhanced Angelic Blessing"]),
        (Spared with { When = Still }, ["Knightborn", "Angelic Blessing"]),
        (Spared with { When = Melee }, ["Parry"]),
        (new(Ignores: 2), ["Enhanced Self-Repair", "Self-Repair Boost", "Enhanced Plaguebound", "Plaguebound Boost", "Enhanced Cursed Undead"]),
        // A third of what it loses stands again at each activation, as long as any of it is left.
        (new(Ignores: 1.5), ["Reanimation"]),
        (new(When.Grounded, Ignores: 2), ["Grounded Protection"]),
        (Veil, ["Darkborn", "Shadowborn", "Wild Veil"]),
        (Veil with { When = When.Always }, ["Enhanced Darkborn", "Enhanced Shadowborn", "Enhanced Wild Veil"]),
        (new(Still, Shroud: 4), ["Ranged Shrouding"]),
        (new(Still, Shy: 2), ["Melee Shrouding"]));

    static readonly FrozenDictionary<string, Nerve> Nerves = Table<Nerve>(
        (new(Bonus: 1, Still: true), ["Hive Bond", "Hold the Line"]),
        (new(Bonus: 1), ["Enhanced Hive Bond", "Enhanced Hold the Line", "Banner", "Bravery", "Courage"]),
        (new(Bonus: 2), ["Hive Bond Boost", "Hold the Line Boost"]),
        (new(Left: 0.5), ["Fearless", "No Retreat"]),
        // Shaken, it stands again on a roll as the round opens.
        (new(Left: 0.8), ["Battleborn", "Honor Code", "Steadfast", "Vale Oath", "Unmovable"]),
        (new(Left: 0.7), ["Enhanced Vale Oath"]));

    static readonly FrozenDictionary<string, Pace> Paces = Table<Pace>(
        (new(2, 4), ["Fast", "Enhanced Scurry", "Enhanced Lustbound"]),
        (new(-2, -4), ["Slow"]),
        (new(1, 2), ["Agile", "Scurry", "Lustbound"]),
        (new(1, 1), ["Musician"]),
        (new(0, 4), ["Rapid Charge"]),
        (new(4, 0), ["Rapid Advance"]),
        (new(Free: 2), ["Wolfborn", "Rapid Blink", "Wave-Step"]),
        (new(Free: 3), ["Bounding", "Teleport"]),
        (new(Free: 4), ["Enhanced Wolfborn", "Enhanced Rapid Blink", "Rapid Blink Boost", "Enhanced Wave-Step"]));

    /// <summary>Rules <see cref="Profile"/> and <see cref="Arm"/> read by name, for what they do beside the tables: numbers on the weapon, attacks of their
    /// own, blows out of turn, what a melee is won by.</summary>
    static readonly FrozenSet<string> Read = new[] { "AP", "Blast", "Deadly", "Reliable", "Assault", "Impact", "Heavy Impact", "Ravage", "Takedown Strike", "Takedown Shot",
        "Crossing Strike", "Strafing", "Counter", "Counter-Attack", "Fear", "Scourge", "Retaliate", "Self-Destruct", "Deathstrike", "Defense", "Armor", "Tough", "Flying", "Strider",
        "Traversal", "Hero", "Immobile", "Cumbersome" }.ToFrozenSet();

    public const string Aura = " Aura";
    static readonly (string Ending, When When)[] Endings = [(" in Melee", Melee), (" when Shooting", Shooting)];

    /// <summary>The estimates know the rule, in one of the tables or by name.</summary>
    public static bool Knows(string rule)
    {
        if (rule.EndsWith(Aura)) rule = rule[..^Aura.Length];
        var plain = Plain(rule).Name;
        return Read.Contains(plain) || Edges.ContainsKey(plain) || Guards.ContainsKey(plain) || Nerves.ContainsKey(plain) || Paces.ContainsKey(plain);
    }

    public static IEnumerable<Edge> EdgesOf(IEnumerable<string> rules) => rules.SelectMany(rule =>
    {
        var (name, when) = Plain(rule);
        return Edges.TryGetValue(name, out var edges) ? edges.Select(e => e with { When = e.When | when }) : [];
    });

    public static IEnumerable<Guard> GuardsOf(IEnumerable<string> rules) => Of(Guards, rules);
    public static IEnumerable<Nerve> NervesOf(IEnumerable<string> rules) => Of(Nerves, rules);
    public static IEnumerable<Pace> PacesOf(IEnumerable<string> rules) => Of(Paces, rules);

    /// <summary>The rules without those a stronger form of the same stands in for.</summary>
    public static HashSet<string> Settled(IEnumerable<string> rules)
    {
        var all = rules.ToHashSet();
        all.RemoveWhere(r => all.Contains($"Enhanced {r}") || all.Contains($"{r} Boost"));
        return all;
    }

    static (string Name, When When) Plain(string rule)
    {
        if (!Edges.ContainsKey(rule))
            foreach (var (ending, when) in Endings) if (rule.EndsWith(ending)) return (rule[..^ending.Length], when);
        return (rule, When.Always);
    }

    static IEnumerable<T> Of<T>(FrozenDictionary<string, T> table, IEnumerable<string> rules) where T : struct
    {
        foreach (var rule in rules) if (table.TryGetValue(rule, out var effect)) yield return effect;
    }

    static FrozenDictionary<string, T> Table<T>(params (T Effect, string[] Rules)[] rows) => rows.SelectMany(r => r.Rules.Select(name => (name, r.Effect))).ToFrozenDictionary(x => x.name, x => x.Effect);
}

using System.Globalization;
using Tabletop.Content;
using Tabletop.Geometry;

namespace Tabletop.Ai.Thinking;

/// <summary>What a unit's estimate is made against: the block it needs, the wounds each model takes, how many stand and what its rules do for it.
/// Weak: Shaken or fatigued. Whole: more than half of it is left.</summary>
readonly record struct Target(int Defense, int Tough = 1, int Models = 1, bool Cover = false, IReadOnlyList<Guard>? Guards = null, bool Weak = false, bool Whole = true)
{
    /// <summary>How far a range of so many inches gets to it.</summary>
    public double Reach(double range)
    {
        foreach (var g in Guards ?? []) if (g.Shroud > 0) range = g.Shroud > 6 ? range - g.Shroud : Math.Max(Math.Min(6, range), range - g.Shroud);
        return Math.Max(0, range);
    }
}

/// <summary>Effects compared by what they are, so that two models with the same weapon count as one kind.</summary>
sealed class EdgeSet(IEnumerable<Edge> edges) : IEquatable<EdgeSet>
{
    public static readonly EdgeSet None = new([]);
    public readonly Edge[] All = [.. edges];
    public bool Equals(EdgeSet? other) => other is not null && (ReferenceEquals(this, other) || All.AsSpan().SequenceEqual(other.All));
    public override bool Equals(object? obj) => Equals(obj as EdgeSet);
    public override int GetHashCode() { var h = new HashCode(); foreach (var e in All) h.Add(e); return h.ToHashCode(); }
}

/// <summary>One model's weapon as the estimate reads it. Range null: a melee weapon. OnCharge: it strikes only for a charging unit. First: it strikes before
/// a unit that charges. Sure: each 6 is a wound, with no block.</summary>
sealed record Arm(Guid Weapon, string Name, double? Range, bool Melee, double Attacks, int Quality, int Ap = 0, int Blast = 1, int Deadly = 1, bool OnCharge = false, bool First = false, bool Sure = false)
{
    public EdgeSet Edges { get; init; } = EdgeSet.None;

    /// <summary>A weapon with its own rules and those of the model that carries it. A rule no table names changes nothing: the server still plays it.</summary>
    public static Arm Of(Weapon weapon, int quality, IReadOnlyList<PropertyInstance> carrier)
    {
        var rules = RuleTable.Settled(weapon.Properties.Concat(carrier).Select(p => p.Name));
        int X(string rule, int none) => weapon.Properties.Concat(carrier).Where(p => p.Name == rule).Select(p => p.Parameter ?? none).DefaultIfEmpty(none).Max();
        double? range = weapon.Stats.TryGetValue("Range", out var r) ? Number(r) : null;
        return new Arm(weapon.Id, weapon.Name, range, range is null || rules.Contains("Assault"), Number(weapon.Stats.GetValueOrDefault("Attacks")) ?? 0,
            rules.Contains("Reliable") ? 2 : quality, X("AP", 0), Math.Max(1, X("Blast", 1)), Math.Max(1, X("Deadly", 1)),
            First: rules.Contains("Counter") || rules.Contains("Counter in Melee") || rules.Contains("Counter-Attack")) { Edges = new EdgeSet(RuleTable.EdgesOf(rules)) };
    }

    /// <summary>Impact(X): dice a charging model rolls before it strikes, hitting on 2+.</summary>
    public static Arm Impact(int dice, int ap = 0) => new(Guid.Empty, "Impact", null, true, dice, 2, ap, OnCharge: true);
    /// <summary>Ravage(X): dice a model rolls before it strikes, each 6 a wound.</summary>
    public static Arm Ravage(int dice) => new(Guid.Empty, "Ravage", null, true, dice, 6, Sure: true);
    /// <summary>Takedown Strike(X) and Takedown Shot(X): attacks at Quality 2+ with AP(2) and Deadly(3), once a game.</summary>
    public static Arm Once(string name, int attacks, double? range) => new(Guid.Empty, name, range, range is null, attacks, 2, 2, Deadly: 3) { Edges = new EdgeSet(RuleTable.EdgesOf(["Limited", "Takedown"])) };

    static double? Number(string? text)
    {
        var digits = new string((text ?? "").TakeWhile(c => char.IsAsciiDigit(c) || c == '.').ToArray());
        return double.TryParse(digits, CultureInfo.InvariantCulture, out var n) ? n : null;
    }
}

/// <summary>Average wounds, from the numbers on the cards. It ranks choices; the server's dice decide.</summary>
static class Wounds
{
    static double Chance(double needed) => Math.Clamp((7 - needed) / 6.0, 1 / 6.0, 5 / 6.0);

    /// <summary>The share of a unit an attack of so many wounds on average removes, and the chance it removes the whole: an average that just covers what is
    /// left does so about half the time, so neither is certain until the average is well past it.</summary>
    public static (double Share, double Destroys) Of(double wounds, double left)
    {
        var over = Math.Pow(wounds / left, 4);
        return (wounds / left / Math.Pow(1 + over, 0.25), over / (1 + over));
    }

    /// <summary>The wounds one weapon deals on average before the target runs out of them. Distance in inches; held: it shoots without having moved.</summary>
    public static double Expect(Arm arm, Target target, bool charging = false, double distance = 0, bool tired = false, bool melee = false, bool held = false)
    {
        melee |= charging || arm.Range is null;
        var now = (melee ? When.Melee : When.Shooting) | (charging ? When.Charging : 0) | (held ? When.Held : 0)
            | (distance > 9 ? When.Far : 0) | (distance > 12 ? When.Farther : When.Near) | (arm.Range is { } range && distance > range / 2 ? When.Half : 0)
            | (target.Tough >= 3 ? When.Tough3 : 0) | (target.Tough >= 9 ? When.Tough9 : 0) | (target.Defense <= 3 ? When.Strong : When.Soft)
            | (target.Weak ? When.Weak : 0) | (target.Whole ? When.Whole : 0) | (target.Cover ? When.Grounded : 0);

        var (truer, ap, extra, more, six, again, bleeds, less) = (0.0, (double)arm.Ap, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0);
        var (noCover, noRegeneration, straight, single) = (false, false, false, false);
        foreach (var e in arm.Edges.All)
        {
            if ((e.When & now) != e.When) continue;
            truer += e.Hit; ap += e.Ap; extra += e.Hits; more += e.Attacks; bleeds += e.Wounds;
            (six, again, less) = (Math.Max(six, e.SixAp), Math.Max(again, e.Again), Math.Max(less, e.Less));
            noCover |= e.NoCover; noRegeneration |= e.NoRegeneration; straight |= e.Straight; single |= e.Single;
        }
        var (firm, plate, kept) = (0.0, 0.0, 1.0);
        for (var i = 0; i < (target.Guards?.Count ?? 0); i++)
        {
            var g = target.Guards![i];
            if ((g.When & now) != g.When) continue;
            if (!straight) { truer -= g.Hit; plate += g.Ap; }
            firm += g.Defense;
            if (!noRegeneration) kept *= 1 - g.Regenerates / 6;
            kept *= 1 - g.Ignores / 6;
        }
        if (arm.Sure) return tired ? 0 : arm.Attacks / 6 * kept;

        var hit = tired ? 1 / 6.0 : Chance(arm.Quality - truer);
        var sixes = Math.Min(extra / 6, hit);
        var hits = arm.Attacks * (1 - less) * (1 + Math.Min(more / 6, hit)) * (hit + sixes) * (single ? 1 : Math.Min(arm.Blast, Math.Max(1, target.Models)));
        if (target.Cover && !noCover && !melee) firm++;
        double Fails(double by)
        {
            var blocks = Chance(target.Defense + Math.Max(0, by - plate) - firm);
            return (1 - blocks) * (1 + Math.Min(again / 6, blocks)) + Math.Min(bleeds / 6, 1 - blocks);
        }
        var share = six > 0 ? 1 / 6.0 / (hit + sixes) : 0;
        return hits * ((1 - share) * Fails(ap) + (share > 0 ? share * Fails(ap + six) : 0)) * Math.Min(arm.Deadly, target.Tough) * kept;
    }

    /// <summary>A unit's shooting from these places at another where it stands, by average. seen: the models that see it, all when null.</summary>
    public static double Shooting(Force from, IReadOnlyList<Point2> places, Force to, bool cover, IReadOnlyList<bool>? seen = null, bool held = false)
    {
        var total = 0.0;
        var target = to.AsTarget(cover);
        for (var i = 0; i < from.Bodies.Count; i++)
        {
            var body = from.Bodies[i];
            if (body.Longest <= 0 || seen is not null && !seen[i]) continue;
            var distance = to.EdgeFrom(places[i], body.Radius);
            if (distance > body.Longest) continue;
            foreach (var arm in body.Arms)
                if (arm.Range is { } range && distance <= target.Reach(range)) total += Expect(arm, target, distance: distance, tired: from.Shaken, held: held);
        }
        return total;
    }

    /// <summary>The share of so many models that come near enough to strike in a melee: all of one, fewer of a crowd, as games between AIs measured.</summary>
    public static double Reaching(double models) => models <= 1 ? 1 : Math.Pow(models, -0.12);

    /// <summary>A unit's blows on another in a melee from the models that reach it; share is how much of it is left to strike.</summary>
    public static double Melee(Force from, Force to, bool charging, double share = 1)
    {
        var (all, left) = (Reaching(from.Bodies.Count), share * Reaching(from.Bodies.Count * share));
        var total = 0.0;
        var target = to.AsTarget(false);
        foreach (var body in from.Bodies)
            foreach (var arm in body.Arms)
                if (arm.Melee && (charging || !arm.OnCharge)) total += Expect(arm, target, charging, tired: !charging && from.Tired, melee: true) * (arm.First && !charging && !from.Tired ? all : left);
        return total;
    }

    /// <summary>The wounds a unit's rules deal back for each wound it takes in a melee.</summary>
    public static double Spite(Force from, Force to) => from.Rules.Retaliates + from.Rules.Bursts > 0
        ? (from.Rules.Retaliates + from.Rules.Bursts / Math.Max(1, from.Tough)) * (1 - Chance(to.Defense)) : 0;
}

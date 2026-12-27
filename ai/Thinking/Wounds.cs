using System.Globalization;
using Tabletop.Content;
using Tabletop.Geometry;

namespace Tabletop.Ai.Thinking;

/// <summary>What a unit's estimate is made against: the block it needs, the wounds each model takes and how many stand.</summary>
readonly record struct Target(int Defense, int Tough = 1, int Models = 1, bool Cover = false, bool Regenerates = false, bool Stealthy = false);

/// <summary>One model's weapon as the estimate reads it. Range null: a melee weapon. OnCharge: it strikes only for a charging unit.</summary>
sealed record Arm(Guid Weapon, string Name, double? Range, bool Melee, double Attacks, int Quality, int Ap, int Blast, int Deadly, bool Rending, bool ExtraOnSix,
    bool ExtraOnSixCharging, bool ExtraOnSixFar, bool Thrust, bool IgnoresCover, bool IgnoresRegeneration, bool OnCharge = false)
{
    /// <summary>A weapon with its own rules and those of the model that carries it. A rule not named here changes nothing: the server still plays it.</summary>
    public static Arm Of(Weapon weapon, int quality, IReadOnlyList<PropertyInstance> carrier)
    {
        bool Has(string rule) => weapon.Properties.Any(p => p.Name == rule) || carrier.Any(p => p.Name == rule);
        int X(string rule, int none) => weapon.Properties.Concat(carrier).Where(p => p.Name == rule).Select(p => p.Parameter ?? none).DefaultIfEmpty(none).Max();
        double? range = weapon.Stats.TryGetValue("Range", out var r) ? Number(r) : null;
        return new Arm(weapon.Id, weapon.Name, range, range is null || Has("Assault"), Number(weapon.Stats.GetValueOrDefault("Attacks")) ?? 0,
            Has("Reliable") ? 2 : quality, X("AP", 0), Math.Max(1, X("Blast", 1)), Math.Max(1, X("Deadly", 1)), Has("Rending"), Has("Surge"), Has("Furious"), Has("Relentless"),
            Has("Thrust"), Has("Blast") || Has("Indirect") || Has("Unstoppable"), Has("Rending") || Has("Bane") || Has("Unstoppable"));
    }

    /// <summary>Impact(X): dice a charging model rolls before it strikes, hitting on 2+.</summary>
    public static Arm Impact(int dice) => new(Guid.Empty, "Impact", null, true, dice, 2, 0, 1, 1, false, false, false, false, false, false, false, OnCharge: true);

    static double? Number(string? text)
    {
        var digits = new string((text ?? "").TakeWhile(c => char.IsAsciiDigit(c) || c == '.').ToArray());
        return double.TryParse(digits, CultureInfo.InvariantCulture, out var n) ? n : null;
    }
}

/// <summary>Average wounds, from the numbers on the cards. It ranks choices; the server's dice decide.</summary>
static class Wounds
{
    static double Chance(int needed) => Math.Clamp((7 - needed) / 6.0, 1 / 6.0, 5 / 6.0);

    /// <summary>The share of a unit an attack of so many wounds on average removes, and the chance it removes the whole: an average that just covers what is
    /// left does so about half the time, so neither is certain until the average is well past it.</summary>
    public static (double Share, double Destroys) Of(double wounds, double left)
    {
        var over = Math.Pow(wounds / left, 4);
        return (wounds / left / Math.Pow(1 + over, 0.25), over / (1 + over));
    }

    /// <summary>The wounds one weapon deals on average before the target runs out of them. Distance in inches, for the rules that read it.</summary>
    public static double Expect(Arm arm, Target target, bool charging = false, double distance = 0, bool tired = false)
    {
        var thrust = charging && arm.Thrust;
        var far = arm.Range is not null && distance > 9;
        var hit = tired ? 1 / 6.0 : Chance(arm.Quality + (target.Stealthy && far ? 1 : 0) - (thrust ? 1 : 0));
        var sixes = arm.ExtraOnSix || arm.ExtraOnSixCharging && charging || arm.ExtraOnSixFar && far ? 1 / 6.0 : 0;
        var hits = arm.Attacks * (hit + sixes) * Math.Min(arm.Blast, Math.Max(1, target.Models));
        var cover = target.Cover && !arm.IgnoresCover && arm.Range is not null ? 1 : 0;
        double Fails(int ap) => 1 - Chance(target.Defense + ap - cover);
        var ap = arm.Ap + (thrust ? 1 : 0);
        var rending = arm.Rending ? 1 / 6.0 / (hit + sixes) : 0;
        var through = hits * ((1 - rending) * Fails(ap) + rending * Fails(ap + 4));
        return through * Math.Min(arm.Deadly, target.Tough) * (target.Regenerates && !arm.IgnoresRegeneration ? 4 / 6.0 : 1);
    }

    /// <summary>A unit's shooting from these places at another where it stands, by average. seen: the models that see it, all when null.</summary>
    public static double Shooting(Force from, IReadOnlyList<Point2> places, Force to, bool cover, IReadOnlyList<bool>? seen = null)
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
                if (arm.Range is { } range && distance <= range) total += Expect(arm, target, distance: distance, tired: from.Shaken);
        }
        return total;
    }

    /// <summary>A unit's blows on another in a melee, every model striking; share is how much of it is left to strike.</summary>
    public static double Melee(Force from, Force to, bool charging, double share = 1)
    {
        var total = 0.0;
        var target = to.AsTarget(false);
        foreach (var body in from.Bodies)
            foreach (var arm in body.Arms)
                if (arm.Melee && (charging || !arm.OnCharge)) total += Expect(arm, target, charging, tired: !charging && from.Tired);
        return total * share;
    }
}

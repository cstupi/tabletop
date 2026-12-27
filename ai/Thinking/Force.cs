using Tabletop.Content;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Ai.Thinking;

/// <summary>A model on the table: where it stands and what it fights with.</summary>
sealed record Fighter(ModelView Model, Point2 At, double Radius, IReadOnlyList<Arm> Arms)
{
    public double Longest { get; } = Arms.Select(a => a.Range ?? 0).DefaultIfEmpty(0).Max();
}

/// <summary>A unit on the table with its numbers read once: how it hurts, how it is hurt, how far it goes and what it is worth.</summary>
sealed class Force
{
    public const string ShakenCondition = "shaken", FatiguedCondition = "fatigued", SetAsideCondition = "set-aside";

    public Force(UnitView view, UnitThreat? threat)
    {
        View = view;
        Bodies = [.. view.Standing.Select(m =>
        {
            var at = m.At!.Value;
            var rules = m.Slot.Properties.Concat(view.Definition.Properties).ToList();
            var quality = Stat(m.Slot, view.Definition, "Quality", 4);
            var impact = rules.Where(p => p.Name == "Impact").Select(p => p.Parameter ?? 0).DefaultIfEmpty(0).Max();
            IEnumerable<Arm> arms = m.Slot.Weapons.Select(w => Arm.Of(w, quality, rules));
            return new Fighter(m, at.Placement.Position.Horizontal, Math.Max(m.Slot.Base.A, m.Slot.Base.B) / 2, [.. impact > 0 ? arms.Append(Arm.Impact(impact)) : arms]);
        })];
        Places = [.. Bodies.Select(b => b.At)];
        Centre = new Point2(Places.Average(p => p.X), Places.Average(p => p.Y));
        Lead = Bodies.MinBy(b => b.At.DistanceTo(Centre))!;
        Radius = Bodies.Max(b => b.At.DistanceTo(Lead.At) + b.Radius);
        Defense = Bodies.GroupBy(b => Stat(b.Model.Slot, view.Definition, "Defense", 4)).MaxBy(g => g.Count())!.Key;
        Quality = Bodies.GroupBy(b => Stat(b.Model.Slot, view.Definition, "Quality", 4)).MaxBy(g => g.Count())!.Key;
        Tough = (int)Math.Round(Bodies.Average(b => b.Model.Toughness));
        WoundsLeft = Bodies.Sum(b => b.Model.WoundsLeft);
        StartingWounds = Math.Max(WoundsLeft, view.Models.Sum(m => m.Toughness));
        PointsPerWound = view.Definition.Points is > 0 and var points ? (double)points / StartingWounds : 25;
        Advance = threat?.ShootMove ?? 6;
        Rush = threat?.Charge ?? 12;
        CanCharge = threat is null || threat.Charge is not null;
        CanShoot = threat is null || threat.ShootMove is not null;
        Longest = Bodies.Max(b => b.Longest);
        (Flying, Strider) = (Has("Flying"), Has("Strider"));
        Regenerates = Has("Regeneration"); Stealthy = Has("Stealth"); Fearless = Has("Fearless");
        bool Has(string rule) => view.Definition.Properties.Any(p => p.Name == rule) || Bodies.Count(b => b.Model.Slot.Properties.Any(p => p.Name == rule)) * 2 > Bodies.Count;
    }

    /// <summary>A unit held off the table as it will be once it is on it, its models in one place.</summary>
    public static Force Waiting(UnitView view) => new(new UnitView(view.Id, view.Team, view.Definition,
        [.. view.Models.Select(m => m with { Location = new OnTable(new Placement(new Point3(0, 0, 0), new Yaw(0))) })], view.Actions, view.Conditions), null);

    public UnitView View { get; }
    public Guid Id => View.Id;
    public Guid Team => View.Team;
    public IReadOnlyList<Fighter> Bodies { get; }
    public IReadOnlyList<Point2> Places { get; }
    public Point2 Centre { get; }
    /// <summary>The model nearest the unit's middle: a spot for the unit is a spot for this one.</summary>
    public Fighter Lead { get; }
    /// <summary>From the lead's centre to the unit's farthest edge.</summary>
    public double Radius { get; }
    public int Defense { get; }
    public int Quality { get; }
    public int Tough { get; }
    public int WoundsLeft { get; }
    public int StartingWounds { get; }
    public double PointsPerWound { get; }
    public double Points => PointsPerWound * WoundsLeft;
    public double Advance { get; }
    public double Rush { get; }
    public bool CanCharge { get; }
    public bool CanShoot { get; }
    public double Longest { get; }
    public bool Flying { get; }
    public bool Strider { get; }
    public bool Regenerates { get; }
    public bool Stealthy { get; }
    public bool Fearless { get; }
    public bool Acted => View.Actions.Count > 0;
    public bool Shaken => View.Conditions.Contains(ShakenCondition);
    public bool Tired => Shaken || View.Conditions.Contains(FatiguedCondition);

    public Target AsTarget(bool cover) => new(Defense, Tough, Bodies.Count, cover, Regenerates, Stealthy);

    /// <summary>From a base's edge at a point to this unit's nearest base edge.</summary>
    public double EdgeFrom(Point2 at, double radius)
    {
        var least = double.MaxValue;
        foreach (var b in Bodies) least = Math.Min(least, b.At.DistanceTo(at) - b.Radius);
        return Math.Max(0, least - radius);
    }

    /// <summary>Every model's place with the unit moved as it stands, its lead to a point.</summary>
    public IReadOnlyList<Point2> Shifted(Point2 lead)
    {
        var by = lead - Lead.At;
        var places = new Point2[Bodies.Count];
        for (var i = 0; i < places.Length; i++) places[i] = Bodies[i].At + by;
        return places;
    }

    public PlacedModel Stood(int body, Point2 at) => Bodies[body].Model.At!.Value is var m ? m with { Placement = m.Placement with { Position = new Point3(at.X, at.Y, m.Placement.Position.Z) } } : default;

    /// <summary>What removing this many of its wounds is worth, in points; the last ones are worth more, and a unit that may break more still.</summary>
    public double WorthOf(double wounds, Weights w, bool melee = false)
    {
        var share = Math.Min(1, wounds / WoundsLeft);
        var left = Points * (1 - share);
        // Half its wounds gone, it tests; a melee lost tests whatever is left, and a unit at half or less then routs.
        var halves = Math.Clamp((StartingWounds - WoundsLeft + wounds) / (StartingWounds / 2.0), 0, 1);
        var fails = Math.Clamp((Quality - 1) / 6.0, 0, 1) * (Fearless ? 0.5 : 1);
        var breaks = halves >= 1 ? melee ? w.Routed : w.Shaken : halves * halves * w.Shaken * 0.5;
        return Points * share * (1 + w.Destroyed * share * share) + left * fails * breaks;
    }

    static int Stat(ModelSlot slot, Unit unit, string name, int none) =>
        (slot.Stats.GetValueOrDefault(name) ?? unit.Stats.GetValueOrDefault(name)) is { } text && int.TryParse(text.TrimEnd('+', ' '), out var n) ? n : none;
}

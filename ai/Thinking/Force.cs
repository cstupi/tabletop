using Tabletop.Content;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Ai.Thinking;

/// <summary>A model on the table: where it stands and what it fights with. Its radius is the long half of its base; a base that is not round
/// has its outline too, since the server measures a marker's range to that.</summary>
sealed record Fighter(ModelView Model, Point2 At, double Radius, IReadOnlyList<Arm> Arms, BaseEdge? Outline = null)
{
    /// <summary>From a point to its base's edge were it stood at a place, facing as it faces now: no move turns a model (<see cref="Answers.Moving"/>).</summary>
    public double EdgeFrom(Point2 place, Point2 point) => Outline is null ? place.DistanceTo(point) - Radius : Outline.To(point + (At - place));

    /// <summary>How far from a point it stands, that way from it, with its base's edge as far off as it may be: the most that is not beyond the inches.</summary>
    public double Stands(Point2 way, double inches)
    {
        if (Outline is null) return inches + Radius;
        var (near, far) = (inches + Outline.Inner, inches + Outline.Outer);
        for (var i = 0; i < 24; i++) if ((near + far) / 2 is var middle && EdgeFrom(way * middle, default) <= inches) near = middle; else far = middle;
        return near;
    }

    public double Longest { get; } = Arms.Select(a => a.Range ?? 0).DefaultIfEmpty(0).Max();
}

/// <summary>A unit on the table with its numbers read once: how it hurts, how it is hurt, how far it goes and what it is worth.</summary>
sealed class Force
{
    public const string ShakenCondition = "shaken", FatiguedCondition = "fatigued", SetAsideCondition = "set-aside";

    public Force(UnitView view, UnitThreat? threat, Rulebook rulebook)
    {
        View = view;
        Rules = rulebook.Of(view.Definition, [.. view.Standing.Select(m => m.Slot)]);
        Bodies = [.. view.Standing.Select(m =>
        {
            var arms = Rules.Arms(m.Slot.Id);
            // The server says how far its longest weapon reaches as its rules leave it.
            if (threat?.Ranges.TryGetValue(m.Id, out var reach) == true && arms.Max(a => a.Range) is { } printed && reach != printed) arms = Rules.Arms(m.Slot.Id, reach - printed);
            return new Fighter(m, m.At!.Value.Placement.Position.Horizontal, Math.Max(m.Slot.Base.A, m.Slot.Base.B) / 2, arms,
                new BaseEdge(m.At!.Value) is var edge && edge.Inner < edge.Outer ? edge : null);
        })];
        Places = [.. Bodies.Select(b => b.At)];
        Centre = new Point2(Places.Average(p => p.X), Places.Average(p => p.Y));
        Lead = Bodies.MinBy(b => b.At.DistanceTo(Centre))!;
        Radius = Bodies.Max(b => b.At.DistanceTo(Lead.At) + b.Radius);
        (Defense, Quality) = (Rules.Defense, Rules.Quality);
        Tough = (int)Math.Round(Bodies.Average(b => b.Model.Toughness));
        WoundsLeft = Bodies.Sum(b => b.Model.WoundsLeft);
        StartingWounds = Math.Max(WoundsLeft, view.Models.Sum(m => m.Toughness));
        PointsPerWound = view.Definition.Points is > 0 and var points ? (double)points / StartingWounds : 25;
        // Until the server has told how far it goes: it is still off the table.
        Advance = threat?.ShootMove ?? 6 + (threat is null ? Rules.Pace.Advance : 0);
        Rush = threat?.Charge ?? 12 + (threat is null ? Rules.Pace.Rush : 0);
        CanCharge = threat is null || threat.Charge is not null;
        CanShoot = threat is null || threat.ShootMove is not null;
        Longest = Bodies.Max(b => b.Longest);
        Still = view.Actions.All(a => a is Actions.Hold or Actions.Idle or Actions.Activate);
        // What holds only for a while is settled here, and what is left is read against each attack.
        var rested = !Tired;
        _guards = [.. Rules.Guards.Where(g => (Still || !g.When.HasFlag(When.Still)) && (rested || !g.When.HasFlag(When.Rested))).Select(g => g with { When = g.When & ~(When.Still | When.Rested) })];
        Shy = _guards.Sum(g => g.Shy);
        var (bonus, left) = (0.0, 1.0);
        foreach (var n in Rules.Nerves) if (Still || !n.Still) { bonus += n.Bonus; left *= n.Left; }
        Falters = Math.Clamp((Quality - 1 - bonus) / 6.0, 0, 1) * left;
    }

    /// <summary>A unit held off the table as it will be once it is on it, its models in one place.</summary>
    public static Force Waiting(UnitView view, Rulebook rulebook) => new(new UnitView(view.Id, view.Team, view.Definition,
        [.. view.Models.Select(m => m with { Location = new OnTable(new Placement(new Point3(0, 0, 0), new Yaw(0))) })], view.Actions, view.Conditions), null, rulebook);

    readonly Guard[] _guards;

    public UnitView View { get; }
    public Profile Rules { get; }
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
    public bool Flying => Rules.Flying;
    public bool Strider => Rules.Strider;
    /// <summary>It has not moved this round.</summary>
    public bool Still { get; }
    /// <summary>Inches an enemy's charge at it falls short.</summary>
    public double Shy { get; }
    /// <summary>The chance that a morale test costs it, a failure its rules soften counted for less.</summary>
    public double Falters { get; }
    public bool Acted => View.Actions.Count > 0;
    public bool Shaken => View.Conditions.Contains(ShakenCondition);
    public bool Tired => Shaken || View.Conditions.Contains(FatiguedCondition);

    public Target AsTarget(bool cover) => new(Defense, Tough, Bodies.Count, cover, _guards, Tired, WoundsLeft * 2 > StartingWounds);

    /// <summary>How far its charge at a unit goes.</summary>
    public double Charges(Force at) => Math.Max(Math.Min(6, Rush), Rush - at.Shy);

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
        var breaks = halves >= 1 ? melee ? w.Routed : w.Shaken : halves * halves * w.Shaken * 0.5;
        return Points * share * (1 + w.Destroyed * share * share) + left * Falters * breaks;
    }
}

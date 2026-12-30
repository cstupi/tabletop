using Tabletop.Ai.Answers;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Ai.Thinking;

/// <summary>Where a unit can go: its lead model's way round walls, difficult ground and the other units, as the server measures a move.</summary>
sealed class Reach
{
    const double DifficultCap = 6, ClimbStep = 3;
    readonly Battle _battle;
    readonly Force _unit;
    readonly Lazy<MoveReach> _reach;

    /// <summary>without: a unit left out of the way, to ask what it blocks.</summary>
    public Reach(Battle battle, Force unit, Guid? without = null, (Guid Unit, IReadOnlyList<PlacedModel> Bodies)? moved = null)
    {
        (_battle, _unit) = (battle, unit);
        _reach = new(() =>
        {
            var start = unit.Lead.Model.At!.Value;
            var far = Math.Max(unit.Rush, unit.Advance);
            if (unit.Flying) return MoveReach.Build(start, far, [], [], null, battle.Situation.Size);
            var others = battle.All.Where(f => f.Id != unit.Id && f.Id != without && f.Id != moved?.Unit && f.Lead.At.DistanceTo(unit.Lead.At) <= far + f.Radius + 3)
                .SelectMany(f => f.Bodies.Select(b => (Unit: f.Id, At: b.Model.At!.Value))).ToList();
            if (moved is { } m) others.AddRange(m.Bodies.Select(b => (m.Unit, b)));
            return MoveReach.Build(start, far, battle.Impassable, unit.Strider ? [] : battle.Difficult, DifficultCap, battle.Situation.Size, [.. others.Select(o => o.At)],
                battle.Situation.Volumes, units: new MoveUnits([.. others.Select(o => o.Unit)], unit.Id), climb: new Climb(ClimbStep));
        });
    }

    public bool Gets(Point2 at, double inches) => _unit.Lead.At.DistanceTo(at) <= inches + 1e-6 && _reach.Value.Reaches(at, inches < _reach.Value.Allowance - 1e-6 ? inches : null);
    /// <summary>The nearest its move gets to a point.</summary>
    public Point2 Toward(Point2 at) => _reach.Value.Clamp(at);

    /// <summary>The move question the server would ask, to form the unit up under its own terms.</summary>
    public static MoveRegion Region(Battle battle, Force unit, double inches, Force? charged = null)
    {
        static IReadOnlyList<Guid> Ids(IEnumerable<WorldVolume> volumes) => [.. volumes.Select(v => v.Id)];
        return new MoveRegion([.. unit.Bodies.Select(b => b.Model.Id)], inches, unit.Flying ? [] : Ids(battle.Impassable), unit.Flying || unit.Strider ? [] : Ids(battle.Difficult), DifficultCap,
            Separation: charged is null ? 1 : null, PassesModels: unit.Flying, ContactWith: charged is null ? null : [.. charged.Bodies.Select(b => b.Model.Id)],
            ContactGrace: charged is null ? null : 0.5, ContactVertical: charged is null ? null : 3,
            SteepVolumeIds: unit.Flying || unit.Strider ? [] : Ids(battle.Situation.Volumes.Where(v => v.Volume.Declarations.HasFlag(TerrainDeclarations.Steep))),
            Climb: unit.Flying ? null : ClimbStep);
    }

    /// <summary>Where each model ends when the unit goes there, by the rules its move is judged by; null when it cannot.</summary>
    public static IReadOnlyList<Point2>? Formed(Battle battle, Force unit, double inches, Point2 lead, Force? charged = null, bool crowds = false)
    {
        var region = Region(battle, unit, inches, charged);
        var to = charged is null ? Moving.Towards(region, battle.Situation, unit.Lead.Model.Id, lead) : Moving.Contact(region, battle.Situation, crowds);
        return to is null ? null : [.. to.Moves.Select(m => m.To is OnTable t ? t.Placement.Position.Horizontal : default)];
    }
}

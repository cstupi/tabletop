using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Client.Core;

/// <summary>A move measured once while the game loads (frame drops plan → Third round): the first unit on the table moved 2" of a 6" move, as a
/// move Ask's render and its first drag frame measure it (its regions, the lead's landing, the contacts, the rulers, the gate and the bar). .NET
/// compiles that code then, so the first move Ask of the session does not. Reads the projection; changes nothing.</summary>
public static class MoveWarmup
{
    public const double Allowance = 6;

    /// <summary>A move of every on-table model of the first unit with one on the table; null when none stands there.</summary>
    public static MoveRegion? Legal(Projection p)
    {
        var lead = p.Models.Values.Where(m => m.Location is OnTable).OrderBy(m => m.Id).FirstOrDefault();
        if (lead is null) return null;
        var ids = p.Models.Values.Where(m => m.UnitId == lead.UnitId && m.Location is OnTable).OrderBy(m => m.Slot.Ordinal).Select(m => m.Id).ToList();
        return new MoveRegion(ids, Allowance, [], [], null);
    }

    /// <summary>One drag frame of the warm-up move: the lead held 2" east of where it stands. Null when nothing stands on the table.</summary>
    public static (MoveGate Gate, IReadOnlyDictionary<Guid, Contact> Contacts)? Run(Projection p, IReadOnlyList<WorldVolume> volumes, TableSize size)
    {
        if (Legal(p) is not { } legal) return null;
        var regions = MoveRegions.Of(p, legal, volumes, size);
        var lead = p.Models[legal.ModelIds[0]];
        var start = ((OnTable)lead.Location).Placement;
        _ = regions.Bands(lead.Id);
        _ = regions.Area([.. legal.ModelIds.Take(2)]);                        // two models' areas as one (MoveReach.Union), as a pickup draws them
        var target = regions.Clamp(lead.Id, start.Position.Horizontal + new Point2(2, 0));
        var held = new HeldBody(lead.Id, new PlacedModel(new ModelBody(lead.Slot.Base, lead.Slot.Height), start), target);
        var stationary = DragBodies.Stationary(p, [lead.Id]);
        var ends = DragBodies.Models([held], stationary, volumes, legal, free: false, level: null, within: (id, at) => regions.Reaches(id, at.Horizontal, level: at.Z));
        var proposed = legal.ModelIds.ToDictionary(id => id, id => id == lead.Id ? start with { Position = ends[id].Lands } : ((OnTable)p.Models[id].Location).Placement);
        var unit = regions.Allowance(proposed.ToDictionary(kv => kv.Key, kv => kv.Value.Position));
        var contacts = ContactCheck.Move(p, legal, proposed, volumes, size, unit, regions);
        var readouts = legal.ModelIds.Select(id => regions.Readout(id, proposed[id].Position, unit)).ToList();
        _ = DecisionCard.Bar(readouts, unit, regions.Minimum(lead.Id));
        Jump(p, legal, volumes, size, lead.Id, start.Position);
        return (MoveRuler.Gate(readouts, Enforcement.Strict), contacts);
    }

    /// <summary>The same model held past its walk in a move that offers a jump: the code that finds where a jump lies, its area and its path.</summary>
    static void Jump(Projection p, MoveRegion legal, IReadOnlyList<WorldVolume> volumes, TableSize size, Guid lead, Point3 from)
    {
        var offered = legal with { Allowance = 2, Jumps = [new JumpOffer("", 2, 0, [lead])] };
        var regions = MoveRegions.Of(p, offered, volumes, size);
        var held = regions.Clamp(lead, from.Horizontal + new Point2(3, 0));
        var to = new Point3(held.X, held.Y, from.Z);
        _ = regions.Readout(lead, to, offered.Allowance);
        _ = regions.JumpArea([lead]);
        foreach (var path in MovePaths.Proposed(regions, MovePaths.Starts(p, offered), offered, volumes, new Dictionary<Guid, Point3> { [lead] = to })) _ = PathMarks.Of(path, vehicle: false);
    }

    /// <summary>
    /// Every method of these types (and the closures and iterators nested in them) compiled now, on any thread: the code a pickup's first frame
    /// runs that the measured move above does not reach (the table's drag, rulers, rings, paths and marks, the decision box's gate) costs that
    /// frame its compile otherwise. A generic or bodiless method is left to its first call. Returns how many were compiled.
    /// </summary>
    public static int Precompile(params Type[] types)
    {
        const System.Reflection.BindingFlags All = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic
            | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.DeclaredOnly;
        var compiled = 0;
        var queue = new Queue<Type>(types);
        while (queue.TryDequeue(out var type))
        {
            foreach (var nested in type.GetNestedTypes(All)) if (!nested.ContainsGenericParameters) queue.Enqueue(nested);
            foreach (var method in type.GetMethods(All).Cast<System.Reflection.MethodBase>().Concat(type.GetConstructors(All)))
            {
                if (method.IsAbstract || method.ContainsGenericParameters || method.GetMethodBody() is null) continue;
                try { System.Runtime.CompilerServices.RuntimeHelpers.PrepareMethod(method.MethodHandle); compiled++; }
                catch (Exception) { }                                                     // a method the runtime will not compile ahead stays for its first call
            }
        }
        return compiled;
    }
}

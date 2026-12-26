using Tabletop.Content;
using Tabletop.Engine.Effects;
using Tabletop.Engine.Interpreter;
using Tabletop.Engine.Properties;
using Tabletop.Engine.Rules;
using Tabletop.Engine.Scheduler;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Rules.Opr;

/// <summary>
/// Relic Hunt and Capture &amp; Hold (3.5.1 pp.25-26, 3.6.0 pp.24-25; spec 2026-12-25-scoring-design.md → Carried markers): "If a unit seizes a marker, remove it from the table, and it
/// counts as being carried by the unit. If the unit is Shaken or destroyed at any point, the marker is dropped within 1” (placed by the opponent)."
/// A carrier inside a transport keeps its marker (owner ruling, 2026-12-25). The book names no unit when several of one team seize a marker: that
/// team picks. A dropped marker stays under its team's control until it is seized or contested (p.6 "Markers stay under the player's control").
/// </summary>
public static class GfCarrying
{
    public const string PickUpSeq = "pick-up-marker", DropSeq = "drop-marker";
    public const string CarryQuestion = "carry_marker", DropQuestion = "drop_marker";
    public const double DropWithin = 1;

    public static bool On(GameState state) => GfOptions.Of(state).Scoring is GfScoringSystem.RelicHunt or GfScoringSystem.CaptureAndHold;

    public static Sequence PickUp() => new(PickUpSeq, [new PickUpStep()]);
    public static Sequence Drop() => new(DropSeq, [new DropStep()]);

    /// <summary>At a round's end, a marker one team seizes with several units: the units, for the team to pick the one that carries it.</summary>
    static ObjectiveStanding? Undecided(GameState state, PropertySet props) =>
        On(state) ? GfObjectives.Standings(state, props).FirstOrDefault(s => s.Outcome == ObjectiveOutcome.Taken && s.Counting.Count > 1) : null;

    public static SequenceStart? RoundEnd(GameState state, PropertySet props) =>
        Undecided(state, props) is null ? null : new SequenceStart(PickUpSeq, new SequenceContext(null, [], [], null));

    /// <summary>A marker whose carrier is Shaken or destroyed. A unit set aside to deploy again (Ambush Re-Deployment) is neither.</summary>
    static (Guid Marker, Guid Unit)? Owed(GameState state)
    {
        foreach (var (marker, unit) in state.Projection.CarriedMarkers)
            if (state.Projection.Units[unit].Conditions is var c && (c.Contains(GfNames.Shaken) || !c.Contains(GfNames.SetAside) && Lookup.AliveModels(state, unit).Count == 0))
                return (marker, unit);
        return null;
    }

    public static SequenceStart? Interruption(GameState state) =>
        Owed(state) is var (_, unit) ? new SequenceStart(DropSeq, new SequenceContext(unit, [], [], null)) : null;

    static string NameOf(GameState state, Guid marker)
    {
        var markers = state.Board.Table.Markers;
        return markers.FirstOrDefault(m => m.Id == marker) is { } m && !string.IsNullOrWhiteSpace(m.Label) ? m.Label
            : $"Objective {markers.Select(x => x.Id).ToList().IndexOf(marker) + 1}";
    }

    sealed class PickUpStep : IStep
    {
        public string Name => "pick-up";
        public StepOutcome Run(StepContext ctx)
        {
            if (Undecided(ctx.State, ctx.Properties) is not { TeamId: { } team } standing) return new Complete([]);
            var units = standing.Counting.Select(c => c.UnitId).ToList();
            if (ctx.History.LastClosed() is not { } closed)
                return new OpenAsks([ctx.Ask(CarryQuestion, $"Which unit carries {NameOf(ctx.State, standing.MarkerId)}?", team,
                    new Options(units.Select(u => new AskOption(u.ToString("N"), ctx.Projection.Units[u].Definition.Name, [u])).ToList()))]);
            var carrier = closed.Single is Chosen c && Guid.TryParse(c.OptionId, out var picked) && units.Contains(picked) ? picked : units[0];
            return new Complete(Taken(ctx.State, standing.MarkerId, team, carrier));
        }
    }

    /// <summary>The marker goes to the team, when it was not its already, and to the unit.</summary>
    public static IReadOnlyList<StateChange> Taken(GameState state, Guid marker, Guid team, Guid unit) =>
        state.Projection.Control.TryGetValue(marker, out var held) && held == team ? [new ObjectiveCarried(marker, unit)]
            : [new ObjectiveControlSet(marker, team), new ObjectiveCarried(marker, unit)];

    sealed class DropStep : IStep
    {
        public string Name => "drop";
        public StepOutcome Run(StepContext ctx)
        {
            var unit = ctx.Frame.Context.ActorUnitId!.Value;
            // The Ask names its marker, so a carrier of several drops them one at a time whatever order the projection holds them in.
            var closed = ctx.History.LastClosed();
            var marker = closed?.Ask.Legal is MarkerPlacement asked ? asked.MarkerId : ctx.Projection.CarriedMarkers.FirstOrDefault(kv => kv.Value == unit).Key;
            if (!ctx.Projection.CarriedMarkers.ContainsKey(marker)) return new Complete([]);
            var near = LastStood(ctx.State, unit);
            var table = ctx.State.Board.Table;
            if (near.Count == 0)                                                              // never on the table: back where it was picked up
                return new Complete([new ObjectiveDropped(marker, (ctx.Projection.Markers.GetValueOrDefault(marker) ?? table.Markers.First(m => m.Id == marker)).Position)]);
            if (closed is null)
                return new OpenAsks([ctx.Ask(DropQuestion, $"Place {NameOf(ctx.State, marker)} within {DropWithin:0}\" of {ctx.Projection.Units[unit].Definition.Name}",
                    Opponent(ctx.State, unit), new MarkerPlacement(marker, near, DropWithin))]);
            var at = closed.Single is MarkerPlaced placed ? placed.Position : near[0].Placement.Position;
            return new Complete([new ObjectiveDropped(marker, at with { X = Math.Clamp(at.X, 0, table.Size.Width), Y = Math.Clamp(at.Y, 0, table.Size.Length) })]);
        }
    }

    /// <summary>"placed by the opponent": with several, the enemy team whose turn it is, else the next enemy in turn order. A team nobody plays is asked last.</summary>
    static Guid Opponent(GameState state, Guid unit)
    {
        var own = Teams.Of(state, unit);
        var s = state.Projection.Scheduler;
        var order = s.Order.Count > 0 ? s.Order.ToList() : state.Info.Teams.OrderBy(t => t.Ordinal).Select(t => t.Id).ToList();
        var from = own is { } o ? order.IndexOf(o) : -1;
        var enemies = Enumerable.Range(1, order.Count).Select(i => order[(from + i + order.Count) % order.Count]).Where(t => t != own).ToList();
        if (s.ActiveTeamId is { } active && enemies.Remove(active)) enemies.Insert(0, active);
        return enemies.Where(t => state.Info.Participants.Any(p => p.TeamId == t)).Concat(enemies).Append(own ?? Guid.Empty).First();
    }

    /// <summary>The unit's models where they stand; a destroyed unit's last removed, where they were removed from; a model inside a transport where the transport is or was.</summary>
    static IReadOnlyList<PlacedModel> LastStood(GameState state, Guid unit)
    {
        var p = state.Projection;
        var alive = Lookup.AliveModels(state, unit);
        if (alive.Count > 0) return alive.Select(m => Stood(state, m, p.Models[m].Location)).OfType<PlacedModel>().Distinct().ToList();
        var own = p.Models.Values.Where(m => m.UnitId == unit).Select(m => m.Id).ToHashSet();
        var log = EventApplier.EffectiveLog(state.Applier.Log);
        for (var i = log.Count - 1; i >= 0; i--)
            if (Removals(log[i].Payload).Where(r => own.Contains(r.ModelId)).ToList() is { Count: > 0 } last)
                return last.Select(r => Stood(state, r.ModelId, r.From)).OfType<PlacedModel>().Distinct().ToList();
        return [];
    }

    static PlacedModel? Stood(GameState state, Guid model, Location at)
    {
        for (var depth = 0; depth < 4; depth++)
            switch (at)
            {
                case OnTable t: var slot = state.Projection.Models[model].Slot; return new PlacedModel(new ModelBody(slot.Base, slot.Height), t.Placement);
                case Inside i: model = i.ContainerId; at = state.Projection.Models[model].Location; break;
                default:
                    if (EventApplier.EffectiveLog(state.Applier.Log).SelectMany(e => Removals(e.Payload)).LastOrDefault(r => r.ModelId == model) is not { } gone) return null;
                    at = gone.From; break;
            }
        return null;
    }

    static IEnumerable<ModelRelocation> Removals(EventPayload e) =>
        (e is StepCompleted s ? s.Changes.OfType<ModelsMoved>() : e is ModelsMoved m ? [m] : []).SelectMany(x => x.Moves).Where(r => r.To is OnShelf && r.From is not OnShelf);
}

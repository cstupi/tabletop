using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Client.Core;

/// <summary>A deploy activation the server is waiting on: the unit picked at a deploy Ask, the models of it still on the shelf, and the distance from
/// enemy units the pick carried for it (PieceSelection.KeepAway: an Ambusher, a 3.6 Scout, a 3.6 Reinforcement copy), or null, and its reach from the
/// team's deployment zone (PieceSelection.ZoneReach: a Scout's), or null, and its terrain standing test for the placement's preview
/// (PieceSelection.Standing), or null.</summary>
public sealed record MidDeploy(Guid UnitId, string Question, IReadOnlyList<Guid> ShelvedModelIds, KeepAway? KeepAway = null, double? ZoneReach = null,
    StandingTerms? Standing = null);

/// <summary>Deploying from the shelf. The deploy Asks pick a unit, and the activation ends only when every model of it is placed (scheduler → Deployment).</summary>
public static class DeployView
{
    static readonly HashSet<string> Questions = [AskQuestions.Deploy, AskQuestions.DeployScouts, AskQuestions.DeployAmbusher, AskQuestions.DeployReinforcement];
    const int PerRow = 5, MaxRings = 64; const double Gap = 0.2;

    /// <summary>Every model of the unit in play where it would stand: a ghost where it is drawn, the rest where they stand on the table; models elsewhere
    /// (the shelf, inside a container) are left out. The models a placement preview (StandingPreview, ObjectiveReach) measures.</summary>
    public static IReadOnlyList<PlacedModel> UnitWith(Projection p, Guid unit, IReadOnlyDictionary<Guid, Placement> ghosts) =>
        p.Units[unit].Definition.Models.Select(m => p.Models[m.Id])
            .Select(PlacedModel? (m) => ghosts.TryGetValue(m.Id, out var at) ? new PlacedModel(new ModelBody(m.Slot.Base, m.Slot.Height), at)
                : m.Location is OnTable t ? new PlacedModel(new ModelBody(m.Slot.Base, m.Slot.Height), t.Placement) : null)
            .OfType<PlacedModel>().ToList();

    /// <summary>The ghosts alone, as placed models.</summary>
    public static IReadOnlyList<PlacedModel> Ghosts(Projection p, IReadOnlyDictionary<Guid, Placement> ghosts) =>
        ghosts.Where(kv => p.Models.ContainsKey(kv.Key)).Select(kv => new PlacedModel(new ModelBody(p.Models[kv.Key].Slot.Base, p.Models[kv.Key].Slot.Height), kv.Value)).ToList();

    /// <summary>One MoveModels from where each ghost's model is now to its ghost, in the ghosts' order.</summary>
    public static MoveModels Place(Projection p, IReadOnlyList<(Guid ModelId, Placement At)> ghosts) =>
        new(ghosts.Select(g => new ModelRelocation(g.ModelId, p.Models[g.ModelId].Location, new OnTable(g.At))).ToList());

    /// <summary>
    /// The unit my team picked at the latest Ask, when that Ask is a deploy question that has closed with a unit and some of its
    /// models are still shelved. Any later Ask — the next deploy, an activation — or a turn's end ends it, because the server moved on (a pick
    /// withdrawn when its unit was set aside ends the turn when the team has nothing left to deploy). Either player of
    /// the team places it (rulebook p.50 Team Games).
    /// </summary>
    public static MidDeploy? MidDeploy(Projection p, IReadOnlyList<GameEvent> log, Guid? myTeam)
    {
        if (myTeam is not { } team) return null;
        Ask? last = null;
        var ended = false;
        var live = EventApplier.EffectiveLog(log);                                // an undo takes back the Asks, closes and turn ends after its point
        foreach (var e in live)
        {
            if (e.Payload is AskOpened o) { last = o.Ask; ended = false; }
            else if (e.Payload is TurnEnded) ended = true;
        }
        if (last is null || ended || !Questions.Contains(last.Question) || !last.Teams.Contains(team) || p.OpenAsks.ContainsKey(last.Id)) return null;
        var answer = live.Select(e => e.Payload).OfType<AskClosed>().LastOrDefault(c => c.AskId == last.Id)?.Answers.FirstOrDefault(a => a.TeamId == team)?.Answer;
        if (answer is not SelectedPieces { PieceIds: [var unit] }) return null;
        var shelved = p.Models.Values.Where(m => m.UnitId == unit && m.Location is OnShelf).OrderBy(m => m.Slot.Ordinal).Select(m => m.Id).ToList();
        var pick = last.Legal as PieceSelection;
        return shelved.Count == 0 ? null : new MidDeploy(unit, last.Question, shelved, pick?.KeepAway?.GetValueOrDefault(unit),
            pick?.ZoneReach is { } reach && reach.TryGetValue(unit, out var r) ? r : null, pick?.Standing?.GetValueOrDefault(unit));
    }

    /// <summary>
    /// The teammate whose layout of my team's deploy pick stands, null when it is mine or no one's. The team shares one layout: any player of it
    /// may pick its models up, and whoever did last holds it, the highest <see cref="Presence.Take"/>; two of the same number (both before either
    /// saw the other) go to the lower participant id, so every client settles on the same player. <paramref name="mine"/> is my own number.
    /// The holder's <see cref="Layout(MidDeploy, Presence)"/> is empty once they cancelled.
    /// </summary>
    public static Presence? Holder(Projection p, GameInfo game, MidDeploy mid, IEnumerable<Presence> others, Guid? me, int? mine)
    {
        var best = Teammates(p, game, mid, others, me).Where(o => o.Take is not null || Layout(mid, o).Count > 0)
            .OrderByDescending(o => o.Take ?? 0).ThenBy(o => o.ParticipantId).FirstOrDefault();
        if (best is null || mine is not { } own) return best;
        var theirs = best.Take ?? 0;
        return theirs > own || theirs == own && me is { } self && best.ParticipantId.CompareTo(self) < 0 ? best : null;
    }

    /// <summary>The number that takes the pick over from every teammate seen: one more than the highest, up to the server's limit.</summary>
    public static int NextTake(Projection p, GameInfo game, MidDeploy mid, IEnumerable<Presence> others, Guid? me, int? mine) =>
        Math.Min(Teammates(p, game, mid, others, me).Select(o => o.Take ?? 0).Append(mine ?? 0).Max(), Presence.MaxTake - 1) + 1;

    /// <summary>The presences of the other players of the team whose pick it is.</summary>
    static IEnumerable<Presence> Teammates(Projection p, GameInfo game, MidDeploy mid, IEnumerable<Presence> others, Guid? me)
    {
        Guid? TeamOf(Guid participant) => game.Participants.FirstOrDefault(x => x.Id == participant)?.TeamId;
        return p.Units.GetValueOrDefault(mid.UnitId) is { } unit && TeamOf(unit.ParticipantId) is { } team
            ? others.Where(o => o.ParticipantId != me && TeamOf(o.ParticipantId) == team) : [];
    }

    /// <summary>A teammate's layout of the pick: their proposed placements of its shelved models.</summary>
    public static IReadOnlyList<ModelRelocation> Layout(MidDeploy mid, Presence of) =>
        [.. of.Placements.Where(x => x.Kind == PlacementKind.Proposed && mid.ShelvedModelIds.Contains(x.PieceId)).DistinctBy(x => x.PieceId)
            .Select(x => new ModelRelocation(x.PieceId, new OnShelf(), new OnTable(new Placement(x.Position, x.Yaw))))];

    /// <summary>
    /// One relocation per model to a tight grid at yaw 0 — rows of five, a row spaced by the widest base across the facing (B) and the rows by
    /// the longest along it (A), each plus a small gap, so an oval or oblong base sits within p.7's 1" of its neighbours — centred on the point
    /// and pushed in so the whole grid is on the table. The player drags the models into position afterwards.
    /// </summary>
    public static IReadOnlyList<ModelRelocation> Layout(IReadOnlyList<ModelInPlay> models, Point3 at, TableSize size)
    {
        if (models.Count == 0) return [];
        var across = models.Max(m => m.Slot.Base.B) + Gap; var along = models.Max(m => m.Slot.Base.A) + Gap;   // yaw 0: B runs along X, A along Y
        var cols = Math.Min(models.Count, PerRow); var rows = (models.Count + cols - 1) / cols;
        var cx = Fit(at.X, cols * across / 2, size.Width); var cy = Fit(at.Y, rows * along / 2, size.Length);
        return models.Select((m, i) => new ModelRelocation(m.Id, m.Location,
            new OnTable(new Placement(new Point3(cx + (i % cols - (cols - 1) / 2.0) * across, cy - (i / cols - (rows - 1) / 2.0) * along, at.Z), new Yaw(0))))).ToList();
    }

    /// <summary>
    /// Shelf models placed relative to a model on the table (a Spawn or Split reserve, placed "fully within 6\"" of its anchor): rings about the anchor's
    /// centre, the first clear of its base by the separation, each as many models as fit a pitch apart, yaw 0; a spot whose base would leave the table is skipped. A row of
    /// <see cref="Layout"/> would reach past 6" for five wide bases; a ring keeps every model as close as it can go. With `fit` a spot is taken only
    /// at the facing it gives (a disembark's Containment.ExitYaw: within the exit reach, on the table, clear of impassable terrain), else skipped,
    /// and the rings stop at `farthest` from the anchor's centre.
    /// </summary>
    public static IReadOnlyList<ModelRelocation> Around(IReadOnlyList<ModelInPlay> models, Placement anchor, Base anchorBase, TableSize size, double? clearance = null,
        Func<ModelInPlay, Point2, Yaw?>? fit = null, double farthest = double.MaxValue)
    {
        if (models.Count == 0) return [];
        var widest = models.Max(m => Math.Max(m.Slot.Base.A, m.Slot.Base.B));
        var pitch = widest + Gap;
        // The anchor's farthest edge from its centre: a rectangle's corner, else its long half.
        var reach = anchorBase.Shape == BaseShape.Rect ? Math.Sqrt(anchorBase.A * anchorBase.A + anchorBase.B * anchorBase.B) / 2 : Math.Max(anchorBase.A, anchorBase.B) / 2;
        var radius = reach + Math.Max(Gap, clearance ?? 0) + widest / 2;   // clear of the anchor by the Ask's separation
        var placed = new List<ModelRelocation>(models.Count);
        var next = 0;
        // Ring by ring outward: a spot whose base would leave the table is skipped (pulling it back on would bring it toward the anchor).
        for (var rings = 0; next < models.Count && rings < MaxRings && radius <= farthest; rings++, radius += pitch)
        {
            var room = Math.Max(1, (int)Math.Floor(2 * Math.PI * radius / pitch));
            for (var i = 0; i < room && next < models.Count; i++)
            {
                var angle = 2 * Math.PI * i / room;
                var m = models[next]; var half = Math.Max(m.Slot.Base.A, m.Slot.Base.B) / 2;
                var x = anchor.Position.X + radius * Math.Cos(angle); var y = anchor.Position.Y + radius * Math.Sin(angle);
                if (x < half || x > size.Width - half || y < half || y > size.Length - half) continue;
                var yaw = new Yaw(0);
                if (fit is not null) { if (fit(m, new Point2(x, y)) is { } fits) yaw = fits; else continue; }
                placed.Add(new ModelRelocation(m.Id, m.Location, new OnTable(new Placement(new Point3(x, y, anchor.Position.Z), yaw))));
                next++;
            }
        }
        return placed;
    }

    static double Fit(double centre, double half, double extent) => extent <= 2 * half ? extent / 2 : Math.Clamp(centre, half, extent - half);

    /// <summary>A pick's eligible ids, less, at a deploy question, a unit with no model on the shelf: one put inside a Transport since the Ask
    /// opened deploys with the Transport (passengers spec), and naming it is the server's deploy_inside breach.</summary>
    public static IReadOnlyList<Guid> Pickable(Projection p, Ask ask) => ask.Legal is not PieceSelection sel ? [] : !Questions.Contains(ask.Question) ? sel.Eligible
        : sel.Eligible.Where(id => !p.Units.ContainsKey(id) || p.Models.Values.Any(m => m.UnitId == id && m.Location is OnShelf)).ToList();

    /// <summary>The eligible ids the table draws no node for: a unit none of whose models is on the table, or a model that is not. A shelved unit can only be picked from the panel.</summary>
    public static IReadOnlyList<Guid> OffTable(Projection p, IEnumerable<Guid> eligible) =>
        eligible.Where(id => p.Units.ContainsKey(id) ? !p.Models.Values.Any(m => m.UnitId == id && m.Location is OnTable)
            : p.Models.GetValueOrDefault(id) is { } model && model.Location is not OnTable).ToList();
}

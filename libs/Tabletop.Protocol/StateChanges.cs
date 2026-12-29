using System.Text.Json.Serialization;
using Tabletop.Content;
using Tabletop.Geometry;

namespace Tabletop.Protocol;

/// <summary>
/// One change to in-play state, stated in full. Applying one is copying. A menu edit logs one as an event;
/// a step, a round boundary or a turn end logs a list of them inside its own event.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(ModelsMoved), "models_moved")]
[JsonDerivedType(typeof(WoundsSet), "wounds_set")]
[JsonDerivedType(typeof(ConditionSet), "condition_set")]
[JsonDerivedType(typeof(ActionRecorded), "action_recorded")]
[JsonDerivedType(typeof(ActionRecordCleared), "action_record_cleared")]
[JsonDerivedType(typeof(GrantAdded), "grant_added")]
[JsonDerivedType(typeof(GrantRemoved), "grant_removed")]
[JsonDerivedType(typeof(SpellTokensSet), "spell_tokens_set")]
[JsonDerivedType(typeof(WoundsThisActivationSet), "wounds_this_activation_set")]
[JsonDerivedType(typeof(ScoreSet), "score_set")]
[JsonDerivedType(typeof(MarkerMoved), "marker_moved")]
[JsonDerivedType(typeof(ObjectiveControlSet), "objective_control_set")]
[JsonDerivedType(typeof(ObjectiveDestroyed), "objective_destroyed")]
[JsonDerivedType(typeof(ObjectiveCarried), "objective_carried")]
[JsonDerivedType(typeof(ObjectiveDropped), "objective_dropped")]
[JsonDerivedType(typeof(ZonesSwapped), "zones_swapped")]
public abstract record StateChange : EventPayload;

/// <summary>Start and stop for each model. Deployment, hand moves, casualties, embarking: all this one kind. Rule: the rule that placed them there
/// (Teleport, Ethereal) in a move, a jump over what lies between and no walk; null for everything else. A move with jumps is up to three of these in
/// one step: the walk to them, the jumps, the walk on.</summary>
public sealed record ModelsMoved(IReadOnlyList<ModelRelocation> Moves, string? Rule = null) : StateChange;
public sealed record WoundsSet(Guid ModelId, int Wounds) : StateChange;
public sealed record ConditionSet(Subject Subject, string Condition, bool Present) : StateChange;
public sealed record ActionRecorded(Guid UnitId, string Action) : StateChange;
public sealed record ActionRecordCleared(Guid UnitId) : StateChange;
public sealed record GrantAdded(Guid UnitId, Grant Grant) : StateChange;
public sealed record GrantRemoved(Guid UnitId, Guid GrantId) : StateChange;
public sealed record SpellTokensSet(Guid ModelId, int Tokens) : StateChange;
public sealed record WoundsThisActivationSet(Guid UnitId, int Wounds) : StateChange;
/// <summary>A team's score, in full. Gained: what a round end added to reach it; null when a player set it by hand.</summary>
public sealed record ScoreSet(Guid TeamId, int Score, int? Gained = null) : StateChange;
/// <summary>A setup marker moved in play; the projection holds its moved copy from then on.</summary>
public sealed record MarkerMoved(Guid MarkerId, Point3 Position, Yaw Yaw) : StateChange;
/// <summary>Who controls an objective marker (GF p.6); TeamId null is neutral. Written by the round-end step and by the menu.</summary>
public sealed record ObjectiveControlSet(Guid MarkerId, Guid? TeamId) : StateChange;
/// <summary>An objective marker destroyed and "removed from play" (OPR Sabotage and Demolition): off the table and held by nobody from then on. Written by the round-end step.</summary>
public sealed record ObjectiveDestroyed(Guid MarkerId) : StateChange;
/// <summary>An objective marker a unit picked up (OPR Relic Hunt, Capture &amp; Hold: "remove it from the table, and it counts as being carried by the unit"): off the table, its control unchanged.</summary>
public sealed record ObjectiveCarried(Guid MarkerId, Guid UnitId) : StateChange;
/// <summary>A carried objective marker put back on the table, its control unchanged.</summary>
public sealed record ObjectiveDropped(Guid MarkerId, Point3 Position) : StateChange;

/// <summary>Two teams' deployment zones change hands: the roll-off winner deployed into the other one (p.6).</summary>
public sealed record ZonesSwapped(int TeamOrdinalA, int TeamOrdinalB) : StateChange;

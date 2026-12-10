# Objective standing: who takes each marker at round end

Objective markers are seized only at the end of a round ([the objectives spec](2026-10-02-objectives-design.md)), and the
table gives no sign of what that check will find. A player who ends a move on or near a marker sees a 3" ring and the marker's
current holder, and must work out the rest: whether the base edge reaches the ring, whether an enemy unit also reaches it,
and whether their own unit counts at all (Shaken, Aircraft, arrived this round). This spec adds that information. The server
works out the standing with the same code that seizes, and both play clients show it on the marker, in its hover label, and
in the move decision before a commit.

Status: ruled by the owner, 2026-12-06 (*Owner rulings*).

## The rule it shows

> At the end of each round, if a unit is within 3" of a marker whilst no enemies are, then it counts as being seized.
> Markers stay under the player's control even if the unit moves away, but if units from both sides contest a marker at the
> end of a round, then it becomes neutral again. (GF p.6; 3.6.0 p.6)

The exclusions are the objectives spec's, unchanged: Shaken (p.10), Aircraft (p.13), units that arrived this round by Ambush or
Reinforcement, 3.6 Spawn / Split placements (`OprCore.PlacedUnitsHoldNoObjectives`), and their passengers (`GfObjectives.ArrivedByAmbushThisRound`).
"Within 3"" is measured from a model's base edge to the marker's centre (owner ruling, 2026-10-25).

**Standing** means what `GfObjectives.Seize` would decide if the round ended now. It is a forecast. Later activations in the
round can change it: units move, die, become Shaken, or arrive. Every place that shows it says "at round end" and "if nothing
else changes", never "you hold it".

## What players see

Both clients use the same three states for each marker:

| State | When | Ring | Chip above the marker |
| --- | --- | --- | --- |
| **Unreached** | No unit that counts is within range | Today's thin ring, in the holder's colour (gold when neutral) | None |
| **Taken** | Units of exactly one team count | Thicker ring in that team's colour | The objective icon in that team's colour, when that team does not hold it now; none when it does |
| **Contested** | Units of two or more teams count | Thicker dashed ring, alternating the teams' colours | The objective icon split into the contesting teams' colours (equal slices), when anyone holds it now; none when it is neutral already |

The disc keeps showing **who holds the marker now** (`Projection.Control`, unchanged). The ring shows **who will hold it at
round end**. So a disc and ring of different colours mean the marker will change hands, and the chip marks it. The chip
is the theme's objective icon, with no text, in a theme chip (`Variation.Chip`, as the header's objective chips use), billboarded,
with `Space.Xs` padding from the spacing scale.

**Hovering the chip** shows its words beside it in the hover label's look: "Team 2 takes it at round end" or "Contested: goes
neutral at round end", then "if nothing else changes". Hovering the chip counts as hovering its marker, so the marker's full
label below appears with it.

**Hovering a marker** extends today's label ("Locked — right-click to unlock" stays when locked). The label gives:

- the marker's name and current holder ("Objective 2 · Team 1"),
- the forecast ("At round end: Team 2 takes it, if nothing else changes"),
- the units that count, one line each in their team's colour ("Wolf Pack · 1.4"" — the closest base edge to the centre),
- the units within range that do not count, each with the reason the server gives ("Raiders · Shaken: can't seize or contest").

With a unit selected, hovering a marker also draws the distance line from the unit's closest base to the marker's centre, as
hovering another unit does today (`HoverLabels`). This is measurement only; the client is allowed to do it.

**The header's objective chips** (`HeaderBar.Objective`) keep their colour (the holder) and gain the forecast in the tooltip:
"Objective 2 · Team 1 · at round end: contested → neutral".

**Before a move is committed.** While a move Ask is open and the unit's ghosts are placed, every marker that the moving unit's
models reach, or used to reach, shows the state it would have **after this move**. The decision box adds one line per marker
whose forecast the move changes, beside the gate lines ("Ends within 3" of Objective 2: Team 1 takes it at round end"; "Leaves
Objective 3: it stays with Team 2"). It informs and never blocks, like the dangerous-terrain warning. A unit that cannot count
gets one line instead: "Wolf Pack can't seize or contest objectives this round: Shaken".

Another player's proposal ghosts (presence) don't change anyone else's markers. Only the mover sees the forecast before the
commit. Once the move lands, the new standing goes to everyone in the game in `ModelFacts`, and every board shows it on the
marker: anyone looking at the table can see that the marker is contested, or will go to that team if nothing else moves
(owner, 2026-12-06).

## Where the decision is made

The client applies no rules. The server sends two things:

1. **The standing at rest**, for every marker, in `ModelFacts`. It is sent on connect and again whenever it changes, as
   `InCover` is.
2. **Both outcomes of the current move**, in the move Ask's `MoveRegion`: for each marker, the outcome if the moving unit ends
   within range and the outcome if it doesn't. The client measures its ghosts against `MarkerRange` with
   `Tabletop.Geometry.Distance.EdgeToEdge`, the same call `Seize` makes, and shows whichever outcome applies. This is the
   `DangerousVolumeIds` pattern: the server names what the rules decide, and the client does the geometry before the commit.

So the "one team takes, two teams contest, nobody keeps" decision exists only in `GfObjectives`.

### The server

`server/rules/opr/GfObjectives.cs` splits `Seize` into the standing and the changes, so the forecast and the seize cannot
disagree:

```csharp
/// <summary>Per marker, what the round end would decide now: the teams whose eligible units reach it, the outcome, and the units
/// within range that do not count, with the reason. `moving`/`movingReaches` replace one unit's reach (the move Ask's two outcomes).</summary>
public static IReadOnlyList<ObjectiveStanding> Standings(GameState state, PropertySet props, Guid? moving = null, bool movingReaches = false);

/// <summary>One ObjectiveControlSet per marker whose outcome differs from its controller (as today).</summary>
public static IReadOnlyList<StateChange> Seize(GameState state, PropertySet props);   // now reads Standings
```

The reason words come from the rules, not the client: "Shaken", "Aircraft", "arrived this round", using the names the army
book or rulebook prints (`GfNames`). Only units that would otherwise be within range are listed as not counting. A model inside a
transport has no position and is never within range, so it is never listed.

`server/engine/Rules/IGameRules.cs` gains one default member, returning none, in the shape of `InCover`:

```csharp
IReadOnlyList<ObjectiveStanding> ObjectiveStandings(GameState state, PropertySet properties) => [];
```

`GfRules.Objectives.cs` implements it with `GfObjectives.Standings`. The engine and the host name no rule.
`GameSession.Facts` adds it to `ModelFacts`, and `Same` compares it.

The move Ask (`GfMoves`, where `MoveRegion` is built) fills `MoveRegion.Objectives` from `Standings(state, props, unit, true)` and
`Standings(state, props, unit, false)`, but only when the game has markers and `MarkerRange` is set. It is null when the unit can't
count; `NotCounting` then carries the reason for the decision box's single line.

### The wire

Additive. Every field is nullable, null from a server that doesn't send it.

```csharp
// libs/Tabletop.Protocol/Wire.cs
public enum ObjectiveOutcome { Unreached, Taken, Contested }

/// <summary>What the round end would decide for one marker now: Taken names TeamId; Counting are the eligible units within range,
/// with their closest base edge to the centre; NotCounting are units within range that cannot seize or contest, with the rules' reason.</summary>
public sealed record ObjectiveStanding(Guid MarkerId, ObjectiveOutcome Outcome, Guid? TeamId,
    IReadOnlyList<UnitReach> Counting, IReadOnlyList<UnitExcluded> NotCounting);
public sealed record UnitReach(Guid UnitId, double Inches);
public sealed record UnitExcluded(Guid UnitId, string Reason);

// ModelFacts gains a trailing
IReadOnlyList<ObjectiveStanding>? Objectives = null

// libs/Tabletop.Protocol/Asks.cs: MoveRegion gains trailing
IReadOnlyList<ObjectiveIfMoved>? Objectives = null, string? CannotHoldReason = null

/// <summary>One marker's outcome after this move: Reached if any of the moving unit's models ends within range, Missed if none does.</summary>
public sealed record ObjectiveIfMoved(Guid MarkerId, ObjectiveOutcome ReachedOutcome, Guid? ReachedTeamId,
    ObjectiveOutcome MissedOutcome, Guid? MissedTeamId);
```

`ProtocolVersion` stays. `wire.generated.ts` is regenerated.

### The client (`client/src/`)

- `Core/ObjectiveView.cs` (new, Godot-free, tested) takes the standings, the projection's control, the team ordinals and `Names`,
  and returns, per marker, the ring state, the chip's icon colours and hover words, the hover lines and the header tooltip. Every string players read is
  produced here.
- `Core/ObjectiveReach.cs` (new, Godot-free, tested) takes a `MoveRegion`, the ghost and resting positions of the unit's models,
  and `MarkerRange`. For each `ObjectiveIfMoved` it returns the outcome that applies (any model within `EdgeToEdge <= range + 1e-6`),
  plus the decision box's lines for the markers whose outcome differs from the at-rest standing.
- `Core/Session.cs` keeps `ObjectiveStandings` from `ModelFacts`, as it keeps `InCover`.
- `Table/MarkerNode.cs`: the ring takes the state's width, colour and dash, and the node gains the chip (a billboarded `Sprite3D` of the theme's objective icon on the chip's panel, its colours split for a contest). `Table/TableInput.cs` picks the chip as its marker (`HoveredMarker`), so hovering either shows the label.
  A change of state rebuilds the node, following the node's existing "a new colour or shape gets a new node" rule.
  `Table/TableView.cs` passes the state, overriding it with `ObjectiveReach`'s outcome while a move Ask's ghosts stand.
- `Table/HoverLabels.cs`: the marker hover lines, and the distance line from a selected unit to a hovered marker.
- `Hud/HeaderBar.cs`: the tooltip.
- `Hud/DecisionBox.Move.cs`: the objective lines under the gate lines.

### The viewer (`viewer/src/`)

It is production's browser play client, so it shows the same thing.

- `lib/connection/gameConnection.ts` keeps `objectives` from `ModelFacts`.
- `lib/play/objectiveView.ts` and `objectiveReach.ts` are ports of the two Core classes, held to the same output by an agreement
  fixture (`tests/Tabletop.Client.Tests` writes it, and `viewer/tests` reads it), following the move-path port.
- `lib/board/draw.ts` draws the ring states and the chip on the board canvas. The board is flat and seen from above, so the chip
  sits centred on the ring's top edge rather than floating over the marker. Today's range ring is drawn dashed in the holder's
  colour. Dashes now mean contested, so the Unreached ring becomes a thin solid line, as in the desktop client.
- Hovering the chip or the marker opens one panel in the look of `TerrainHoverPanel.svelte` (kept off the HUD's panels in the same
  way): the chip's words, then the marker's full label. The viewer shows no marker hover today, so this panel is new.
- `lib/play/scene.ts` uses the reach outcome while a move is being placed. The move decision gets the same lines.
- The viewer keeps its own team colours (`board/palette.ts`, where Team 1 is blue). This spec doesn't change that.

Replays draw what they draw today. A recording carries no facts, and a forecast of a past round end has nothing to add to the
log's "Team 2 took Objective 2".

## Tests

- `tests/Tabletop.GameServer.Tests/ObjectivesTests.cs` (where the seize tests live): `Standings` for unreached, taken, contested, a kept marker, each
  exclusion with its reason, a unit inside a transport, a moved marker. `Seize` equals the changes `Standings` implies on every case
  in today's `ObjectivesTests` (the refactor changes no seize). The move Ask's `Objectives` for a unit reaching, leaving or unable
  to count, under 3.6 and 3.5.1.
- `tests/Tabletop.GameServer.Tests` (session): `ModelFacts` carries the standings, and is sent again when a move changes them and not when
  nothing changes.
- `tests/Tabletop.Protocol.Tests`: the new records round-trip, and an old payload without the fields still reads.
- `tests/Tabletop.Client.Tests`: `ObjectiveView` (every state, chip and tooltip; the hover lines), `ObjectiveReach` (a ghost just
  inside and just outside the ring at the 1e-6 tolerance, a unit that cannot count), and the agreement fixture.
- `viewer/tests` (run by `tests/Tabletop.Viewer.Tests`): the ports against the fixture.
- sim: the `objectives` scenario's invariants gain one: at every rest, the standings' `Taken` and `Contested` outcomes match the
  changes `Seize` would propose.

## Files touched

Created: `client/src/Core/ObjectiveView.cs`, `client/src/Core/ObjectiveReach.cs`, `viewer/src/lib/play/objectiveView.ts`,
`viewer/src/lib/play/objectiveReach.ts`, and their tests.

Modified: `libs/Tabletop.Protocol/Wire.cs`, `Asks.cs`; `server/engine/Rules/IGameRules.cs`; `server/rules/opr/GfObjectives.cs`,
`GfRules.Objectives.cs`, the `MoveRegion` builders (`GfMoves.MoveStep.cs`, and `GfMelee.cs` for the charge); `server/game/Session/GameSession.Facts.cs`; `client/src/Core/Session.cs`,
`Table/MarkerNode.cs`, `Table/TableView.cs`, `Table/HoverLabels.cs`, `Hud/HeaderBar.cs`, `Hud/DecisionBox.Move.cs`;
`viewer/src/lib/protocol/wire.generated.ts` (regenerated), `lib/connection/gameConnection.ts`, `lib/board/draw.ts`, `lib/play/scene.ts`,
and the viewer's hover panel and move decision; `server/rules/opr/AGENTS.md` (the standing), `client/AGENTS.md` and
`viewer/AGENTS.md` (the ring states).

## Owner rulings, 2026-12-06

1. **The ring shows the forecast on the table**, not only on hover: the disc is the holder now, the ring the holder at round end.
2. **Contested is a dashed ring alternating each contesting team's colour**, however many teams that is.
3. **The chip is the objective icon only**, in the incoming team's colour or split for a contest. Hovering it shows the words.
4. **Only the mover sees the forecast before committing.** After the move lands, every player and watcher sees the new standing on
   the board: contested, or going to that team if nothing else moves.

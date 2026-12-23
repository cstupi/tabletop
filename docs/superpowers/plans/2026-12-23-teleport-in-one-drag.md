# Teleport and Ethereal in one drag: plan

Spec: `docs/superpowers/specs/2026-12-22-teleport-in-one-drag-design.md`. Issue #153. Branch `teleport-in-one-drag`, one pull request.

One pull request, because the server stops offering the prompt in the same change that lets both clients drag the jump: half of it on `main`
would leave Teleport unusable in one client. Each task ends green and is its own commit. Tasks 1 and 2 change nothing a player sees.

Tests come first in every task.

## Order

```
1 geometry ──┬─> 3 server ──> 4 server: charge, boarding ──┬─> 7 simulator
2 protocol ──┘                                             │
             └─> 5 Godot client ──> 6 viewer ──────────────┴─> 8 docs, 9 checks and approval
```

## Task 1: the jump in the reach (`libs/Tabletop.Geometry/`)

**Files:** create `JumpField.cs`, `MoveReach.Jump.cs`; change `MoveReach.cs`, `MoveSpace.cs`, `MoveSpace.Search.cs`, `ReachMesh.cs`, `Movement.cs`, `UnitFormation.cs`; delete `JumpReach.cs`.

**How the field works** (the prototype's method). Two layers over one `MoveSpace`:

- *Before the jump:* the start, the settled corners and points 1" apart along every obstacle's edge, each with its walk from the start.
- *After it:* the corners and edge points again, each with the least walk that lands there, settled on from one to the next.
- A jump from node n toward p is allowed when the held stretch on the line n–p is no longer than the jump. Its walk is `d(n) + max(0, |np| − jump)`.
- Nearest reachable spot: nodes ordered by their best case, stopping at the first that cannot beat what is found; each line's held stretches are
  read once (`Farthest`), not stepped along. Stepping made large ovals spike to 80 ms.

**Produces:**

- `JumpField(MoveSpace, MoveSpace.Field walk, int mask, double limit, double jump)`: `Walk(p, bound)`, `Nearest(target, within, under)`, `Route(p, within, walked)`.
- `MoveReach.Build(…, JumpTerms? jump)`, `JumpTerms(double Within, double Less, Walked)`, `Walked` the enemy units a walk had better cross; `MovePath.Jump`, the index of
  the point the jump starts at (null for a plain walk), `Distance` the walk alone. The four route choices of the spec, a walk before a jump in each.
- `MoveReach.JumpBands`, `JumpUnion` and `MoveBands.Jump`: a fourth band, ground reached cleanly only with the jump. Built apart from the other three, which keep today's speed: the jump's
  is 6 to 15 times their work.
- `FormationTerms.Jumps` (per model), read by `InContact`, `Follow` and `Regroup`; `Movement.ContactInReach`'s `jump` runs on the field.

`JumpReach` goes because the offer, the drag and "this charge must make contact" have to agree. If the offer saw a landing the drag could not
find, the player would hold a charge they can neither finish nor pass.

**Tests** (`tests/Tabletop.Geometry.Tests/`):

- [x] `JumpFieldTests`: against a plain search over random tables, every base in the spec's table. No illegal spot, ever; the missed share stated.
- [x] The strip depths of the spec's table, 6" and 3".
- [x] The order of choices: a clean walk uses no jump; a wood in the way is jumped inside normal movement; no room to clear it falls to the cap.
- [x] The jump comes last in the open, starts at the obstacle otherwise, and is no longer than needed.
- [x] Several models crossing one after another through one gap.
- [x] With Crossing Attack or Strafing the jump passes over the fewest enemy units.
- [x] With no `JumpTerms` every answer is unchanged, bit for bit: `ReferenceAgreementTests`, `CavalryRushTests`, `ChargeFormationTests`, untouched.
- [x] Ties are broken by index, so x64, arm64 and WebAssembly agree. `Trig`, never `Math`'s trigonometry.
- [x] A bench of whole units, sizes as in the spec, beside `MoveAreaBench`: worst frame under 8 ms, the jump band under 250 ms.

## Task 2: the wire (`libs/Tabletop.Protocol/`)

**Files:** `Asks.cs`, `StateChanges.cs`; regenerate `viewer/src/lib/protocol/wire.generated.ts` and `recording.generated.ts`.

- `MoveRegion.Jumps`: `IReadOnlyList<JumpOffer>?`, `JumpOffer(string Rule, double Within, double Less, IReadOnlyList<Guid> ModelIds, IReadOnlyList<Guid>? WalkOver)`,
  `WalkOver` the enemy units a Crossing Attack or Strafing model had better walk over. Null when none.
- `MoveRegion.Slowed`: `IReadOnlyDictionary<Guid, double>?`, the inches off the walk of a model that has already taken an Ethereal jump. Null when none.
- `Destinations.Jumps`: `IReadOnlyList<ModelJump>?`, `ModelJump(Guid ModelId, string Rule, Placement From, Placement To)`.
- `ModelsMoved.Rule`: `string?`.

- [x] Each round-trips; an old log and an old answer read with nulls; nulls are not written.

## Task 3: the server takes the drag (`server/rules/opr/`)

**Files:** create `GfMoves.Jumps.cs`; change `GfMoves.MoveStep.cs`, `GfMoves.cs`, `GfMoves.Breaches.cs`, `GfMoves.Contact.cs`, `GfAnswers.cs`, `GfHooks.cs`,
`GfRuleHits.cs`, `GfNames.cs`.

- `GfMoves.JumpsOf`: the live fixed-distance `place` rows at `before-attacking`, less models with a `ModelsMoved.Rule` in this activation or, in a game saved
  before this change, a `reposition` frame of the rule. None for an Aircraft or a unit that may not be moved.
- `GfHooks.ReactionsAt` leaves those rows out when the frame is an Advance, Rush or Charge with a drag to make. It still offers them on a Hold,
  after leaving a Transport, and to an Aircraft. `Stoppable` follows from it.
- `GfAnswers.Moves` stays the one reading. A jump of an unlisted model, a wrong rule, a non-finite point or one over `Within` is a `move_not_offered`.
- `GfMoves.LeapOf` and `Walks`: a model's jump as read, and what it may walk with it, which `PathBreach`, `DifficultCapBreach`, `ContactBreach` and `ApplyMove` all read:
  - both walks together within the allowance, less `Less`;
  - both walks judged together by `Movement.Check` with a `MoveJump` (added to Task 1's geometry: a stated jump, so the server never searches for one),
    in one `MoveSpace` built where the move starts;
  - the landing on the table, clear of bases and impassable ground, not inside another unit's perimeter unless the move ends there;
  - the 1" at the end of the move only;
  - a landing in difficult, steep or dangerous ground enters it, also when no walk follows.
- `ApplyMove` returns up to three `ModelsMoved` in one step; the jump's carries `Rule`, and the rule is listed as applied. Ethereal's condition is set on the
  models that jumped, and a Teleport granted once is spent only then.
- The allowance is read without that condition, and `Slowed` names those models, so a joined Hero keeps its walk after a stop.
- `CrossingStep.Crossed` skips relocations with a `Rule`.
- Read every reader of `ModelsMoved` for "one per step" and "from–to is a walk": `GfCasting.Targeting`, `GfRules.Facts`, `GfObjectives`, `GfMorale`,
  `GfRuleHits`, `sim/Invariants`.

**Tests** (`GfJumpMoveTests.cs`, both 3.6 games; Teleport under 3.5.1 too):

- [x] Each cell of the spec's rules table, at its limit and just past it.
- [x] A wood passed over (no cap), landed in (cap); a dangerous test owed on landing, not on passing; a hill landed on is difficult.
- [x] A landing within 1" on the way is fine, at the end refused; a landing inside a unit's perimeter on the way refused.
- [x] Stop to cast before the jump and after it; the jump is not offered twice; another model still has its own.
- [x] Ethereal: refused after a walk over the reduced allowance; a joined Hero without it still walks 12"; unused, it slows nobody.
- [x] A mixed unit: the Hero walks through a wood and is held to 6", the Ethereal models still walk 6" and jump 6"; the Hero goes round it and walks 12".
- [x] One undo returns the drag. A log with a Teleport prompt open resumes and finishes.
- [x] Not offered when Shaken, or in a unit that may not be moved. The prompt remains on a Hold, after a Transport and for an Aircraft.
- [x] A jump over an enemy is no Crossing Attack; the walk beside it is.
- [x] Change what pins the old prompt: `GfTeleportChargeTests`, `ArmyRuleHookTests`, `GfAofHandPartTests.New`, `AppliedKindsTests`, `GfContactTests`. `GfAofMovesTests.Ethereally` is a Hold and stays.

## Task 4: charges and boarding (`server/rules/opr/`)

**Files:** `GfMoves.Charge.cs`, `GfMelee.ChargeTargets.cs`, `GfMoves.cs` (`ContainersInReach`).

- `ChargePlacements` returns each model's `JumpTerms`, Ethereal's included; `ChargeFormation` passes them as `FormationTerms.Jumps`.
- `ChargeLanding` draws in the last leg only, judged with the legs.
- `ContainersInReach` counts the jump.

- [x] A charge only a jump completes: offered, no pass, contact required, then fought.
- [x] Every charge offered can be finished by its own `ChargeFormation`, over random tables.
- [x] Ethereal's reach at the reduced walk (it always covers its full walk's: any 12" path has 6" of it a 6" jump can take).
- [x] A Transport reached only with the jump is offered, and boarded.

## Task 5: the Godot client (`client/`)

**Files, `src/Core/`:** `MoveRegions`, `MovePaths`, `MovePathCache`, `MoveRuler`, `RulerPath`, `MoveBandLook`, `ContactCheck`, `AskAnswers`, `DecisionView`, `DecisionCard`, `AnimationQueue`,
`GlidePlan`, `CombatLog.Words`, `LogText`, `Formation`. **Nodes:** the move path and `src/Hud/DecisionBox.Move.cs`.

- [x] Ghosts hold at the walk-and-jump limit; the answer carries each jump.
- [x] The walk's bands show first, the jump's when it is built.
- [x] The fourth band, in the team's colour, told apart from the walk's without relying on hue alone (`MoveBandLookTests`).
- [x] Footprints on the walks only; the dashed jump and its label; the same after the move, from the log.
- [x] Card: `Rush 12" + Teleport 6"`, walk and jump apart in the bar. Log: `moved 12" · Teleport 6"`. Neither adds the two up.
- [x] The glide plays walk, jump and walk in turn.
- [x] Only what the step needs runs on the main thread; time a 20-model and a 10-oval drag in the running client.

## Task 6: the browser client (`viewer/`, `libs/Tabletop.Geometry.Wasm/`)

**Files:** `MoveAsks.cs`, the facade; in `viewer/src/lib/play/`: `moveWork`, `moveWorkers`, `movePaths`, `moveOverlays`, `moveBandLook`, `moveRuler`, `contactCheck`,
`decisionBox.move`, `decisionCard`, `decisionView`, `relocations`, `combatLogWords`, `logText`, `formation`.

- [x] The same as Task 5, held to it by the agreement fixtures (`geometry.cases.json`, move paths, combat log), each with jump cases added.
- [x] `MoveBandsShareTests`: the workers' shares together are the whole fourth band.
- [x] The walk's bands show first, the jump's when its workers finish; a drag waits for neither.
- [x] Time the same two drags in Chrome: worst frame under 16 ms, the jump band within a second for the 10 ovals. Measured, and missed for the big
  units: 5 models at most 14 ms; 20 models 28 ms, the same without Teleport; 10 ovals 56 ms, 50 without (the coherency and standing checks, not changed here).
  The jump band is there 0.9 s after Rush for 20 models and 1.8 s for 10 ovals, the walk's at 0.25 and 0.55 s; dragging waits for neither.

## Task 7: the simulator (`sim/`)

- [x] `AnswerPolicy` answers `Jumps`: on a charge from `ChargeFormation`, else on some moves.
- [x] `SuiteCatalog`'s `Teleport()` check reads the jump from the move, not the old prompt; the Ethereal and Dance of Death games likewise.
- [x] Invariants: no jump longer than its rule, no walk over its allowance, one jump per model per activation.

## Task 8: docs

`docs/design/geometry/movement.md` (the exception to destinations only), `docs/design/interpreter/opr-sequences.md` (the move step, charge reach), the module
`AGENTS.md` files, `docs/shipped.md`.

## Task 9: checks and approval

Run side by side where they do not depend on each other:

- [x] `dotnet test`; the viewer's `npm test`; `sim suite` in process and over the socket; `sim lifecycle`. All pass but three tests this branch does not
  touch: `boardStyle` (fails on `main`) and two `ArmyBooks` text checks against the downloaded books.
- [x] Geometry fixtures the same on arm64 and in the x64 container.
- [x] Played in both clients: a wall, a wood too deep to clear, a gap, a charge, a cast part way, Ethereal on Advance and Rush, undo. Seen in Godot:
  all but undo. Seen in the browser: the wall, the wood, the ovals' river, Ethereal's Rush, the log and undo; not the charge, the cast or the Advance.
- [x] Asked for after seeing it (2026-12-23): the jump by hand. First a Stop here on every move with a jump left; then, on the owner's idea, the two bars as
  buttons in its place (`MoveHand`, `DistanceButton`, `moveHand.ts`), the pick sent as a stop the server took already
  (`A_jump_may_be_taken_by_hand_between_stops`). `DifficultCap` goes below zero, so such a stop is no way round the 6" cap
  (`A_jump_into_difficult_ground_counts_the_walk_before_a_stop`).
- [ ] **Shown in the running game and approved before merging** (the issue asks for it), with pictures in the pull request.

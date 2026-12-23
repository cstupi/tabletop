# Teleport and Ethereal in one drag

Issue #153. Every rule set, both clients. Teleport takes up to five clicks today (Commit or Stop here, the rule, Use, drag, Commit, the
leftover move). The player should drag the unit where they want it and press Commit; the game works out where the jump goes.

Status: built, waiting for approval in the running game. Plan: `docs/superpowers/plans/2026-12-23-teleport-in-one-drag.md`.

## The rules

| Rule | Text | Walk + jump |
| --- | --- | --- |
| Teleport | "Once per activation, before attacking, you may place this model anywhere fully within 3" of its position when using Advance/Charge actions, or fully within 6" … when using Rush actions." | Advance 6" + 3", Charge 12" + 3", Rush 12" + 6" |
| Ethereal (AoF) | "Once per activation, before attacking, you may place this model anywhere fully within 6" of its position. If you do, this model moves -6" when using Advance, and -6" when using Rush/Charge until the end of that activation." | Advance 0" + 6", Rush and Charge 6" + 6" |

A **jump** is one such placement, taken once at any point of the move, over whatever stands between. Teleport adds distance. Ethereal adds
none in the open: its jump only replaces walking, so it matters where something is in the way.

## Rulings (Denton044, 2026-12-22)

1. The 1" from other units is held **only where the move ends**. A jump may take off or land within 1" of a unit on the way (as a path may
   pass within it, #102).
2. A jump that lands **in** difficult or dangerous ground counts as moving into it: the 6" cap binds the unit, or the test is owed. A jump
   that goes **past** it does not. Models may cross one by one, each where there is room.
3. Ethereal works exactly as Teleport does, with its 6" taken off the walk. This replaces the issue's Ethereal button.

Confirmed 2026-12-23:

- The jump's own length is never counted as walking: a capped unit walks at most 6" and still has its jump. The same holds for Unstable
  ground's 6" (3.6 p.12) and Steep ground, which is difficult to a model landing on it.
- Both rules are the model's own. In one unit some models can jump and some cannot, and each moves by its own rules. An Ethereal model's walk and
  jump together are its normal move (Rush 6" + 6" = 12"); a joined Hero without Ethereal walks its full 12". So Ethereal's -6" does not slow the
  unit through "the unit would only move as fast as its slowest model" (`GfMoves.SlowestDistance`), which holds for every other difference in speed.
- A model that cannot jump and has to walk through difficult ground is held to 6", and with it, by the rulebook, every model's walk in the unit. That
  costs an Ethereal model that jumps nothing (it walks 6" at most), and a Teleport model keeps its jump on top.
- Ethereal cannot follow a walk longer than the reduced allowance. Today a unit can Rush 12" and then place 6".
- The jump may still be taken by hand ("can a user still have the option to do it manually as they did before?"), with the two bars as buttons: "have
  a button thats highlighted for normal move where it uses up the units normal move, then the user clicks another button and then it will use up the
  special movement for manual distinction." The old rule, Use steps do not come back.

## What the player sees

- **Drag:** each model with the rule can be dragged as far as walk and jump together reach. One drag, one Commit, no prompt before or after.
- **Area:** the ground only a jump reaches is a fourth band: the team's colour, dotted, so it is told from the walk's by its pattern and not by a hue.
- **Path:** footprints along the walk as now; the jump is a dashed line with no prints, labelled with the rule and distance (`Teleport 6"`). One label a
  rule for each unit, on its longest jump. The mover's ruler reads the walk alone.
- **Card:** `Rush 12" + Teleport 6"`; the walk and the jump are two buttons side by side, each with its bar and inches (`Rush` `9" of 12"`, `Teleport`
  `3" of 6"`). A lit one is what the drag spends. In a unit where only some models have the
  rule the title stays `Rush` and a line says who: `1 of 5 models: 6" + Ethereal 6"`.
- **Log:** `moved 12" · Teleport 6"`.
- **By hand:** a move opens with the walk's button lit. A drag then spends the walk, and still takes the jump where the way needs it, which lights both:
  that is the one drag. Clicking the jump's button lights it alone: the drag so far stands as a stop, and the next one spends only the jump, as far as it
  goes from there, with only its dotted area drawn. Clicking the walk's button does the same the other way, for what is left of the walk. With nothing
  dragged a click only changes what is lit. The jump's button is dim once the drag has used it, or once the walk is too long for a rule that takes inches
  off it, and says so. Keys: Commit 1, the walk 2, the jump 3, Pass 4. The bar over the unit leaves the two out.
- A stop is no way round the 6" cap: a unit that walked more before it may not land in difficult ground after it (`DifficultCap` is then below zero).
- **Undo:** one Undo returns the whole drag; after stops, one for each. The path of a move taken back goes with it (`MovePaths.Last` reads the effective log).
- **Cast here** (and Stop here, for a Buff or Mark) stays and opens its window as before, then the same next drag.

The old placement prompt stays only where there is no move to drag: Ethereal on a Hold, and either rule just after leaving a Transport. An
Aircraft keeps it too: its move is a straight line of 30" or more.
Nothing jumps when Shaken, or once shooting or fighting has started.

## Which route a move takes

The first that fits, `Movement.Check`'s order with a jump tried after each walk:

1. round difficult and dangerous ground: walking, then with the jump;
2. round difficult ground: walking, then with the jump;
3. round dangerous ground, within the cap: walking, then with the jump;
4. any, within the cap: walking, then with the jump.

So a short move across a wood uses the jump, though walking would have reached: it costs nothing and avoids the cap.

- The jump is as long as the move needs and no longer. It starts at the obstacle after walking up to it; in the open it comes last.
- A unit that passes through enemies (Flying, Traversal) with Crossing Attack or Strafing walks through them: its jump is put where it
  passes over the fewest enemy units.
- Neither end of a jump may overlap a base, touch impassable ground, leave the table, or (on the way) stand inside another unit's perimeter.
- Each model chooses its own jump. The unit's own models do not stand in each other's way, as in any move.
- A unit that passes models or impassable terrain on its way (Flying, Traversal) passes them at a jump's ends on the way too.
- Forming a scattered unit up again (p.7, `UnitFormation.Regroup`) is asked of its walk alone: no unit has to jump to get back into coherency.

**The jump must clear the ground and the whole base.** The deepest strip a model crosses without landing in it:

| Base | 6" jump | 3" jump |
| --- | --- | --- |
| 25 mm | 5.0" | 2.0" |
| 32 mm | 4.7" | 1.7" |
| 40 mm | 4.4" | 1.4" |
| 50 mm | 4.0" | 1.0" |
| 60 mm | 3.6" | 0.6" |
| 100 mm | 2.1" | none |

**Boarding a Transport.** Its reach counts the jump. Today a unit can stop, Teleport and walk aboard with what is left; without the prompt that
would be lost. Boarding is answered by the Transport alone, so no jump is recorded.

## Charges

- Reach already counts Teleport (`GfMelee.ChargeTargets`). It counts Ethereal's jump at the reduced walk the same way.
- `charge_contact` counts the jump: a charge that can make contact only by jumping must make it, and has no pass.
- The draw-in to base contact (`ChargeLanding`) shortens or lengthens the last leg, judged with the jump.
- As today, a charge is offered when one model reaches the target. In a unit of several, the rest may be unable to follow it in coherency.

## How it is built

**The jump is in the answer.** `Destinations` stays the final positions and gains, per jumping model, where it takes off and where it lands.
The server judges walk, jump and walk with the checks it has, and never searches for a route, so client and server cannot disagree on one.
This is an exception to `docs/design/geometry/movement.md` → The wire carries destinations, not paths: a landing is the player's
placement, not a path. Each walking leg is still destinations only.

- `MoveRegion.Jumps`: the rule, its distance, what it takes off the walk, and the models that still have it. Null when none.
- `Destinations.Jumps`: model, from, to. Null when none.
- `ModelsMoved.Rule`: set on the placement's relocations. One step records up to three `ModelsMoved`: walk, jump, walk.

**Server (`server/rules/opr/`).**

- `MoveStep` fills `Jumps` from the free-standing fixed-distance `place` rows live at `before-attacking`, less the models that jumped earlier in the
  activation. `ReactionsAt` stops offering those rows when the action has a move to drag. A prompt already open in a saved game still resolves.
- `PathBreach`, `DifficultCapBreach`, `ContactBreach`, `ChargeLanding` and `ApplyMove` read a model's legs instead of one start and end.
- A Teleport granted once by a spell (Dance of Death) is spent by a move that jumps, and kept by one that does not.
- A landing in dangerous or difficult ground counts as entering it, for Teleport and Ethereal only; other placements are unchanged.
- `CrossingStep` and the log's distance skip relocations that carry a `Rule`.

**Geometry (`libs/Tabletop.Geometry/`).** `JumpReach` becomes a field built once per model per Ask, beside `MoveReach`: the walk before the jump
(corners and obstacle edges) and the walk after it. It gives the area, the drag limit, the route and the charge reach. The server's charge
offer uses the same code, so what is offered and what can be dragged agree.

**Clients.** Godot: `MoveRegions`, `MovePaths`, `MovePathNode`, `MoveBandLook`, `DecisionCard`, `AnimationQueue` (legs in turn, not together). The viewer's
ports of the same, and the WebAssembly facade.

**Simulator.** Its policy needs to jump on a charge that only a jump completes, since that charge can no longer be passed.

## Speed

A prototype against this library, on an M3 Max: whole units dragged past their reach among 50 models (other units as perimeters) and 18 terrain
pieces, all four route choices searched. "Frame" is the time to place every held model, without contacts or drawing. The browser's figures are
its WebAssembly in Node, on one thread; the page splits the area over two to four workers.

| Unit | Worst frame, Godot | Worst frame, browser | Area, Godot (today) | Area, browser (today) |
| --- | --- | --- | --- | --- |
| 20 infantry, 32 mm | 0.8 ms | 1.3 ms | 39 ms (6) | 236 ms |
| 10 heavy, 40 mm | 0.3 ms | 0.9 ms | 29 ms (3) | 178 ms (36) |
| 10 cavalry, 60 × 35 mm oval, 16" + 6" | 3.3 ms | 7.3 ms | 210 ms (14) | 1068 ms (184) |
| 6 monsters, 60 mm | 0.2 ms | 0.7 ms | 26 ms (3) | 193 ms (30) |
| 3 chariots, 120 × 92 mm oval, 16" + 6" | 1.1 ms | 2.4 ms | 89 ms (10) | 1181 ms (132) |
| 1 titan, 160 mm | 0.1 ms | 0.4 ms | 6 ms (1) | 59 ms (7) |

The drag is smooth in both. The area is several times today's work, so it is drawn in two steps: the walk's bands first, as fast as now, then the
jump's when ready. Dragging waits for neither. Preparing a unit takes up to 47 ms in Godot and 350 ms in the browser, off the main thread.

With the other models as bases, not perimeters, the worst Godot frame was 10.4 ms (the cavalry). Over 3,000 random spots, 500 per unit, against the
shipped jump search: 2,996 agreed, 4 legal spots were missed, no illegal spot was allowed. A missed spot stops the drag slightly short; it never
sends an illegal move.

## Tests

- **Geometry:** the field against a plain search over random tables, with every base in the table above; the strip depths; the route order; a jump
  that ends in difficult or dangerous ground.
- **Server, 3.5.1, 3.6 and AoF:** each row of The rules; a wood passed over and a wood landed in; a dangerous test owed and not owed; 1" at the end
  only; a stop to cast before and after the jump; Ethereal refused after a long walk; one undo; a charge that must make contact.
- **Clients:** the area, card, path and log agree between Godot and the viewer (the agreement fixtures).
- **Simulator:** a Teleport unit and an Ethereal unit play whole games.
- Shown in the running game for approval before merging.

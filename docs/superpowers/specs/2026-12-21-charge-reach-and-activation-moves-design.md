# Charge reach from rule moves, and activation moves before the action

Issue #133: "The wave step currently happens after the unit declares its actions. It should happen right when the unit activates, so the
unit can move first and then declare actions." The same question for Teleport: a unit should be able to charge farther than its charge
distance when a rule moves it, and Teleport may come at any point of the charge move (move 8", Teleport past difficult ground, finish the
charge).

p.7 (3.6.1): "Units may only take a Charge action if at least one model is within charge distance of the target unit (including any
additional movement from special rules)."

## The two kinds of rule

| Rule | Text | When it acts | Declared first? |
| --- | --- | --- | --- |
| Wave-Step (AoF), Rapid Blink (GF 3.6), Wolfborn, Bounding | "When this unit is activated, you may move all models with this rule in it by up to D3"" | `activation-start` | No: the move comes before the action |
| Rapid Blink (GF 3.5.1) | "When this unit is activated, you may place all models … within D3"" | `activation-start` | No |
| Teleport | "Once per activation, before attacking, you may place this model anywhere fully within 3" of its position when using Advance/Charge actions, or … 6" … Rush actions" | `before-attacking`, Advance, Charge or Rush taken | Yes: it needs the action |

The two need different fixes. Moving the activation step earlier does nothing for Teleport, and counting extra reach is a poor fit for a D3 move
whose length is unknown until it's rolled.

## 1. Teleport adds to charge reach (built, 2026-12-21)

- `GfMelee.ChargeTargets` adds to each living model's charge distance the longest fixed-distance `place` row its live set holds at
  `before-attacking` with Charge taken (`ChargePlacements`): Teleport 3". It is per model ("this model"); a granted Teleport (Teleport Aura)
  reaches every model it is granted to. A rolled distance adds nothing. A unit that may not be moved (3.6.1 Immobile) adds nothing. The
  activate Ask's Charge offer (`ActivationChoices`) and `charge-target` both read it.
- Difficult ground: a placement is no move, so it lengthens the 6" cap by as much (`Cap + extra`): a 6" move in difficult ground, then the
  placement. This is an approximation; see 3.
- A placement made inside a Charge keeps no 1" separation (`GfMoves.RepositionStep.PlacementRegion(…, charging: true)`), as the charge move
  keeps none, so Teleport may land in base contact or within 1" of the target after a full charge move. It may still not overlap a model.
  Outside a Charge the 1" stays.
- Teleport partway through the charge move already worked: the move Ask offers a stop when the `before-attacking` checkpoint has something
  for the mover, the window offers Teleport, and the move goes on with what is left (`distance_used_tenths` is untouched by the placement).
  Moving 8" in the open, Teleporting over a wood and moving the last 4" never enters difficult ground, so no cap applies.
- Tests: `GfTeleportChargeTests`.

## 2. Activation moves before the action (#133, to build)

Today every action sequence opens with `activation-terrain` then the `activation-start` window (`GfMoves.Hold/Advance/Rush/Idle`,
`GfMelee.Charge`), so the activate Ask picks the unit and its action together (`ActivationOption.Id(unit, action)`) before the D3 move.

Proposal: split the activation in two only for a unit that has something at `activation-start`.

1. The activate Ask offers, for a unit with an `activation-start` reaction (`GfHooks.ReactionsAt` at that point would offer something:
   Wave-Step, Rapid Blink, Spawn, a "When this unit is activated, pick one effect" choice), one option `Activate` in place of its actions.
2. Chosen, it runs a new `activation-open` sequence: `activation-terrain`, then the `activation-start` window. The unit is the actor; nothing
   is recorded as its action yet.
3. At the window's end the team is asked the action (`ActivationChoices` read again, now from where the unit stands), and the action's
   sequence runs without its own `activation-terrain` and `activation-start` steps (they ran).
4. A unit with nothing at `activation-start` keeps today's one Ask, so most games and logs do not change.

Questions for the owner:

- **Undo.** The split adds an undo point between the move and the action. Should undoing the action return to the action Ask (keeping the
  roll and move), or all the way to activation? The issue's comment already reports an undo problem here.
- **Old logs.** An unfinished game hydrated under the new code has `activation-start` inside its action frames. The plan: a frame keeps the
  order it started with (as `GfCasting.SpendFirst` does for `targets_first`), so old frames replay unchanged.
- **Instinctive, Delayed Action, Coordinate** read or offer actions at the activate Ask. They would read the action Ask of step 3 instead.
- **Units that declare no move.** A Hold unit with Wave-Step can move D3 first and then Hold and shoot. That is what the rule text says; confirm.

Alternative, not recommended: keep the one Ask and count the D3's maximum (3", or 6" for 2D3) as charge reach. A low roll then leaves a declared
charge out of reach (p.7 "if being within charge distance becomes impossible … the unit may complete its move in any direction"). That goes
against the issue's "activate, wave step (move), declare actions, resolve".

## 3. Teleport past difficult ground in the reach check (open)

The charge move itself handles a Teleport over difficult ground correctly (above). Only the offer is approximate: `Movement.ContactInReach`
checks one path with the cap raised by the placement distance. A target 13" away behind a 2" wood is found by a path round the wood when it
fits in 15", but not by "8" in the open, 3" jump over the wood, 2" more" when the way round is longer than 15". An exact check needs a path
search with one free jump of up to 3" anywhere along it (`Tabletop.Geometry`).

Question for the owner: is the approximation good enough, or should the reach check search paths with a jump? If exact, it is a Geometry
change, verified on x64 (`ReferenceAgreementTests` and the charge-formation fingerprints drift on arm64).

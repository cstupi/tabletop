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
  placement. Replaced by the exact search of 3.
- A placement made inside a Charge keeps no 1" separation (`GfMoves.RepositionStep.PlacementRegion(…, charging: true)`), as the charge move
  keeps none, so Teleport may land in base contact or within 1" of the target after a full charge move. It may still not overlap a model.
  Outside a Charge the 1" stays.
- Teleport partway through the charge move already worked: the move Ask offers a stop when the `before-attacking` checkpoint has something
  for the mover, the window offers Teleport, and the move goes on with what is left (`distance_used_tenths` is untouched by the placement).
  Moving 8" in the open, Teleporting over a wood and moving the last 4" never enters difficult ground, so no cap applies.
- Tests: `GfTeleportChargeTests`.

## 2. Activation moves before the action (#133, built 2026-12-22)

A unit with something at `activation-start` activates first and picks its action after (`server/rules/opr/GfActivate.cs`); any other unit keeps
the one Ask, so most games and logs do not change.

1. The activate Ask offers such a unit the one option `Activate` in place of its actions (`GfActivate.Choices`), its note naming the rules:
   Wave-Step, Rapid Blink, Wolfborn, Bounding, Spawn, a "When this unit is activated, pick one effect" choice, an optional roll (Reckless
   Piercing). Delayed Action's `Delay` stands beside it; a Shaken unit is offered Idle as before.
2. Chosen, the `activate` sequence runs `activation-terrain`, the `activation-start` window, `declare-action` and `act`. Nothing is recorded as
   the unit's action before `declare-action`.
3. `declare-action` asks "Pick an action" (question `activate`, inside the frame) with the actions legal from where the unit now stands, so a
   Charge the move brought into reach is offered; it records the action. `act` runs the action's own sequence inside the frame, whose
   `activation-terrain` and `activation-start` stand aside.

The questions, settled on the defaults proposed here (the owner may still overrule them):

- **Undo.** Undoing the action returns to the action Ask, keeping the roll and the move; undoing again returns the move, then the window, then
  the activate Ask. A roll undone past is rolled anew.
- **Old logs.** An action sequence that was started without an `activate` frame round it runs its own two opening steps, as before.
- **Instinctive, Coordinate, Delayed Action.** Instinctive limits the action Ask of step 3. Coordinate's pick offers `Activate` for a unit with
  such a rule. Delay is chosen in place of activating.
- **Hold.** A unit may move by its rule and then Hold and shoot, as the rule's text says.
- An activation abandoned before its action counts as taken (recorded Idle).

The issue's comment also reports trouble with undo and with "1" spacing". `GfActivateTests` holds both under each rule set: the undo chain above,
and the 1".

The 1" and a start move (a contributor's reading, 2026-12-22, for the owner to confirm: "1" spacing is ok as long as the model doesn't end their
activation"; p.7 says "Models may never be within 1” of models from other units"): the move at the activation's start may end within 1" of another
unit when an Advance can take the unit clear again (`GfMoves.MayEndClose`). The unit then carries the condition `within 1" after its first move`,
is not offered Hold, and its Advance or Rush must end with every model over 1" away (`move_separation`; no pass within it); a Charge is free. A unit
that may only Hold keeps the 1" on the start move itself, and so does a placement with no way back. The clients draw the "Too close" mark on that
Advance only once the server has refused it: they leave a unit that starts within the 1" to the server.

Alternative, not recommended: keep the one Ask and count the D3's maximum (3", or 6" for 2D3) as charge reach. A low roll then leaves a declared
charge out of reach (p.7 "if being within charge distance becomes impossible … the unit may complete its move in any direction"). That goes
against the issue's "activate, wave step (move), declare actions, resolve".

## 3. Teleport past difficult ground in the reach check (built 2026-12-22)

The reach is exact: `Movement.ContactInReach(…, jump)` looks for a path of at most the charge distance broken once by a placement of up to 3",
which counts toward neither the distance nor the difficult cap and goes over whatever stands between (`JumpReach`, `docs/design/geometry/movement.md`).
A target behind a wood with no way round is offered when "8" in the open, 3" over the wood, the rest" reaches it. This replaces the cap raised by
the placement distance. `ContactReachJumpTests` holds it to a plain search over random tables; with no placement every answer is what it was.

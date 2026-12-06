# Pooled wound allocation

Grimdark Future 3.6.1 and 3.5.1, Age of Fantasy 3.6.1: one engine path.

## Ruling (owner, 2026-12-05)

The defender assigns wounds exactly as the rules require, but once for a whole shooting and once per melee strike step, after every
weapon group has rolled to hit and to block, not once per weapon group. This departs from p.8's literal sequence ("has to be followed
separately for each weapon group: … 4. Remove Casualties"), keeping its "all weapons are fired simultaneously".

The card is `remove_casualties`: the defender picks which models die, and which models take wounds when a wound does not kill (Tough),
bound by p.15's order (non-Tough first, the Tough model with most wounds until killed, a Tough model in a non-Tough unit last, Heroes
last). Each Deadly wound is one pick: the picked model takes X wounds, or as many as it has left, and the excess is lost, never carried
to another model (p.14 Deadly: "these wounds don't carry over to other models if the original target is killed"). Deadly wounds come
first in the card (p.14: "Hits from Deadly must be resolved first"), then ordinary wounds, which carry over model to model (p.8).

## Settled gaps

- Order: Takedown, Deadly, the rest (`GfGroups`). Takedown wounds go on the model their group picked, with no Ask, before the card
  (p.15 Takedown: "resolved as if it was a unit of [1]"; excess is lost). A Takedown model another Takedown group already killed takes
  nothing more.
- Rolls to ignore wounds (Regeneration and its kind) are rolled after the pick, per model and per attack. A wound whose weapon ignores
  Regeneration (Rending, Bane, Unstoppable) rolls none; another weapon's wounds on the same model roll.
- Two targets get one pooled step each, in the order their groups were declared.
- Protection Feat's `use_rule` is asked once per pooled step.
- Melee: every group of the striking unit rolls, with no early stop; one pick per strike step. Counter and Unwieldy strike steps are
  pools of their own.
- Unchanged, each dealing its own wounds: spells, a rule's hits and wounds (Retaliate, Deathstrike, Ravage, Crossing Attack, Strafing),
  Impact, dangerous terrain, Hazardous self wounds, No Retreat.
- The card is asked once. A model left with exactly one eligible choice is filled without asking, then the card offers the models
  eligible after it; picks the answer cannot place (a full model, a model out of p.15's order, an under-count) are laid by p.15's order
  on the first eligible model, without a second Ask. When laying every wound in p.15's order kills the whole unit and no wound rolls to
  ignore, nothing is asked (owner ruling 2026-11-09).

## Wire

`Allocation.Batches` (`WoundBatch(Label, Amount, Multiplier, CarriesOver)`), set only on a pooled card: the asked picks by kind, Deadly
first, each Deadly multiplier its own batch, the ordinary wounds one batch; `Amount` counts picks (unmultiplied wounds) and the Ask's
`Amount` is their sum. The answer stays `Allocated`: per model, in the order it names them, a count of picks taken from the batches in
order; a Deadly pick costs X of the model's room (at least one), an ordinary pick one. A null `Batches` is the per-frame card every other
deal-wounds asks.

## Log

The pooled `deal-wounds` frame is pushed by `fire-groups` (parent `shooting`) or a melee strike step (parent `melee`), after its last
group and before the attack's once grants are released. Its `assign` writes `took_`, `killed_`, `ignored_`, `wounds_dealt`,
`wounds_total` as before, plus `wound_multiplier_<attack frame>` for each Deadly attack, `ignore_<roll index>_<attack frame>` naming
the attack each ignore roll belongs to, and `dealt_<attack frame>_<model>`, the wounds each attack landed on each model. The attack-sequence's `resolve-hits` pushes no `deal-wounds` of its own.

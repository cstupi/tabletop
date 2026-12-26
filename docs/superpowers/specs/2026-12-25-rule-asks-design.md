# A rule's use on the card: #151, #158, #163

Both clients, every rule set. The decisions are the owner's on issue #151.

## A unit's only rule opens at once

When one rule is on offer at a point, its own step opens without "use it?" first; with more than one, the list comes first
(`2026-12-07-expanding-choice-design.md`).

| Rule | First Ask |
| --- | --- |
| A move at activation (Wave-Step, Rapid Blink) | the D3 is rolled, then the drag |
| Another rule's move (Hit & Run, a move after melee or shooting) | the drag |
| Pick one effect (Vinci Tech, Versatile Attack) | the effects |
| A Buff, Mark, Debuff or Mend | the target pick |
| Spells | the spell list |

A rule used once per game and a rule that rolls before its pick keep the Use step. Skipping a rule opened this way is not a use of it, and it is not
offered again at that point.

A move commanded by a spell or a rule (Mind Control) reads the same way.

## The card

- `Ask.Rule` names the rule or spell. It is the card's title with the unit beside it; the prompt follows without the name ("Rolled 3, move up to 2\""), then
  the rule's full text.
- A move's buttons are the rule's name and "Skip" with the rule's name. The button over the unit reads the rule's name too. A unit's own move keeps its
  action as the title, Commit and Pass.

## An embarked unit

A unit inside a Transport is offered its choices at activation (Vinci Tech), and the closest target is measured from the Transport. A rule that moves its
models is not offered until they are on the table.

## A charge whose target is destroyed

3.6.1 p.7: "if being within charge distance becomes impossible (due to killed models, special rules, etc.), then the unit may complete its move in any
direction and ends its activation." The move Ask says "Blue unit 1 is destroyed. Move up to 12\" in any direction, or end the charge", names nothing to make
contact with, and its Pass reads **End charge**. Ending it ends the activation: no spell list follows, as the move offered the stop to cast.

The header keeps "Charge move" as the current step while a stop or a cast splits the move.

## Where it lives

- Engine: `Reaction.Direct`, `Windows.Run`, `Windows.Skips`, `StepContext.Ask(rule:)`. Rules: `GfHooks.ReactionsAt`, `GfPick.OpensDirectly`,
  `GfMoves.MoveStep`.
- Godot: `DecisionCard.Head`, `DecisionCard.TargetGone`, `CardActions.Of`, `UnitActionsView`, `HeaderView.Outline`. Viewer: `decisionCard.ts`,
  `cardActions.ts` (`commitWord`, `passWord`), `unitActionsView.ts`, `headerView.ts`.
- Tests: `GfDirectOffersTests`, `GfChargeTargetKilledTests`, `DecisionCardTests`, `HeaderViewTests` and the viewer's same cases.

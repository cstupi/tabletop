# Expanding choice cards: Cast which spell?, Before attacking

Both clients, every rule set. Follows PR #87 (a spell's and a Buff's, Mark's or Debuff's text and range on its target pick).
A team with one offer sees no list: `2026-12-25-rule-asks-design.md`.

## Ruling (owner, 2026-12-07)

The pick-spell card and the before-attacking card read as one card that expands, not as tiles with hover tooltips ("hover makes it look
like it's not part of the UI"). The list shows every option; a click opens one in the card, as the target pick shows a spell, with the
other options kept down the card's side so the player can switch or come back. The owner picked the local expand: opening, switching and
going back send nothing; a confirm sends the choice.

## The card

- **List.** One row per option of the Ask: its name, its range ("18\"") and, for a spell, its casting value ("cast 2"), and its key cap.
  When the options come from more than one model, each row names its model under the name. Pass stays at the foot. The pointer on a row
  lights its pieces and draws its range ring on the table.
- **Expanded.** A click or the row's key opens it: the side list (heading "Spells" or "Options") with the open row lit, and beside it the
  option's name, pills (casting value, "range 18\"") and its rule text. The ring stays on the table. The foot is the primary (**Cast** for a
  spell, **Use** for a window option; Enter), the way back (**All spells**, **All options**; Esc), then Pass. Keys keep their sequence: the
  options 1 to N, then the foot.
- A key or a click on another side row switches to it at once. Esc on the list is the game menu's, as before.
- An option with nothing to look over is chosen on its click, as a tile was: a window option with no rule text ("Cast a spell"). A spell
  always expands, so its range shows even before the rule texts have loaded.
- Which Asks expand: the pick-spell Ask (`cast`) always; a window's Ask (`react`) when one of its options has rule text. Every other
  options Ask keeps its tiles, and so does a window drawn before the rule texts land (drawn again with them, as PR #87's tooltips were).
- After the primary the server's next Ask follows unchanged (for a spell, the target pick with its ring and text).

## Wire

`AskOption.Range` (`TargetRange?`, the record PR #87 added for `PieceSelection.Range`): on a spell option of `cast`, the spell's printed
`targeting.range` from its caster model (`GfCasting.SpellOptions`); on a Buff, Mark or Debuff option of `react`, the entry's range from the
carrying model (`GfHooks.ReactionsAt` → `Reaction.Range` → `Windows.Run`). Null for a spell that targets nothing and for every other
option. A Spell Conduit is picked after the spell, so a cast option's ring is always the caster's.

`Reaction` (engine) gains the optional `Range`; it names no rule. Nothing else on the wire changes; answers are the same `Chosen`.

## Where it lives

- Godot: `ExpandingChoice` and `ExpandRow` (`client/src/Core/`), the card in `DecisionBox.Expanding.cs`, its actions in
  `CardActions.Expanded`; the ring is `RangeRingNode.Preview`, fed by `DecisionBox.RangePreviewed` and drawn as the target layer.
- Viewer: `expandingChoice.ts`, `DecisionBox.#renderExpanding` and the `expanding` control, `cardActions.expandedActions`; the ring is
  `DecisionPanel.preview`, read by `PlayPage`'s target layer.

## Tests

- Server: `TargetRangeAskTests` (each cast option's range, under 3.5.1 and 3.6; a Buff's react option's range).
- Godot core: `ExpandingChoiceTests`. Viewer: `expandingChoice.test.ts` (the same cases), `decisionBox.test.ts` (list, expand, switch, Esc,
  Enter, the ring's preview, Use, an option chosen at once, the window drawn again with its texts). The calls agreement replays a choice
  on an expanding card as the player makes it: the row then the primary, a key then Enter.

# Summary log ledger

The play log's summary (Detailed off) draws each volley as a ledger, names the unit on every loss line and drops the round and
team from a block's header. The detailed log is unchanged. It replaces the summary's `{unit} → {target}  H: n  W: n` lines
(combat-log spec → The log's text). Owner's choice, 2026-12-19, from the mock-ups at
https://claude.ai/artifact/XPXxLjqyVNkqGNcKuZux2V (board F).

## What it shows

```
Round 1
Red unit 1 · Hold → shoots Blue unit 2     Hits  Blocks  Wounds
  Sniper Rifle · Takedown                     2       0       2
  Lascannon · Deadly(3)                       2       1       3
  Total                                       4       1       5
  Blue unit 2 lose 4 models · 1 of 5 left
Looters · Charge → Berserkers · moved 3"   Hits  Blocks  Wounds
  Strike                                      1       0       1
  Berserkers lose 1 model · 15 of 20 left
  Berserkers · strike back
    Dual Hand Weapons                         1       0       1
    Heavy Dual Hand Weapons                   1       0       1
    Total                                     2       0       2
  Looters lose 2 models · 1 of 3 left
  Looters, Berserkers · Fatigued
```

- **Header.** `{Unit} · {Action}[ → {verb }{targets}][ · moved {d}"]` (`ActivationBlock.Summary`): the `Round N` line and the
  header's team colour give the round and team. `Round N` draws in the accent colour. The detailed log, the replay caption and
  `Undone to:` keep `R{round} · {Team} · …`.
- **Column heads.** `Hits`, `Blocks`, `Wounds`, each after a tab on the header of an activation that holds an attack (owner,
  2026-12-19: "tables should show hits blocks wounds to be more explicit"; a head line per volley was too noisy, one on the round
  line scrolled away).
- **Volley.** A unit's attacks at the same targets, one after another (each weapon is an attack frame), with the rolls per wound
  of any of them, are one paragraph of rows. The block's header says who attacks whom, so the rows of the block's own unit stand
  bare under it (owner: "we just need to show A attack profile then B profile"). A head line comes only where the header does not
  say it: `→ {targets}` when the block's unit attacks more than one set of targets, `{unit} · strike back` for a melee attack by
  another unit, else `{unit} → {targets}[ (Rule)]`; the rows are indented under a head line.
- **Row.** One per block: `{weapons} · {profile}[ · {granted modifiers}][ · cover]`. The profile is the weapons' special rules as
  the army lists them (`AP(1), Rending`; `AttackTag.Profile`); hits a rule dealt name the rule and the block's own modifiers
  (`Heavy Impact · AP(1)`). A modifier a rule granted (`RollModifier.Via`: `Rending AP(+4)` on a 6) makes its block a row of its
  own. Blocks of the same weapon and profile are one row, their numbers summed (two Sniper Rifles); each other weapon has its own
  row, like profile or not (owner: two weapons in one row were "not clear on which is which"). Hits: the block's dice. Block: its successes. Wnds: its failures and the extra wounds its faces set off, times the
  attack's wound multiplier. An attack no block followed reads its hits alone.
- **Wounds ignored.** A roll per wound is a row, `Regeneration 5+: rolled 6 2, 1 ignored`, with `-1` under Wnds.
- **Total.** When the ledger has more than one row: the columns summed, the wounds less those ignored.
- **Losses.** `{Unit}: N models wounded` and `{Unit} lose N models · {left} of {size} left`, a line per unit (`CombatLog.Standing`:
  the unit's models less those gone to the shelf and not back, as of that event; an undo drops later moves). Models a step brings back and wounds it takes off read `{Unit}: N models restored` and `{Unit}: N wounds healed`. Both logs' change
  lines, a test's consequence and a block's chain read so.
- **A condition several units take.** Within one activation, change lines that set the same condition (`{unit} · Fatigued` after
  each side of a melee) read once, where the last stood: `Looters, Berserkers · Fatigued`. Summary only.

## Text and drawing

`LogSheet` writes a ledger line as its label, then a tab before each of its three cells, so a copy pastes into columns. No rule is
named: the words are the army's and the records'.

- Godot: `CombatLogPanel` sets `RichTextLabel.TabStops` (each a distance from the one before) to three columns as wide as the
  widest head plus `Space.M`, ending at the text's right edge. A label too wide for the first stop, measured in the panel's font,
  is drawn over its cells (`LogBbcode.Of`'s `fits`); the copied sheet is unchanged.
- Browser: `CombatLogPanel.svelte` draws a line with tabs as an inline flex row, the label filling and each cell right-aligned in
  a fixed column; the tabs stay in the text.

## Colour

Owner, 2026-12-19: units read in their team's colour and the text has the mock-up's contrast. `LogInk.Of(paragraph, line, units)` gives
the runs of a summary line that are not plain text; it reads the line and changes none of it.

- A unit's name: its team's colour, wherever it stands (`Names.UnitTeams`; a name two teams share stays plain).
- Muted (`DimText`): a block header's other words, a row's profile after its weapons, `Total`, a roll per wound's row, a zero under
  Wnds, `· strike back`, `· 7 of 10 left`, the column heads.
- `passed` in the success colour, `failed` in the failure colour and what it led to as a warning; a modifier a rule granted
  (`Rending AP(+4)`) as a warning; `Round N` in the accent.
- A struck or faded paragraph keeps its one colour. The detailed log is as before: a block's header in its team's colour.

Godot draws the runs as `[color]` inside the paragraph's link (`LogBbcode.Of`'s `ink`). The browser panel does not draw them yet.

## Not in this change

The setup lines (roll-off, one line per deployment) and the wording of tests (`Morale Quality 4+: rolled 5, passed`) are as before.

## Activations apart, and who tests

- An empty line follows each activation (a depth-0 block) when anything follows it, so one activation reads as one group. `Round N` stays
  on the line above its first activation. The empty line is the first line of the next paragraph, so a copy keeps it.
- A test whose frame gives a reason (`SequenceContext.Action` of the morale test: `melee`, `wounds`) is two lines: `{Unit} lose melee`
  (`{Unit} at half strength` for `wounds`), then the roll indented under it, what it led to without the unit's name again:
  `Morale Quality 5+: rolled 3, failed → Fled!`. A test with no such reason (a spell's) keeps its one line.

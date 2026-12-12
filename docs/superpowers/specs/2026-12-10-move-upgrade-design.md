# Move an upgrade to another model

Web app and management. Every rule set. Issue #103.

## Problem

Army Forge's export says which options a unit took, never which model took them. `ArmyForgeModels` places each option on "the model
least changed so far, the last of those", so a banner, a sergeant and two special weapons land on four models. That guess is often not
the player's miniatures. Dark Elves (AoF 3.6.1) Witches with "Replace one Dual Toxin Daggers: Spiked Catchpole" and the Command Group's
Sergeant import with the catchpole on model 5 and the Sergeant on model 4. The player's sergeant holds the catchpole, which the rules
allow, and nothing on the army page can say so. Which model holds an upgrade matters in play: casualties, a rule's carrier.

## Ruling (owner, 2026-12-10)

The player moves an upgrade from one model to another on the web army page after import. The import's guess stays as it is (changing it
would only trade one guess for another).

## What moves

An **upgrade** is one selection instance's gains on one model: the weapons, upgrade items and rules one option of one `selectedUpgrades`
entry gave that model, and for a "replace" the book lines it took. Moving it from model A to model B:

- **upgrade / attachment:** its lines leave A for B.
- **replace:** its lines leave A for B, and B gives the lines it took (weapon or item, by the import's `Target` reading) back to A.
- Weapon rows move as rows (their stats and weapon rules as imported) and keep their place in their slot's order.
- A's and B's derived content is **rebuilt, never patched**: from each slot's held lines, the import's own code writes again its
  `slot_property` rows (`ArmyForgeImport.Stacked`: ratings add, an unrated rule once), its `ArmyBookAdditions` weapons (Takedown Shot or
  Strike, with the range of the model's longest gun now) and its name (the import's upgrade-item naming rule, number kept). A→B→A gives
  back the imported army exactly.
- A rule that ends up on every model after a move stays on the slots. Nothing is promoted to, or taken from, `unit_property`.
- **Mounts** (an upgrade publishing `bases`): the upgrade takes the base the import gave with it to B, and A gets the entry's base back
  (`Body(e.Bases)`), with the height and `Vehicle` the import derives from each. A slot whose base or height the player changed keeps it.
- The mesh stays on its slot: a mesh is a miniature, and the player picks it again if the miniature changed.

## What never moves (written unmovable at import)

- A selection whose gains reached every model ("all", a replace with no count, "exactly" the unit's size).
- An upgrade any of whose rules or item-content rules landed on `unit_property`: its weapon must not leave its rule on the unit.
- A split replace: when no one model held every target, the targets came from several models and the gains went to several
  (`ArmyForgeModels`, the `split` branch). It is not one model's.
- An upgrade carrying Spawn, Split or Reinforcement (its reserve unit is built from its carrier: `ArmyBookReserves`), and every upgrade of
  a reserve unit (`Unit.Reserve`).
- An upgrade a later selection depends on: one whose gained weapon a later replace took or a later attachment attached to. The later
  upgrade may still move when its own rules allow.
- Units placed by `Deal` / `DealRules` (no replayable selections) write no upgrades. Armies imported before the migration have none.
  Neither shows a move control. Re-import makes a new army (`reimport`), so it starts again from the import's guess, as meshes do.

## Who may take it (server-checked)

B may take a movable upgrade when every one holds:

1. B is another slot of the same unit and the same Army Forge entry (a combined unit's partner and a joined hero are other entries).
2. B holds no other upgrade of the same section, unless the section lets one model take several. "Upgrade up to three models with one
   each" gives a model one of Sergeant, Musician or Banner. Upgrades of different sections stack: the catchpole and the Sergeant.
3. For a replace: B holds every line it took (name and copies), each a book line no upgrade gave, or a line an upgrade that cannot
   move gave B when A holds that upgrade too (issue #107: Snake Sisters take every Blood Glaive for a Seeker Bow and Strike, then one
   Seeker Bow for a Splinter-Barb Bow; the Splinter-Barb Bow moves to another sister, whose Seeker Bow goes back to A as A's own copy of
   the first upgrade's).
4. For an attachment: B holds its target weapon and fewer of the attachment than of that weapon.

A Reinforcement copy (`Army.CopiedBy`) is never moved itself: a move on its original makes the same move on it, slot for slot by ordinal.
The import writes the copy's upgrade rows and line origins as it writes the original's.

## Storage (migration `042_slot_upgrade.sql`; `docs/schema.md` follows)

- `weapon.ordinal`, `slot_property.ordinal` (int, backfilled from today's `ctid` order). `ArmyRepository.Get` orders by them: its `ctid`
  order holds only while those rows are never updated, and a move updates them.
- `model_slot.recipe jsonb null` (`ArmyUpgrades.SlotRecipe`): the slot's Army Forge entry and naming section, the body its entry stands
  on without a mount, its parts (each loadout copy and slot rule in placement order: the upgrade that gave it, the line's name, an item's
  name and mount, its rules, its weapons as imported) and the upgrades it holds (section uid and label, option label, variant, a
  replace's takes, an attachment's targets, what it gave, movable, whether its section lets one model take several). Built as tables at
  first (`slot_upgrade`, `slot_line`); a recipe is only ever read and written whole with its slot, so it is one column. A mount's base is
  in its part: the player-changed check compares the slot's base and height with it (and with the entry's body).

`ArmyForgeModels.Selection` parses the section's `uid` and `label` and the option's `label`; `FromSelections` tracks which selection gave
each held entry and returns, per model, its upgrades, their lines, takes, dependencies and movability, which the import writes.
`Tabletop.Content` does not change: `ModelSlot` and the snapshot keep their shape, and a game's frozen army is never touched.

## API

`POST /v1/armies/{id}/upgrades/{upgradeId}/move` `{ "toSlotId": "…" }`, owner-scoped (another owner's army or an unknown upgrade 404).
One transaction with the army row locked (`select … for update`), so two moves never interleave. A breach is 422 with one sentence
("Witches 4 already has a Command Group upgrade"). The legality and the rebuild are one pure class (`ArmyUpgradeMoves`), used by the SQL
repository and the in-memory fake alike.

The import, `GET`, `PATCH` and the move answer an `ArmyView`: the `Army` plus `upgrades`,
`[{ id, slotId, section, label, moveTo: [{ slotId, refused: string | null }] }]` (an unmovable upgrade has an empty `moveTo`).
`label` is the option's label, unless a later replace took some of the upgrade's gains from its model: then the Army Forge labels of
the gains it still holds there ("Strike (A1)" where a Splinter-Barb Bow replaced the Seeker Bow of "Seeker Bow, Strike", issue #106).
`web/src/lib/api/types.ts` follows.

## Web army page

- Each per-model and single-model row draws a chip per entry of `upgrades` on its slot; the slot's other marks (`slotMarks`) stay plain
  text. A group row (`Witches ×3`) draws none: its **per model** rows do.
- A chip of a movable upgrade carries a move button ("Move Sergeant", icon `move`, added to `icons.ts`), the summary of the page's `Menu`:
  "Move Sergeant to", one row per other model of the unit with its marks, the `moveTo` slots with no `refused` enabled, the rest disabled
  with `refused` shown under the name. A pick sends the move; the status reads "Moved Sergeant to Witches 5".
- After a move the groups are computed again (`slotGroups`): a model that came to match a group joins it.
- Keyboard: the summary is a tab stop; `Menu` gains Up, Down, Home and End over its enabled rows, Enter picks, Esc closes.

## Tests

- Management, `ArmyForgeModelsTests`: the upgrades `Place` records (Witches catchpole and Sergeant; a replace's takes; a mount; a split
  replace, an "all" selection and a unit-level rule unmovable; a dependency; `Deal` and `DealRules` record none).
- `ArmyUpgradeMoveTests`: the catchpole to the sergeant; A→B→A gives the imported army; weapon and rule order after a move; a Command
  Group upgrade refused on a model holding one; a replace refused on a model without the line; an attachment's target; a dependency
  refused; Spawn and a reserve refused; a Reinforcement copy moved with its original; a combined partner and a joined hero refused; a
  stacked rating and an unrated rule rebuilt; Takedown's range after a gun moves; a mount's base moved and a player's base kept; slot
  names; two concurrent moves; another owner 404; an army from before the migration shows no upgrades.
- `RepositoryContract` (the move, fake and SQL), `MigrationTests` (042 and its backfill), the `ArmyView` shape of import, `GET`, `PATCH`.
- Web: `cards.test.ts` (chips from `upgrades`, groups after a move), `moves.test.ts` (the request, the menu's rows and refusals),
  `menu.test.ts` (the arrow keys).

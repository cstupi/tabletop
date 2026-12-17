# Terrain standing: cover, difficult and dangerous over a unit

Issue #111: "Put icon over unit indicating it is (or would be if placing) in difficult, cover etc with an icon over the head of the unit."
Mockup: the "Terrain standing icons" design canvas (four artboards: table, move, deploy, browser viewer).

## Owner's rulings (2026-12-16)

- The effects shown are cover, difficult and dangerous. Steep is left out: it acts only on a model entering it.
- Over the table the terrain icons show only over the selected or hovered unit, to keep the table quiet. The cover shield, which showed over
  every unit in cover, waits for focus too. A unit's other icons (activated, conditions) are unchanged.
- While a player places a unit (a move Ask's ghosts or a deployment's), it must be explicit whether the unit would stand in special terrain:
  the preview always shows, whatever is focused, in icons and words, and says what the unit would leave as well as what it would gain.
- Deployment previews as moves do.
- The browser viewer gets the same rows and preview.

## What the server sends

The rules decide every effect; the clients only measure their ghosts against what the server sent, as the objective preview does.

### Where each unit stands now: `ModelFacts.Standing`

`IGameRules.TerrainStanding(state)`: per unit with a living model on the table, the terrain effects that apply where it stands, as declaration
names (`BuiltinTerrain.DeclarationNames`): `cover`, `difficult`, `dangerous`, in that order. A unit with none is left out. It rides in
`ModelFacts.Standing` and goes out when it changes, as every fact does. `ModelFacts.InCover` stays for the unit card and older clients.

Grimdark Future and Age of Fantasy (`GfStanding`):

- `cover`: `IGameRules.InCover`'s reading, p.11 / 3.6.0 p.12's terrain half (a majority of living models fully inside cover terrain; a
  single-model unit's base centre). The Banner of Eternal Flame keeps cover.
- `difficult`: a living model's base touches a Difficult volume (`GfMoves.StandsIn`, as the charge offer holds a unit standing in it to 6"), or
  the unit counts as in difficult terrain (a count_as_terrain row, the move step's cap); never for a unit that ignores difficult terrain
  (Aircraft, Flying, Strider, the banner).
- `dangerous`: a living model's base centre is inside a Dangerous volume, or the unit counts as in dangerous terrain, so it would test when
  activated (p.11's "is activated in it", `GfMoves.StandingInDangerous` with no Rush or Charge); never for a unit that ignores dangerous terrain
  (Aircraft, Flying, the banner).

### Where it would stand: `StandingTerms`

`StandingTerms(CoverVolumeIds, CoverWholeBase, CoverNeeded, DifficultVolumeIds, DangerousVolumeIds)` is the test above in geometry, for one
unit, so a client can apply it to ghosts:

- cover: the unit's models whose base is in one of `CoverVolumeIds` (fully inside when `CoverWholeBase`, `Cover`'s
  `Containment.VolumesFullyContaining`; else its base centre, `Containment.VolumesContaining`) number at least `CoverNeeded` (more than half the
  living models). Empty ids: never in cover.
- difficult: any model's base touching one of `DifficultVolumeIds` (`Movement.VolumesOnPath` along a path of no length, `GfMoves.StandsIn`).
  Empty for a unit that ignores it.
- dangerous: any model's base centre in one of `DangerousVolumeIds`. Empty for a unit that ignores it.

It rides on:

- `MoveRegion.Standing`: the move step's region (Advance, Rush, Charge), a rule's `reposition` move. A forced move another team makes carries none.
- `PieceSelection.Standing`, keyed by unit, on the deploy picks (`deploy`, `deploy_scouts`): each eligible unit's terms.

A count_as_terrain effect (a rule that makes a unit count as in difficult terrain wherever it stands) is in the fact, not the terms: the preview
measures ground only.

## What the clients draw

### Over the table (Godot `UnitMarkers`, viewer `unitMarkers.ts`)

The row over a focused unit (selected or hovered) adds one badge per `Standing` effect after activated, in `TerrainEffects` order. An unfocused
unit shows none. From a server that sends no `Standing`, `InCover` stands for `cover`.

A badge is the effect's icon in dark ink on a solid fill with a dark edge and a soft shadow, so it reads over any terrain, zone or model. The fills
are colour-blind safe (Okabe–Ito) and differ from the terrain tints for now: sky blue `#56B4E9` cover, yellow `#F0E442` difficult, vermillion
`#D55E00` dangerous (`UnitMarkers.IconColour`, viewer `iconColour`). They stay apart under red-green and blue-yellow colour blindness, where
`TerrainEffects`' green, yellow and orange collapse into one olive. The terrain tints move to the same palette in their own change.

Where the row stands (owner's ruling, 2026-12-16, to keep the table clear for fine placement):

- Godot: beside the hovered unit's name, on its first line, scaled so the row is as tall as the name's text (`UnitMarkers.BesideName`); a focused
  unit with no name shown (selected, not hovered) keeps the row over the unit at the same size.
- Viewer: above the name label, 18 px icons.

### The placement preview (`StandingPreview`, Core and viewer)

`StandingPreview.Of(terms, unitModels, now)`: `unitModels` is every living model of the unit where it would stand (a ghost where it is drawn, the
rest where they stand), `now` the unit's current `Standing` (none for a deployment). It returns:

- `Effects`: each effect the ghosts reach, with the cover count (`3 of 5`, `needs 3`) when cover is tested;
- `Left`: each effect in `now` the ghosts do not reach ("Leaves cover");
- `Short`: cover tested and not reached with some models inside ("Not in cover · 2 of 5, needs 3");
- `Open`: none of the above ("Open ground").

Drawn twice, always while the ghosts are down:

- over the ghosts' centroid on the table, a badge per effect they would stand in, the same badges as over a unit, and nothing when they would
  stand in none (owner's ruling, 2026-12-16: icons only, the words on the card); it is never decluttered away;
- on the decision card under the gate, "Where it ends" / "Where it lands" with one line per chip: the word and the server's sentence for the
  declaration (`Session.TerrainRules`), the cover line with its count, what it would leave, cover short of its count, and open ground.

It informs and never holds the commit.

## Tests

- Server: `GfStandingTests`, paired 3.5.1 / 3.6: each fact, ignoring units, a single-model unit's cover, the terms on the move region and the
  deploy pick, a `ModelFacts` change after a move.
- Client: `UnitMarkersTests` (focus only, the badge fills, the row beside the name), `StandingPreviewTests` (cover count, short, left, open, whole base against centre).
- Viewer: `standingPreview.test.ts`, its port, and the row in the board's drawing.

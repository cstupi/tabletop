# Terrain with levels implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:executing-plans, task by task within your track. Steps use checkbox (`- [ ]`) syntax.

**Goal:** units move, stand and shoot on, under and inside multi-level terrain, and players place a two-storey ruin and ten ork kit pieces.

**Architecture:** a level-aware path search sits beside the flat one in `Tabletop.Geometry` and runs only where a raised floor or wall is in reach. The
built-in catalog gains entries of several volumes. The meshes are procedural, like the rest.

**Tech stack:** C# / .NET 10, xUnit, Godot 4.7 client, Svelte/TS viewer over the WebAssembly geometry, vitest.

**Spec:** `docs/superpowers/specs/2026-12-29-terrain-with-levels-design.md`. Read it whole first.

## Tracks

| Track | Branch (from `terrain-with-levels`) | Owns |
| --- | --- | --- |
| L Levels | `terrain-levels-move` | `libs/Tabletop.Geometry*`, `libs/Tabletop.Protocol`, `server/rules`, `server/engine/Interpreter`, `ai`, `sim`, both clients' play and drag code |
| C Catalog | `terrain-levels-catalog` | `libs/Tabletop.Content`, `DraftLimits`, management layouts, both clients' setup lists, cards and limits, `MeshLoader` fitting |
| M Meshes | `terrain-levels-meshes` | `scripts/TerrainMeshes`, the `.glb` files, the new catalog entries |

L, C and M1–M2 run at once. M3 starts when C is merged. J runs when all three are. A track that needs a change in another's files reports it instead.

## Global constraints

- Climb step 3", from the rule set; geometry names no rule. Deck joint 0.25". Dragged-deck overlap 0.5". Deck 0.25" thick, top at 3".
- 32 volumes a piece, 128 pieces a table. 50 000 triangles and 3 MB a mesh, 60 MiB together.
- One world unit is one inch; table frame, Z up. *Raised* means a Solid whose `Volume.Bottom` is above 0.
- On a table with no raised Solid and no impassable volume above the ground, the flat search runs unchanged and gives the same results.
- 3.6 first in every rules test, then 3.5.1 and Age of Fantasy through `Editions`.
- TDD. New files under 500 lines. C# only. No page citations or filler in player-visible text.
- Godot runs on Xvfb on an unused display with `WAYLAND_DISPLAY` unset, never `:0`. At most two Blender or Godot processes.
- Commit per task on the track's branch. Never push. Update the module's `AGENTS.md` with the task that changes it.

## Review focus

1. A unit starts under a deck and is ordered onto it: the path goes out over an edge and its length counts (L2).
2. A game saved before this change, with a model resting on a sliver of a hill: it may still move (L3).
3. An undo or a replay of a move that ended on a deck: the model returns to its own level (L4).
4. An asset the player uploaded with a raised floor: it gets the same movement as a built-in (L2).
5. A deck turned 30° beside another: the joint rule and the overlap allowance hold for turned rects (L1, L5).

---

## Track L

### Task L1: levels in geometry

**Files:** create `libs/Tabletop.Geometry/Levels.cs`; test `tests/Tabletop.Geometry.Tests/LevelsTests.cs`.

**Produces:**
- `bool WorldVolume.IsRaised()`
- `static class Levels`: `const double Joint = 0.25`; `bool Supported(PlacedModel at, IReadOnlyList<WorldVolume> volumes)`; `bool Apply(PlacedModel start, double reach,
  IReadOnlyList<WorldVolume> surfaces, IReadOnlyList<WorldVolume> impassable)`
- `sealed record Climb(double Step, double? To = null)`: the step limit and the level asked for at the destination.

- [ ] Failing tests on a 7 × 3.5 deck at 2.75–3: `Supported` is true for a 1.26" base wholly on it, false hanging 0.1" off, true across a 0.2" gap to a second
  deck, false across 0.3", true on the table and for any overlap with a Solid from 0. The same pairs turned 30°. `Apply` is false for a hill, a tower and a wood; true
  for a deck in reach and for an impassable volume with `Bottom` 2.5.
- [ ] Implement. `Supported`: the base outline, less the union of same-height raised tops each grown by half of `Joint`, is empty.
- [ ] Pass, commit.

### Task L2: the level-aware search

**Files:** create `libs/Tabletop.Geometry/LevelSpace.cs`, `LevelSpace.Search.cs`; modify `Movement.cs`, `MoveReach.cs` (split what passes 500 lines);
test `tests/Tabletop.Geometry.Tests/LevelPathTests.cs`.

**Consumes:** L1. **Produces:** `Climb? climb = null` as the last parameter of `Movement.Check`, `Movement.Region`, `Movement.ContactInReach` and `MoveReach.Build`; `double Level` on
`MoveCheck` and `MovePath` (the height the path ends at); `IReadOnlyList<double> MoveReach.LevelsAt(Point2)`. With `climb` null, or `Levels.Apply` false, today's code runs.

The search:

- A state is a point and a level. The ground level is the table and every Solid from 0, its height there `Collision.Rest` over those alone. Each set of raised tops
  at one height, joined within `Joint`, is a level whose domain is base centres on it.
- Each obstacle blocks only on levels where the model's interval there meets the obstacle's `[Bottom, Top]`. A raised Solid is itself an obstacle on a level where the
  model does not fit beneath it. An impassable top is never a level.
- Levels join where the base centre is on a raised outline and the heights differ by at most `Step`. Crossing costs nothing; length is measured in plan.
- On the ground level, a Solid whose top is over `Step` above the height beside it is a wall, unless the model starts on it.
- Nodes: today's ring corners per level, and points every 0.25" along each raised outline in reach, as joins between levels. A straight segment may change level at
  each outline it crosses. A\* and Dijkstra as in `MoveSpace.Search.cs`.
- Other units: one perimeter per distinct resting height (bases within 0.5" of height share one).
- Difficult, dangerous, steep and unstable volumes count where the interval on that level meets theirs, ends included.
- A destination is legal when `Levels.Supported` there. `Climb.To` picks the level nearest it; null takes the shortest path to any.

- [ ] Failing tests, exact lengths within 0.05":
  - `Walks_under_a_deck`: ground to ground straight beneath, level 0, straight length.
  - `Climbs_over_the_edge`: ground to deck, level 3, straight length.
  - `From_under_to_on_top_goes_out_and_back`: under the middle of a 7 × 7 deck to on top of the same point, 7.0".
  - `A_step_over_three_inches_is_no_way`: a 3" deck reached, a 3.1" one not.
  - `Two_steps_reach_the_tower_top`: lower deck 4.5 × 6.5 at 3", upper 4.5 × 4.5 at 6", from the front; not from the back.
  - `A_wall_overhead_does_not_block`: an impassable 3–6 volume over the path. `Through_a_doorway_not_the_wall`: a 2" gap with a lintel from 2.5".
  - `A_tall_model_goes_round`: a body 2.8" tall round the deck, one 2.7" under it.
  - `Models_block_on_their_own_level_only`, and a unit with bases on and under a deck leaves the empty ground beneath open.
  - `Dangerous_ground_beneath_a_deck_is_not_entered_on_top`.
  - `Region_check_and_contact_agree`: 500 seeded destinations over a built table; `MoveReach` reaches one exactly when `Movement.Check` allows it.
  - `Flat_tables_are_unchanged`: 200 seeded scenes with no raised volume; every result equal with and without `climb` where no Solid tops 3".
- [ ] Implement; whole geometry suite passes; `JumpReachBench` within 5% of before. Commit.

### Task L3: the server judges by level

**Files:** `libs/Tabletop.Protocol/Asks.cs`, `ProtocolVersion.cs`; `server/rules/opr/GfMoves*.cs`, `GfMelee*.cs`, `GfNames.cs`; `UnitFormation.cs`, `Containment.cs`, `SweptPath.cs`,
`Contacts.cs`; `server/engine/Interpreter/Battlefield.cs`; test `tests/Tabletop.GameServer.Tests/GfLevelsTests.cs`.

**Produces:** `double? Climb` last on `MoveRegion`; `GfNames.ClimbStep = 3`; `ProtocolVersion.Current` one higher.

- [ ] Failing tests per edition: a move under a deck, onto it, and from ground to a 6" tower refused; ending 0.5" off a deck edge refused with "would end its move partly
  off a floor"; a hut on a deck does not refuse a landing beneath it; a landing on the hut's roof refused, Flying too; Flying onto a 6" deck allowed; a charge onto a
  deck reaches; dangerous ground tests nobody on the deck above; a unit split 3" apart in height is in coherency; a model on a sliver of a hill still moves off it.
- [ ] Every `Movement`, `MoveReach` and `UnitFormation` call in rules passes the terrain as surfaces and `Climb` with the Z sent. `LandsInImpassable` tests height: a volume the landed
  body's interval meets, or whose top it rests on.
- [ ] Pass; whole game-server suite passes. Commit.

### Task L4: both clients and the computer

**Files:** `client/src/Core/MoveRegions.cs`, `ContactCheck.cs`, `DragBodies.cs`, `HoldLevel.cs`, `client/src/Table/TableInput.Hold.cs`, `TerrainFade.cs`; `libs/Tabletop.Geometry.Wasm`; viewer `src/lib/geometry`,
`src/lib/play`; `ai/Answers/Moving.cs`, `ai/Thinking/Reach.cs`, `sim/Answers`; tests beside each.

- [ ] Failing tests: `HoldLevel.Start(double z)` gives a held model its own height; a drag from the ground across a deck ends beneath it; one from the deck ends on it; where that
  level is closed, the nearest open one; PageUp then PageDown returns. Terrain still starts lifted. A replayed or undone move restores Z.
- [ ] Pass the Ask's `Climb` everywhere a client measures. The move area is drawn on each level reached. `TerrainFade` counts a model beneath a raised Solid as hidden. The browser
  board labels a model above the table with its height (`3"`) and draws models beneath a deck.
- [ ] The computer opponent answers with the Z of the level it means. Client, viewer and AI suites pass. Commit.

### Task L5: sight and resting

**Files:** `SightBlockers.cs`, `LineOfSight.cs`, `Cover.cs`, `Collision.Surfaces.cs`, `Collision.Slide.cs`; tests `SightBlockersTests`, `LineOfSightTests`, `SurfacesTests`, `GfLevelsTests`.

- [ ] Failing tests: a shooter and target on one deck, not screened by it; from the ground below, screened or blocked by it; `crumbly-rock` results unchanged. A dragged deck
  overlapping another at its height by 0.4" stays level, by 0.6" lifts; the same turned 30°.
- [ ] A line that only touches the top of the raised Solid its shooter or target stands on is not obstructed, in `LineOfSight` and `SightBlockers` alike. `Collision.DeckOverlap = 0.5`.
- [ ] Pass; `dotnet run --project sim -c Release -- timing reference` gives the same event hash as before the track and no slower command. Commit.

## Track C

### Task C1: entries of several volumes

**Files:** `libs/Tabletop.Content/BuiltinTerrain.cs`, `RandomTables*.cs`; `client/src/Core/BuiltinCatalog.cs`, `BuiltinContent.cs`, `TerrainGroups.cs`, `TerrainTiles.cs`; every other reader the compiler names; viewer
`src/lib/setup/catalog.ts`, `terrainGroups.ts`, `TerrainCard.svelte`; tests beside each.

**Produces:** `BuiltinTerrain(string Name, string Label, IReadOnlyList<Volume> Volumes, string Mesh, TerrainSize Size, string? Group = null)` with `TerrainDeclarations Declarations` (the
union); `TerrainSize(Footprint Footprint, double Top)`. JSON as the spec's Catalog section: `volumes`, `size: { a, b, top }`, `group`.

- [ ] Failing tests: a two-volume entry parses in C# and TypeScript to the same volumes; defaults for `offset`, `yaw`, `bottom`; refused with a named fault: both forms at once, `volumes` without
  `size`, a volume outside `size`, over 32 volumes, `bottom` not under `top`. Every existing entry parses as before. `Place` gives each volume a new id. Reset volumes restores all.
- [ ] The list shows a `group` as its own heading, after the others; search still finds its pieces. A random table's output for 20 seeds is unchanged.
- [ ] Pass, commit.

### Task C2: fitting and limits

**Files:** `client/src/Table/MeshLoader.cs`, `TableView.cs`; `client/src/Core/SetupLimits.cs`; `server/engine/Setup/DraftLimits.cs`; `server/management/Content/Layouts/LayoutRules.cs`; viewer `src/lib/setup/limits.ts`; tests beside each.

- [ ] Failing tests: 128 pieces allowed and 129 refused, 32 volumes allowed and 33 refused, in the server, management and both clients, their messages naming 128.
- [ ] `LoadBuiltinAsync(string name, TerrainSize? fit, bool fetch)`: a built-in's mesh is fitted to its catalog `Size`; a piece whose single volume the player edited is still fitted to it.
- [ ] A draft of 128 pieces of 24 volumes saves, loads and broadcasts under the message size limit. Pass, commit.

## Track M

### Task M1: the ruin's mesh

**Files:** create `scripts/TerrainMeshes/StoreyRuin.cs`; modify `Catalog.cs`, `Model.cs` (`Budget.TotalBytes = 60L << 20`), `client/content/builtin/catalog.json` (`meshes` only); tests `tests/Tabletop.TerrainMeshes.Tests`.

**Produces:** mesh `two-storey-ruin`, and `StoreyRuin.Volumes`, the prisms the masonry is built from, so mesh and volumes come from one description.

- [ ] Failing tests: it is 8.5 × 6.5 × 7; no vertex of the walls lies over 0.25" outside the prisms; every opening is empty of geometry at its middle; the budget holds.
- [ ] Build it with `Masonry` to the spec's dimensions: chipped blocks, sills and lintels in paler stone, broken upper edge, planked floor on joists, ladder at the open edge, rubble.
- [ ] Generate, import, and look at it: `scripts/shots` in Godot from the front, back and above. Compare with `ruin2.png` and `ruin2-outside.png` (paths in your brief). It must look like painted
  terrain beside the existing ruins. Commit.

### Task M2: the ork kit's meshes

**Files:** create `scripts/TerrainMeshes/OrkTimber.cs` (planks, beams, plates, lashings), `OrkDecks.cs`, `OrkBuildings.cs`; modify `Catalog.cs`, `catalog.json` (`meshes` only); tests as M1.

**Produces:** meshes `ork-walkway-short`, `ork-walkway`, `ork-platform`, `ork-ramp`, `ork-ladder`, `ork-railing`, `ork-hut`, `ork-watchtower`, `ork-palisade`, `ork-gate`.

- [ ] Failing tests: each fills its spec size; every deck top is flat at its height within 0.05"; the ramp is a plane from 0 to 3" within 0.1"; posts stand within 0.4" of the corners.
- [ ] Build, generate, and look at each in Godot against `kit.png` and `built.png`. Two walkways end to end read as one. Commit.

### Task M3: the catalog entries (after C is merged)

**Files:** `client/content/builtin/catalog.json`; test `tests/Tabletop.Content.Tests/LevelPiecesTests.cs`.

- [ ] Failing tests: the eleven entries exist with the spec's labels, sizes, kinds and declarations; the kit's `group` is "Ork village"; `two-storey-ruin`'s volumes equal `StoreyRuin.Volumes`; ten 32 mm bases
  fit wholly on `ork-walkway`, `ork-platform` and the ruin's floor in 1" coherency.
- [ ] Write the entries. Pass, commit.

## Task J: together (after L, C and M are merged)

- [ ] Tests on the real entries: from each upper window a trooper is seen on the ground 6" from the wall, and none through the wall beside it; none through a floor; between the two sides
  under a deck; a unit walks up `ork-ramp` onto `ork-walkway`, and may stop on the ramp.
- [ ] Whole unit suite, viewer suite, rules suite on the socket driver, `lifecycle`, timing reference.
- [ ] Play a 3.6 game in Godot on a table built by hand from the kit and the ruin, lobby to end screen: units on and under a walkway, shots out of windows, a charge onto a deck. Then in the browser.
- [ ] `docs/shipped.md`, the terrain counts in the `AGENTS.md` files, then the pull request.

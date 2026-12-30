# Terrain with levels: the two-storey ruin and the ork kit

## Intent

The owner wants more themed terrain, with height: *"2 stories ruins with windows to shoot out. Ork village with walkways"*. Units are placed on
these pieces, so walkways are wide enough for a unit. The pieces are *"regular terrain models they can add and build a map with and not predone
sets"*: each is its own entry in the setup terrain list, dragged and turned as terrain is today.

**Goals**

- A built-in piece can have several levels a model stands on, solid walls, and windows that sight passes through.
- One two-storey ruin and ten ork kit pieces, built on that.
- Movement, sight and resting are right above, below and beside a level.

**Not in this design**

- Snapping, ready-made villages or grouped pieces (owner ruling).
- The refinery, bunker, desert town and river bridge. They follow in the same form once these play well.
- The new pieces in the random tables. They are placed by hand.
- Counting climbed height toward a move's distance. A move is measured in plan, as on hills today.

**It fails if** a unit cannot physically fit where the piece invites it, what is drawn differs from what blocks, or a model under a walkway is
treated as standing on it.

## Approaches

How a player puts the kit together:

1. Pieces snap at their edges. Neat joins, but new behaviour in both setup screens.
2. **Pieces are dragged by hand, as today. Picked by the owner.** Nothing new to learn; joins are the player's to line up.

How a built-in describes its shape:

1. **Several volumes per catalog entry. Chosen.** `TerrainPlacement` already carries a list, and sight, collision and resting already read each
   volume's `Bottom` and `Top`.
2. Collision from the mesh. Rejected: the server never reads meshes, and geometry is prisms by design.
3. One dense Area per ruin, as `ruined-corner` is now. Rejected: it has no upper floor and no real windows.

## Rules read

Grimdark Future 3.6.1 p.12, Climbable: terrain *"over 3” tall count as Impassable terrain, but any terrain piece that is up to 3” tall may be
climbed as part of a unit’s move (units may not end their move mid-climb)"*; models at different elevations have 3" coherency; terrain up to 1"
tall *"may be ignored for the purposes of movement"*. 3.5.1 p.11 Elevated says the same, and Age of Fantasy 3.6.1 p.12 matches.

3.5.1 p.11 also has units not *"end their move partially overhanging gaps or terrain"*.

So levels are 3" apart. A deck may be climbed from any side; a ramp or ladder is never required.

## Levels in movement (`libs/Tabletop.Geometry`, `server/rules/opr`)

Three things are wrong for levels today: an impassable volume blocks its footprint at every height (`MoveSpace` walls, `LandsInImpassable`);
nothing limits a climb; and a path under a deck is rested on the deck, because it uses the highest surface.

- **A path has a level.** It starts at the model's own height. At each point the model rests on an open surface (`Collision.Surfaces`) it can
  reach from the one before.
- **A step between surfaces is at most 3"**, up or down. The value is the rule set's, passed in as the difficult cap is; geometry names no rule. A
  larger step blocks the path. Two 3" steps are allowed in one move when a model's base can stand on the surface between them.
- **Up and down over an edge.** A raised Solid (its volume's `Bottom` is above 0: a deck) is climbed onto or off only where the base crosses its
  outline. A model never rises through a deck or drops through one.
- **A model ends its move on a deck with its whole base on it.** Decks at one height with a gap of at most 0.25" between them count as one. Solids
  that start at the piece's base (hills, ramps) keep today's rule.
- **Walls block by height.** An impassable volume stops a model whose height interval overlaps it, and its top is never a place to stand, for
  Flying units too, as today. A model may pass beneath one: a lintel, or a hut that stands on a deck.
- **Another unit blocks by level.** Its perimeter is one hull per resting height, so a unit half on a walkway leaves the empty ground beneath open.
- **Where several levels are reachable** at a destination, the level asked for (the Z sent) decides, and the path is measured to that level.
- **Difficult, dangerous, steep and unstable volumes** count only when the model's height interval on the path meets theirs. An Area's interval
  is its `Bottom` to `Top`, both ends included.
- **Flying and Aircraft** ignore the step limit as they ignore impassable terrain. Their landing is still judged, by height.
- The server's check, the move region both clients draw, charge reach, formations and the computer opponent all use this one test.
- On a table whose pieces all have one volume starting at 0, no legal move becomes illegal, except a climb or drop over 3" in one step. Solids over
  3" that are not declared impassable become unclimbable, which is the rule.

**Sight** already tests each line against each volume's height. One change: a line that only touches the top of the raised Solid its shooter or
target stands on is not blocked by it. Without that, a unit on an open walkway would count as screened by its own floor, and gain cover, against
a shooter on the same walkway. The viewer's geometry is the same library.

A shooter inside a ruin gives its target no cover from that ruin's own walls: the line starts in the piece. Other terrain on the line counts as ever.

**Placing by hand.** A click, a drop or a drag goes onto the deck the pointer is on, in both clients, for units and for terrain pieces in setup;
PageDown takes held models beneath it. A model is placed only where its whole base is held: not on a wall's top, and not over a floor's edge.

A model 2.75" tall or more does not fit under a deck. The largest models go round.

## Catalog (`client/content/builtin/catalog.json`)

An entry has either today's `kind`, `footprint`, `top`, `declarations`, `notes`, or a `volumes` list. Each item has `kind`, `footprint`, `offset`
(default 0, 0), `yaw` (default 0), `bottom` (default 0), `top`, `declarations` and `notes`. Existing entries are unchanged.

- `BuiltinTerrain.Volume` becomes `Volumes`. Every reader follows: both clients' placing and Reset volumes, search and grouping (the union of the
  volumes' declarations), the random table (footprint is the bounding rect, signature the union), and the viewer's `catalog.ts`.
- An entry with `volumes` also gives `size` (`a`, `b`, `top`): the box its mesh is fitted to, where today's mesh is fitted to the first volume.
  Every volume must lie inside it.
- An optional `group` names a heading in the terrain list. The kit's is "Ork village". Entries without one are grouped by what they do, as now.
- `DraftLimits`: 32 volumes a piece (was 8) and 128 pieces a table (was 64), since a kit uses many pieces, with at most 1024 volumes and
  16,000 characters of notes in all, so a whole table stays a message under 1 MB. Management's and the viewer's limits
  follow.
- **Decks may overlap a little when placed.** A dragged deck or ramp that overlaps another deck, or a deck that overlaps a ramp, at the same height by up to 0.5" stays on
  its level instead of being lifted on top, in both setup screens, so hand-placed walkways and ramps can be butted together. An impassable piece (a hut, a wall) is lifted as before.
- A client built before this change must keep working on the catalog it already has when it meets the new one.

## Pieces

Every surface meant for a unit is at least 3.5" wide, except the ruin's floor, which is 3" deep. Ramps are 3" wide. A deck is a Solid 0.25" thick
with its top at 3", and blocks sight. Posts and braces are drawn but do not collide, and stand within 0.4" of a deck's corners.

| Id | Label | Size (inches) | Volumes |
| --- | --- | --- | --- |
| `two-storey-ruin` | Two-Storey Ruin | 8.5 × 6.5 × 7 | below |
| `ork-walkway-short` | Ork Walkway, Short | 3.5 × 3.5 × 3 | deck |
| `ork-walkway` | Ork Walkway, Long | 7 × 3.5 × 3 | deck |
| `ork-platform` | Ork Platform | 7 × 7 × 3 | deck |
| `ork-ramp` | Ork Ramp | 3 × 6 × 3 | twelve Solid slices, 0.5" deep, each 0.25" higher than the last, up to 3" |
| `ork-ladder` | Ork Ladder | 1 × 0.5 × 3 | one Area, no declarations: a marker of the way up |
| `ork-railing` | Ork Railing | 3.5 × 0.25 × 0.6 | one Area, cover |
| `ork-hut` | Ork Hut | 4 × 3 × 3 | Solid, impassable, blocks sight |
| `ork-watchtower` | Ork Watchtower | 4.5 × 6.5 × 6.6 | lower deck 4.5 × 6.5 at 3"; upper deck 4.5 × 4.5 at 6", flush with the back; three Area parapets on the upper one, 0.6" high, cover |
| `ork-palisade` | Ork Palisade | 6 × 0.5 × 2 | Solid, cover, difficult, blocks sight |
| `ork-gate` | Ork Gate | 6 × 0.5 × 4.5 | two posts and a crossbar from 3.5", all impassable and blocking sight; 5" clear between the posts |

- **No separate corner piece.** Railings are separate, so every deck edge is open and the short walkway is the corner and the crossing.
- **The ramp is a smooth slope** (owner ruling: *"Ramps. Not stairs"*), drawn as one. Its thin slices stay within 0.25" of the drawn slope, so a model
  walks up it and may end its move anywhere on it, its base level and its uphill edge on the planks.
- **The watchtower's lower deck** stands 2" out in front of the upper one, so the climb is two 3" steps over open edges. The upper deck's front has no
  parapet.
- **Railings and parapets are Areas**: they give cover and never stop a move, and nothing stands on top of one.

**The two-storey ruin**

- Two full-height walls meet at a corner: 8" with three windows a storey, and 6" with a doorway and a window below and a window above. A third wall,
  4" long, is broken off under 4.5". The fourth side is open.
- Windows are 1.2" wide and open to 2.5" above their floor. Ground-floor sills are 0.4" high. Upstairs the openings reach almost to the floor, with a
  0.1" sill: a trooper's eye is 0.625" up, and over a 0.5" sill it would see nothing on the ground nearer than about 20". Over this one it sees a
  trooper on the ground from about 4" out.
- Walls are 0.4" thick. The doorway is 2" wide and 2.5" high.
- Walls are Solid, impassable and block sight, in as many prisms as the openings need. Lintels and sills are parts of the wall:
  models shoot through windows and do not move through them.
- The upper floor is a Solid at 3", 7" × 3", along the long wall. It blocks sight. A model gets up by climbing its open edge; the ladder is drawn there.
- One Area over the whole footprint, 0–7", declares cover and dangerous on rush or charge, as the other ruins do. It does not block sight: the walls
  do, and a window is a real gap.
- The broken profile is drawn within 0.25" of the prisms.

## Meshes (`scripts/TerrainMeshes`)

Procedural, painted by `Bake`, authored in inches as the other pieces are. The ruin uses `Masonry`; the kit gets its own planks, beams and
scrap-plate builder. Weathered wood, rusted plate, faded red and yellow paint, bone trim. 50 000 triangles and 3 MB a file stay; the total rises
from 40 MiB to 60 MiB. Files are fetched when first needed and kept, so the total is not a start-up cost.

## On screen

- **A dragged model stays on the level it started on** where that level is open under it, and otherwise takes the open surface nearest it. It no longer
  goes to the highest surface. PageUp and PageDown still step it between levels, in both apps. Dragged terrain still lifts to the highest surface.
- A piece fades in the Godot client when a model stands under one of its decks, as it does for a model hidden inside it.
- The browser board is drawn from above: a model on a level shows its height (`3"`), and models under a deck stay visible through it.
- The move area is drawn on the level the unit can reach, and on both where both can be.

## Tests

- Geometry: under, onto and off a deck, never through one; no landing part off a deck; across a 0.25" joint; a 3" step and a 3.1" one; two steps; a wall above a model's head; through the doorway and not through the
  wall; region, check and charge reach agree on each.
- Cover: none on an open walkway from a shooter on the same one; some behind a railing.
- Sight on the real catalog entries: out of each window, down to a trooper 6" from the wall, not through the wall beside it, not through a floor, under a deck.
- Rules, on 3.6 first, then 3.5.1 and Age of Fantasy: unit coherency across levels, a charge onto a deck, dangerous only at its own height.
- Catalog: both parsers read the same entries to the same volumes; every volume is inside `size`; a 10-model unit on 32 mm bases fits on the long
  walkway, the platform and the ruin's floor in coherency.
- The timing reference shows no command slower on the existing tables.
- Played in the Godot client from the lobby to the end screen on a table of these pieces, then in the browser.

## Order of work

Two tracks at once (owner ruling), each on its own branch and worktree, merged into `terrain-with-levels`:

- **Levels:** movement, sight's one change, resting and dragging, in both apps.
- **Pieces:** the catalog, limits and setup screens, then the ruin's and the kit's meshes and volumes.

They meet at the sight, fit and play tests on the real pieces, which run after both are merged.

## Left to the builder

How a path carries its level in `MoveSpace` and `MoveReach`; how the volumes are cut; each mesh's detail; the catalog's compatibility mechanism.

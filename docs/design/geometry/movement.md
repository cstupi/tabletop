# Geometry: movement along the path

How `Tabletop.Geometry` measures a move, draws where a model can go, and judges a move for the server. Section 12 of
`design.md` points here.

## The rule

- p.5 MEASURING MOVEMENT: *"When measuring how far a model moves always measure so that no part of its base moves further
  than the total distance."* The path may bend; its length is what counts.
- p.9 CHARGE MOVES: *"charge moves don't have to be in a straight line"*; a charge target is valid when a model *"is within
  charge distance of one model from the target unit, and has a clear path to reach it"*.
- p.11 IMPASSABLE: *"Units may not move through impassable terrain"*. DIFFICULT: *"If any model in a unit moves in or
  through difficult terrain at any point of its move, then all models in the unit may not move more than 6" for that
  movement."* DANGEROUS: *"If a model moves in or through dangerous terrain, or is activated in it, then it must take a
  dangerous terrain test."*
- p.13 Flying *"may move through units and terrain"*; Aircraft *"ignore all units and terrain when moving and stopping"*.
- p.7: *"Models may never be within 1” of models from other units, unless they are using a Charge action, and may never move through
  other models or units (friendly or enemy), even if they are using a Charge action."* Owner ruling (2026-11-27): "never move through" holds
  along the whole path; a path that slips between two models of another unit moves through that unit. Owner ruling (2026-12-10, #102): the 1"
  is held at the landing only, so a path may pass within 1" of a unit on the way
  (`docs/superpowers/specs/2026-11-27-move-through-units-design.md`).

So a model reaches a spot behind a wall by going round it, and a 12" Rush that goes round a wood never enters it and is not
capped.

## Configuration space

A base moves by translation (its yaw is fixed during a move). For a base `B` placed at its centre and an obstacle `O`, the
centres at which `B` meets `O` form `O ⊕ (−B)`. Every base and footprint here is a circle or a convex polygon, so that set is
exactly a convex core (a point or a convex polygon: the Minkowski sum of the cores) grown by a radius (the sum of the
circles' radii): `MoveShape`. A centre `p` is inside when the core's signed distance at `p` is under the radius by more than
`Tolerance.Distance`, which is `Outline.InteriorsIntersect`'s test. Segment tests are exact: the segment's distance to the
core against the radius, and for a polygon against a polygon (radius 0) a Cyrus–Beck clip against the core inset by the
tolerance.

`MoveSpace` holds one base's shapes from where it stands, in groups a search turns on or off:

| Group | From | Held to it |
| --- | --- | --- |
| `Walls` | the impassable volumes the caller lists | always; one the base already stands in may be left only along a line heading out of it (its signed distance growing from the first step), never along it or deeper in |
| `Bodies` | other models' bases; with `MoveUnits`, units' perimeters | where the heights overlap too: the mover rested on the surfaces at each 0.1" of the part of the segment inside the shape (`Collision.Rest`), so a base passes above or below a model on another level; a model it starts on is left out |
| `Difficult`, `Dangerous` | the volumes the caller lists | only in the searches that avoid them |

`MoveSpace.Held` (walls, `Bodies`) is what holds every move; `MoveSpace.Models` (`Bodies`) the group met in plan and height.

### Units

`MoveUnits(Of, Own, Bases)` gives the unit of each model a move is given (`Of[i]` for `models[i]`). Each unit other than `Own`
and those in `Bases` (a charge's target) is one obstacle, its perimeter: the convex hull of its models' bases (`MoveSpace.UnitCore`), from
its lowest base to its tallest top. A unit of circles of one size is the hull of their centres grown by the radius, exactly; circles of
several sizes are each the 16-gon circumscribing what lies beyond 0.05" under the smallest radius, grown by that radius; a unit with an oval
or rect base is the hull of the polygons' vertices and the circles' circumscribed 16-gons. As a `MoveShape` the hull is a convex core and the
radius (`MoveShape.Of(core, radius, mover, origin)`). The perimeter is never grown by the 1": p.7's separation holds at the landing only
(the server's `ContactBreach`, the clients' `Contacts`). `Own` and `Bases` block as their models' bases. Where the base starts decides the
obstacle: outside the perimeter, the perimeter in `Bodies`; inside it, the unit's bases in `Bodies`; a base it overlaps is left out, as
without units. So a model is never trapped by where it stands. Every body obstacle carries its unit's id,
and `MoveSpace.FirstMet` names the first one a path meets.

The table is a box for the centre (the slab shrunk by the base's extent); a base that already stands off it is held to no
table on the way. Only shapes within the search's length of the start are built: a path no longer than `L` stays within `L`
of it.

## Shortest paths

The shortest path for a translating convex base among convex obstacles bends only at obstacle corners, tangent to them.
Each shape gets a ring of corners just outside it (`MoveShape.Ring`): a polygon core's corner pushed out 0.001" along its
bisector; a rounded corner circumscribed by a polygon whose extra length round a half-turn is about 0.02" (at most 64 corners
to a full turn). The graph is the start, the goal and the ring corners no active obstacle holds, joined where the way is
`Clear` and, between two corners, where the line is tangent to both rings (the reduced visibility graph). Paths found are
legal (every leg is tested against the exact shapes) and at most a few hundredths of an inch longer than the exact shortest;
tests compare against the exact values (`MovementPathTests`: 11.588" round a 2" wood, 9.425" round a 2" × 4" block).

- `MoveSpace.Route(goal, groups, limit)`: A* for one destination (heuristic: the straight distance), the straight line first.
- `MoveSpace.Settle(groups, limit)`: Dijkstra over every corner within `limit`, a `Field`. A point's distance is the least,
  over the start and each settled corner it can see, of the corner's distance plus the straight line; the corner the last
  point used is tried first (asked across a grid, it usually wins, and the scan then skips most corners unchecked).
- Ring corners are built on first use: a move whose straight line is clear never builds them.

## Which path a move takes

`Movement.Check(start, destination, allowance, impassable, difficult, cap, table, models?, surfaces?, dangerous?, steep?, units?)` returns
`MoveCheck(Distance, EffectiveAllowance, WithinAllowance, CrossesImpassable, EntersDifficult, LeavesTable, Path,
CrossesModels, Unit)`. The path is the first that fits, in order:

1. round every difficult and dangerous volume, within the allowance;
2. round every difficult volume, within the allowance;
3. round every dangerous volume, within the cap;
4. any path, within the cap.

Without a cap (Strider, Flying, Aircraft) the order is round both, round dangerous, any, all within the allowance. A player
going round a wood or a pit never chose to enter it, and the cap binds the whole unit, so keeping out of difficult ground
comes first. `EntersDifficult` is whether the chosen path's base touches a difficult volume; then `EffectiveAllowance` is the
cap. Every choice is held to walls, bodies and the perimeters (`Held`). A destination none fits is tried again without any model: found, it
is `CrossesModels` (the server's `move_through_models`), and `Unit` names the unit the path met first (`FirstMet`: a perimeter or a base).
Nothing fits at all: the shortest path at any length gives the `Distance` a refusal quotes,
and `CrossesImpassable` is set when the straight line meets an impassable volume or no path gets there. `LeavesTable` is the
base off the slab at the destination.

`Movement.Measured(…, dangerous, unstable, unstableOver, steep?)` is the path a move is measured along when some volumes are dangerous only to a
long path (3.6.0 Unstable): `Check` round `dangerous`; when that path is longer than `unstableOver` and enters a dangerous or unstable volume,
`Check` again round both. The server's `ApplyMove` measures and tests along it; with no unstable volume it is `Check`.

`Movement.VolumesOnPath(start, path, volumes)` names the volumes the base touches along a path (p.11 "in or through");
`Movement.VolumesCrossed(start, destination, volumes)` is the same for the straight line.
`Movement.ContactDistance(start, target, limit, impassable, table, models?, units?, surfaces?)` is the shortest path to base contact with a
model, round impassable volumes and, given `models`, round them and their units' perimeters as `Check` holds a path (the target left out of
`models`; its unit among `Bases`), when it is at most `limit` (p.9's "clear path to reach it"; p.15's container in reach).
`Movement.ContactInReach` passes the same to it and to each landing's `Check`, which then fits only round the models.

Its `jump` (`JumpTerms`) is one jump at any point of the move (A jump in the move, below), read off the same `MoveReach` the drag uses, so a charge
offered is one the drag, and `UnitFormation`, can finish. Given several targets, models of one unit, it says whether any is in reach: each is tried
without the jump first, then one `MoveReach` answers for them all, since building it is nearly all the cost.

`Check`'s and `Measured`'s `jump` (`MoveJump(From, To)`) is a jump already chosen: the server's side of the same move. The move is a walk to `From` and
one on from `To`, both by the same one of the choices above, their lengths together within its limit. What the jump passes over is not judged; where it
lands is ground the move enters, and a body there blocks it as one on a path does. `MoveCheck.Distance` is the walk either side, `MoveCheck.Jump` the
index in `Path` of where it leaves. The jump's own length, and what taking it costs the walk, are the caller's to judge.

## The reach and the drawn area

`MoveReach.Build(start, allowance, impassable, difficult, cap, table, models?, surfaces?, dangerous?, unstable?, unstableOver?, units?)`
settles two fields once per model per move Ask: one round the difficult volumes (walls, bodies and perimeters too) and one through
them. Every field, the area, the clamp and the route are held to `Held`, so the area drawn goes round each other unit's perimeter. The cap binds only when a difficult volume is in
reach: one listed out of reach caps nothing, as `Check` fits round it within the allowance. Owner ruling: *"the visible
feedback to users should just show the furthest they could move accounting for both if they cross or go around the
difficult"*, so a point is reachable when the field round difficult ground reaches it within the allowance **or** the field
through it within the cap, and the client draws that one area.

- `Route(to, shortest?)`: the path a move to `to` is measured along, `Measured`'s path: `Check`'s order over the dangerous volumes the reach was
  given, chosen again round the unstable ones past `unstableOver`; `shortest`, the shortest whatever it enters, once the unit is capped (the cap is
  judged by the shortest path; with a jump, A jump in the move, below). The client's ruler follows it and reads its length. Its
  fields round dangerous ground are settled on first use, or ahead by `PrepareRoute` (the client calls it on the pool when the Ask opens).
- `Clamp(target, cap?)`: the target when reachable, else the nearest point a path within the limit gets to (from the start
  and each settled corner, as far toward the target as the length left and the way allow). With `cap`, the unit is held to it.
- `Triangles(least?)`: the area as triangles. `ReachMesh` walks a quadtree over the square of the allowance, from coarse cells
  8" across (each quarter of one walked by itself on the pool, since a cell among many models can be most of the work, the triangles joined in cell
  order, so the result is the same as one walk; a browser's workers take the quarters q ≡ k mod n each, a share): a
  cell clear of the limit by more than its diagonal, with no shape or table edge crossing it, is drawn whole or dropped (a path
  length changes no faster than the distance moved); one inside a wall is dropped; the rest split down to about 0.25", which
  marching squares cut at the limit: interpolated along an edge where the field is smooth, bisected where an obstacle cuts
  it off; a fine cell wholly inside is two triangles, a cut one a fan from its first corner. A point whose straight line from
  the start meets no obstacle of any group takes that line's length for every field. `least`, a minimum move's straight
  distance (p.13 Aircraft), cuts the middle out.

`Movement.Region(…)` is `MoveReach.Build(…).Triangles(least)` as a `MovementRegion(Origin, Allowance,
CappedByDifficultTerrain, Triangles)`.

### Bands

`MoveReach.Build(…, dangerous, unstable, unstableOver)` takes the volumes the move Ask names dangerous to the move: `dangerous` at any length,
`unstable` only to a path longer than `unstableOver` (spec `2026-11-09-move-area-bands-design.md`). They change no reach, clamp or route. The client
draws the area split by what reaching a point costs (`BandAt`, `Bands(least?)` as `MoveBands(Clear, Difficult, Dangerous)`):

- Clear: within the allowance round every difficult volume (when the cap binds) and every volume dangerous to the path;
- Difficult: else within the cap through difficult ground, round every volume dangerous to the path;
- Dangerous: else reached at all.

Each is a level of fields settled on first use, a field whose groups (`MoveSpace.Dangerous`, `MoveSpace.Unstable`) add nothing in reach being the
reach's own; the bands and the route share them (by groups and limit). `ReachMesh` walks one quadtree for the three, a band one level less the one inside it, so the bands are disjoint and cover the area.

`MoveReach.Union(reaches, least?)` draws several models' areas as one (a move's held models): each band is the union of that band of every
model's area, so a band drawn over another (clear, difficult, dangerous on top) shows every model's, and no two triangles of one band overlap. One
walk over a box holding every area, on the first model's grid, each band's field the least of the models' at a point; a field is held within
`ReachMesh.Deep` of zero (past every coarse cell's diagonal and a fine cell's side the walk reads only its sign, so the triangles are those of the
exact least), and a model whose straight line less its allowance cannot bring a band under the least so far is not searched.
`ReachMeshReferenceTests` holds the walk to the plain walk it replaced (cells to 2", four triangles a fine cell, one thread: the same area and the
same points inside) and the union to each model's `BandAt`.

### A jump in the move

A rule may place a model once in its move, at any point of it, "anywhere fully within" a distance (Teleport, Ethereal; spec
`2026-12-22-teleport-in-one-drag-design.md`). `JumpTerms(Within, Less, Walked?)`: how long the jump is, what the walk loses when it is taken (Ethereal's
6"), and the units this model had better walk over (Crossing Attack). The jump passes over whatever stands between and counts toward neither the
allowance nor the cap.

`JumpField` holds, for one model and one set of groups to avoid, every point's least walk with one jump in it. It is two layers of nodes: before the
jump, the start, the corners the walk settled and points about 1" apart along every obstacle's edge; after it, the corners and edge points again, each
with the least walk that lands there or goes on to it. A jump lies on a straight line between two nodes, or a node and the point asked for, and serves
when all that holds the base on that line lies within one jump. The jump's end is clear of the groups; only where the move ends may it stand inside
another unit's perimeter (`MoveSpace.Lands`). A route found is a route there is; one that fits by less than the sampling may be missed, so a drag stops
slightly short there and never sends an illegal move.

`MoveReach.Build(…, jump)` keeps up to four such fields (`MoveReach.Jump.cs`) and widens `Clamp`, `Route`, `BandAt` and `Reaches` with them. `Route`
takes the first of these that gets there, each as a walk before it is tried with the jump, so the jump is spent before the cap or a test is taken and
never where a clean walk will do:

1. round difficult and dangerous ground, within the allowance;
2. round difficult ground, within the allowance;
3. round dangerous ground, within the cap;
4. any way, within the cap.

Once another model takes the unit into difficult ground (`shortest`), a model takes the first of a walk, a jump round dangerous ground and any jump
that walks at most the cap, also when no difficult ground is in its own reach.

`MovePath.Jump` is the index of the point the jump leaves from, and `MovePath.Distance` the walk alone. `Bands` and `Union` stay the walk's own.
`JumpBands` and `JumpUnion` are the whole area in four bands, `MoveBands.Jump` the ground only a jump reaches at no cost; what is left to Difficult and
Dangerous is what neither a clean walk nor a clean jump reaches. They take several times the walk's bands, so both clients draw those first.
`SweptPath.Of(start, path, jump, …)` leaves footprints on the walks only. `FormationTerms.Jumps` and `Slowed` give `UnitFormation` the same per model.

## Terrain with levels

`docs/superpowers/specs/2026-12-29-terrain-with-levels-design.md`. A Solid whose own bottom is above its piece's base is *raised* (`Levels.IsRaised`): a deck, an upper floor. Every
question takes a `Climb` last: `Step`, the most a step between two surfaces rises or drops (the rule set's, 3"), and `To`, the height asked for where the move ends. Where a raised
Solid, a slope (a steep Area), or an impassable volume off its piece's base, lies in reach (`Levels.Apply`), the search is `LevelSpace` and the reach `LevelReach`; everywhere else, and with no `Climb`,
it is `MoveSpace`, which knows no step limit and stops a base at a wall in plan.

- **Levels.** Level 0 is the table with every Solid that stands there. Each height raised tops stand at is one more, its domain the base centres on those tops, gaps up to `Levels.Joint` (0.25")
  between them closed. A Solid from its piece's base stands on whatever is at its foot: a hut on a deck belongs to the deck's level. On a level the base rests at one height at each point:
  the level's own, or the highest Solid standing there that it touches. An impassable top is no level.
- **What blocks.** A wall or another model holds the base only where their height intervals share more than a touch; difficult, dangerous and unstable volumes count ends included. Another
  unit's perimeter is one hull for each height its bases rest at (those within 0.5" share one). A floor or Solid the body does not fit past is an obstacle too.
- **Changing level.** Over a floor's edge, where the base centre is on the higher floor's outline (a joint is no edge); or against what the body does not fit beneath, where the base first
  touches it, as onto a hill. A step is at most `Step`, needs the height between clear of walls and bodies, and between two raised floors needs a place on the lower one for the whole base at that
  edge. A step costs nothing: length is measured in plan. On one level a Solid more than `Step` over what is beside it is a wall, unless the base starts on it.
- **Straight lines.** `LevelSpace.Walk` cuts a line wherever the base comes onto or off anything that matters to it, reads each level between two cuts once, and carries the set of levels it can be on
  from cut to cut. So a straight line over an edge costs its own length, exactly.
- **The graph** has a state for each point and level: the corners round what blocks on any level, the corners where two floors of one height meet, and joins every 0.25" along each edge (further apart past
  600 of them), used only by a path that turns back the way it came on another level: out from under a floor and in again on top.
- **Ending.** On level 0 anywhere; on a raised level with the whole base on its floors (`Levels.Supported`). `To` picks the open level nearest it (the higher on a tie), and then no other will do; null takes the
  one the shortest path gets to.
- **Answers** carry `Level`, the height the move ends at, and `Track`, the way with its heights (`MoveTrack`), which `VolumesOnPath` reads so ground beneath a deck is not entered on top. Both are null
  on a table without levels.
- **The area** is every level's as one, or one floor's: `MoveReach.Floors` lists the heights in reach and `OnFloor(height)` is the reach whose `Bands` and `Union` are that floor's.
- **A drag.** `Collision.Land` takes the height each held model keeps to (`levels`): it rests on its open surface nearest that height, a wall it is dropped in moves it aside rather than up,
  and no spot partly off a floor is free. `Collision.Hover` with a level draws it beneath a deck it lands beneath. `Levels.StandAt` is the height for whoever answers a landing without a hand:
  the highest surface that holds the whole base, or the nearest to a height.
- **Landings.** `Levels.LandsIn`: over a raised Solid only an impassable volume the body meets in height counts, or one whose top it rests on, unless its whole base is on a raised floor at that height (a floor over the walls of the
  storey below). `Contacts.Of` marks a landing partly off a floor `OffFloor`. `FormationTerms.Climb` gives `UnitFormation` a `MoveReach` per model where levels are in reach: a landing is on the level that model gets to nearest its lead's.
- **A jump** (`LevelJump`) leaves whatever level the walk is on and lands on any that is open.

## The wire carries destinations, not paths

`Destinations` stays a list of relocations; the path is not on the wire. The one exception is a jump: `Destinations.Jumps` says for each model that
took one which rule it was and where it left and landed, since which rule was spent, and where, is the player's choice and changes what the log holds.
The server judges that jump and never searches for one. Each side computes the same shortest path from the
same inputs: the Ask's own parameters, the board's volumes and the models where the projection has them. The rulebook asks
whether a legal path of at most the allowance exists, not which one the player traced, so the server needs only the
destination to judge: the shortest legal path is the most generous reading, and the order above settles which terrain it
enters. A path on the wire would be one more thing to validate (each leg, each corner, its length) and would let two answers
to the same destination be judged differently. Floating-point differences between machines only move a path by
millionths of an inch; the server is the judge and the client's area and ruler are its prediction.

## Timings

Release, a 72" × 48" table with 150 models in 5-model units and four terrain pieces, the mover in the middle (17 shapes within
12"):

| What | Time |
| --- | --- |
| `MoveReach.Build`, 12" | 2.3 ms |
| `Triangles`, 12" | 11 ms (6,400 triangles) |
| `Movement.Region`, 6" | 1.0 ms |
| `MoveReach.Clamp` (a drag frame, one model) | 0.1 ms |
| `MoveReach.Route` (the ruler) | 0.004 ms |
| `Movement.Check` (the server, one model) | 0.12 ms |
| `Movement.ContactDistance` (a charge target pair) | 0.001 ms |

The area is built once per model per move Ask, the first time it is shown; a drag frame costs the clamp and the route per held
model.

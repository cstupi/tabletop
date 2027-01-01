# scripts/TerrainMeshes

The generator for the client's built-in terrain meshes, `client/content/builtin/terrain/*.glb`. Procedural, deterministic C#
(seeded `System.Random` and hash noise); no Godot, no packages. Tests: `tests/Tabletop.TerrainMeshes.Tests`.

```bash
./scripts/terrain-meshes                         # writes all 73 into client/content/builtin/terrain/
./scripts/terrain-meshes client/content/builtin/terrain dunes quicksand   # or just the named ones
godot --headless --path client --import          # then refresh the .import files
```

## Layout

- `Catalog`: name → builder, the 73 meshes `client/content/builtin/catalog.json` lists under `meshes`, in its order, each
  painted by `Bake` at its authored inches (a unit-box mesh at its `Typical` size); `All` builds each once per process,
  `Generate` afresh. `Program` writes each (or the ones named after the output directory) and prints its triangles and size.
- `Bake`: the painter's finish over the vertex colours (spec `docs/superpowers/specs/2026-10-19-tabletop-look-design.md` →
  Terrain): a warm-brown wash by ambient occlusion (24 cosine rays against the model's opaque triangles and the table, 1.6"
  reach, averaged over a welded point's faces within 60°; foliage washed less) and a pale drybrush on convex edges a
  brush-width (0.25") wide. Translucent parts are left as built.
- `Model`, `Part`, `Material`: a mesh in the unit box (footprint x, z in [−0.5, 0.5], within r = 0.5 when `Round`; height y in
  [0, 1]; glTF Y-up), one `Part` per `Material`. Every vertex is clamped into the box. Colours are sRGB per vertex. A model
  given `Inches` is authored in inches at its catalog entry's footprint and top (x across `a`, z along `b`, a circle's
  diameter on both), centred, and each vertex is divided by them before the clamp; `Model.Inch` maps a Grid colour
  function's unit point back.
- `Shapes`: boxes, prisms and cones under a transform, limbs and chains of them between points, star-outlined slabs, icosphere
  blobs (lumpy, flat or smooth), blade tufts, `Ground` and `Disc` height fields in inches; `Part.Grid` for smooth height
  fields. `Paint`: colour mixing and value noise.
- `Foliage` (with `Quill`, a pen authoring in inches into a part, scaled for unit-box models): the vegetation and water pieces'
  detail, all flat-shaded: bark tubes, branching trees with clump foliage of single-triangle or diamond leaf cards
  (`Broadleaf`), conifers of drooping needle sprays (`Conifer`), fronds, blades, grass tufts, faceted stones, leaf litter, and
  faceted ground (`Field`, `Disc`, `Rect`). Leaves, blades and fronds go on `DoubleSided` materials.
- `Stand` (with `Soil`): a round piece of planted ground 6" across and 6" high: its base, its `Trunks`, and the ferns, bushes, grass, stones,
  litter and log strewn clear of them. The woods, `JungleLooks` and `SporeGrowth` are built on it.
- `Crag` (with `Pen`, flat triangles authored in inches, divided by a scale for unit-box models): the stone pieces' detail.
  `Stack` builds a stratified outcrop from rows by height and columns by angle: layers of random thickness, each set back,
  shifted, grooved at its bedding plane and lipped at its top, dipping; flat joint planes through every layer and through one,
  chips (joint planes through a band of height), cracks; a flat top or a broken dome, a tone per joint face and layer. Its
  `Outline`, `Profile` and `Band` make a cliff band round a hill's riser; `Carve` cuts a cave. `Chunk` is a broken stone (the
  convex hull of a few points), `Scree` a scatter of them, `Base` a flocked polar base, `Tufts` static grass. `Rock`,
  `Crumbly`, `Hill`, `Crater`, `Lair` and `Quicksand` use it; `rock` and `crater` are `Inches` models, the hills author in
  inches at 8" × 2" (`hill`) and 6" × 2" (`hill-rect`).
- `Masonry`: the built pieces' detail, authored in inches: `Block` (a box with every edge chamfered so the drybrush catches it;
  optionally chipped corners and rough, shifted corners for broken stone; `corners: false` drops the corner facets on trim
  seen from afar), `Girder` (I-section), `Rebar`, `Leaf` cards, `Rubble` (a grit mound under individual blocks, bricks and
  slabs), and `Unit`, which copies an inches-authored model into the unit box. `Ruins`, `RuinPieces`, `Building`, `Huts`, `Tower`, `Wall`,
  `Barricade` and `Mines` use it; `RuinPieces` builds on `Ruins`' wall (courses to any height, a string course at any level,
  corner facets optional), frames, pilasters and flagstones; `Building.Window` (a pointed-arch window in a stone frame) is shared with `Tower`. All but
  the ruins are `Inches` models; `ruins` and `overgrown-ruins` are authored at 6" × 6" × 4" and copied into the unit box with
  `Masonry.Unit` (the 4" ruin shares `ruins`).
- `Hewn`: dressed stone, authored in inches: `Block` (a convex block cut by planes: faces a little out of true, every arris its own
  width, corners knocked off in flat chips) and `Scar` (a shot's mark). `StoreyRuin` uses it.
- `Timber`: rough carpentry, authored in inches: `Plank` (its top flat, a painted grain, a drying crack, broken or split ends), `Beam`,
  `Pole`, `Nail`, and `Loft`, the skin over rings of points they are made of. Its wood material's name has no wood word in it, so
  `SurfaceFamilies` leaves it plain: the client's wood print is laid in world space, and its grain would cross the painted one on a turned piece.
- `Glb`: one primitive per material, identical vertices shared; POSITION, NORMAL (float), COLOR_0 (linear, normalized bytes), 16- or 32-bit indices;
  PBR factors (base colour white, the colour is the vertex colour). Opaque materials in one node, alpha-blended ones in a
  second, neither transformed.
- Pieces, by catalog mesh: `Hill.Round` (`hill`), `Hill.Square` (`hill-rect`), `Woods` (`woods`, and its looks, below), `Ruins.Build` and
  `Ruins.Overgrown` (`ruins`, `overgrown-ruins`), `Building` (`building`), `Huts` (`huts`, the group of small buildings),
  `Tower` (`tower`, the large sight blocker), `Wall` (`wall`), `Barricade` (`barricade`), `Rock` (`rock`), `Crumbly.Rock` and
  `Crumbly.Dunes` (`crumbly-rock`, `dunes`), `Field` (`field`, low wheat), `Crops.Tall` and `Crops.Plantation` (`tall-crops`,
  `plantation`), `Water.River` and `Water.Lake` (`water`, `lake`), `Rivers.Stream` and `Rivers.Toxic` (`stream`,
  `toxic-river`, both on `Water.River`'s styled form), `Sludge.Canal` and `Sludge.Field` (`sludge-canal`, `sludge-field`),
  `Crater`, `Haze` (`haze`: an inches model at 8"×6", a stained base with sludge pools, crust plates, pipe stubs, a drum, rubble and dead tufts under translucent billows), `Marsh` (`death-marsh`), `Mines` (`mine-field`), `Quicksand`, `Vegetation.Deadly` and `Vegetation.Jungle`
  (`deadly-vegetation`, `jungle`), `Lair` (`beast-lair`), and the ruins planet's `RuinPieces.Corner` (`ruined-corner`: a
  two-storey corner 6" × 6" × 5", a first-floor stub and the joists above it), `RuinPieces.Wall` (`ruined-wall`: a wall section
  6" × 1.5" × 4" with two rows of windows and a doorway) and `RuinPieces.Field` (`rubble-field`: a collapsed building's footprint
  6" × 4" × 1", wall stumps, rubble heaps, cracked slabs and girders), and `StoreyRuin` (`two-storey-ruin`, 8.5" × 6.5" × 7": three
  walls of hewn courses with real openings, a planked upper floor at 3", a ladder, flagstones and rubble), `OrkDecks`
  (`ork-walkway-short`, `ork-walkway`, `ork-platform`, `ork-ramp`, `ork-ladder`, `ork-railing`) and `OrkBuildings` (`ork-hut`, `ork-watchtower`,
  `ork-palisade`, `ork-gate`), and the fortifications: `Palisade` (`palisade`, `palisade-long`), `Bunker` (`bunker`, `bunker-long`), `Sandbags`
  (`sandbags-long`) and `LowWall` (`low-wall-long`), and `Hillside` (`hillside`, `hillside-half`, `hillside-corner`, `hillside-summit`, `hillside-path`, `hillside-cliff`).
- Looks: another mesh for an entry already there, the same rules and size (the entry's `looks`; its own `mesh` is the first look). `CraterLooks.Flooded`,
  `CraterLooks.Cluster` and `Paving.Blown` (`crater-flooded`, `crater-cluster`, `crater-paved`), `RockLooks.Spires` and `RockLooks.Boulders`
  (`rock-spires`, `rock-boulders`), `HillRocky` (`hill-rocky`, for all three round hills), `BarricadeLooks.Scrap` and `BarricadeLooks.Crates`
  (`barricade-scrap`, `barricade-crates`) and `RuinsCollapsed` (`ruins-collapsed`, for all three ruins). They take the first look's colours and
  scatter from its class (`Crater`, `Rock`, `Hill`, `Barricade`, `RuinPieces`).
- `Salvage`: drums, tyres, barrels and crates, authored in inches, turned on `Lathe` or nailed up.
- `Cast`: poured concrete's skin, authored in inches: `Face`, a wall's or roof's face as one smooth grid fine enough to paint on, with holes through it, and
  `Reveal`, the stepped inside of a hole. The arrises are worn and chipped by a function of place, and a hole's reveal takes the face's own stations, so
  faces meet without a crack. `Skin` is the grid under both. `Bunker` uses it, `LowWall` for its render.
- `OrkTimber`: what the ork pieces share: `Sheet` (dented or corrugated plate, its paint worn to rust), `Lashing`, `Horn` and `Skull`.

## Another look of a piece

A catalog entry's `looks` lists other meshes for the same rules and size (`{ "id": "forest-pine", "label": "Pines", "mesh": "woods-pine" }`; the id is
the entry's and a word). A look keeps the first mesh's roundness, inches and room for bases, and differs from it in layout and outline, not only colour (`LookTests`, `PlantLooksTests`).

- `Woods.Look` describes a wood: soil, trees (`Tree`: place, `Species`, height), bark, canopies, undergrowth. `Mixed` is the first (`woods`); `Pine`,
  `Autumn`, `Dead`, `Birch` and `Cactus` are `woods-pine`, `woods-autumn`, `woods-dead`, `woods-birch` and `woods-cactus`. `WoodTrees` holds the birch, the dead tree, the snag and the cactus.
- `JungleLooks.Ferns` and `JungleLooks.Palms` (`jungle-ferns`, `jungle-palms`), `SporeGrowth` (`deadly-vegetation-spore`).
- To add one: a `Look` (or a builder on `Stand`), its line in `Catalog.Builders` and, for a unit-box mesh, in `Catalog.Typical`; its name in the catalog's `meshes`, its
  `looks` line in each entry, with the `boards` it suits; the full generator; its `.glb.import` (`importer="keep"`).

- The client colours soil, grass, leaves and rock for the board by the material's name (`client/src/Core/BoardTones.cs`, `PartOf`): reuse those names, or add the new one there.

## Rules the meshes keep

- `MeshLoader.LoadBuiltin` scales the box non-uniformly onto the placement's first volume (a hill is fitted 3–4 times wider
  than tall, a wall 12 times longer than deep), so details meant to look round are authored tall in the box.
- A mesh, and each look of it, is shared only by the same terrain at another size (`hill`, `woods`, `ruins`); every other entry has its own. The ones
  with an `Inches` model are authored at their entry's footprint and top, so a 0.1" mine field keeps its mines, wire and plates within 0.1".
- What is drawn matches what collides (client UX spec → Physical collision): every mesh a Solid entry draws reaches y = 1; the
  hills' plateau is flat at y = 1 inside `Hill.Top`; the rocks' and the beast lair's tops are flat at their volume's top; the
  ruins', the ruined corner's and the rubble field's floors stay at ground level (Areas: models stand on the table inside).
- `StoreyRuin.Walls` holds the walls' stretches and openings; `StoreyRuin.Volumes` turns them into the prisms the catalog entry
  declares (table frame, y to the back, the mesh's −z), and `StoreyRuin.Build` lays the courses inside the same stretches. Change a wall there and
  both follow. Masonry stays within 0.25" of the prisms, the openings are clear, and nothing hangs under the floor's 0.25" (`StoreyRuinTests`).
- `Bunker.Short` and `Bunker.Long` hold the bunkers' walls and openings, `Plan.Volumes` the prisms their entries declare, and `Bunker.Build` casts the
  concrete inside the same ones. The outer faces stand 0.12" in from the footprint, under the roof's eave; what lies at the walls' foot, the door leaves
  and the rungs fill that strip. A slit's sill is at 0.6", under the 0.625" eye of a model 1.25" tall. A doorway runs up to the roof: a model climbs over
  a floor's edge only where no wall stands in it, so the doorways are the way up (`BunkerTests`, `BunkerPlayTests`).
- An ork deck is flat on top at its height, its beams are inside the 0.25" it collides as, and below it only the corner posts stand, all
  within 0.4" of a corner. Its outermost planks have straight edges on the piece's own edge, so decks placed end to end read as one.
  The ramp's high end is the back (the mesh's −z), its boards one plane (`OrkKitTests`).
- A hillside block is turf level right out to the footprint's edge at 2", its bank inside the footprint, so blocks side by side make one top and one stands on
  another. The turf's material is not `Brushed`: a pale edge would draw the join (`HillsideTests`). The path's high end is the back (the mesh's −z).
- At most 50 000 triangles and 3 MB per file, 80 MiB for all of them (`Budget`); `GlbPreflightTests` also checks the shipped files. The tests judge winding in the
  authored inches, where a thin piece's slopes are as drawn.
- Godot's runtime glTF import leaves vertex colours off on a mesh's first primitive; `MeshLoader` turns them on, and takes a
  node whose surfaces are all alpha-blended out of the shadow pass.
- A full run into `client/content/builtin/terrain` also writes `meshes.sha256` (`Stamp`): the hash of this folder's source
  and of each shipped mesh. The tests fail when either differs, so run the full generator after any change here. They do not
  compare against a fresh build: MathF's last bits differ between C runtimes (WSL against the release's SDK container), and a
  welded vertex or a colour byte on a rounding boundary then lands differently.

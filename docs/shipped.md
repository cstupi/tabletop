# Shipped

What each batch built, with the owner's rulings made along the way. `docs/handoff.md` holds the current state.

## 2026-12-31, copying terrain in setup

- Ctrl+C copies the selected terrain piece with its look, facing, scale and edited volumes; Ctrl+V pastes it under the pointer, as often as wanted, landing
  as a dropped tile does. Ctrl+D puts a copy edge to edge with the selected piece: right, left, back or front of it, the first side that is free.
- The new piece is selected, so Ctrl+D again carries the row on. In both apps; Godot's keys can be rebound.

## 2026-12-31, hillside pieces

- Six pieces under Hillside, for building a large hill by hand (owner's request): hillside (24"×12"), half (12"×12"), corner, summit (12" round), each 2" high;
  hill path (4" wide, up 2") and cliff (12" long, 4" high, impassable). Blocks butt together and stack. The random table never lays them.
- A block's slope is steep: climbing it is difficult, walking off it or along joined blocks is open ground. The path is open ground both ways.

## 2026-12-31, looks for terrain pieces

- The same piece, size and rules in different looks (owner's request): forests (pines, autumn, dead, birches), dense vegetation (tree ferns, palms), deadly
  vegetation (giant fungi), crater (flooded, cluster, broken paving), large rock (spires, boulders), hills (rocky), barricade (scrap, crates), ruins (collapsed).
- One tile a piece. Each piece added takes the look fewest on the table have, a random table mixes them, and the terrain card's Look changes one.

## 2026-12-31, city surfaces and fortifications

- Four table surfaces: city block, ruined city, medieval city, industrial. The cities' streets run every 12" round blocks about 7" square, so a 6"×6" building
  stands on a block.
- Six terrain pieces under Fortifications: palisade (6") and long palisade (12"), 2" high; bunker (7"×4.5") and long bunker (12"×4.5"), 3" high; long
  sandbags and a long low wall, 12" long and 1" high.
- A bunker has slits at the front and both ends, 0.6" to 1.4" up, doorways at the back, cover inside, and a flat roof models stand on. A model
  climbs onto the roof at a doorway; its walls are impassable.

## 2026-12-29, terrain with levels

Spec `2026-12-29-terrain-with-levels-design.md`.

- Eleven pieces: a two-storey ruin with windows on both floors, and an ork village of separate pieces (two walkways, platform, ramp, ladder, railing,
  hut, watchtower, palisade, gate). Each is placed by hand like any other piece: no snapping, no ready-made sets, ramps and not stairs (owner rulings).
- Units move under a raised floor, onto it and along it, up to 3" of climb a step. A base has to rest wholly on a floor; floors side by side count as one.
- A dragged model goes onto the deck the pointer is on, else keeps the level it started on (owner ruling). Page Up and Page Down step it, in both apps.
- A click or a drop on a deck places on the deck. No model is placed on a wall's top or over a floor's edge.
- A ramp or walkway pushed up to half an inch into another stays level with it.
- A floor blocks sight through it and does not hide the models standing on it. Shooting out of a ruin gives the target no cover from that ruin's walls.
- A catalog entry may hold several volumes. A table holds 128 pieces, 32 volumes a piece, and 1024 volumes and 16,000 characters of notes in all.
- **Wire.** Protocol version 6: move questions carry `Climb`. An older client is refused as it connects.

## 2026-12-27, the AI plays Age of Fantasy

Spec `2026-12-27-ai-armies-and-levels-design.md`.

- Add AI works in an Age of Fantasy 3.6 game, on every level, with one of five armies of exactly 750 points: Human Empire (Balanced), Orcs
  (Aggressive), Chivalrous Kingdoms (Fast), Shadow Stalkers (Ambush), Dwarves (Slow).
- A lobby moved between Grimdark Future 3.6 and Age of Fantasy 3.6 keeps its AI, which brings an army of the new game. Moved to 3.5.1, the AI leaves.
- On Medium and Hard a charge brings every model it can into the fight, in both games, and the look-ahead starts in round 2.
- With equal armies, 300 games over the five armies: Medium beats the first AI 56%, Hard beats it 62%, and Hard scores 54% against Medium. In
  Grimdark Future, over its five: Medium 59% (300 games) and Hard 63% (200) against the first AI.
- On Medium against the other four, 240 games each: Dwarves 56%, Orcs 56%, Human Empire 50%, Chivalrous Kingdoms 46%, Shadow Stalkers 42%.
- **Wire.** `RulesOptionsMessage.Computers`, the offer under the new rule set. An older client keeps the offer it connected with.

## 2026-12-27, AI armies, play styles and Hard

Spec `2026-12-27-ai-armies-and-levels-design.md`, module `ai/`.

- Add AI draws one of five armies, each exactly 1,000 points of 3.6 with a style: Battle Brothers (Balanced), Orc Marauders (Aggressive), Dark Elf
  Raiders (Fast), Alien Hives (Ambush), Robot Legions (Slow). Its row shows army, style and points. A change of level keeps the army.
- Levels are Easy, Medium and Hard. Easy plays as before; a game's Normal goes on as Medium. Medium and Hard play the rest of the game out in rough
  before each activation. With equal armies Medium beats the old Normal 60% and Hard beats Medium 58%.
- It weighs the rules of whatever army a player brings, read once as the game begins.
- A unit split by casualties rejoins when either part can reach the other, equal halves included (owner ruling).
- A Scout placed by an army with Re-Deployment stays where it was placed; it was taken straight back off the table.
- The question that places a Reinforcement copy carries its reach from the table edge (`PieceSelection.EdgeReach`).

## 2026-12-26, an AI opponent

Issue #38. Spec `2026-12-26-ai-opponent-design.md`, module `ai/`.

- The creator seats an AI on the other team of a two-team Grimdark Future 3.6 game with alternating activation: Add AI on an empty team's
  column, Easy or Normal, changed or removed on its row, in the lobby, in setup and while deployment waits.
- It brings Battle Brothers, exactly 1,000 points (owner ruling), an army of its own that no account holds.
- An activation weighs every unit, action, destination and target: wounds dealt, what the enemy can do to it there, the objectives, and the
  unit it stands in the way of. How far it moves is part of the choice. The limit is 10 s an activation (owner ruling); the longest seen is 3.2 s.
- Easy picks among its best six choices instead of the best. Normal beats Easy in 72 of 100 games and a random player in 100 of 100.
- The combat log gives the AI's reason under each of its activations, in the game and in the replay.
- Undo skips the AI's actions and goes to the player's own last one, since the AI would take its action again at once.
- `ai/` references `libs/` only. The game server knows `IComputerOpponents`; `server/game/Computer/ShippedComputers.cs` alone names the module.
- The Godot combat log stays at its newest entry when its panel changes size.

## 2026-12-26, teammates place a unit together

Issue #128. While a team's unit is being deployed, every player of the team sees one set of models and may drag, place or cancel them; before, the first to click kept the others out until they placed it, cancelled or disconnected.

Rulings:
- Any teammate may move the models at any time. Whoever moved them last is in control, and the models stay where they were left.
- A click on the empty table does nothing while the models are down.

- **Wire.** `Presence.Take`, the order in which teammates took the layout. A client that sends none counts as 0, so an older one cannot take the models back.
- **Server.** A Place of a unit that is already placed is refused under every enforcement setting (`HandMoves.AlreadyPlaced`); Silent and Warn let a late one move it.
- **Godot client.** `DeployView.Holder` and `DecisionBox.Follow`. The browser client still shows the unit only once it is placed.

## 2026-12-25, fewer clicks, second pass

Issue #152. Questions with one sensible answer are no longer asked. Unfinished games play on under this; a question already open or answered in one still reads.

- **Shooting.** The target card opens at once, with a Don't shoot button; the Shoot or Don't shoot question before it is gone.
- **Extra attacks.** Predator, Primal, Bloodborn, Clan Warrior, Royal Warrior and the like roll at once. A Hazardous weapon's are still asked for.
- **Reanimation.** Always restores, models before wounds. It asks which model returns only when more could return than the roll restores and they differ in weapons, rules or wounds. The log reads `1 model restored` or `2 wounds healed`, where it said `wounded`.
- **One target.** A Charge, a spell and Retreating Strike with one legal target take it.
- **Engine.** `Complete.Answer`: a step that took its one target logs it as `StepCompleted.Answer`, where the clients, the log and the simulator read a picked one.

## 2026-12-25, the 3.6 army rules play as the books print them now

One Page Rules reworded 43 Grimdark Future 3.6 army rules and 21 Age of Fantasy ones after they were first entered. The texts are the books' again, and 27 Grimdark Future rules play differently; Age of Fantasy already played this way. Every unfinished 3.6 game moves to them. 3.5.1 is unchanged.

- **"Over 9"/6" away" is gone.** Rules that help an attacker (Devout, Ferocious, Havocbound, Infected, Targeting Visor, Versatile Warrior, Warbound, Watchborn) work against the closest valid target. Rules that help a defender (Changebound, Darkborn, Hive Bond, Hold the Line, Knightborn, Machine-Fog, Melee Shrouding, Ranged Shrouding, Screened, Shadowborn, Versatile Defense) work until the unit has activated and moved that round; Darkborn, Shadowborn and the two Shroudings worked always before.
- **Changed numbers.** Fragment, Obliterate and Reap re-roll successful Defense results of 4-6 (was 5-6), and Fragment works on Defense 4+ to 6+. Targeting Visor deals an extra hit on a 6 to hit (was +1 to hit). Enhanced Darkborn and Enhanced Shadowborn always take 4"/2" off the attacker's range (was 8"/4").
- **Simulator.** `SuiteCatalog.Army36R.cs` plays them through the Age of Fantasy games' builders.

## 2026-12-25, renaming a unit

Issue #89. The army page renames a unit from its heading, as it renames the army. `UnitPatch` takes an optional `Name`; a name alone leaves the unit's meshes, and a Reinforcement copy is renamed with its original. A game keeps the names it was created with; a new game takes the new ones. Re-importing takes the list's names again.

## 2026-12-25, UI scale up to 200%

Issue #157; spec `2026-12-25-ui-scale-200-design.md`. The slider goes to 200%, and every page fits a 960x540 view, which is Full HD at 200%.

- A window too small for that view draws at a smaller scale than the setting: 133% at most at 1280x720, less at a larger text size. The setting keeps its value, and the scale follows a resize. A window under 960x540 draws under 100%, where its buttons were off the screen before.
- **Play.** A view under 1280 wide has its own row table, `HudFrame.CompactPlay` (ported to the viewer): the open log takes the left column in the roster's and the card's place, and the header gets the width up to Undo and two tighter fits. Deployment's large turn line shrinks to fit there. In every view the toasts and the loading strip draw over the panels.
- **Pages.** Options puts the description under the rows; the key overlay stacks its groups and scrolls; the setup key hints drop from the end; the Terrain tool scrolls in a low window; the top bar with three or four teams drops the chips' titles, then cuts End setup; setup's toasts stand over the terrain card; the undo prompt cuts a long roll.
- Left alone: the 3D table still draws at the view's resolution, so it is soft at 200%.

## 2026-12-24, offering a Charge costs less in a Teleport game

Issue #156. In an all-Teleport game the slowest command took about 290 ms, most of it building jump reaches to decide whether to offer a Charge; it now takes about 120 ms, and the mean command 14 ms, from 27. No rule changes.

- **Rules.** `ActivationChoices` and Instinctive ask `GfMelee.HasChargeTarget`, which stops at the first enemy unit in reach, the nearest tried first. `ChargeTargets` still lists them all, in the same order.
- **Geometry.** `Movement.ContactInReach` takes several targets, models of one unit, and builds one `MoveReach` for them, where each pair of models had its own.
- **Tests.** Over random tables, the several-target answer equals a reach built for each target; `HasChargeTarget` equals a non-empty `ChargeTargets`. `EngineWork` counts contact searches, one a model and enemy unit, and `CommandCostTests` limits them over `reference-teleport`.

## 2026-12-24, anyone can time the server

Issue #156. `dotnet run --project sim -c Release -- timing <scenario> [--seed N]` replaces the scratch program the issue's figures came from.

- **Simulator.** `timing` plays a game twice: the first counts `EngineWork`, the second is timed. It prints the times by command kind, the slowest three, the counts and a hash of the events, which shows whether two builds played the same game. `reference` and `reference-teleport` are the issue's two games.
- **Tests.** `CommandCostTests` plays the catalog's `reference` with the same counter; its limits are unchanged.

## 2026-12-23, a command costs the server less

Issue #156. A command had gone from about 4 ms to 33 ms since October, most of it collecting rules for charge distances. No rule changes.

- **Engine.** `Lookup.WeaponProperties` returns at once when no weapon is asked about. `IGameRules.HasLegalTurn` answers "has this team a turn?" at the first option. `EngineWork` counts rule gathers and weapon searches.
- **Rules.** `ActivationChoices`' second charge search reuses the first's distances; `SlowestDistance` settles its slowest model again only for a recorder.
- **Tests.** `CommandCostTests` limits both counts per command over the reference game.

## 2026-12-23, Teleport and Ethereal in one drag

Issue #153; spec `2026-12-22-teleport-in-one-drag-design.md`. A move that may have a Teleport or Ethereal placement in it is one drag and one Commit; the
game finds where the jump goes.

Rulings:
- The 1" from other units holds only where the move ends, a jump's ends on the way included.
- A jump that lands in difficult or dangerous ground counts as moving into it; one that goes past it does not. Models may cross one by one.
- Ethereal works exactly as Teleport does, with its 6" taken off the walk. Both rules are the model's own: a joined Hero without Ethereal walks its full 12".
- The jump is never counted as walking. A model that has to walk through difficult ground holds the whole unit's walk to 6"; a model with a jump keeps it on top.
- The jump may still be taken by hand: the walk's and the jump's bars are buttons, and the lit one is what the next drag spends. The old rule, Use steps are gone.
- An undone move's path no longer stays on the table (both clients, any move).

- **Engine.** `MoveRegion.Jumps` and `Slowed`, `Destinations.Jumps`, `ModelsMoved.Rule`; `GfMoves.Jumps.cs`. One step records walk, jump and walk, so one Undo returns the drag. The old prompt stays on a Hold, just after leaving a Transport and for an Aircraft. A charge's reach and a Transport's count each model's jump.
- **Geometry.** `JumpField` and `MoveReach.Jump.cs` replace `JumpReach`: one field gives the area, the drag's limit, the route and the charge offer. `ReachMesh` walks an area by quarter cells, so one crowded cell no longer holds up the rest.
- **Clients.** The fourth band (dotted), the dashed jump and its label, the card and bar with walk and jump apart, the log line `moved 8" · Teleport 3"`, and the glide in three parts. Godot's dangerous band is striped diagonally at last (its stripes had no table coordinates). The viewer fills each band as outlines and not triangles, which froze the first drag frame. Shot scripts can `drag` and `drop`. A dim flat action on Godot's card looks dim.
- **Simulator.** `AnswerPolicy` jumps on every other move that offers it; a ninth invariant holds each jump to its offer.

## 2026-12-22, a dragged model lands at the nearest legal spot

Issue #150; spec `2026-10-24-held-pieces-lift-over-design.md` → Landing.

Rulings:
- A model dropped within 1" of another unit lands at the nearest spot in reach that is not, under every enforcement setting; Alt places it exactly.
- Each held model finds its own spot, so a formation bends; the player adjusts it from there. Coherency is never snapped.

- **Geometry.** `LandGap` on `Collision.Land`, judged with `Contacts`' own test. **Clients.** `DragBodies.Gap` and the viewer's `gapOf` build it from the Ask's `Separation`; the server is unchanged.

## 2026-12-10, a move may pass within 1" of a unit

Issue #102; spec `2026-11-27-move-through-units-design.md`.

Rulings:
- p.7's "may never be within 1” of models from other units" holds at the landing only: a path may come within 1" of another unit on the way, never through it, and may never end within 1" of one. "Never move through other models or units" still holds along the whole path (the 2026-11-27 ruling). The detour round a unit still counts against the allowance.

- **Engine.** `GfMoves.ContactBreach` no longer judges the path for `move_separation`; a landing within 1" stays `move_separation`, a path through a unit `move_through_models`. Every path the server measures (`Route`, `ApplyMove`, the difficult cap, charge targets, containers in reach, regroup and charge formations, forced moves) goes round each unit's plain perimeter. AoF Traversal is applied only by a path that would go through a unit.
- **Geometry.** `MoveUnits` loses `Separation`; `MoveSpace` drops the grown-perimeter groups; `MoveCheck.NearModels` and `ContactKind.PassesNear` are gone.
- **Clients.** Godot's and the browser's reach area, clamp, ruler, footprint path and contact marks go round the plain perimeters; "passes within 1"" is no longer a mark. A landing within 1" is still marked.

## 2026-11-30, Age of Fantasy 3.6.1 plays its own rules

Age of Fantasy (`age-of-fantasy-3.6`) plays its own core document, hand part and spells instead of Grimdark Future 3.6's; specs
`2026-11-29-aof-3-6-1-rules-diff.md` and `2026-11-29-aof-3-6-1-rules-diff-army-books.md`.

Rulings (the specs' six):
- Transport in AoF plays by Grimdark Future p.15, the only OPR 3.6.1 text for it; four AoF books field Transports.
- Blast's text in twelve AoF books (4") contradicts AoF p.13; the core entry holds p.13.
- "The closest valid target" is judged for the unit, not per model: p.8's valid target for shooting, p.9's for a charge, p.5's unit-to-unit distance; units tied for closest are all the closest.
- "Haven't activated and moved during their activation this round" is false once any model was relocated by a move applied while the unit's own activation was open. A Hold's turn in place, a move outside the activation (the 3" move of a charged unit, a consolidation after another unit's charge, a spell's move) and a deployment do not count.
- Sergeant's core entry holds p.13's text ("AP(+1) on its weapons when attacking"); the books print a shorter one with the same effect.
- Retreating Strike's "ends its move ... after being in melee" is judged once, when the `after-melee` window closes, on where the unit then stands; a unit that did not move is judged where it stands.

Other rulings:
- Aircraft is read as the name plus the rule set's entry (`GfMoves.IsAircraft`); an AoF unit carrying the name plays as a normal unit.
- Retreating Strike is a melee step of its own (`retreating-strike`, `OprGame.RetreatingStrike`), so Grimdark Future logs do not move.
- Generated attacks (Bloodthirsty Fighter) are pushed from `attack-end`, are part of the melee, ask no defender choice and need a living holder.
- A roll whose step also decided is split into roll then gated repeat for three AoF paths (Reckless Piercing, Bloodthirsty Fighter's offer, Retreating Strike's wounds), so a re-roll or edit of those dice counts.
- Traversal is read for every move of the unit; Ethereal and "grounded when activated" clear at the turn's end.
- A Feat's answer is `use_<unit>_<entry>`; the defender's Feat is asked when it strikes, the charger's at melee-start; a Shaken unit is not asked Reckless Piercing.
- Guarded, Sturdy and Hold the Line carry only the `actor_state` condition; Versatile Defense's melee rows drop the Charge condition ("is attacked").
- Both clients list each closest unit under the weapon groups as `<name> · closest` on declare_targets (and tag the aimed chip and charge_target's rows); nothing shows when the Ask carries no closest units.
- Spawn and Split gains from upgrades stay unimported.

- **Engine.** `OprGame.MarksActivationMoves` and `RetreatingStrike`; the `closest_target` predicate and `Effect.OnFail` (migration `041_closest_target.sql`); `GfTargets`; Feats and optional rolls at a point; generated attacks.
- **Content.** AoF's core document (pp.13-15, Command Groups, Transport), its hand part and the generated books and spells.
- **Suite.** AoF games for every played entry (`army:aof-3.6:<uid>`, `spells:aof-3.6:<uid>`, `SuiteCatalog.SpecialAof.cs`); all three rule sets are coverage-gated; five suite games hold on seeds 1-5.
- **Import fix.** A rule gained as an upgrade (Sergeant, Musician, Banner) reaches one model each, in every rule set; an army imported earlier gains them on a re-import.
- **`UnitFormation.Closer`** returns only landings that lower the coherency shortfall, so the server never demands a "move closer together" it then refuses.
- **Limited.** A Limited weapon whose target an earlier group of the same shooting destroyed is spent: the weapons are recorded as used (`limited_<i>_<weapon>`) when the attack counts settle, in Grimdark Future logs too.
- **Activation-end choices.** A choice that lasts "until the end of the activation" (Vinci Tech, Versatile Warrior, Versatile Expert, Versatile Reach, Versatile Attack, Watchborn and their Enhanced forms) clears when the activation ends, in every rule set (`GfNames.ActivationEndChoices`), so a later strike back gets no bonus; Grimdark Future logs gain the clear.

## 2026-11-13, v0.1.42, clause tests, importer check, whole-list games

Clause-by-clause tests written from the 3.6.0 rule texts (`tests/Tabletop.GameServer.Tests/Clauses*Tests.cs`) and the engine
fixes they asked for, applied to 3.5.1 where its text says the same.

Rulings:
- No Retreat answers only "a Morale Test that causes it to be Shaken or Routed": an already-Shaken unit that does not rout rolls nothing.
- Transport capacity (p.15's spaces) holds for embarking in play as for deploying inside.
- Ravage and Regenerative Strength wounds are taken in melee: they set off Deathstrike, Retaliate and Self-Destruct.

- **Activation.** Coordinate offers a Shaken friendly unit, which spends the activation idle and stops being Shaken; Surprise
  Attack's "first time this unit is activated" counts an idle activation.
- **Asked instead of forced.** Reanimation's restores (`reanimation`, one Ask per roll), Takedown's model pick may be passed
  (`takedown_target`), Takedown Strike before it strikes (`takedown_strike`), Caster Group's caster at the first round start and
  when it is killed (`caster_group`).
- **Attacks.** After a Rush only the models Quick Shot is live for shoot; Takedown Shot fires only at the model's other weapons'
  target; a Limited weapon is used only when its model attacked with it.
- **Deployment.** A unit inside an Ambushing Transport neither seizes nor contests in the round it arrives, disembarked or not;
  Ambush Re-Deployment's unit is an Ambusher at the next round only; a Transport without room is not offered to embark in.
- **Destroyed.** A Rout counts as destroyed (p.10, both editions): Frenzy and Vengeance tokens, Split's new unit before the last
  model goes, and Reinforcement's copy next round.
- **Markers.** Piercing Frenzy and Piercing Growth tokens stay for the game (an AP grant derived from a marker was spent at the
  first attack's end).
- **Reinforcement.** The copy is offered at the start of the round after its original was destroyed and at no later one; it is
  snapshotted on its original's mesh, base and height (`Army.WithCopiesBodied`); the web's army page and the army counts leave copies out.
- **Import.** Every unit and upgrade option of every book is imported and held to loadout invariants (`ArmyBookLoadoutInvariantTests`);
  the importer replays the export's selected upgrades over the book loadout (`ArmyForgeModels`), so a replacement's gains go to the
  model that gave up its targets; 2x weapons give two copies; combined entries keep their own loadouts; Takedown Shot and Strike make X attacks.
- **Whole-list games.** Four Army Forge lists (Goblin Reclaimers, War Disciples, HDF Artillery Blob, Ratmen Clans) are lifecycle
  shapes played to the end of round four against the stack (`sim/Lifecycle/Armies/3.6/lists/`).
- **v0.1.41.** A mesh pick sets the row it was opened from; alike models are one row with **per model** under it.

## 2026-11-12, v0.1.40, army rules audit

Every special rule of the 49 3.6 army books (412 names, 288 spells, 90 generated wrappers) read against its text, and three Army Forge
lists (Goblin Reclaimers `nsYPyI5HHwNM`, War Disciples `pW2ex9C2oidG`, HDF Artillery Blob `ipY2KtxH4tJG`).

Owner rulings:
- Instinctive: "still allowing moving (but requiring shooting the closest thing) OR charging".
- "Some rules and auras are FROM specific models and if those models die the aura goes away."
- "The unit would only move as fast as its slowest model to retain cohesion."
- "The asigning of mesh's also needs to let the user know which one is the banner model".

- **Mixed units.** A joined Hero's or a partial upgrade's rules act for the models that hold them and no others: a weapon group resolves
  in parts per carrier (`GfGroups.Split`), `holds_property` is judged over the party, a "This model and its unit" rule reaches the whole
  unit while a carrier lives, attack-start rolls and pick-one-effect choices are offered to the holders (`GfHooks.HolderParties`),
  Frenzy and Growth tokens reach only models with the rule, a Takedown judges the picked model alone.
- **Movement.** A unit's Advance, Rush and Charge distance is the least over its models (`GfMoves.SlowestDistance`); one Immobile,
  Cumbersome or 3.5.1 Artillery model restricts the unit.
- **Instinctive.** Charge when one is open, Hold or Advance when it can shoot, never Rush; holds for a unit a model without it joined.
- **Arithmetic and scope.** An AP reduction (Fortified, Guardian, Primeborn, Piercing Debuff) comes off a hit's total AP once, per-die
  AP included; hits no weapon dealt (Impact, rule-hits) take no weapon-worded rule; Heavy Impact's AP(1) is its own model's hits;
  Dodge and 3.6 Impact are off while Shaken; Crossing Attack rolls per model that crossed; 3.6 Banner is morale from shooting or melee.
- **Choices.** Asked instead of forced: Protection Feat (`use_rule`), the "may roll +1 attack" rules (`extra_attacks`), Spotter and Tag
  tokens (`remove_tokens`, once per target).
- **Other.** Ambush Re-Deployment after a Coordinate activation; Casting Buff picks a Caster Group's caster.
- **Import and web.** An upgrade that arms nobody takes no weapon slot; a slot carrying an upgrade the rest of its entry lacks is named
  for it (`Infantry Squad (Company Standard) 2`); the army page lists under each model the weapons and rules that set it apart.

## 2026-10-30, Grimdark Future 3.6.0 as a second edition

Branch `gf-3-6-0`, not tagged. Specs `2026-10-29-rule-set-versions-design.md`, `2026-10-29-gf-3-6-0-rules-diff.md`,
`2026-10-29-gf-3-6-0-rules-diff-modules.md`.

Owner ruling (2026-10-29): "both rulebooks stay playable. 3.6.0 is a second rule set beside 3.5.1, built by copying the existing
rules and changing what differs; each game chooses one; existing and unfinished games stay on 3.5.1; new games default to 3.6.0."

- **Two rule sets.** `grimdark-future` stays 3.5.1 (its content hash is pinned by a test); `grimdark-future-3.6` is 3.6.0. A
  difference that is a number or a yes/no is an `OprCore` value (`OprCore.Of(state)`); a step whose logic changes has a 3.6 copy
  beside the 3.5.1 one in the sequence catalog; a rule whose text changes has its `ruleText` replaced in the 3.6 core file. The
  lobby offers the set by name; `rules_options` carries the catalog, zones and terrain words; the protocol version is 5.
- **Armies know their edition.** `army.edition` (migration `023_army_edition.sql`), `PickArmy` and `EndSetup` refuse a mismatch;
  the pickers' "3.5 list" and "3.6 list" reasons name the army's own `edition` field. The generator writes books per edition
  (`generate --edition 3.5|3.6`): 49 3.6 books, 196 spells.
- **Rules built for 3.6.0:** the core and special-rule differences, the 3.6 hand part and generated rules, spells, reserves, strike-turn
  rolls, dice moves, placement distances, Steep terrain (`025_steep_terrain.sql`), foreign to-hit penalties
  (`024_foreign_to_hit_penalties.sql`), and the AP floor on parameter rows (`026_parameter_floor.sql`).
- **Rules suite:** 631 games (3.5.1 308, 3.6.0 323), coverage 3.5 545 of 545 and 3.6 515 of 515 (61 not automated).
- **Rulings taken in the build:**
  - The printed Army Forge spell text is the authority over its structured fields.
  - A spell whose effect is a token loss, whose attack type is empty, or whose grant is undefined or text-only is text-only in 3.6.
  - Counter in Melee is read as Counter, not as a Counter-Attack rename.
  - Enhanced Watchborn is Watchborn without the range band.
  - 3.5.1's AP rows that print "to a min. of AP(0)" (Fortified, Fortified Growth, Guardian, Primeborn) carry `floor: 0`, a rule fix
    that moves every 3.5.1 game; the rest of the 3.5.1 content is byte-identical.

## 2026-10-24, v0.1.24

Released as v0.1.24.

- **Graphics settings** (spec `2026-10-24-graphics-settings-design.md`): Settings → Graphics: Display (Windowed, Fullscreen
  borderless), Quality (Low, Medium, High: MSAA, shadow splits and atlas, render scale), Render scale 50–100 % (FSR 1 below
  100 %), VSync; `Core/GraphicsSettings`, `Table/GraphicsApplier`. The table's `SubViewport` had no MSAA before; Medium is today's
  shadows with 2× MSAA. The window's size and position are kept.
- **Browser play** (spec `2026-10-24-browser-play-design.md`, plans `2026-10-24-browser-play-{a,b,c1,c2,d1,d2,d3,d4}*.md`): every
  signed-in player sets up, plays and replays games in the browser at `/viewer/` (the website header's **Play**), models as
  circles on the 2D board; Godot and the browser share a table.
  - Tables: `Tabletop.Content` `RandomTables` lays a planet's rolled terrain on the table, the same count of each kind per team
    (mirrored for two teams, one per team per round for three or four); `POST /v1/layouts/random`; four predefined 72×48 tables
    at `GET /v1/layouts/builtin`; Godot's Setup has the planet pick, Random table and the predefined tables. Wasteland reaches
    15 % difficult, which is what p.19's table holds (p.12's thirds are guidelines).
  - `libs/Tabletop.Geometry.Wasm`: Geometry compiled to WebAssembly (`viewer/src/lib/geometry/`, about 1.7 MB brotli, loaded
    only for setup and play); `scripts/geometry-wasm`, compose one-shot `geometry-wasm`; `/viewer/` CSP allows
    `'wasm-unsafe-eval'`. `RangeOutline` and `Contacts` moved into Geometry; the client calls them.
  - Viewer: games list, create, join, leave, end, delete; `GameConnection` (refusals matched by message id); lobby; setup
    (terrain, markers, zones, layouts, random); play (decision box for every Ask mode, drag moves and deploys landing as
    Godot's, contacts, refused commits, combat log matching Godot's on the fixtures, unit card, dice, Undo, header, roster,
    range rings, sight check, menus, waiting panel); replays on `/ws?watch=1`.
  - Stack tests (`cd viewer && TABLETOP_E2E=1 npm run test:e2e`) play lobby to setup, deployment drags, a refused move, and a
    whole round from the browser modules. The whole-round driver always holds, so move, shoot and assign Asks are covered by
    unit tests only there.
  - Not built: the browser's level keys (it always drops lifted), the reach outline, closest-base lines, a Leave menu item,
    banners beyond the roll-off.
- Validated on `main` after the last merge: unit suite all green, E2E 425/425, viewer 744 unit and 4 stack tests, web 128,
  rules suite 306/306 in process. Nothing has been looked at on screen yet.

## 2026-10-24, v0.1.23

**Tagged: v0.1.23** (pushed). Specs `docs/superpowers/specs/2026-10-24-*`, plans `docs/superpowers/plans/2026-10-24-*`.
- **Held pieces lift over.** Every pick-up is lifted: models and terrain go straight to the cursor over everything, drawn
  0.5" above what is under them, a ring marking where they land; the drop lands at the nearest clear spot (a model within its
  reach in a move step, searched 24" out; a terrain piece clear of Impassable pieces). PageDown/PageUp step the held pieces
  down or up one surface (`HoldLevel`); at a level they slide along what is at that height and pass under a Solid with room.
  `Battlefield.Settle` and setup terrain edits (`DraftEditor.Rest`) rest on the open surface nearest the Z sent; without an
  overhang that is the old rest.
- **Sound effects.** Shoot, melee, move and wound cues (`SoundCues`, `SoundPlayer`), once per cue per live batch, never on
  catch-up, replay or undo; WAVs synthesised by `scripts/Sounds` into `client/content/sounds/`. Settings: Sound, Volume.
- **The roll-off result.** The roll-off no longer opens a Continue for every team (it still gates under the wait setting,
  which only the rules suite uses for fixed dice); a game stopped at the old gate resumes (`SequenceInterpreter.StaleGates`).
  Every client shows "Team k goes first" with each team's roll for 4 s ahead of the turn banner (`RollOffBanners`; the
  ranking step writes `rolled_<ordinal>_<k>`).
- **Four-team games.** Lifecycle shape `four-teams` (8 accounts, 2 a team, four army books) and `FreeForAllChecks` over every
  shape; `FourTeamGameTests`; suite game `core-four-teams`. Fixed: a game of three or four teams started setup with only the
  two long-edge zones, so teams 3 and 4 could deploy anywhere; it now starts on p.50's four corner areas
  (`ZoneStyles.FreeForAll`), and a team created during setup moves default zones to the corners.

- **Decision box hover.** Hovering an option's button lights its unit in `Palette.Hovered` and darkens the other choices, so
  same-named units tell apart.
- **Web: mesh pickers by folder.** The army page's pickers list one library folder (and its sub-folders), the army's choice,
  kept in the browser per army (`web/src/lib/armies/folder.ts`).

Validated on the merged `main`: unit suite all green, E2E 425/425 (the seven lifecycle shapes included), the rules suite in
process 306/306 and over the socket 305/306: `battle-brothers-re-deployment` stopped with `NoAskNoEvents` after its
re-deploy in the full socket run and passed three runs alone, so it reads as the socket driver's step timing under load
(`sim/Run/RunLoop.cs`), not a rule.

## 2026-10-20

**Tagged: v0.1.22** (the owner deploys and says which is live on the home server `docker1` at
`https://tabletop.cstupi.com`, files at `https://files.tabletop.cstupi.com`).

On `main` and pushed (`68a242bc`):
- Owner ruling: "If a rule FIX is released it shouldnt publish a new version. everything should move to it.. its a fix".
  Every game not ended runs the set the game server seeded for its game rules: repinned at hydration, grants matched to the
  new set by entry and position path (spec `2026-10-19-games-follow-the-current-rules-design.md`). Checked live: a `playing`
  game on the old set moved on connect (one Information line); the ended TestAmbush kept its set.
- The lifecycle suite (spec `2026-10-20-lifecycle-suite-design.md`; `sim lifecycle`, `LifecycleTests` E2E): six shapes
  (`two-players`, `self-play`, `team-game`, `late-joiner`, `ambusher`, `leave-and-delete`) from `POST /v1/games` to delete,
  every step over `/v1` or the game socket as the client does, the status asserted at each step, the new game on the newest
  set (Fanatic, Ambush, Death Bolt present), `ended` in the row, replay over `/ws?watch=1`. Armies come from the dev-mode route
  `POST /v1/dev/armies/import` (a list body, the fetched import's code). It closes the gap the sim's socket driver leaves:
  `SocketRowSeeder` writes rows and starts games at `playing`.
- A player who left a lobby or setup game (the client's Leave: `POST /leave`, then the socket closes) stayed in the game server's
  lobby until the next edit, and `EndSetup` snapshotted the leaver's army onto the board. The session now reads the participant
  rows again on every lobby/setup connect, on a participant's last socket closing, and at `EndSetup` (`LobbyLeaveTests`).
  Found by the lifecycle suite.
- `GET /v1/properties` lists the newest seeded set first, so the create dialog defaults to the current rules. A set a failed
  `PropertiesStoreTests` run left in the dev DB ("Core 25453bf2", no army-book rules, no spells) sorted first by name, and 28
  dev games, the owner's Test and TestAmbush among them, ran without Fanatic and spells. The test now cleans up in `finally`.
- Casualty pick: a click on a picked model that can take no more puts it back (`CasualtyPick.Click`); a Clear button.

Next: a release when the owner says "tag it".

Release flow: tag `vX.Y.Z` on main and push when the owner says (owner ruling: "tag it" means tag and push at once, no
extra pre-tag run; the release runs its own tests); on docker1 `git fetch --tags && git checkout vX.Y.Z && scripts/release
--deploy home --version vX.Y.Z` (tests in containers, client built in the Godot builder container, publishes `releases/`
and `builtin/`, deploys). The owner's other Claude sessions take instructions over Remote Control: `docker1-logical-curry`
(server; it cannot run superuser DB queries without the owner's approval) and `syn01-piped-castle` (NAS; no root).

## 2026-10-19

Released on 2026-10-19 (v0.1.20–v0.1.22), beyond the bullets below:
- Setup: the print dropdown changes the board and names the board's print; Q/E held turn a held piece or models smoothly
  (120°/s, Shift 30°/s; `CameraFocus.HeldTurn`); Clear terrain (asked first; `ReplaceDraft` of the draft without terrain,
  which gives markers and zones new ids); the Ruins planet pack (`Planet.Ruins`: `ruined-corner`, `ruined-wall`,
  `rubble-field` meshes, the built-in mesh cap 40 MiB).
- Deployment: a model arriving with Show hitboxes off no longer throws in `TableView.Redraw` (it froze placement and lost
  the unit); placing after an undo (`DeployView.MidDeploy` reads the live log); one account on both teams follows the
  latest of its teams to start a turn or answer an Ask between turns (`Seats.Acting`), so the camera no longer swings to
  Team 1 and a round boundary's Ambusher pick can be placed; the decision box places a pick by any team of the account.
- `Session` raises each subscriber on its own (`Handlers.Raise`): one that throws no longer skips the render mark.
- The log over the dice tray no longer throws in `GameScreen.Layout`.
- The terrain-mesh staleness test reads `scripts/TerrainMeshes/meshes.sha256` (source and file hashes): a fresh build differs
  between C runtimes (v0.1.19 failed its release tests on it).

Seen in the real client on 2026-10-19 (WSLg harness): deployment with hitboxes off and on, self-play handover, undo then
re-place, print changes, held Q/E, Clear terrain. Not yet seen in the client: the Ambusher placement in self-play, the Ruins
planet pieces on the table, the movement area and bent ruler. In the harness no dropdown list opens (no keyboard focus).

Leads not reproduced (2026-10-19 client validation):
- Ctrl+Z pressed three times in a row each reported "Undone to #17" and stopped; the log's Undo to here still worked. A
  second run stepped back normally.
- A self-play Fanatic game reset to the round-0 roll-off between client restarts, losing its placements.

Dev-stack leftovers from 2026-10-19: games `repro soul-snatcher-cults-fanatic …` (several), `Validate setup`, and the
tabletop-look staging games under `look-dev`; delete when convenient. Leaked test sets (`Core …`, `GF test`) stay in
`management.properties`; deleting one needs its games deleted first (owner's call).

Built since v0.1.1 (details in the design docs and module AGENTS.md):
- **Client:** release builds always use their built-in servers; dev builds use `Tabletop-dev` and say "(dev)". Built-in
  content (catalog `client/content/builtin/catalog.json`, 33 terrain meshes from `scripts/TerrainMeshes`, 7 board prints from `scripts/TableTextures`) is
  packed as the fallback and published to MinIO `builtin/` by each release; `GET /v1/builtin` serves it and clients switch
  when `Tabletop-Builtin-Version` changes. Placement ghosts draw the model's mesh. Unit card groups like models with wound
  totals; terrain details/controls live in the unit card's slot (`TerrainCard`). Ruler: hold Ctrl (starts under the
  cursor), H toggles 2D/3D (`TapeMeasure`, `Measurement` mode on the wire), M click-click. Spell hover text on cast options
  and log rows. Terrain turns in setup (Q/E held turn it smoothly, Shift slower; card/menu when selected); drags slide along contacts.
- **Game flow:** deployment waits until every team has a player and an army (`WaitingForPlayers`; owner ruling: "You need
  an army on your team.", so a seat with no army does not hold it); a participant row is a seat (one
  team, one army, migration 018); one account may hold several seats (self-play); team games per p.50: turns alternate by
  team, and either player of the team takes the activation (and the deployment) with any unit of the team and answers every
  Ask to the team (owner ruling: "Either player from the team can take the activation across any unit in their team."). Under strict a team may not
  pass while a unit can activate (p.7). A unit set aside during deployment withdraws the stale deploy Ask
  (`SchedulerBase.Withdrawn`), including on hydration.
- **Web:** Sci-fi/Fantasy themes; GLBs default to glTF metres/Y-up with a size readout; the mesh preview orbits over the
  table with fill/rim light; asset page has the same scale/orientation tools; uploads land in the open folder; Library
  multi-select with bulk endpoints (≤ 200 ids); `/download` page.
- **Ops:** home stack logs to journald (docker1 caps the journal at 500M); servers log one line per message.
- **Owner rulings:** Caddy routes on docker1 are fine, Caddy config stays out of the repo; never touch Pi-hole; dice are
  never set by hand (`SetDice` is suite-only); behaviour decided in code is verified by unit tests, screen checks are for
  layout and look.

**Open / next:**
- Movement along the path (geometry `docs/design/geometry/movement.md`): a move is measured along the shortest path its base can
  take (p.5), round impassable terrain, other models and the table edge, and round difficult and dangerous terrain when that fits;
  a 12" Rush round a wood is not capped, a model reaches behind an impassable block, a charge goes round to base contact (p.9). The
  client draws one area (owner ruling: *"the visible feedback to users should just show the furthest they could move accounting for
  both if they cross or go around the difficult"*), holds a drag to it, and the ruler follows the bent path with its length. The wire
  is unchanged: each side computes the same path. The client's through-model mark keeps its path on the table and, once the unit
  is capped, within the cap. The sim's random moves go round models as the server allows; eight suite games were given new seeds
  for it. Suite game `core-round-the-terrain`. Not yet seen: the area and the bent ruler in the client.
- **Tabletop look** (spec `docs/superpowers/specs/2026-10-19-tabletop-look-design.md`): seven gaming-mat boards (grass, desert, urban, snow, ash, wasteland,
  alien) from `scripts/table-textures`, drawn through `board.gdshader` with derived normals and anti-tiling on a wooden
  table; `TableLighting` (warm shadowed key, cool fill, sky ambient, SSAO, AgX); every built-in mesh built with its
  detail in the geometry (`Crag`, `Masonry`, `Foliage` helpers), painted by `Bake` (AO wash, edge drybrush) and given
  triplanar surface grain by `TerrainLook`. Built-in content is 39.5 MiB of meshes and 12.5 MiB of prints. A draft now
  accepts Dangerous on Rush and Charge (`DraftLimits`), which the built-in ruins and quicksand carry and setup refused.
  Weak spots: broadleaf leaves read as small triangles close up; the urban and desert mats are bright under the key light;
  the hills' earth bands between ledges are smooth; building facades away from the light are dark.
- One socket suite run on 2026-10-19 failed one game that passed on the rerun; its name was lost. The suite's report file
  (`recordings/suite-latest.md`) now keeps it if it recurs.
- Alien Hives miniatures (owner's request, Army Forge `yrLpcpMH6fIA`): accepted by the owner as good enough to save an army, outside the repo at
  `C:\Users\clays\Downloads\alien-hives\` — `src\` holds the generator (numpy SDF → marching cubes → painted GLB), the
  list JSON and the owner's style reference; `draft\` holds all 12 models (three passes) and a side-by-side with the
  reference; `src\README.txt` lists the gaps. Not yet put on an army.
- Client Replay (`docs/design/client/replay.md`): Home's Replay on a game the player is in (`playing` or `ended`;
  "Games I'm in" lists `GET /v1/games?joined=true`) opens it read-only on `/ws?watch=1`, which the game server holds as a
  watcher for a participant or an admin, ended games included. The replay bar steps by round, turn, action and step,
  plays at 0.5–8×, scrubs, and the combat log follows the position.
- Admin Replays: the viewer's hosted build at `https://tabletop.cstupi.com/viewer/` (web image, no Caddy change). The
  website shows a Replays link to accounts with the `admin` role; the viewer reuses the website's session, lists every
  game including ended ones, and replays a game's log on its timeline over `wss://…/ws` (an admin watches any game).
- Management has no per-request log lines, so a manifest/asset fetch can't be traced in the journal; add an
  Information line per `GET /v1/games/{id}/assets` (game id, asset count).
- Miniatures generated for the owner (power-armour gunner, Soul-Snatcher Cults, Orc BOOM) live outside the repo in the
  owner's Downloads; their generator scripts are in the session scratchpad only.

## 2026-10-17

**Home deployment:** the owner's home server `docker1` runs the stack (`/opt/docker/tabletop`, compose project `tabletop-home`,
`deploy/docker-compose.home.yml`, `scripts/release --deploy home`), behind the owner's Caddy on `gateway_default`:
`https://tabletop.cstupi.com` (web, `/v1`, `/ws`) and `https://files.tabletop.cstupi.com` (MinIO, data on the NAS share
`/mnt/tabletop/minio`; nightly Postgres dumps to `/mnt/tabletop/pg-backups`). Stytch live project with custom domain
`login.tabletop.cstupi.com`. DNS in Route 53 (CNAMEs to `dub.cstupi.com`, updated by the owner's dynamic DNS). Not yet exercised live: `/ws`
end to end, a real sign-up. A management crash exits 139 rather than a clean code (seen when the DB login failed).

**Production path** (`deploy/README.md`): Release images (`server/*/Dockerfile`, non-root, Production) or systemd units,
`deploy/docker-compose.prod.yml`, `prod.env.example`. Caddy and the WAF are the owner's; `deploy/README.md` lists the
upstreams they front. Migrations run as the owner role through `Tabletop.Management --migrate`;
runtime roles `tabletop_management` / `tabletop_game` have DML only (`scripts/postgres/roles.sh`); MinIO signs with a
bucket-scoped service user (`scripts/minio/init.sh`). Dev mode is `ASPNETCORE_ENVIRONMENT=Development` plus
`TABLETOP_DEV_MODE=1` (compose, `scripts/management`, `scripts/game`); `StartupGuard` refuses dev settings anywhere else.
Upstream MinIO images are gone; both compose files use `pgsty/minio` pinned by digest; S3 or R2 is the production store.

**Security hardening** (four reviews: management, game server, deployment, uploaded content):
- Management: the dice seed is server-only (`GameInfo.RngSeed` `[JsonIgnore]`); `ArmyLimits` bounds import and patch;
  uploads go to `staging/`, are hashed and validated on confirm (`GlbHeader`, `ImageHeader`, `UploadLimits`), size caps
  and a locked per-account quota, `UploadSweeper`; asset references must be the caller's; the manifest presigns only
  participants' assets; rate limits per IP and per email behind `TABLETOP_TRUSTED_PROXIES` (addresses or CIDR); 1 MB
  bodies; enums by name; `Limits.Text` on names; new accounts are `Player-xxxx`; generic auth errors.
- Game server: bounded send queue, frame caps (8 KB connect, 64 KB, 512 KB for a layout), per-connection rates, 4
  sockets per account, Kestrel connection limits, JWKS refetch floor with a 1 h stale bound, close at JWT expiry; from
  `playing` a teamless participant is a watcher; `SetConfiguration` creator-only; `PickTeam` takes an empty team, or any
  team when the creator places someone (`ParticipantId`; no client UI for that yet); a throwing `Advance` stores nothing
  and the session stays live; dice per roll clamped to 1000; tables ≤ 144"; draft, army, presence and text bounds;
  asset ids in setup edits must belong to a participant; per-game hydration lock; the draft write is one batch.
- Client: `AssetCache` caps downloads; `GlbPreflight` checks a GLB before Godot parses it.
- Free-text "Mark as having taken…" is refused for an action the rules don't define.

**Releases** (spec `2026-10-17-client-releases-design.md`, `deploy/README.md` → Releases): `client/export_presets.cfg`
(Windows, Linux, macOS; unsigned); `scripts/release-client` exports and uploads to `releases/<version>/` plus
`releases/latest.json`; `scripts/release` builds, tests, publishes the client, installs the web build and deploys
(`--deploy docker|systemd|none`, `--dry-run`); `ci.yml` builds and tests main.
`GET /v1/client/latest` serves 15-minute links to signed-in users; the web app's `/download` page lists them; the
client's update-required screen links to it. The owner releases by hand on docker1.

**Client and web:** feedback text for refusals, closes and HTTP errors (`Feedback`); watcher mode; rename; lobby Players
list with the creator's team pickers; End/Delete/Leave; setup caps shown before sending; Reauth on the open socket;
Spawn/Split ring placement; 1" separation in the move gate; reserve chips; Add a grant. The web app has the client's
Sci-fi and Fantasy themes (`web/src/themes.css`), plain errors, upload progress and a download page.
Claude checks the client on screen itself (WSLg + Godot movie frames + xdotool); right-click popups are not captured.

**Rules:** under strict a team may not pass its activation while a unit can activate (p.7); warn records
`activation_required`.

**Army-book rules:** all play, including Spawn, Split, Reinforcement (reserve units the import adds,
`ArmyBookReserves`) and Takedown Shot / Strike (`ArmyBookAdditions`).

## 2026-10-16

- **Combat log settled** (C below): `main`'s build kept; the `combat-log` branch's extras ported.
- **F** checked over the socket: Shaken, Aircraft, Artillery and No Charge notes reach the wire.
- **Server rules:** a Scout's `set-aside` clears on its deploy turn (p.14); `Lookup.AuraGrants` reads models in play;
  p.15 passengers deploy only with their Transport, and only a unit never deployed and set aside exactly when the
  Transport is (`MayDeployInside`, `hand_move` breach); p.6/p.14 "fully within" the zone is a `deploy_zone` breach before
  round one when the game has zones (`ZoneStyles.BaseFullyWithin`); a Takedown pick offers only models the weapon reaches
  and sees with the target's own models ignored, and cover reads the picked model alone (p.14).
- **Movement:** `MoveRegion.IgnoresTerrain` (wire) keys the Aircraft landing exemption on Aircraft (p.13), not on
  `MinDistance`; a forced move out of a wall applies, one that stays in it is refused under strict.
- **Client:** every model of a move glides; `UnitCard` rebuilds only when `UnitCardContent` changes and keeps its scroll;
  a held model shows its own move region (`MoveRegions`); the drag clamp follows its reach (`MoveRegions.Clamp`); the
  re-grab rule is in Core (`DragBodies.Grabs`).
- **Base shape at import** (spec `2026-10-16-base-shape-at-import-design.md`): import takes `bases.round`, falling back
  to `bases.square` as a `Base.Rect`; there is no choice on the import form.
- **Management:** starter seeding's blob writes share a 5 s budget, so a MinIO outage holds a login at most that.
  Repositories sit behind interfaces (`IAccountRepository` …, `IMigrator`).
- **Viewer:** the live log labels a breached answer.
- **Docs:** `docs/schema.md` and the interpreter design reconciled with the spell library; both split
  (`docs/schema-diagram.md`; `docs/design/interpreter/` index plus `properties`, `resolution`, `decisions`,
  `interfaces`, `operations`).

**Owner rulings, 2026-10-16 (built):** account deletion deletes the games the account hosted and leaves the games it
joined (`IGameRepository.Leave`; accounts are normally locked, not deleted — locking is not built); base height is 1.5 ×
the larger dimension of the imported base.

**Passengers** (spec `2026-10-16-passengers-design.md`). During deployment a roster right-click on my shelved unit
offers **Put in transport: [Transport]** / **Take out of transport**: a hand move placing it `Inside` the still-shelved
Transport (`GfRules.MayDeployInside`: never deployed, matching set-aside, p.15 spaces), no deploy turn spent; it deploys
inside the Transport when that is placed. In play, a right-click on a model of my moving unit offers **Board transport:
[Transport]** when one is in reach. `ModelFacts.DeployInside` carries the choices. Suite game `core-transport-deploy`.
Embarking in play still does not check p.15's spaces.

**2026-10-17:** Ambush placement over 9" from enemy units (p.13, breach `ambush_distance`); under Takedown, Blast's cap and
the defence roll read the picked model (p.14); AP reads `AP(1)`, a granted one `Rending AP(+4)`; a die a rule rerolls carries its
new face's triggers (`RollRecord.FaceTriggers`); rolls, rerolls and modifiers are the rules' alone: `RerollDice`,
`AddModifier` and the log's Reroll / Set die / +1 buttons are gone (protocol 3); `SetDice` is accepted only with `GameServerOptions.AcceptsSetDice` (Development, and the sim's
in-process driver), for the rules suite's fixed dice.
Model against model is 3D (`libs/Tabletop.Geometry`: `Collision.Crosses`, `Slide`, `Separate`, `Distance.BodyToBody`,
movement paths): a model's volume is its base times 1.5 × the larger base dimension, so a model crossing above a lower
one passes it, and the 1" separation is measured in 3D. An Aircraft's placement ignores units and terrain (p.13): no 1"
separation, no impassable landing check; overlap still applies. A body rests on its open surface nearest the Z it
was given (`Collision.RestNear`), so a model can stand under a roof or floor with room.

## 2026-10-15

**A. Setup panel** (`SetupToolbar`). The selected piece's controls are first; Table, Terrain, Markers, Zones and Layouts
collapse under headings. In setup Delete/Backspace (`Intent.Remove`) removes the selected terrain or marker, and a
right-click on one opens `MenuModel.ForSetupPiece` (Remove). Objectives were always placeable; the button was buried.

**B. Move step** (`TableInput`, `.Hold`, `MoveRuler`). A drag picks a ghost up where it stands (`Drag.Grabs`; distance
from `Origins`), so Shift-adjusting one model keeps the unit's move. Q/E held with no rows turn each held model smoothly (p.7), each
with its own facing. One ruler per held model, along its path; without Alt a model is held to its reach (`MoveRegions.Clamp`);
`MoveRuler.Gate` counts models out of range by path length — under strict Enter and C wait, under warn and silent they send.

**C. Combat log** (spec `2026-10-13-combat-log-design.md`, plan `docs/superpowers/plans/2026-10-15-combat-log.md`).
One line per roll, faces against the target its modifiers make; question/answer/close, empty steps, sequence and turn
boundaries are dropped; a failed morale reads `<unit> Fled!`. Wire: `RollModifier.Via`, `Die.Triggered`, and
`RollRecord.Cover` (`CoverVerdict`: InCover, Models, Of, IgnoredBy) on every shooting defense roll, from
`GfRolls.InCover`. Lines read e.g. `Block · Defense 4+ (no cover: 0/3 models) · ⚀ ⚄ · 1 blocked, 1 wound`.
The `combat-log` branch's extras are ported onto `main` (2026-10-16): the nested `Cast [spell]` block,
`Hold → shoots [target]`, a single-die test's `failed → Shaken`, the roll-off's tie names and winner, grant and
cross-unit condition lines, repeated-undo headers, Hud row wrapping with a width floor and tray clipping; spell hit dice and
defense dice carry their triggers; an added attack die names no extra attacks.

**D. Markers, casting, set-aside, terrain labels.** Per-model red wound pips and blue spell-token dots
(`ModelMarks`, `ModelMarkNodes`); a yellow 12-spike ring round every base of a Shaken unit. The move step's stop button
reads **Cast a spell (C)** when a moving model holds tokens (`DecisionView.StopLabel`); tokens were always gained and spent
automatically (`GfHooks`, `GfCasting`). A roster row's right-click offers **Set aside** / **Return to deployment** for my
fully shelved Ambush or Scout unit (`MenuModel.ForRosterUnit`, condition `set-aside`). Hovering terrain in play shows
`TerrainLabel` (name, each volume's declarations and height); a click pins it. Uploaded terrain reads "Terrain": the asset
manifest has no names.

**E. Game end.** Ruling: strict ends after round 4; under warn each round end from round 4 asks every team
**End or Continue** (`Engine/GameOverAsk.cs`) — any End ends the game with strict's result and scores, all Continue plays
on; silent continues. After the end everyone stays in to view the board and score. `EndMessage` is a modal: End/Continue
while asked, then Stay/Leave. The sim answers End. Before this, warn games never ended, which is why the owner never saw
the end message.

**F. Team tint and limited-choice reasons.** Every model takes a light tint of its team colour (`Palette.Tinted`);
yellow stays the selection. `AskOption.Note` carries the ruleset's reason an activation choice is limited
(`GfRules.ActivationChoices`: Shaken → Idle p.10, Aircraft → Advance, Immobile/Artillery → Hold, no Charge without an enemy
in range); the decision box and the unit card show it. Checked over the socket: all four notes reach the wire.

**G. Owner rulings and requests.**
- Line of sight: the owner's "no line of sight" screenshot (game TestSetupCaster, `01a142ac-…`) was not a sight bug:
  every model draws in the same placeholder green (hence F), the yellow unit was their own Mutant Brutes, and the
  Assassins were really behind the 8" Large Building. A replay of every seq found no false block.
- "Your own units DO screen": a target unit's models screening its other models (`Sight.cs`) stays the default.
- Optional rules are built per game (spec `2026-10-15-optional-rules-design.md`, plan `2026-10-17-optional-rules.md`):
  `game.optional_rules` jsonb (migration 010), `GfOptions`, lobby buttons; `unit_sight_blocking` per_model|perimeter (convex
  hull of the bases; the book never defines the outline), `line_of_sight` core|hybrid_true (p.56; a Tough between classes
  stays in the lower class until the next named value), `melee_separation` on|off (p.10). Protocol version 2.

**Housekeeping.** Docker Desktop restarting takes every container down with exit 255;
`docker compose up -d` brings them back.


# sim

`Tabletop.Sim`: plays a whole game with no Godot client, from a scenario, and writes one recording per run. Its `suite`
verb plays the rules suite (themed games that check every catalog rule and spell); `lifecycle` plays whole games against the
stack by the client's path (management over HTTP, the game over the socket); `serve` hosts the suite over HTTP;
`timing` measures what each command costs the server.
Consumed by developers, `tests/Tabletop.Sim.Tests` and `tests/Tabletop.Viewer.Tests`. Not shipped to players and not referenced by a server.

## Layout

- `Program.cs`, `SimOptions.cs`, `Summary.cs`: console entry, option parsing (`UsageException`), the per-run summary table and `summary.json`.
- `Scenarios/`: `Scenario`, `ScenarioBuilder`, `ScenarioCatalog` (the named scenarios), `ScenarioCompiler`, `Expectation`.
- `Answers/`: `IAnswerSource`, `AnswerPolicy` (the default, with the `MoveGoal` delegate), `ObjectiveGoal`, `ClosingGoal`, `AnswerScript` (named answers by question and ordinal, plus `ScriptMatch` picks), `AskPicks`, `PolicyView`. `Chooser.cs` is the seeded random stream.
- `Suite/`: the rules suite. `TestGame`, `DiceFix`, `GameCheck`, `KnownDefect` (`TestGame.cs`); `Checks`, `Fired`, `Coverage`, `LogQueries`; `SuiteRunner`, `SuiteReport`, `SuiteReportFiles`, `DiceFixingDriver`, `SuiteSocket`, `SuiteRows`; the games in `SuiteCatalog.Core*.cs`, `SuiteCatalog.Special*.cs`, `SuiteCatalog.Army*.cs`, `SuiteCatalog.Spells.cs` and `SpellGames.cs`.
- `Timing/`: the timing verb. `TimingRun` (`TimeStats`, the output), `TimedGame` (one game and its log hash), `TimedDriver`, `WorkCounter`.
- `Computer/`: matches between two of the AI's seats (Computer matches, below). `ComputerMatch` (one game and its `ComputerResult`), `ComputerSeat` (a `ComputerPlayer` of `ai/` connected as a client), `RandomPlayer` (`AnswerPolicy` as a seat), `MatchArmies` with `Armies/*.json`, `ComputerRun`, `ComputerArguments`, `ComputerTrace` (how each activation was decided, a JSON line each).
- `Serve/`: `ServeApp` (the runner's minimal API), `ServeArguments`, `SuiteRun`.
- `Drivers/`: `IGameDriver`, `InProcessDriver`, `SocketDriver` with `ISocketRows` (`SocketRowSeeder`, its Postgres implementation), `ScenarioRows`, `RecorderClient`, `IWebSocketConnector` (`ClientWebSocketConnector` offers permessage-deflate as the Godot client does, `Connect` and `Reauth` uncompressed), `SocketFrames` (the client socket's read loop).
- `Lifecycle/`: the lifecycle suite. `LifecycleShape` (`LifecycleShapes`), `LifecycleRunner` (`LifecycleEndpoints`, `LifecycleResult`), `LifecycleGame` (partials `.Lobby`, `.Play`, `.Leave`, `.Whole` with `WholeGame` and `WholeGameRecord`), `LifecycleScenario`, `ClientSocket`, `ManagementApi`, `LifecycleArmy`, `LifecyclePlayer`.
- `Run/`: `RunLoop`, `RunOutcome`, `RunReport`, `AskFingerprint` (stuck detection), `HandPlacement` (deployment from the seed).
- `Invariants/`: `Invariants` (the checks), `ProjectionComparer`.
- `Recording/`: `Recording`, `RecordingJson` (`SchemaVersion`), `FrameProjector`, `LogLines`.

## How it works

- `ScenarioCatalog` holds `skirmish`, `terrain`, `player-turn`, `free-for-all`, `stalemate`, `final-round`, `final-round-warn`, `final-round-silent`, `casting`, `army-rules`, `objectives`, `reference`, `reference-teleport`. `--list` prints them.
- A scenario has a seed, a round cap, a scheduler shape, an enforcement setting, armies, terrain, an optional `AnswerScript` and `Expectation`s.
- A scenario plays Grimdark Future v3.6.1 (`Scenario.Rules`, `ScenarioBuilder.Rules(id)`; default `RuleSets.Gf360`) unless it names
  `RuleSets.Gf351`; every catalog scenario plays 3.6.1, its rules named as the 3.6 books print them (`army-rules`: Grounded Defense).
- `ScenarioCompiler` turns it into a `CompiledScenario`; `CorePropertiesOf(rulesId)` gives an edition's shipped set and `CoreProperties` is 3.5.1's; `Program.PlayAsync` builds `ComposedAnswers`: the script first, then `Scenario.Policy()` unless `ScriptOnly`.
- `RunLoop` asks the driver for open Asks, answers each, drains events, and ends in a `RunOutcome`: `Ended`, `RoundLimit`, `Stuck`, `Failed` or `Paused`.
- `AnswerPolicy` picks uniformly over exactly the legal set the server sent, one case per `LegalSet` shape. It never narrows the set.
  The one Ask it does not draw is `game_over` (warn's End or Continue after round 4), which it answers End, so a `warn` run finishes.
- A unit that starts a move (not a charge) out of coherency is regrouped first (`AnswerPolicy.Regrouped`, the server's `UnitFormation.Regroup`,
  else `Closer`), a move that also offers a transport included.
- `AnswerPolicy` reads a `MoveRegion` as the server judges it: once any model's sampled path enters a difficult volume, every model
  sampled further than `DifficultCap` is sampled again within it (p.11); a disembark is sampled until the base is fully within
  `ExitWithin` of the container and fully on the table; a move is judged along its path with `Movement.Check`, as the server
  judges it (a model a hand move left in impassable terrain heads out of it; the cap is read from each model's path,
  `AnswerPolicy.Route`); a `MinDistance` is sampled above where the table has room for it, and where it has none, on the
  sampled bearing at `Movement.RoomAlong` (`GfMoves.Minimum`). When every sample misses under a minimum, the bearing to the farthest
  corner and then each of `Movement.Rays` bearings is tried at its least, every check and `Clear` included; standing still comes only
  when none passes.
- Over terrain with levels a landing is answered at the height nearest the model's own that holds its whole base (`PolicyView.RestOf`, `Levels.StandAt`), and a sample its path does not reach there within the Ask's `Climb` does not pass (`AnswerPolicy.Passes`).
- `AnswerPolicy.Clear` mirrors `GfMoves.Contact`: a sampled landing is on no other base, has a path round the standing models within the allowance (`Movement.Check`'s `CrossesModels`, in three dimensions over the terrain; a sample whose straight line crosses a model passes when the way round fits) unless the region `PassesModels`, and keeps the region's `Separation` (`Distance.BodyToBody`). A repair pass after the sample cap redraws any landing no longer Clear. `PolicyView.RestOf(modelId, at, yaw?)` rests a landing on the terrain; `HandPlacement` anchors clear of other bases, within the zone (when 40 random draws miss, a 0.25" scan of the zone's
  bounding box; the zone's centre only when nothing fits), and an Ambusher anywhere over 9" from every enemy model (p.13), or the distance `GfAmbush` gives (Infiltrate 3", Repel Ambushers 12"), within 6" of a friendly Ambush Beacon first.
- A charge move (`MoveRegion.ContactWith`, p.9) answers with `UnitFormation.InContact` over the Ask's own parameters (`ContactVertical` included), the
  search the server's `charge_contact` makes, each landing at the rest height it returns, so a charge that could reach contact in coherency does;
  when there is none it is sampled as any move.
- Coherency (p.7, the server's `move_coherency`; `AnswerPolicy.Coherency.cs`): a sampled answer that takes a unit in coherency out of it
  is formed up (`FormUp`): a sampled model keeps its landing and each other takes its start moved as the lead moved, else a spot beside a
  model of its unit (`Movement.ContactPoints` at 0.3" and 0.7"; with a goal, the passing one nearest it), each sampled model in turn as the
  lead, then the first at half and a quarter of its move; failing all, every model stands.
- A move Ask that offers jumps (`MoveRegion.Jumps`) is answered with one every other time (`AnswerPolicy.Jumps.cs`), so a game sees both whatever its seed: a model with the
  jump goes as far as walk and jump reach (`MoveReach`), the rest form up on it (`UnitFormation.Follow`). A charge uses what `UnitFormation.InContact` needs.
- `AnswerPolicy` reads only `PolicyView`'s geometry members. A policy that reads other state is a second `IAnswerSource`.
- The one opt-in exception is a `MoveGoal` (`Scenario.Goal`, `ScenarioBuilder.Seeking`). It names a point per model and only ranks
  the destinations the uniform sampler already found legal: all `MoveSamples` are drawn and the passing one nearest the point wins.
  `ObjectiveGoal.Nearest` (the nearest objective marker the model's team does not control) reads team and control; `objectives`
  opts in to it. `ClosingGoal.NearestEnemy` (the nearest enemy model on the table) is `reference-teleport`'s. Build a run's policy with
  `Scenario.Policy()` so the goal comes along.
- `sim/` holds no second implementation of the rules. It asserts invariants over the log and projection.
- `InProcessDriver` hosts the engine in the process. `SocketDriver` plays over the game server's WebSocket, after `ISocketRows` seeds the rows (`SocketRowSeeder`: Postgres) and the sessions are minted.
- `DriverMode.StepAndWait` stops with one Ask open and answers nothing (`RunOutcome.Paused`).
- `Invariants.CheckAll` runs nine checks: replay reproduces the projection, an undo keeps the earlier dice, every Ask answered by an addressed team, no model in two places or off the slab, the round advances only through the boundary Ask (a `game_over` Ask between them is skipped), nothing advances after the end, control follows the markers, spells come from the caster's book, a jump keeps to its offer (its rule, its length, once a model an activation).
- One file per run: `<scenario>-<seed>.json` in `--out` (default `./recordings`, git-ignored), plus `summary.json`.
- A recording is a projection frame per event, not an event log. It is never replayed into the engine.
- Exit code: 0 when no run failed, 1 otherwise, 2 for usage errors.
- `Scenario.SelfPlay` (builder `SelfPlay()`): one account holds every team, a participant row each, and the driver connects once
  (`CompiledScenario.Connected`, `ConnectionFor`, `CredentialOf`); every answer names its team (`IGameDriver.AnswerAsync` sends
  `AnswerAsk.TeamId`). `core-self-play` plays it through deployment and four rounds.
- `ScenarioArmy.Team` (builder `team:`) seats an army on a team ordinal, so a team holds several (rulebook p.50 Team Games). `RunLoop`
  has a team's seats take turns answering its Asks (`RunLoop.Seat`), whatever unit an answer picks, and the seat that picked a deploy
  unit places it (owner ruling: either player of a team activates any unit of the team).
  `core-team-game` plays two a side through deployment and four rounds.
- `ScenarioArmy.SetAside` (builder `setAside:`) lists unit ordinals the run sets aside before the first answer: one `SetCondition`
  of the ruleset's set-aside condition per unit, as the unit menu does. A Scout or Ambush unit plays only when set aside.
  `ScenarioArmy.SetAsideAtLastAsk` (builder `setAsideAtLastAsk:`) sets a unit aside instead of answering when its team's deploy Ask
  offers it alone; `special-ambush-set-aside-at-last-ask` plays it.
- `ScenarioArmy.Passengers` (builder `passengers:`) maps a unit ordinal to the Transport unit ordinal it deploys inside: after the
  set-aside conditions, one `MoveModels` per unit from the shelf into the Transport's first model, as the roster's Put in transport
  does (passengers spec). `core-transport-deploy` plays it under strict.
- `ScenarioArmy.Conditions` (builder `conditions:`) lists (unit ordinal, condition) pairs the run sets before the first answer, after the set-aside ones,
  as the unit menu does: a unit Shaken from the start (the rally games).
- `ScenarioArmy.Models` (builder `models:`) gives one model its own rules, stats or weapons (`ScenarioModel(unit, model, ...)`, 1-based):
  a Hero in a unit, a lone caster.
- `ScenarioArmy.Reserves` (builder `reserves:`) marks a unit as an import's reserve unit (`ScenarioReserve`: the rule, and the unit or model
  holding it); it stays on the shelf until its rule places it. `HandPlacement` places a Reinforcement copy within 12" of a table edge (3.6: 9", over 9" from enemy models; `OprCore.ReinforcementEdgeReach`, `ReinforcementClearance`).
- `HandPlacement.Grid` lays a unit in rows of up to five, each axis stepped by the widest base's extent there plus 0.5" (an oval's length
  runs along its facing), with fewer columns where five would spread past p.7's 9" edge to edge.
- `HandPlacement` anchors an Ambusher over its distance from enemy models (`GfAmbush`), and under 3.6 a Scout in its zone over 9" from
  models of non-Scout enemy units (`OprCore.ScoutClearance` of `GrimdarkFutureRules.Of(CompiledScenario.Info.GameRules)`).
- `Scenario.OptionalRules` (builder `Options`) is the game's optional-rules map, in `GameInfo` and the socket seeder's row.
  `ScenarioArmy.Sizes` (builder `sizes:`) gives a unit its own model count; `ScenarioArmy.Anchors` (builder `anchors:`) fixes where a unit's
  first model deploys, its row following as `HandPlacement` lays one. `core-perimeter-sight` (the core game's perimeters), `core-per-model-sight`, `core-hybrid-sight` and
  `core-melee-no-separation` (`SuiteCatalog.Core.Options.cs`) play the optional rules; `core-scoring-*` (`SuiteCatalog.Core.Scoring.cs`) play one scoring each and count its VP again from the log; the two carried-marker ones (`SuiteCatalog.Core.Carrying.cs`) also check each pick-up and drop.
- `ScriptBuilder.Match(question, pick)` answers every Ask of that question the pick answers; a keyed answer for the same ordinal wins,
  a null pick falls through to the policy. `AskPicks` picks by label or name, never by id: `Activate(ask, "Red unit 1", "Charge")`,
  `Labeled`, `Spell(ask, projection, "Zap!")`, `Pieces(ask, projection, "Blue unit 1")`, and for `declare_targets` `ShooterOf`, `AllAt(ask, projection,
  "Blue unit 2")` (every weapon group at one unit) and `Aimed(ask, projection, shooter => target)`; `new Passed()` holds fire. A charge or a spell
  with one legal target opens no Ask: a check reads `LoggedStep.Offered`. Ids are minted at compile time, so a
  script cannot name them.

## Timing

- `dotnet run --project sim -c Release -- timing <scenario> [--seed N]` plays the game twice in process: the first warms the code up and counts
  `EngineWork`, the second is timed with nothing listening. It prints milliseconds per submitted command, overall and by kind (the question
  answered, a move's with its sequence; `!` marks a refused one), the three slowest, the work counts and a hash of the event log.
- Times are per submitted command and counts per answered Ask: deployment's `MoveModels` answers no Ask, so the two totals differ.
- The hash numbers ids by first appearance, so two builds that play the same events print the same one. A rules or content change may move it: compare
  two builds, never pin it in a test. Exit code 1 when a game fails or the two games' hashes differ.
- Compare times only between runs taken back to back, in Release; a Debug build prints a warning.
- `reference` and `reference-teleport` are issue #156's games, 15 units of 5 a side; the second gives every unit Teleport among impassable walls.
  `CommandCostTests` limits the rule gathers and weapon searches over `reference` and the contact searches over `reference-teleport`.
- A `WorkCounter` counts only games started in the async flow that made it: construct it in the method that starts the game.

## Computer matches

- `dotnet run --project sim -c Release -- computer [--seeds A..B] [--a PLAYER] [--b PLAYER] [--army-a ARMY] [--army ARMY] [--weights W=N,W=N] [--out DIR]` plays
  a game per seed in process, Grimdark Future 3.6 or, when an army named is an Age of Fantasy one, that: a seed gives the table (one of the predefined four), three to five markers and the dice, and A and
  B swap sides every seed. Players: `hard`, `medium`, `easy`, `first` (the AI as first
  released, without slips), `random`, `fallback` (the least legal answer to everything). It prints a line per game and A's
  score, a draw a half, with the average margin in points of the game's score ("by", and how far off it may be), and exits 0 only when every game ended with none of the AI's answers refused and none replaced by the fallback.
- `--army-a` and `--army` are what A and B bring instead of Battle Brothers, by the AI's own army names (`orc-marauders`, and `orc-marauders-2000` or `orcs-1500` at the large size) or the simulator's. Another: an Army Forge list under `Lifecycle/Armies/3.6/`, a line in
  `ComputerArmyTests.The_simulators_armies_are_the_imports_of_its_lists`, then `TABLETOP_WRITE_AI_ARMY=1 dotnet test tests/Tabletop.Management.Tests
  --filter FullyQualifiedName~ComputerArmyTests` writes `Computer/Armies/<name>.json`.
- `--army every-rule` (and `--army-a`) is a different army for each seed: eight units, each with two of the 3.6 books' rules drawn at random and one on each weapon, but for
  Reinforcement and Split, whose copies an import makes. Some hundreds of games, a second or two each, are the check that the AI and the server get through whatever a
  player brings: `computer --seeds 1..300 --a easy --b easy --army-a every-rule --army every-rule`. `ComputerMatchTests` plays a few.
- `every-fantasy-rule` is `every-rule` over the Age of Fantasy books. A side that names no army brings the balanced one of the other's game.
- `--weights` tries A with some of `Weights` changed (`Taken=0.5,Marker=60/90/140/320`). Forty games are within 8% of the truth two times in
  three, a hundred within 5%: compare on the same seeds, and check a winner on seeds it was not chosen on.
- `./scripts/ai-lab` plays these as an experiment: paired cells on the same seeds, stamped with the commit they were played on, read with an
  interval, and written into the log of what has been tried (`scripts/AiLab/AGENTS.md`).
- `--out` writes a recording per game; each activation's answer line ends with the AI's reason.
- `TABLETOP_AI_TRACE=<path prefix>` writes down how each activation was decided (`ComputerTrace`, from the `Decided` that `ComputerPlayer.Watch` of `ai/` is told):
  one file for the run, `<prefix><A's army>__<B's army>__<first seed>-<last seed>.jsonl` (an army the run did not name is `usual`), with a JSON line for each
  activation a level of the AI decided (`random` and `fallback` decide none) and one for each game's end. The prefix's folder must be there. Nothing is written
  without the variable, and play is the same with it and without (`ComputerMatchTests`).
  - A decision: `seed`, `armyA`, `armyB`, `seat` (the player, A or B), `team` (0 or 1), `level` (the player's name), `round`, `seq`; `ranked` (the plans the weighing
    ordered) and `tried` (those of them it looked ahead at; 0 where it did not: a level that never does, a round before its first, one plan only, or no time left);
    `place` (the taken plan's place in the ranking, 0 its first); `score` and `action` of the plan taken beside `bestScore` and `bestAction` of the ranking's first,
    with `sameUnit` and `sameMove` (the two are one move, or the same thing done an inch to the side); `taken` and `best` (what looking ahead made of the two:
    `plays`, `mean`, where a win is 1 and a loss 0 with a little for how clearly, and `won`, the share of plays won with a draw a half; null for a plan it did
    not play out); `mine` and `theirs` (each side's `markers` held, `points` on the table and `waiting` off it, `units`, `toAct`, `score`); `eachRound` (the game
    scores its markers each round).
  - A game's end: `seed`, `armyA`, `armyB`, `winner` (`a`, `b` or `draw`), `margin`, `failed`.
  - The same code, players, armies and seed give the same lines. Games played side by side write theirs as they come, so group a file's lines by `seed`.
  - Through the lab it is `./scripts/ai-lab again CELL --seeds F..T --trace`, which also sets each game against the one the cell holds.
- `timing computer` prints the AI's thinking per activation against a hundred-model horde.

## The rules suite

- A `TestGame` is a `Scenario` plus its group (`core`, `special`, `army:<label>:<book uid>`, `spells:<label>:<book uid>`, the label the rule set's `SuiteCatalog.EditionLabel`), `Covers` (catalog entry
  names), `Dice` (`DiceFix`) and `Checks`. `SuiteCatalog.All` holds every game, one partial file per group.
- The runner judges every game by `Checks.Ended()`, `Checks.Invariants()` and `Checks.FiredAll()`, then its own checks. A check returns
  null or the reason; its name quotes the rule and page. A check with `Entries` is an exact check, reported against those entries'
  coverage. A check that can fail for several reasons (`GameCheck.Each`: `invariants`, `fired`, the army exact checks) reports one
  failure line per reason, so a pin on one reason never covers another.
- The army attack checks (extra hits, attacks and wounds, self wounds, AP, per-die AP, re-rolls) take as occasions every attack the game
  names for its rule, from the attack-sequence frames and the army definitions: `By` the holder, `On` the holder, `With` the weapon,
  narrowed by `When.Shooting` or `When.Charging`. They never select by `Applied`, so a rule that stops acting on some occasions fails.
- Fired: the entry is in a step's `StepCompleted.Applied` or a `RollModifier.Source` of the effective log (`Fired.In`). A rule that acts
  where no step completes (Scout, Ambush, Immobile, Aircraft's Advance-only restriction) gets the game's `Evidence` predicate instead.
- An army game's holding side (`SuiteCatalog.Army.cs` `Game`: the rule side when it shoots or is shot or charged, the opponents unless they charge) holds by Immobile; under 3.6.1 p.14 Immobile "May not move or be moved", so a 3.6 game whose rule moves a holding unit (Hit & Run, Guerrilla, Harassing, Mind Control's target) passes `holdByImmobile: false`, which scripts a Hold on each of that side's activations instead.
- `DiceFix(roll, ordinal, faces, key?)`: the ordinal-th roll of that kind in the game gets those faces by `SetDice`. With a `RollKey`
  (actor, target, weapon, action, by name), only the rolls whose frame's context matches are counted, so the fix lands on that unit's
  roll however many others the seed rolled first; a game that needs a situation places and scripts its units into it and keys its fixes. `SetDice` is no player
  command: a game server takes it only with `GameServerOptions.AcceptsSetDice` on, which dev mode sets (Development and `TABLETOP_DEV_MODE=1`: the
  compose `game` service) and the in-process driver passes to its `RulesEngineFactory`; anywhere else it is refused. A game with fixes runs
  with the step gate on (`Scenario.WaitsBetweenSteps`), so a completed step's rolls stay editable (the roll-off's too, whose Confirm opens only then); a fix that never meets its roll fails
  the game. A fix lands before the step that decides from those dice (opr-sequences.md → Dice edits), so the casting result, a
  hit's extra hits and per-die grants, and a morale test's consequence follow the fixed faces; added attack dice were drawn on the
  faces as rolled.
- `LogQueries.Of(run)` reads the effective log for checks: frames with parents and steps, rolls with dice as they stand after edits and
  rerolls, Asks with answers, removals, deployments, activations, moves. It reads the log; it never computes a rule.
- Expected values in checks are literals from the rule text. `sim/` holds no second rules engine.
- A game an engine defect blocks keeps its failing check and is pinned: `game.Pinned("D5", check, reason, driver?)`. A failure is the
  defect's only when it starts with `check` and contains `reason`, text the defect itself produces, so the same check failing for
  another reason is unexpected; `driver` limits a pin to one driver. The report marks matched failures `known defect <id>: `, counts
  the game as failing on a known defect when every failure matched, and lists each pin no failure matched
  (`(pinned Dn did not fail: <check>)`), pass or fail. The defect ids are listed in
  `docs/handoff.md` → Rules-suite gaps.
- A defect exhibit is a game whose only purpose is its pinned check; it covers nothing (`Covers` empty) and its check's `Entries`
  name the rule it shows.
- A `TestGame` runs under `Edition` (a game-rules id, `RuleSets.Gf351` unless the game names one: `.In36()`, `.BothEditions()`, a 3.6
  book's game, `SpellGames.Game` over a set; the scenario's own `Rules` does not choose it): the
  scenario compiles against that edition's core set and its armies' snapshots carry the edition. `Editions: [Gf351, Gf360]` runs it
  twice (`SuiteCatalog.Expand`), the 3.6 run named `<name>@3.6`, the 3.5.1 one keeping the bare name; a game under 3.6 alone is
  `<name>@3.6` too. A core or special game under 3.6 also runs under Age of Fantasy 3.6 (`<name>@aof-3.6`: the two cores read the same rules in these games),
  but for the names in `SuiteCatalog.GrimdarkOnly` (a Grimdark Future book's spell, Aircraft, Bad Shot: content the AoF set does not hold). The run's name and group segment is the rule set's `SuiteCatalog.EditionLabel` (`3.5`, `3.6`, `aof-3.6`). Groups `army:<label>:<uid>` and `spells:<label>:<uid>` (`SuiteCatalog.ArmyGroup`, `SpellsGroup`); `--only <name>` selects the 3.5.1 run, `--only <name>@3.6` the 3.6 one, `--only <name>@aof-3.6` the AoF one, a group all. Core and special games whose checks quote no rule the 3.6 set changes run both (`.BothEditions()` in their catalog list); the rest are 3.5.1-only. Army and spell games are single-edition (`Expand` throws on more than one: the books' uids differ per edition), and `BookOf` takes the three-part group only.
- `--seed N` plays every selected game on seed N instead of its scenario's own (`SuiteOptions.Seed`; the policy, the hand placement and the
  server's dice all follow it), and each failing game's replay line carries it. Without it every game keeps its own seed. A full run on
  seeds 1–5 (`suite --seed 1` … `--seed 5`, about 4.5 min with all five in parallel, each with its own `--out`) is the robustness check.
- Spell games deploy every unit on its lane (`SpellSetup.Anchored`, on by default) and set each caster's first casting die to 6
  (`SpellGames.Game`'s `firstCastsPass`; off for the repeated-spell and edited-casting-die games), so every spell resolves at least once.
- `spells:3.6:<uid>`: `SpellGames.Books(set)` over the 3.6 set, one game per book with a played spell; a text-only spell (`played: false`) is
  neither cast nor covered. The tables are per edition (`SpellTables` 3.5.1, `SpellTables36` in `SuiteCatalog.Spells36.cs`), each check quoting
  its edition's text. A `SpellSetup`'s `Rules` and `TargetRules` add rules to every model of the book's army or the targets (Caster for a spell that takes tokens, Wolfborn for one that boosts it). `TargetModels`, `TargetTough`, `TargetDefense` and `Anchored` shape the targets and deploy every unit on its lane. `SuiteCatalog.RepeatedSpellGames36` (Decimate, Destructive, Smash, Pierce, Scourge) are no book's game: six units on fixed lanes cast one spell, each aimed at a set target (`Aimed`) so casts land on both sides of the rule's line (half the target's size, half the spell's range), with fixed casts and blocks (`Passes`, `Blocks`) where the check needs one; they cover nothing. `army:3.6:<uid>` (`SuiteCatalog.Army36.cs`): a 3.5.1 game whose rule 3.6 keeps word for word (quote and case changes included; `Requote36` gives its check names the 3.6 text) plays again on the 3.6 book
  that prints it (`Kept36`, `Books36`), a renamed rule gets its game under the 3.6 name, and `SuiteCatalog.Army36<batch>.cs` cover
  the rules 3.6 rewrites.
- `spells:aof-3.6:<uid>`: `SpellGames.Books(set)` over the AoF 3.6 set (`SuiteCatalog.SpellsAof36`, `SuiteCatalog.SpellsAof.cs`), one game per book
  with a played spell, its setup, dice and checks from `SpellTablesAof`, which merges four tables of ten books each (`SpellTablesAof1`–`4` in
  `SuiteCatalog.SpellsAof1.cs`–`SpellsAof4.cs`; a book in two throws). A book's game with any exact check has one for every spell it casts
  (`SpellGamesTests`). The tables share one set of check helpers (`SuiteCatalog.SpellsAof.Checks.cs`: hits and weapon rules; `SuiteCatalog.SpellsAof.Grants.cs`: grants, roll modifiers, moves and dice keys; the 3.6 helpers `ShiftingForm`, `ShockSpeed`, `TerrifyingFury`, `SmitingRune`, `FixedBlock` and `Held` take the spell's name). `SuiteCatalog.RepeatedSpellGamesAof` (`SuiteCatalog.SpellsAof.Repeated.cs`) are no book's game: every unit of a book casts one spell (6 to 12 casters, `RepeatedAof`, each aimed at one target unit, every cast keyed to pass but the Reap games'), sized so the face a re-roll acts on (a 6, a successful 4-6) is missing in under one run in a million, the check needing it on the side where the rule acts and showing the rule absent on the other: a target of another Defense or Tough (`SpellSetup.TargetDefenseOf`, `TargetToughOf`; `ScenarioArmy.UnitStatsOf`, builder `unitStatsOf:`), a block from at or under half the range, a unit at half or less; Reap's Fatigued target charges each round. To add one: a `RepeatedAof` call with the book uid, the spell, a name in `RepeatedSpellGamesAof`, its check (`Needing(rule, ...)` adds the face cases), the aim per caster and the setup; state the dice count and the chance of a missing face in its comment; run it on seeds 1–5.
- `army:aof-3.6:<uid>` (`SuiteCatalog.ArmyAof.cs`, books in `BooksAof.cs`): a 3.6 army game whose covered rules the AoF hand part keeps word for
  word plays again on an AoF book that prints them (`KeptAof`; `RequoteAof` gives the check names AoF's wording for the rules AoF rewords only;
  `RenameAof` shortens a name that leaves no room for `@aof-3.6`), the pattern games replay on AoF books carrying a wrapper of each pattern
  (`PatternsAof`), and the re-authored and new rules have their games in the batches `SuiteCatalog.ArmyAofA.cs`, `B`, `C`, `E`, `F`, `G`, each game
  `.InAof()`. `ArmyGamesTests.Aof.cs` asserts the catalog: every AoF army game is a kept, own or batch game, and no played AoF entry is left without
  a game (the `Pending<X>` lists are empty).
- `.InAof()` (`SuiteCatalog`): the game runs under Age of Fantasy 3.6.1 alone, named `<name>@aof-3.6`, with no Grimdark twin.
  `SuiteCatalog.SpecialAof.cs` holds the AoF-only special games, each check citing `AoF p.N`: `special-command-group` (Sergeant, Musician,
  Banner), `special-brace-and-parry`, and the AoF games of the 3.6 ones `GrimdarkOnly` keeps from a twin (the gunline without Bad Shot, the casting
  games casting a Dragon Empire spell).
- `SuiteCatalog.Core36.cs` and `SuiteCatalog.Special36*.cs` hold the 3.6-only games, one per rule whose 3.6.0 text changed or is new: a game declared `.In36()` (`Scripts36`, `Edition = RuleSets.Gf360`) runs under 3.6.0 alone as `<name>@3.6`, its checks quoting `3.6.0 p.N`; `core-side-battle` there runs both (`.BothEditions()`).
- The 3.6.0 game files are `SuiteCatalog.Core36.cs`, `Special36*.cs`, `Spells36.cs`, `Army36.cs` and the army batches `Army36A.cs`, `Army36B.cs`, `Army36C.cs`, `Army36F.cs`, `Army36G.cs`, `Army36H.cs`/`Army36H2.cs`, `Army36I.cs`/`Army36I2.cs`, `Army36J.cs`/`Army36J2.cs`, `Army36K.cs`, `Army36L.cs`, `Army36M.cs`, `Army36N.cs`, `Army36P.cs`, `Army36R.cs` (the rules worded as in AoF, through the AoF batches' builders, which take a book of either rule set: `ArmyGames.Under`) (a trailing `2` splits a batch; `Books36.cs` holds the 3.6 book table); `SuiteCatalog.All` reads them all. A `special` game carries three to five rules (rules-suite spec); the bound holds for 3.5.1 games only, a 3.6.0 game covers as many entries as its rule needs. A game cannot show a refused placement (the run loop reads a refusal as Stuck), so `GfScout36Tests` proves Scout's refusals. A `DiceFix` lands after the roll it names, so a forced re-roll inside roll-to-block (Bane, Lacerate, Smash, Decimate, Obliterate, Fragment, Reap) is decided on the faces as first rolled, and so is Shred's `Applied` record; Shred's wounds follow the faces as they stand, so a keyed 1 deals its extra wound. A check that needs a re-rolled face is held by a repeated game (`Repeated36`, `SuiteCatalog.SpellsAof.Repeated.cs`): enough dice that the face is missing in under one run in a million.
- Coverage: per shipped set (`SuiteRunner.CoverageOf`), every entry of each set with the games of its edition that cover it, whether it fired in all of them, and its exact checks. A
  run fails on a covered entry that did not fire; a full run also fails on an uncovered one of any set (`Coverage.Complete`: all three rule
  sets, Age of Fantasy 3.6 included, are gated), an `--only` run never does. A text-only
  entry (`played: false`, generated) is listed as not automated and never counted. A generated wrapper (an entry with effects in
  `army-book-rules.part.json`) is covered by pattern: by the games whose `Pattern` is its name's last word, when
  they passed and its base is covered and fired.
- The report (`SuiteReportFiles`): every `suite` run, either driver, `--only` included, writes `suite-<run id>.json` and
  `suite-<run id>.md` to `--out` (default `./recordings`, git-ignored) and copies them to `suite-latest.json` and `suite-latest.md`.
  The JSON (`SuiteRunDocument`) holds the run id, driver, selection, start and end, `verdict` (`running`, `passed`, `failed`,
  `aborted`), the verdict line as `summary`, every `SuiteGameResult` (failure lines, known, pinned, stale, replay, seed,
  `durationSeconds`, `edition`) and the coverage table (each entry with its set's `edition`). The Markdown is the verdict line, a Failures section (each failing game's lines and replay
  command), stale pins, a games table (with an Edition column), then coverage per set. Both are rewritten after every game, so a run that throws or is cancelled
  (Ctrl+C) keeps its games under `aborted`, with no coverage; a second Ctrl+C ends the process.
- The console prints the run id and report path, a counter every 25 games, each failing game (and each stale pin) with its lines
  and replay command as it finishes, the coverage entries the run fails on, the verdict line and the report paths. `--verbose` adds
  a line per game and the whole coverage table.
- Socket games play on a fixed account pool: participant i of any game is `sim-player-<i>` (`SocketCredentials.NameFor`,
  `PoolSize` 9: eight armies and the recorder), and every kept game's spectator is `sim-spectator` (`SuiteRows.Spectator`).
  Every run and every concurrent game (the CLI suite beside `sim-runner`) shares them; the dev mint gives a name the same account
  every time, and a 409 from two first mints at once is asked again.
- A socket run holds its lock (`ISocketRows.HoldAsync`; Postgres: an advisory lock), sweeps games an interrupted run left (named `suite-run <run id> <game>`, `SuiteRows`), seeds and deletes each
  game's rows: its log and the game, which cascades team, participant and the table_state tree. It never deletes an account: the
  pool outlives every run, and deleting one would cascade into the participants of games still running. A failed delete is that
  game's failure. `--keep` keeps the game (`suite <run id> <game>`), writes each recording, and adds `sim-spectator` as a participant
  (no team) for the live feed.
- `serve` hosts the runner on `127.0.0.1:5180` (compose service `sim-runner`, socket driver at `ws://game:5200/ws`): `GET /suite` (each game's name, group, covers, `edition` and `ruleSet` name),
  `POST /runs {only, driver, keep}` (409 while one runs), `GET /runs/{id}/events` (server-sent `game` per result, then `done`),
  `GET /runs/{id}/recordings/{game}`, `POST /runs/{id}/games/{game}/spectate` (a fresh session for the kept game's spectator).
  The viewer's Tests page drives it. A kept run writes its report files and recordings to `<serve --out>/<run id>/`; an unkept
  run writes nothing.

### Adding an AoF army game (batch tasks)

1. Write the game in the batch's file (`ArmyGames.ArmyAof<X>`), one `Game(...)`/`Carried(...)` on `BooksAof.<Book>` per rule, `.InAof()`, every
   check quoting the AoF text (`.superpowers/armyforge/age-of-fantasy/3.6/books/*.json`, `specialRules[].description`); helpers beside it, in
   `SuiteCatalog.ArmyAof<X>.Checks.cs` once the file would pass 400 lines.
2. In `tests/Tabletop.Sim.Tests/Suite/ArmyGamesTests.Aof<X>.cs`, add the game's name (with `@aof-3.6`) to `Games<X>` and remove the entries it
   covers from `Pending<X>`.
3. `dotnet run --project sim -- suite --only <name>@aof-3.6 --seed N` for N = 1..5, then `dotnet test tests/Tabletop.Sim.Tests`.

An AoF spell table (`SpellTablesAof<n>`) keys each entry by the AoF book uid and is checked with `suite --only spells:aof-3.6:<uid>` on seeds 1–5.

### Writing a suite game that holds

Owner, 2026-10-26: *"Why would dice seeds need to change because charge has a leeway?!"* A game must reach its checked situation by
construction, never by the seed's luck: one extra die anywhere earlier (a model drawn into contact, a dangerous-terrain test on another
path) shifts every later die, and a seed-dependent game breaks with no rule wrong.

1. Place what the check needs: `Army(...)` sizes, `unitRules`/`modelRules`/`unitStats`, `setAside`, `Table(...)`, terrain, and
   `Seeking(...)` for where the policy moves.
2. Script every decision the check depends on with `AnswerScript`: `.Match(question, pick)` by unit name (`AskPicks.Activate`,
   `AskPicks.Pieces`) rather than `.At(question, ordinal, ...)`, which shifts like a dice index.
3. Pin only the dice the check reads (`DiceFix`), and only where the roll is reached by steps 1–2, keyed to the roll with a `RollKey`
   (actor, target, weapon, action) so its ordinal counts that unit's rolls alone: `new DiceFix("morale", 0, [1], new RollKey(Actor: "Red unit 3"))`.
   `special-artillery-emplacement` and `special-command-squad` are worked examples.
4. Check the game on several seeds: `suite --only <game> --seed N` for seeds 1–5 and a few others. It is done when every seed passes.
5. Never fix a broken game by changing its seed.

### A game left at an Ask, for a look on screen

The compose `game` service runs `main`; a worktree's server change is looked at on its own server:

1. Run the worktree's game server on a free port: the `TABLETOP_*` lines of `.env` exported, `ASPNETCORE_ENVIRONMENT=Development`,
   `TABLETOP_DEV_MODE=1`, `Kestrel__Endpoints__Http__Url=http://127.0.0.1:<port>`, `dotnet run --no-launch-profile --project server/game`.
2. Add a throwaway scenario (never committed) with `SelfPlay()`, the table and terrain wanted, a script that answers up to the Ask and a
   `.Match(question, …)` that throws there; run it with `--driver socket --no-recording`, `TABLETOP_DB_CONNECTION` from `.env`,
   `TABLETOP_SIM_WS=ws://127.0.0.1:<port>/ws`. The run fails at that Ask and the game stays open on it.
3. Sign in `sim-player-0` (`POST /v1/dev/sessions`) and open the game: Godot with `gameServerUrl` pointing at the port (client
   `AGENTS.md` → Driving a game by eye; Home then Space then the wheel frames the acting unit from above).
4. Delete the game's rows after (`game.game_event` by `game_id`, then `management.game`).

## The lifecycle suite

- Spec `docs/superpowers/specs/2026-10-20-lifecycle-suite-design.md`. Every step goes through management's `/v1` (`ManagementApi`) or
  the game socket (`ClientSocket` outside play, `SocketDriver` in it); nothing is written to Postgres, so it needs no database connection.
- Shapes (`LifecycleShapes.All`): `two-players`, `two-players-3.5`, `two-players-aof`, `self-play`, `team-game`, `late-joiner`, `ambusher`, `four-teams`,
  `goblins-vs-disciples`, `hdf-vs-ratmen`, `self-play-ratmen-hdf`, `whole-lists-aof`, `against-ai`, `against-ai-aof`, `leave-and-delete`.
- `against-ai` (`LifecycleShape.Computer`, `LifecycleGame.Computer.cs`): the creator adds the server's AI, sets it to every level the Welcome offers and
  plays it at the last, answered by a `ComputerPlayer` of the sim over the creator's socket: any refusal of its answers fails the shape. It is the AI through
  management, the game server and Postgres with no client; the strength and the rules are `computer`'s to check.
  Account 0 creates; `lifecycle-player-0..7` take seats, `lifecycle-spectator` joins every played game and is the driver's recorder. Never deleted.
- Armies come from `POST /v1/dev/armies/import` (dev mode only) with the body `LifecycleArmy.List(book, ambush, ruleSet)` builds, its books by the shape's rule set (`LifecycleArmy.Books(ruleSet)`). 3.6
  (the default): `Lifecycle/Armies/3.6/<uid>.json`, three units of each book at their default loadout, cut from the 3.6 Army Forge dump:
  book 0 Daemons of War (Blood Warriors, Blood Hounds, Blood Beast Riders), then Human Defense Force, Battle Brothers and Orc Marauders.
  3.5: book 0 is management's Army Forge fixture (embedded from `tests/Tabletop.Management.Tests/Fixtures/`), cut to three units; books
  1..3 are `Lifecycle/Armies/<uid>.json`. Age of Fantasy 3.6: `Lifecycle/Armies/aof-3.6/<uid>.json` (embedded as `lifecycle-army-aof-3.6-<uid>`, the rule set's `SuiteCatalog.EditionLabel`), Dwarves and Orcs, about 750 points each of unjoined units at their default loadout, cut from the AoF 3.6 Army Forge dump. The `ambusher` shape adds Ambush to book 0's riders (`LifecycleArmy.AmbushUnit(ruleSet)`, Grimdark Future only). A
  `Seat` names its book, or a whole list of the shape's rule set (`Seat.List`; `LifecycleArmy.Lists(ruleSet)` and `List(ruleSet, name)`:
  `Lifecycle/Armies/<label>/lists/<name>.json`, the label `SuiteCatalog.EditionLabel`, embedded as `lifecycle-list-<label>-<name>`; 1000-point
  Army Forge export bodies imported as they stand, joined Heroes, combined units and upgrades included). Grimdark Future 3.6: `goblin-reclaimers`,
  `war-disciples`, `hdf-artillery-blob`, `ratmen-clans`. Age of Fantasy 3.6: `vinci-wagons` (Duchies of Vinci: Vinci Leader joined to Militia
  with Sergeant, Musician and Banner, a Vinci Scholar with Caster(2), a Support Wagon with Transport(11); Vinci Tech on every unit) and `wood-elf-host` (Wood Elves: Glade
  Leader joined to Glade Defenders with Sergeant, Musician and Banner, combined Glade Guardians, an Eternal Elder with Caster(2), Glade
  Scouts; Wild Veil on every unit), composed by hand from the AoF 3.6.1 Army Forge dump in the export's shape (Adding a real Army Forge list). `LifecycleArmy.For(seat, …)` gives the
  body and the lobby asserts the import holds `LifecycleArmy.UnitsOf(body)` units besides reserve copies (entries that join no other). Nothing calls Army Forge.
- A shape with a whole-list seat is `Whole`: after EndSetup every unit the creator socket's `ModelFacts.MaySetAside` names is set aside
  (Scout, Ambush, an Ambush Aura), it is played by `LifecyclePlayer` (the uniform policy over each Ask's legal set, taking a charge or a shot
  when offered and moving toward the nearest enemy model, a `MoveGoal`), `FreeForAllChecks.DeployedInZones` is skipped (a Scout deploys
  outside the zone, a Vanguard moves out of it; the server judges both), and `WholeGame` asserts: every non-reserve unit came on by its own
  deploy Ask (set aside: `deploy_scouts`, or `deploy_ambusher` from round two), four rounds and `game_ended`, at least one shooting attack, one
  melee attack and one morale test, no event accepted with a warning, each Reinforcement copy offered (`deploy_reinforcement`) in the round
  after its original was destroyed and no other, placed only by that Ask, and bodied on its original's slots in the board's snapshot. Its
  `WholeGameRecord` (rounds, attacks, wounds as failed defense dice, casualties, units destroyed, copies and placed, morale tests, Asks
  answered by question) is printed as the shape finishes. `TABLETOP_SIM_LIFECYCLE_SEED` sets the policy's and placement's seed (default 1).
- `LifecycleShape.Rules` (default `Gf360`) is the game-rules id the game is created on and `Edition` the army edition it takes; the import
  body carries `edition`, and the lobby step asserts a `Gf360` game's set is the default. `two-players-3.5` is `two-players` on `Gf351`
  with the 3.5 lists, the one shape that keeps 3.5.1 covered; `two-players-aof` is `two-players` on `Aof36`, Dwarves against Orcs, and
  `whole-lists-aof` the whole `vinci-wagons` against `wood-elf-host` on `Aof36`. The lobby asserts the import's and `GET /v1/armies`' (game system, edition) are the rule set's.
- After play every shape is read by `FreeForAllChecks` (`Suite/`; p.50 and p.6): the roll-off ranks every team, deployment and each
  round's turns go round the order one unit a turn, every model stands in its team's zone at round one, round one follows the deployment
  order and later rounds who finished activating first, every team on the table takes turns, and `game_ended` names the teams holding the
  most markers. `core-four-teams` (eight armies on four teams, free-for-all corners) runs the same checks in the rules suite.
- A lobby edit is answered by a broadcast `GameInfo` and a setup edit by a broadcast `Board`, neither naming the edit, so
  `ClientSocket.EditAsync` waits on a condition of the state or the `Refused` with the edit's id. `ExpectRest` makes the next `AtRest`
  the one waited for (EndSetup's, a late army's).
- Play: `LifecycleScenario.From` reads the `CompiledScenario` back from the server's `GameInfo` and `Board` (the board's armies are
  the seats, the recorder last), then `SocketDriver` and `RunLoop` with the default policy, round cap 5: the game ends by its rules.
- Every step asserts the status (`GET /v1/games/{id}` and each participant's `?joined=true` row); a failure names its step. Each shape
  deletes its game and armies in `finally`; a run first sweeps lifecycle games and armies older than an hour.

### Adding a real Army Forge list as a lifecycle shape

1. Save the list's Army Forge export body (the JSON management's import reads, `GET https://army-forge.onepagerules.com/api/tts?id=<list id>`
   of a saved list; fetched by hand, never by a test) as `sim/Lifecycle/Armies/<label>/lists/<name>.json`, `<label>` the rule set's
   `SuiteCatalog.EditionLabel` (`3.6`, `aof-3.6`); each folder's `lists/*.json` glob in `Tabletop.Sim.csproj` embeds it. Army Forge saves a
   list only to a signed-in account: without one, compose the body from the Army Forge book dump (`.superpowers/armyforge/<system>/<edition>/books/`)
   in the shape of the committed exports: per entry the book unit (no `product`), `armyId`, `selectionId`, `combined`, `joinToUnit`, each
   `selectedUpgrades` row (`instanceId`, the section and option as the book has them, without `options` and `product`) and the `loadout` the selections give (a
   replaced weapon's count down, the option's weapons and items added; a rule gain such as Sergeant stays in `selectedUpgrades`); `listPoints`
   the units' and options' costs. `LifecycleAofListImportTests` (management) runs such a body through `ArmyForgeImport`.
2. Add `<name>` to the rule set's list in `LifecycleArmy.Lists`, and an `InlineData` (rule set, entries, units that join no other) to
   `LifecycleArmyTests.A_whole_list_is_the_army_forge_export_with_joined_entries_counted_once`.
3. Add a shape seating it: `new Seat(account, team, List: "<name>")` with the shape's `Rules`, a name of at most 21 characters (the game name's 64). `Whole` follows.
4. `dotnet run --project sim -- lifecycle --only <shape>` against the stack (`TABLETOP_SIM_MANAGEMENT=http://127.0.0.1:5173` on WSL), on
   `TABLETOP_SIM_LIFECYCLE_SEED` 1..3. A refusal, stall or warning names the game, Ask and frames; that is the server's finding, not the script's.

## Commands

```bash
dotnet run --project sim -- --list
dotnet run --project sim -- skirmish --seeds 1..20             # in-process on 3.6.0, recordings in ./recordings
dotnet run --project sim -- skirmish --seed 7 --rounds 2 --no-recording
dotnet run --project sim -- skirmish --driver socket           # needs the stack below
dotnet run --project sim -- suite                              # every suite game, in-process
dotnet run --project sim -- suite --only core,special --driver socket --keep
dotnet run --project sim -- suite --seed 3                     # every game on seed 3 (robustness)
dotnet run --project sim -- suite --list
dotnet run --project sim -- lifecycle                          # every lifecycle shape against the stack (about 2 min)
dotnet run --project sim -- lifecycle --only late-joiner,ambusher
dotnet run --project sim -c Release -- computer --a hard --b medium --seeds 1..40   # the AI against itself
dotnet run --project sim -- serve                              # the runner service on 127.0.0.1:5180
dotnet test tests/Tabletop.Sim.Tests                           # unit; --settings tests/e2e.runsettings for Postgres, the suite games and the lifecycle shapes
```

- Suite options: `--only A,B` (game names or groups), `--driver in-process|socket`, `--keep`, `--out DIR` (the report and kept
  recordings), `--verbose`, `--list`, `--seed N`. Read `recordings/suite-latest.md` after a run; each failing game also prints its lines and replay command.

- Lifecycle options: `--only A,B` (shape names), `--list`. Environment: `TABLETOP_SIM_MANAGEMENT` and `TABLETOP_SIM_WS` (defaults as
  below), `TABLETOP_SIM_LIFECYCLE_SEED`; no database connection.

- Options: `--seed N`, `--seeds A..B`, `--driver in-process|socket`, `--out DIR`, `--rounds N`, `--no-recording`, `--list`.
- `--driver socket` needs Postgres, the game server and management running, both servers in dev mode (Development and `TABLETOP_DEV_MODE=1`; the game
  server for `SetDice`, management for the session mint).
- Sessions come from `POST /v1/dev/sessions`, which exists only in dev mode, for the pool accounts above.
  `SocketCredentials.Refresh` mints a pool account's session again; `SocketDriver` sends it as a `Reauth` a minute (`renewBefore`) ahead of
  each socket's token `exp`, so a run longer than a session's lifetime keeps its sockets.
- Socket environment, from the process or the working directory's `.env`: `TABLETOP_DB_CONNECTION` (required), `TABLETOP_SIM_WS` (default `ws://127.0.0.1:5200/ws`), `TABLETOP_SIM_MANAGEMENT` (default `http://127.0.0.1:5100`).

## Conventions and pitfalls

- A scenario passes against both drivers (`DriverAgreementTests`, the socket one over the in-memory stores).
- Script keys are the question name and its ordinal in the run. Server-minted Ask ids are not keys.
- A wipe-out does not end a run. The round-4 end depends on the enforcement setting.
- Socket runs seed Postgres with the server's own effect ids, so grants are checked by name, not id.
- `sim/` references `server/game` (`Tabletop.GameServer`). No server references `sim/`.
- `viewer/src/lib/protocol/recording.generated.ts` is generated from the `Recording` types here. Changing them means regenerating (see `tests/AGENTS.md`).
- A change to `FrameProjector` or `LogLines` regenerates `viewer/tests/fixtures/` and ports to `viewer/src/lib/live/`.

## Docs

- `docs/design/simulation/design.md`
- `docs/superpowers/specs/2026-09-06-simulation-design.md`
- `docs/superpowers/specs/2026-10-09-rules-suite-design.md` (the suite)
- `docs/superpowers/specs/2026-10-20-lifecycle-suite-design.md` (the lifecycle suite)
- `docs/superpowers/specs/2026-10-02-spell-library-design.md` (the `casting` scenario), `docs/superpowers/specs/2026-10-02-army-rule-hooks-design.md` (`army-rules`), `docs/superpowers/specs/2026-10-02-objectives-design.md` (`objectives`)

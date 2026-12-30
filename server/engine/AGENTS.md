# server/engine

`Tabletop.Engine` (`net10.0`, class library): the game-agnostic engine: event log contract, interpreter, effects, dice, schedulers,
command dispatch, setup limits, property sets and the `IGameModule` contract. It names no rule and no game. It may reference `libs/`
(`Tabletop.Geometry`, `Tabletop.Content`, `Tabletop.Protocol`) and `Microsoft.Extensions.Logging.Abstractions` only; the host
(`server/game/`), the rules modules (`server/rules/`) and `scripts/ArmyBooks` reference it. Namespaces are `Tabletop.Engine.<Folder>`.

## Layout

- `Modules/IGameModule.cs`: a game's rule sets (`RuleSets`, the catalog's records), the `IGameRules` of each (`Rules`), and one composed property document per rule set (`Documents`).
- `Dispatch/`: `CommandDispatcher`, `EnforcementPolicy` (silent/warn/strict), `HandMoves` (the `hand_move` breach), `LegalSetMembership`, `MenuLimits`, `MenuTranslation`, `EventFilter`.
- `Log/`: `IEventLog`, `InMemoryEventLog`, `Replay`.
- `Setup/`: `DraftEditor` (edits to the setup draft), `DraftLimits` (what a draft may hold: `TableState.MaxTerrain` pieces of `MaxVolumesPerPiece` volumes, markers, text), `ArmyLimits` (what a picked army may hold).
- `Rules/`: `IRulesEngine` and `GameState`, `IGameRules`, `InertEngine`.
- `Engine/`: `RulesEngine`, `RulesEngineFactory`, `GameOverAsk`, `IScheduler`/`ISchedulerFactory`.
- `Properties/`: `PropertySet`, `EffectAliases`, `PropertySetDocument`, `IPropertiesStore`, `PropertiesSeeder` (reads each module assembly's embedded `Content/`), `CurrentProperties`.
- `Dice/`: `IDiceSource.cs` (`DiceSource`, `ScriptedDice` for tests), `DiceCursor`, `Roller`, `RollPlan`.
- `Effects/`: `LiveProperties`, `RollEffects`, `Conditions`, `StatReader`, `Lookup`, `Interaction`, `AppliedEntries`, `EngineWork` (counts of rule gathers, weapon searches and contact searches, as metrics; a game module counts the last through `SearchedForContact`; `CommandCostTests` limits them per command).
- `Interpreter/`: `SequenceInterpreter`, `FrameReader`, `Steps`, `StepContext`, `Windows`, `Battlefield`, `Sight`.
- `Scheduler/`: `SchedulerFactory`, `AlternatingActivationScheduler`, `PlayerTurnScheduler`, `SchedulerBase`, `RollOff`, `TurnCycle`, `ActivationOption.cs`, `SchedulerTypes.cs`.

## How it works

- A threshold read from a stat carries its basis: `StatReader.TargetNumber` returns a `TargetRead` (value, printed value, each replace_stat and modify_stat row), `StepContext.Plan` puts its `ThresholdBasis` on the `RollPlan` and `Roller` on the `RollRecord`. `StatReader.Peek` reads without spending or recording. Casting's 4+, fatigue and a property's own roll carry none.
- What the detailed log reads (detailed-log spec): `RollEffects.Attributed` writes `RollPlan.Ignored` (to `RollRecord.Ignored`): the modify_roll rows of properties pass one removed whose conditions hold (`LiveSet.RemovedRows`) and the negative hit modifiers a `to_hit_penalties` suppression drops (a `foreign_to_hit_penalties` one keeps those `LiveSet.OwnedBy` the roller), and the positive modifiers of `IGameRules.DefenseRoll` a `positive_defense` suppression drops, cover's +1 among them, `By` the suppressors; `StatReader` writes `ThresholdBasis.Ignored` the same way for replace_stat and modify_stat rows; `LiveSet.ReadRemoved` records each removed rule it reads into `AppliedEntries.Ignore`, which `SequenceInterpreter` writes as `StepCompleted.Ignored`; `StepContext.Roll` stamps `DieReplacement.By` with the rule whose force_reroll row matched the die. None of it changes a result.
- A once grant a step reads is spent through `StepContext.Consume`: outside a sequence `IGameRules.HoldsOnceGrants` names it is `RollEffects.Consume` at once; under one the step emits nothing and writes `held_<unit>_<grant>` into its `StepCompleted.Values`, and the sequence's end releases every grant held by the frame and the frames under it by Consume's rule (`RollEffects.Release`), so every row of a once entry applies across the sequence.
- A command frame goes to `CommandDispatcher.Dispatch`, which returns `Applied(events, warning)` or `Refused`. It never appends or broadcasts.
- `Classify` sorts commands: `Override` (menu edits: moves, markers, wounds, conditions, score, round), `Undo`, `Abandon`, `Answer`, `Engine` (`SetDice`).
- `RulesEngine.Advance` is `SequenceInterpreter.Advance` while frames are on the stack; the `IScheduler` runs only when no framed Ask is open and the stack is empty. While a framed Ask is open it emits only `SequenceInterpreter.StaleGates`.
- A `GameEndingBreach` from `IGameRules.JudgeAdvance` (a mission's last round over) ends the game under `strict`, passes quietly under `silent`, and under `warn` is `OfferEnd`: `GameOverAsk` opens one sealed, unframed `game_over` Ask (End, Continue) to every team with a participant, once per round boundary. Any End closes it at once (`GameOverAsk.Settle`) and the next `Advance` writes the `strict` `game_ended`; every team's Continue lets `round_started` through with the warning. A `set_round` while it is open closes it unanswered.
- Undo is `Undone(toSeq)`: events are never removed. `EventApplier.EffectiveLog` is the live log; `Replay.To` rebuilds a projection to a seq.
- The engine holds no state between calls. A step reads position, values and history from the log (`FrameReader`) and returns one outcome: `Complete`, `Finish`, `OpenAsks`, or `Push`.
- `RulesEngineFactory` loads the game's `PropertySet` by `game.PropertiesHash` (cached per hash) and calls `ISchedulerFactory`. A missing hash throws `PropertiesNotFoundException`.
- `SchedulerFactory` picks `AlternatingActivationScheduler` or `PlayerTurnScheduler` from `game.SchedulerShape`.
- Dice: die `i` of a game is a pure function of (`rng_seed`, `i`) in `DiceSource.Draw`. `DiceCursor.DrawnSoFar` counts every die in the whole log, undone events included (roll records plus rerolls); edits draw nothing.
- Effects run two passes over live properties. Pass one (`LiveProperties`, to a fixed point): which properties are live, grants, suppressions, parameter changes, suppressed modifier classes. Pass two (`RollEffects` and readers): what the live properties do to a roll or stat.
- `StepCompleted.Applied` lists the catalog entries that acted in that run of the step, each once, in order of first application;
  null when none did. Each `StepContext` owns an `AppliedEntries`: a live set settled through `StepContext.Settle` records every
  effect row that applies, and a ruleset hook that changes a result adds the rule it names (`ctx.Applied.Add`). A rule that acts in
  the scheduler or in action legality completes no step and is not listed. A live set settled with no recorder (an offer of targets)
  lists and spends nothing. The rules suite reads it to judge which rules fired.
- `SequenceInterpreter` opens a "Continue: {step}" confirm Ask between steps, and before a repeat of a frame's first step, when `Info.WaitsBetweenSteps` is on, gated to the actor's team. The client never offers the flag; it serves development. Under the same flag a frame with no actor and no parent (the roll-off) is gated to every team; without it the roll-off rolls and ranks in one run (roll-off result spec). A frame waiting only on a Confirm the flag no longer asks for (a log stopped at the roll-off's gate when it opened whatever the flag said) has it closed unanswered (`SequenceInterpreter.StaleGates`, asked by `RulesEngine.Advance` while a framed Ask is open). The roll-off's ranking step writes `place_1..place_n` and `rolled_<ordinal>_<k>`, each team's faces, which the client's `RollOffBanners` shows.
- An override command passes `MenuLimits` first: an action, or a grant's entry and effect, named in the property set; a condition 1–64 characters (free names by design); positions finite within the table's diagonal of its centre; bounded numbers.
- A `MoveModels` goes through `HandMoves.Judge` and `EnforcementPolicy.Decide`: placing the unit the actor's team last picked at a deploy Ask from the shelf onto the table, a shelved unit of the actor's team inside a container the rules allow (`IGameRules.MayDeployInside`; no Ask is answered, so no deployment turn is spent), or back out of one still on the shelf, is legal (passengers spec); placing a Transport whose occupants the rules no longer allow is not; anything else is `hand_move`, which `silent` accepts, `warn` warns and `strict` refuses. A placement may also be one of `IGameRules.PlacementBreach`'s, legal or not.
- `IGameRules.Interruption` names a sequence the state owes before anything else happens (a drop): `RulesEngine.Advance` starts it between any two steps while no Ask is open and
  no interruption is running. It is read from the state alone, so its frame must settle what it is owed for. The frame below never sees it (`FrameReader`), nor does the turn cycle
  (`TurnCycle`). `BeforeRoundEnd` runs its sequences after `end_round` is answered and before `round_ended`, until it names none.
- `IStep.Label` puts a step in its sequence's outline; `SequenceStarted.Outline` carries the labelled steps in order.
- `Windows` offers interrupting reactions as one Ask per eligible team, in reaction order (`GameRules.OrderReactions`, else turn order after the actor's team); each option carries its `Reaction.Range` as `AskOption.Range`. A team's only offer opens its sequence without that Ask when it is `Reaction.Direct` (spec `2026-12-25-rule-asks-design.md`); a sequence that ended with nothing done is a skip (`Windows.Skips`), not a use (`FrameReader.Acted`).
- Before round one a menu edit is read at once (`SchedulerBase.Withdrawn`): the active team's deploy Ask whose `PieceSelection` differs from a fresh
  `LegalTurn` (a unit set aside, returned to deployment, put in a Transport) closes with no answers and is asked again, or the turn ends unpassed
  when nothing is left; a pick whose unit was set aside before any model left the shelf (`IGameRules.ActivationWithdrawn`) likewise. A game whose
  log stopped on such an Ask recovers on its next `Advance`, hydration included.

## Conventions and pitfalls

- The engine never appends or broadcasts. The session does both.
- Dice are never drawn from a clock or a global generator. Anything random goes through `Roller` and `DiceCursor`. `Roller` clamps a roll to `MaxDice` (1000) with a logged warning and throws on a negative count.
- `WaitsBetweenSteps` is the per-game flag behind every "Continue" Ask (`SequenceInterpreter.cs`). Players never see it.
- Every `IGameRules` wrapper that forwards by hand (the tests' `WithSequences`) forwards `SequenceOf`, `HasLegalTurn`, `MaxWounds`, `Shooters`, `ShotRanges`, `MayDeployInside`, `DeployInside`, `MaySetAside`, `SetAsideRules`, `Threats`, `InCover`, `TerrainStanding`, `Scores`, `SetupProblem`, `BeforeRoundEnd`, `Interruption`, `IsInterruption`, `AnswerBreach`, `PlacementBreach`, `OptionCatalog`, `Zones`, `TerrainWords`, `TerrainRules`, `MarkerRange`, `Coherency`, `ActivationMoveCondition`, `OptionProblems`, `SightPolicy` and `HoldsOnceGrants`, or a wrapped ruleset answers 1, nobody, no ranges, never, nothing, nobody, no threats, nobody in cover, nothing broken, no options, the default zone legs, no terrain words or rules, no marker range, no activation-move condition, core sight and no holding sequence.

## Tests

- In `tests/Tabletop.GameServer.Tests` beside the host's and the rules' (`Infrastructure/`: `SchedulerHarness`, `FixedAskEngine`, `TestProperties`, `FakeRules`/`StubRules`). `ScriptedDice` fixes faces.

## Docs

- `docs/design/interpreter/design.md` (an index: `properties.md`, `resolution.md`, `decisions.md`, `interfaces.md`, `operations.md`, `effect-grammar.md`), `docs/design/scheduler/design.md`; specs in `server/game/AGENTS.md` → Docs.

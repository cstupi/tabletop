# ai

`Tabletop.Ai` (`net10.0`, class library, namespace `Tabletop.Ai`): the computer opponent. It is a client: the messages the server sends a
player go in, commands come out. It references `libs/` only and holds no rule: what is legal and how far, how hard and how near things reach
come from the questions and `ModelFacts`. `BoundaryTests` holds both, and that only `server/game/Computer/ShippedComputers.cs`, the host's
project file and `sim/` name it.

## Layout

- `ComputerPlayer.cs`: the whole public surface beside `Armies/`: `Receive(message)`, `Owes`, `Decide(limit, stop)`, `Fallback()`.
- `Following.cs`: the game from the messages (`EventApplier`), and what is owed: `OwedAnswer` (an open question to its team) or
  `OwedPlacement` (a unit it picked at a deploy question, until its models are placed). A round's end is left to a person while one plays.
- `Thinking/`: `Situation` (one position copied out, so events that arrive while it thinks change nothing under it), `Battle` (each side's units as
  `Force`s, sight, ground), `Wounds` and `DangerMap` (average wounds dealt, and what the enemy could do at a spot), `Markers` (what standing at or
  going for each objective is worth), `Helping` (units in each other's way), `Spots` and `Reach` (places worth weighing, and which a move gets to),
  `Planner` (`Rank`: every option scored roughly, the best formed up exactly), `Levels` (what Easy does with the ranking), `Reasons` (the log line),
  `Weights` (every preference, as data; points are the unit), `Deadline`.
- `Answers/`: `Answering` (every question but the activation, over `Moves`, `Targets`, `Reactions`, `Deployment`), `FallbackAnswers` (a legal answer
  from the shape of the legal set), `Moving` (move questions through `UnitFormation`), `Deploying` (a picked unit's block on the table).
- `Armies/`: `ComputerArmies.For(gameRules)`, `battle-brothers.json`.

## How it plays

- An activation: `Planner.Rank` weighs every unit offered at every action, spot and target. A score is points of enemy removed, less points it stands to
  lose there beside where it stands now, plus what it changes at the markers, plus a share of what it opens for a unit it was blocking. The pick is kept
  until the next activation: the move, the charge target and the shots that follow are answered in its light.
- `Wounds` reads the names of common weapon and unit rules to estimate with. It judges nothing: a rule it does not name is ignored and the server plays it.
- To make it care about something else, change `Weights`; to weigh something new, add a term in `Planner.Weigh` and a table in `SetTablesTests`.
- Time (`timing computer`, one core, against ten units of ten on the wasteland table): median 0.06 s, worst 0.23 s an activation, on a limit of 10 s.

## Commands

```bash
dotnet test tests/Tabletop.Ai.Tests
dotnet run --project sim -c Release -- computer --seeds 1..10 --a normal --b easy   # games between computer players
dotnet run --project sim -c Release -- timing computer                              # how long an activation takes at worst
TABLETOP_WRITE_AI_ARMY=1 dotnet test tests/Tabletop.Management.Tests --filter ComputerArmyTests   # the shipped army from its Army Forge list
```

## Docs

- `docs/superpowers/specs/2026-12-26-ai-opponent-design.md`

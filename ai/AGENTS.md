# ai

`Tabletop.Ai` (`net10.0`, class library, namespace `Tabletop.Ai`): the computer opponent. It is a client: the messages the server sends a
player go in, commands come out. It references `libs/` only and holds no rule: what is legal and how far, how hard and how near things reach
come from the questions and `ModelFacts`. `BoundaryTests` holds both, and that only `server/game/Computer/ShippedComputers.cs`, the host's
project file and `sim/` name it.

## Layout

- `ComputerPlayer.cs`: the whole public surface beside `Armies/`: `Receive(message)`, `Owes`, `Decide(limit, stop)`, `Fallback()`.
- `Following.cs`: the game from the messages (`EventApplier`), and what is owed: `OwedAnswer` (an open question to its team) or
  `OwedPlacement` (a unit it picked at a deploy question, until its models are placed). A round's end is left to a person while one plays.
- `Thinking/Situation.cs`: one position copied out, so events that arrive while it thinks change nothing under it.
- `Answers/`: `FallbackAnswers` (a legal answer from the shape of the legal set), `Moving` (move questions through `UnitFormation`),
  `Deploying` (a picked unit's block on the table).
- `Armies/`: `ComputerArmies.For(gameRules)`, `battle-brothers.json`.

## Commands

```bash
dotnet test tests/Tabletop.Ai.Tests
dotnet run --project sim -c Release -- computer --seeds 1..10 --a normal --b easy   # games between computer players
TABLETOP_WRITE_AI_ARMY=1 dotnet test tests/Tabletop.Management.Tests --filter ComputerArmyTests   # the shipped army from its Army Forge list
```

## Docs

- `docs/superpowers/specs/2026-12-26-ai-opponent-design.md`

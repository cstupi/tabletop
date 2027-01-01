# ai

`Tabletop.Ai` (`net10.0`, class library, namespace `Tabletop.Ai`): the computer opponent. It is a client: the messages the server sends a
player go in, commands come out. It references `libs/` only and holds no rule: what is legal and how far, how hard and how near things reach
come from the questions and `ModelFacts`. `BoundaryTests` holds both, and that only `server/game/Computer/ShippedComputers.cs`, the host's
project file and `sim/` name it.

## Layout

- `ComputerPlayer.cs`: the whole public surface beside `Armies/`: `Receive(message)`, `Owes`, `Decide(limit, stop)`, `Fallback()`, and `Watch`, which is told how
  each activation was decided (`Thinking/Decided.cs`: `Decided`, with a `Glance` for what looking ahead made of a plan and a `Standing` for each side). It is for
  whoever measures the AI: the game server sets none, play never reads it, and the AI decides the same watched and unwatched. The simulator writes it down
  (`sim/AGENTS.md` → Computer matches, `TABLETOP_AI_TRACE`).
- `Following.cs`: the game from the messages (`EventApplier`), and what is owed: `OwedAnswer` (an open question to its team) or
  `OwedPlacement` (a unit it picked at a deploy question, until its models are placed). A round's end is left to a person while one plays.
- `Thinking/`: `Situation` (one position copied out, so events that arrive while it thinks change nothing under it), `Battle` (each side's units as
  `Force`s, sight, ground), `RuleTable` (what each army-book rule does to an attack, a defence, morale and movement, by name), `Rulebook` (a unit's
  rules read once a game into a `Profile`), `Wounds` and `DangerMap` (average wounds dealt, and what the enemy could do at a spot), `Markers` (what standing at or
  going for each objective is worth, an oval base measured to it as it stands, as the server does), `Helping` (units in each other's way), `Spots` and
  `Reach` (places worth weighing, and which a move gets to), `Lasting` (which units the enemy cannot shift quickly),
  `Planner` (`Rank`: every option scored roughly, the best formed up exactly), `Foresight` (tells the best plans
  apart by playing on from each), `Skirmish` (the rest of the game in rough, under a millisecond a play) over `Terrain` (the ground in one-inch squares),
  `Levels` (what Easy does with the ranking), `Reasons` (the log line),
  `Weights` (every preference, as data; points are the unit), `Deadline`.
- `Answers/`: `Answering` (every question but the activation, over `Moves`, `Targets`, `Reactions`, `Deployment`), `FallbackAnswers` (a legal answer
  from the shape of the legal set), `Moving` (move questions through `UnitFormation`; over terrain with levels each model is answered at the level its move gets to nearest the one it stands on), `Deploying` (a picked unit's block on the table).
- `Armies/`: `ComputerArmies` (`Sizes`, `All`, `For`, `StyleOf`) and one file for each army and size: five factions for Grimdark Future 3.6 (1,000 and 2,000 points)
  and five for Age of Fantasy 3.6 (750 and 1,500), one of each style. The first size is the usual one, which `All` and `For` give when none is named, and what the game
  server seats; a file at the other ends in its points (`orcs-1500.json`).

## How it plays

- An activation: `Planner.Rank` weighs every unit offered at every action, spot and target. A score is points of enemy removed, less points it stands to
  lose there beside where it stands now, plus what it changes at the markers, plus a share of what it opens for a unit it was blocking. The pick is kept
  until the next activation: the move, the charge target and the shots that follow are answered in its light.
- Levels are `Weights`: `First` (Easy, which also slips), `Medium` (a short look ahead: 12 plans, 6 plays each to begin with), `Hard` (60 and 40). A play has both sides
  act by `Habits`, the same for both. Half the plans drop out at each step and the rest are played twice as often. Every plan meets the same dice.
  It looks ahead from round 2 (`Weights.LooksFrom`); in round 1 the ranking stands, which scored better in both games.
- Setting down: Hard puts the dearest unit down first, each where it is soonest at all the markers: one counts for half as much for every full move it is away, and
  for less with its own units near. A unit that lasts goes where the most markers are and minds no enemy that reaches it (`Weights.Reaches`). Easy and Medium put the
  cheapest down first, each for the marker the fewest of its units are nearest to. On every level a unit with a range of 24" or more goes down after the others.
  On Hard, against Hard without it, that gains 2.7 ±1.9 points of score in Age of Fantasy; 1.7 ±2.1 in Grimdark Future, not told from nothing. Not tried on Medium.
- A charge on Medium and Hard brings every model it can into the fight (`Weights.Crowds`, `UnitFormation.Engaged`). Easy brings the first model to the enemy and the rest behind it.
- Medium and Hard weigh a marker at two thirds of the first's, the way to one at 0.9 and bad ground at 4 (`Weights.Tuned`). Against the same level
  without them that scores 55% on Medium and 58% on Hard in Grimdark Future, 52% and 49% in Age of Fantasy.
- Tune over all ten armies, on seeds the weights were not chosen on: one army's score over 60 games is out by 12 points either way, five armies over 300 by about 5.
- A style (`ComputerStyle`) comes with the army and shifts `Weights.For`, on every level. A Fast army's way to a marker stops at 0.9, where Medium and Hard
  already stand.
- Rules: `RuleTable` holds every rule of the books that changes an estimate. `Following` makes one `Rulebook` as the board arrives and every unit of both
  armies is read into it there; after that a unit is read again only for a new set of models left. Nothing looks a rule up while weighing. It judges
  nothing: the server plays every rule, named or not.
- A rule new to the books: a row in `RuleTable`, or a line in `RuleTableTests.LeftOutByName` with what kind it is;
  `Every_rule_in_the_books_is_weighed_or_left_out_on_purpose` fails until one is there. Left out: spells, marks and buffs laid on other units, once-a-game
  feats, moves after fighting, second activations.
- Nothing under `Thinking/` or `Answers/` names a game: another rule set is its armies in `ComputerArmies.Files` and its books' rules in `RuleTable`. The host then offers them in
  that rule set's games (`IComputerOpponents.Offer`).
- Another army: an Army Forge list as a fixture for each size, a row in `ComputerArmies.Files`, then the command below; compare it with the others by `--army-a` and `--army`.
- To make it care about something else, change `Weights`; to weigh something new, add a term in `Planner.Weigh` and a table in `SetTablesTests`.
- Time (`timing computer`, one core, against ten units of ten on the wasteland table): median 0.8 s, worst 6.8 s an activation on Hard, on a limit of 10 s. With the large armies on both sides
  (mirror games against Easy in the lab, #211, on a machine with several times more work than cores) 5 of 20 games in Grimdark Future had an activation that reached the
  limit, three of them a process's first game, which also compiles the code; the AI then plays the best it has found, and none fell back. The worst in Age of Fantasy was
  8.1 s. Not measured on a quiet machine.

## Commands

```bash
dotnet test tests/Tabletop.Ai.Tests
dotnet run --project sim -c Release -- computer --seeds 1..10 --a hard --b medium   # games between computer players
dotnet run --project sim -c Release -- computer --seeds 1..300 --a easy --b easy --army-a every-rule --army every-rule   # random book rules on every unit
dotnet run --project sim -c Release -- timing computer                              # how long an activation takes at worst
./scripts/ai-lab run marker/lower --weights Marker=40/58/85/142 --seeds 7001..7120  # an experiment's games, in Docker (scripts/AiLab/AGENTS.md)
TABLETOP_WRITE_AI_ARMY=1 dotnet test tests/Tabletop.Management.Tests --filter ComputerArmyTests   # the shipped armies from their Army Forge lists
```

## Docs

- `docs/superpowers/specs/2026-12-26-ai-opponent-design.md`, `docs/superpowers/specs/2026-12-27-ai-armies-and-levels-design.md`
- `scripts/AiLab/experiments.md`: what has been tried on the AI, on which code, and what it scored. Read *Where things stand* before
  tuning, and add an entry after. An entry has the commands that play it again, and its code is beside the log (`scripts/AiLab/code/`).
- `.claude/skills/ai-experiment/SKILL.md`: how an experiment on the AI is run, from the question to its entry in the log.

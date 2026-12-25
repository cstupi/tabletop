# Scoring

A game is scored by one of OPR's mission scorings, picked in the lobby's options as **Scoring** and frozen when play starts. The server pays
VP, destroys markers and names the winner; the clients draw what it sends. The core mission's seizing is the objectives spec's
(`2026-10-02-objectives-design.md`).

## The choices

`game.optional_rules` key `scoring`; no key is `most_markers`.

| Value | Missions it scores | The rule |
| --- | --- | --- |
| `most_markers` | Core p.6, Duel, Seize Ground, Breakthrough, King of the Hill | "the player that controls most markers wins" |
| `progressive` | Pitched Battle, Headquarters, 3.6 Domination | VP at each round end for each marker controlled; most VP wins |
| `domination` | 3.5.1 Domination | as `progressive`, the 1 VP for more markers every round |
| `mosh_pit` | Mosh Pit | VP for the marker controlled and for having seized it first |
| `sabotage` | Sabotage | "the player that managed to destroy the enemy marker whilst keeping their own marker intact wins" |
| `demolition` | Demolition | VP while your marker stands and for destroying the enemy's |

### VP by edition

| | 3.6.1 (GF and AoF, pp.24–25) | 3.5.1 (p.26) |
| --- | --- | --- |
| X | "X VP …, where X is the current round number" | 1 |
| More markers than the opponent | nothing | 1 VP "at the end of the game"; every round under Domination |
| Mosh Pit | "X VP if they control the objective marker, plus X VP if they were the first to seize it" | "1 VP …, and 1 VP if they were the first to seize it" |
| Demolition, own marker | "X VP if their objective has not been destroyed" | "1 VP if their objective marker has not been destroyed" |
| Demolition, the enemy's | "X VP on the round in which they destroy the enemy objective" | "1 VP if they destroy the enemy marker whilst their own marker was already destroyed" |

`OprCore.RoundNumberVp` picks the column.

## Rulings

- Mosh Pit's first-seize VP is paid at every round end from the first seize on, held or not (owner, 2026-12-25).
- The first to seize is the first round-end seizure in the log. A control edit from the menu seizes nothing.
- "Already destroyed" (3.5.1 Demolition) is before this round end: two markers destroyed at one round end pay neither side for it.
- A round end seizes first, then pays by the control that leaves.
- A score set by hand stands, and the next round end adds to it. Under `most_markers` and `sabotage` it decides nothing.
- Sabotage with neither or both markers destroyed is a tie. So are equal VP.
- 3.5.1's bonus at the end of the game is paid at round 4's end. A game played on is paid per marker in later rounds, without it again.

## Sabotage and Demolition

"Each objective marker belongs to the player that placed it": the log does not hold who placed a marker, so a marker belongs to the team
whose deployment zone is nearest its setup position (the rule puts it on that zone's edge). A marker moved by hand keeps its owner.

Setup ends only with two teams and two markers, one nearest each zone (`IGameRules.SetupProblem`); the refusal says which is missing. The
marker's place on the edge is the players'.

A marker its owner's opponent alone would seize is destroyed: `objective_destroyed` in that `round_ended`. It leaves the table, the header, the
menu and control for good (`Projection.DestroyedMarkers`), and an undo brings it back. The standing forecasts it as `destroyed`.

## Wire

- `round_ended` carries the seizures, then a `score_set` per team paid, with `gained`; a team paid nothing has none.
- `ModelFacts.Scores` (`ScoreLine`): a word and a number per team for the team tiles and the end screen: `VP`, `held` (markers held, under
  `most_markers`) or `destroyed`. A non-zero score set by hand shows as VP under any scoring. A client without it (a replay) draws the
  projection's scores as VP.
- A `set_configuration` that changes the rule set drops an option value only the last one offered (Domination, 3.5.1 to 3.6).

## Not covered

Relic Hunt and Capture & Hold (units carrying markers), Attack & Defend, side missions, and each mission's marker count and placement.

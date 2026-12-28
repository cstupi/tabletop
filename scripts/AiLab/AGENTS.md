# scripts/AiLab

The lab for experiments on the computer opponent (`ai/`), and their log. It plays paired games between two computer players through
`sim computer` (`sim/AGENTS.md` → Computer matches) in the .NET SDK container, keeps every game under `.lab/` (git-ignored), and makes
the rows of `experiments.md`: what was tried, on which code, and what it scored. Developer-only. Python 3 from the standard library
and one shell script, the only Python in the repository; it needs Docker and nothing else, and nothing ships or references it.
Tests: `test_lab.py` beside it.

```bash
./scripts/ai-lab build                                                        # sim, Release, in the container, stamped with its commit
./scripts/ai-lab run base/medium --seeds 3001..3120                           # a control: Medium against itself, 600 games
./scripts/ai-lab run try/approach --weights Approach=0.9 --seeds 3001..3120   # A with a weight changed, on the same seeds
./scripts/ai-lab report try/approach base/medium                              # each cell, and the one against the other
./scripts/ai-lab row "Approach 0.9, Medium" try/approach:base/medium          # the row for the log
./scripts/ai-lab verify                                                       # every row of the log, made again from the games here
./scripts/ai-lab test                                                         # the AI's unit tests, in the container
python3 scripts/AiLab/test_lab.py                                             # the lab's own tests; no Docker
```

## Layout

- `lab.py`: every verb. `build`, `test` and `run` start the container; `report`, `row`, `screen`, `verify` and `same` only read games.
- `job.sh`: runs in the container, one chunk of a cell's games in one of the machine's slots. Every run on the machine shares the slots
  (a Docker volume of locks, `tabletop-ai-lab-locks`), and chunks take them in the order they came.
- `experiments.md`: the log.
- `test_lab.py`: how a game's line is read, the three readings, the interval, the rows, the stamp; and that the stamp covers every file a
  build of sim reads and the army sets are `ai/Armies/`.

## Cells

- A cell, `EXP/NAME`, is one set-up over a seed range: the two players (`--a`, `--b`, as `sim computer` names them; Medium by default), A's
  changed weights (`--weights`), the armies, and the commit of the build. `.lab/results/EXP/NAME/` holds `cell.txt` (the set-up) and
  the sim's lines for each chunk of 40 seeds of an army pair. A is the side under test, B the opponent.
- A cell that holds another set-up refuses the run. A finished chunk is skipped: run a cell that stopped again, and widen `--seeds` in
  steps of the chunk for more games. `run` leaves with a failure when a chunk was not played to its end.
- `--armies`: `mirror` (the default; each of the five Grimdark Future armies against itself), `cross` (each against the other four), `aof`
  and `aof-cross` (the same for Age of Fantasy), or pairs as in `orcs:dwarves,dwarves:orcs`.
- The same build, players, weights, armies and seed give the same game, whatever else the machine is doing; 30 games played on arm64 and
  on emulated x64 were the same too. `ai-lab same CELL OTHER` compares two cells game for game: use it to show that a branch with its new
  switch off still plays main's games, and that a change made in code is the one that was tried as a setting.
- The sim swaps the sides every seed: give a range as many even seeds as odd.

## What a figure counts

- A game is left out when it failed, or when one of the AI's answers took its whole time limit (10 s an activation, 0.4 s anything else):
  that answer was cut short, so the game depends on the machine's load and is not the game its seed gives. `report` says how many.
- Each chunk plays one more game first, on the seed before its range, and drops it: the process is slow until it has warmed up.
- A score is wins plus half the draws. A row reads its cells one of three ways:
  - `CELL`: A's score less 50. Right when B is the unchanged player of the same level, or to say how strong one level is against another.
  - `CELL:CONTROL`: the same, less the share of the seeds' luck that a control shows. A control is like players (the same level and army on
    both sides, no weights changed) on the same seeds, so its true score is 50 and what it scored above or below is luck.
  - `CELLS --minus CELLS`: the first cells' score less the others', game by game on the games both played.
  `CELL/B` reads a cell from B's side; `CELL@ARMY` only the games where the side read brings that army.
- The interval is 95%, counted by seed: the games of one seed share a table, sides and dice, so they are not five separate tries. z is the
  gain over its standard error.
- A change is taken for real at 2 points or more with z of 2 or more, on seeds it was not chosen on, in both games. A cell against its own
  twin (the same level without the change) is the weaker half of that: the levels against each other and against level first are the other.
- `screen PREFIX` reads a screening design, cells that each change many weights at once: for every weight at two levels, the cells with
  the higher less the cells with the lower.

## The stamp

- `build` writes the commit it built into `sim/bin/-lab/lab-code.txt`, with a hash of whatever differs from that commit in what a build
  of sim reads (`SOURCES` in `lab.py`; documents aside). `run` refuses when there is no stamp or that code has changed since, and writes
  the stamp into `cell.txt`; `row` puts it in the row. So a run cannot be of other code than it says, which is how 200 games of the first
  night were lost (the log's E08).
- A stamp with `+` and six characters after the commit is uncommitted work: commit the experiment's code, and push it, before its row goes in the log.
- The build goes to its own output folders (`bin/-lab/`, `obj/Unix-lab/`), beside the stack's and the host's.

## Settings

- `LAB_HOME`: where the games and the package cache go, `.lab/` in the repository by default. Point several worktrees at one, so they
  share controls.
- `LAB_SLOTS`: games at once across the machine, 8 by default and never more than Docker has processors: a game takes one, about 4 s
  at Medium and 12 s at Hard, and a game slowed by its neighbours runs into the time limits.
- `LAB_IMAGE`: the image, `mcr.microsoft.com/dotnet/sdk:10.0` by default. The lab refuses one of another processor's kind than the
  machine's, which Docker would emulate: several times slower, and into the time limits.
- `--worktree DIR` builds and plays another checkout's code with this one's lab.
- A host variable named `TABLETOP_AI_*` is passed to the games, for a switch an experiment reads from the environment.

## The log

- One entry for each experiment, the ones that found nothing too, added at the end and never rewritten: a later result is a new entry that
  names the old one. Only `Where things stand` at the top is kept current.
- Every figure in it is a row from `ai-lab row`, or a line of `ai-lab report` or `ai-lab same` with its command. `ai-lab verify` makes
  every row again from the games on the machine and fails on a difference; rows whose games are elsewhere are counted and passed over.
- Before trying something on the AI, read `Where things stand` and search the entries for it. After, add the entry, with the verdict in a
  sentence.
- The games themselves stay on the machine that played them: 124,000 so far are 240 MB.

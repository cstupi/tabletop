# scripts/AiLab

The lab for experiments on the computer opponent (`ai/`), and their log. It plays paired games between two computer players through
`sim computer` (`sim/AGENTS.md` → Computer matches) in the .NET SDK container, and makes the rows of `experiments.md`: what was tried,
on which code, and what it scored. The code that played its games is in the repository beside it (`code/`), and each entry has the
commands that play them again. The games of the entries up to E25 are there too (`games/`); later ones are not kept. Developer-only. Python 3 from the standard library
and one shell script, the only Python in the repository; it needs git, and Docker to build and to play, and nothing ships or
references it. Tests: `test_lab.py` beside it. How an experiment is run, from the question to its entry in the log, is the
`ai-experiment` skill (`.claude/skills/ai-experiment/SKILL.md`).

```bash
./scripts/ai-lab build                                                               # sim, Release, in the container, stamped with its code
./scripts/ai-lab run marker/medium --seeds 7001..7120                                # a control: Medium against itself, 600 games
./scripts/ai-lab run marker/lower --weights Marker=40/58/85/142 --seeds 7001..7120   # A with a weight changed, on the same seeds
./scripts/ai-lab report marker/lower marker/medium                                   # each cell, and the one against the other
./scripts/ai-lab row "Marker 40/58/85/142, Medium" marker/lower:marker/medium        # the row for the log
./scripts/ai-lab patch 6a1c81e0                                                      # an experiment's build, into code/ when main has not got it
./scripts/ai-lab verify                                                              # each row can be played again, and is made again where its games are here
./scripts/ai-lab code 6a1c81e0 ../patience                                           # a logged build's code, in a worktree of its own
./scripts/ai-lab again order3/medium.patience100 --seeds 4001..4008 --worktree ../patience   # 40 of a cell's games once more: are they the same?
./scripts/ai-lab test                                                                # the AI's unit tests, in the container
python3 scripts/AiLab/test_lab.py                                                    # the lab's own tests; no Docker
```

## Layout

- `lab.py`: every verb. `build`, `test`, `run` and `again` start the container. The others only read games; `patch`, `pack`, `code` and `verify`
  ask git as well.
- `job.sh`: runs in the container, one chunk of a cell's games in one of the machine's slots. Every run on the machine shares the slots
  (a Docker volume of locks, `tabletop-ai-lab-locks`), and chunks take them in the order they came.
- `experiments.md`: the log.
- `games/`: the games of the log's entries up to E25. `cells.tsv` has a line for each cell: its set-up, the code that played it, its seeds, and how many games
  it has with a hash of them. `EXP.tsv.gz` has a line for each game of an experiment's cells.
- `code/`: a patch for each build whose commit main has not got.
- `.lab/` (git-ignored, or `LAB_HOME`): this machine's games as the container wrote them.
- `test_lab.py`: how a game's line is read, the three readings, the interval, the rows, the stamp and the fingerprint, what is packed
  and what is refused; and that the fingerprint covers every file a build of sim reads and the army sets are `ai/Armies/`.

## Cells

- A cell, `EXP/NAME`, is one set-up over a seed range: the two players (`--a`, `--b`, as `sim computer` names them; Medium by default), A's
  changed weights (`--weights`), the armies, and the code of the build. `.lab/results/EXP/NAME/` holds `cell.txt` (the set-up) and
  the sim's lines for each chunk of 40 seeds of an army pair. A is the side under test, B the opponent.
- A cell that holds another set-up refuses the run. A finished chunk is skipped: run a cell that stopped again, and widen `--seeds` in
  steps of the chunk for more games. `run` leaves with a failure when a chunk was not played to its end.
- A cell in `games/` is read from there, on any machine, and is not played over: more seeds of its set-up go into a new cell, and a row
  pools the two (`ai-lab row LABEL CELL OTHER`). A new experiment takes a name that neither `games/cells.tsv` nor a
  `run` line of the log has.
- `--armies`: `mirror` (the default; each of the five Grimdark Future armies against itself), `cross` (each against the other four), `aof`
  and `aof-cross` (the same for Age of Fantasy), `large`, `large-cross`, `aof-large` and `aof-large-cross` (the same at 2,000 and 1,500 points), or pairs as in `orcs:dwarves,dwarves:orcs`.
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
    both sides, no weights changed) on the same seeds, so its true score is 50 and what it scored above or below is luck. The share is
    fitted from the games: how far the cell's scores follow the control's, game for game. Over the log's cells of 570 games and more it
    runs from 0.15, where the change alters most games, to above 0.9, where it alters few, and the interval narrows with it. On a few
    dozen games the fit is noise and can fall below zero, which moves the figure away from 50: read a trial's plain score.
  - `CELLS --minus CELLS`: the first cells' score less the others', game by game on the games both played.
  `CELL/B` reads a cell from B's side; `CELL@ARMY` only the games where the side read brings that army.
- The interval is 95%, counted by seed: the games of one seed share a table, sides and dice, so they are not five separate tries. z is the
  gain over its standard error.
- A change is taken for real at 2 points or more with z of 2 or more, on seeds it was not chosen on, in both games. A cell against its own
  twin (the same level without the change) is the weaker half of that: the levels against each other and against level first are the other.
- `screen PREFIX` reads a screening design, cells that each change many weights at once: for every weight at two levels, the cells with
  the higher less the cells with the lower.

## The stamp

- `build` writes into `sim/bin/-lab/lab-code.txt` the code it built and a fingerprint of its sources: a hash of every file a build of
  sim reads (`SOURCES` in `lab.py`; documents aside), as the folder has them. Two builds with one fingerprint are of the same game
  code, whatever commit it sits in.
- `run` refuses when there is no stamp or the sources have changed since the build, and writes both into `cell.txt`; `row` puts the
  code in the row. So a run cannot be of other code than it says, which is how 200 games of the first night were lost (the log's E08).
- The code is the commit, with `+` and six characters after it when the folder differs from the commit: uncommitted work, which nobody
  can build again. Commit an experiment's code before its cells are played. It need not be pushed or merged: `patch` keeps it.
- A folder with the sources of the commit of main it grew from goes by that commit, whatever else its branch holds: an experiment
  that changes a setting, the log or the lab plays main's code, and `pack` writes no patch for it.
- A folder that holds one of `code/`'s patches on the commit the patch grew from goes by that build's name, so more cells of it can
  be played and packed.
- `build`, `run` and `again` take the top folder of a checkout, where the fingerprint can be taken.
- The build goes to its own output folders (`bin/-lab/`, `obj/Unix-lab/`), beside the stack's and the host's.

## The games and code in the repository

- **Games are not packed any more, since 2026-12-31.** An entry goes in with its rows, the commands that play its cells and
  `ai-lab patch CODE` for each build that is not on main. What follows holds for the games that are there, E01 to E25.
- `ai-lab pack EXP` (or cells by name) writes the cells' games and set-ups into `games/`, and the code that played them into `code/`
  when main has not got its commit.
- A cell is packed whole: every army pair of its set-up on the same seeds, every chunk played to its end, on committed code, and on
  the sources its commit has. `--partial` packs a cell whose last chunks were never played, as three cells of the first experiments
  were logged. `--code` names the code of a cell that does not say it, which only the cells of the lab before stamps need
  (`code_from` is `notes` for those, `stamp` for the rest).
- Packed games are never rewritten: `pack` passes over a cell that is packed as it is, and refuses one whose games or set-up differ.
  The hash in `cells.tsv` is of the cell's set-up and of its games, and `verify` makes it again with the count and the seeds, so a
  change to a table or to a set-up shows in a file a review can read.
- What is not packed stays out of the log: a trial of a few seeds, a cell that was stopped, and the games of `again`, which are played
  anew each time.
- A game's line in `EXP.tsv.gz`: `cell` (its name in the experiment), `army_a`, `army_b`, `seed`, `status` (`ended`, or `FAIL` when the
  sim could not finish it), `rounds`, `winner` (`A`, `B` or `draw`), `margin` (points of the game's score the winner led by), `commands`,
  `refused` and `fallbacks` (answers of the AI the server refused, or that fell back to the least legal one), `longest` and `other`
  (the longest the AI took over an activation and over any other answer, in seconds).
- For a question the three readings do not cover, read the games in Python. `lab.games(CELL)` gives every game of a cell by
  (A's army, B's army, seed), with `score` (A's: 1, a half or 0), `margin`, `commands` and `clean` (it counts: it ended, inside the
  time limits). `lab.summary` takes (seed, score less a half) for each game and gives a dict: `games`, `seeds`, `gain` (points of
  score), `half` (half the 95% interval) and `z`:

  ```bash
  python3 - <<'EOF'
  import sys; sys.path.insert(0, "scripts/AiLab"); import lab
  games = lab.games("order4/medium.retuned.patience")
  odd = [(k[2], g["score"] - 0.5) for k, g in games.items() if g["clean"] and k[2] % 2]     # the odd seeds, where A has the first seat
  print(lab.summary(odd))     # {'games': 2000, 'seeds': 400, 'gain': 2.85, 'half': 2.11, 'z': 2.64}, rounded
  EOF
  ```

  Two parts of a cell on different seeds are separate tries: their difference has the root of the two halves' squares for its half
  (the odd seeds' 2.11 and the even seeds' 2.05 give 2.94). Parts that share seeds, as two armies' games do, are not: pair them by
  seed and give `lab.summary` each seed's difference. A split by seat also holds what the seat itself is worth, which a control
  split the same way shows.
- A patch in `code/` is what its build adds to the commit of main it grew from, in what a build of sim reads and in the tests. Its
  head says that commit (`base`) and the fingerprint the patch gives on it (`sources`), which is the one its cells were played on.
- Cells that no entry names, the decision traces of E05 and E12 (176 MB) and full recordings are not packed. Any game's recording is
  `sim computer --out` on the cell's build, with its players, armies, weights and seed. Any game's trace is `ai-lab again --trace`
  (below) on a build that writes one: main from #200 on, and the builds `d65bf68a` and `ef85e0aa`.

## Playing a cell again

- `ai-lab code CODE DIR` puts a packed build's code in a worktree: its commit when main has it, else its patch on the commit it grew
  from, checked against the fingerprint. A `DIR` that is not there yet is made (`git worktree add`); one that is must be at that commit.
  `git worktree remove --force DIR` takes it away again: a patch is uncommitted work there, hence `--force`.
- `ai-lab build --worktree DIR`, then `ai-lab again CELL --seeds F..T --worktree DIR`: the seeds are played afresh into
  `again/EXP.NAME` with the cell's set-up, and each of the cell's games on them is set against the new one. It passes when every
  game of the cell that counts came out the same, and says how many did not, or failed or ran into a time limit this time.
- `again` refuses seeds the cell has no games on, a build of other sources than the cell's, and host switches other than the cell's.
- `--trace` on `again` also has the games write down how each activation was decided, into `again/EXP.NAME/trace.*.jsonl`: a file for
  each chunk, its warm-up game included, with a JSON line for each decision and one for each game's end (`sim/AGENTS.md` → Computer
  matches has the fields). The games are set against the cell's as ever, so each use shows again that the trace changed none. It
  fails on a build whose code writes no trace. A score says that a change won; the trace is where to look for why.
- The sources count, not the commit. A checkout whose sources are a cell's plays it again as it is, with no `--worktree`:
  `ai-lab build` prints the checkout's, `games/cells.tsv` has each cell's, and *The code* in the log says which builds main shares
  its sources with.
- `spared2-oldbuild-invalid/neutral.first` (E08) was played on a build nobody can name. It is packed as the evidence of that entry,
  with code `unknown`, and cannot be played again.

## Settings

- `LAB_HOME`: where this machine's games and the package cache go, `.lab/` in the repository by default. Point several worktrees at
  one, so they share controls.
- `LAB_SLOTS`: games at once across the machine, 8 by default and never more than Docker has processors: a game takes one, about 3 s
  at Medium and up to 15 s at Hard, and a game slowed by its neighbours runs into the time limits.
- `LAB_IMAGE`: the image, `mcr.microsoft.com/dotnet/sdk:10.0` by default. The lab refuses one of another processor's kind than the
  machine's, which Docker would emulate: several times slower, and into the time limits. Where the machine holds that tag for
  another kind, as an arm64 Mac that pulled the x64 image does, name the tag of its own: `mcr.microsoft.com/dotnet/sdk:10.0-noble-arm64v8`.
- `--worktree DIR` builds and plays another checkout's code with this one's lab.
- A host variable named `TABLETOP_AI_*` is passed to the games, for a switch an experiment reads from the environment, and is written
  into the cell's set-up. `TABLETOP_AI_TRACE` is not one of them: it changes no game, so it is no part of a set-up, `again --trace`
  sets it, and the lab refuses to play with the host's own.

## The log

- One entry for each experiment, the ones that found nothing too, added at the end and never rewritten: a later result is a new entry that
  names the old one. Only `The code` and `Where things stand` at the top are kept current.
- Every figure in it is a row from `ai-lab row`, or a line of `ai-lab report`, `ai-lab same` or `ai-lab again` with its command.
  `ai-lab verify` makes again every row whose games are packed or on the machine, and checks the packed games and each build's code.
  It fails on a difference, and on a row whose cells are neither packed nor in a `./scripts/ai-lab run` line of the log: an entry goes in
  with the commands that play it.
- An entry ends with *To run it again*: for each build a line that puts its code in a worktree and builds it, and a line for each cell with
  its players, weights, armies and seeds written out, each starting `./scripts/ai-lab run`. What the rows do not come from, a count in
  traced or recorded games, is told in words: what was counted, on which seeds and code.
- A clone with its history cut short (`git clone --depth`) may not have the commit a patch goes on. `verify` counts such builds and
  passes; `git fetch --unshallow` brings the commits.
- Before trying something on the AI, read `Where things stand` and search the entries for it. After, add the entry, with the verdict in a
  sentence and the commands that play it.

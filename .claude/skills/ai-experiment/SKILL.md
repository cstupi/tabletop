---
name: ai-experiment
description: Use when asked whether a change to the computer opponent (`ai/`) plays better, to tune its weights, to try an idea on how it plays (a new weight or rule of thumb, the look-ahead, which unit activates), to say what has been tried on the AI and what it scored, to answer a question from the AI-against-AI games already played, or to check, extend or play again a result in the AI's experiment log. Covers the AI lab (`scripts/ai-lab`), the log (`scripts/AiLab/experiments.md`) and the code and older games kept beside it.
---

# An experiment on the computer opponent

Whether a change makes the AI play better is settled by games. Most of what has been tried found nothing (the log's *Closed, nothing
found*), and a few hundred games cannot tell a gain of two points from luck. The lab plays the games and reads them the same way each
time:

| | |
| --- | --- |
| `scripts/ai-lab` | The lab. `scripts/AiLab/AGENTS.md` is its reference: every command, how a figure is counted, the settings. |
| `scripts/AiLab/experiments.md` | The log: one entry for each experiment, with its rows, its verdict and the commands that play it again. *Where things stand* at the top is the summary. |
| `scripts/AiLab/games/` | The games of the entries up to E25: `cells.tsv`, a line for each cell with its set-up and code, and a table of games for each experiment. Later games are not kept in the repository. |
| `scripts/AiLab/code/` | The code of each logged build that is not on main, as a patch. |

Reading, checking and asking the packed games something new need Python 3 and git. Building and playing need Docker.

## 1. Read the log first

1. Read *Where things stand* in `scripts/AiLab/experiments.md`, then search the entries for the idea, by a weight's name or by what it
   does. What was tried has an entry and a verdict, also when it found nothing. Say so instead of trying it again, unless the question
   or the code has changed since.
2. `./scripts/ai-lab verify` says in seconds whether the log's rows, the games that are here and its code agree on this clone.

## 2. Ask the games already played

No Docker, nothing to build, for the entries up to E25. A later entry's games are on the machine that played them, or are played again
first with the commands at its end.

- A cell, `EXP/NAME`, is one set-up over a seed range. An entry's rows name their cells in the last column, and
  `grep '^order4/' scripts/AiLab/games/cells.tsv` gives an experiment's cells with players, weights, armies, code and seeds.
- `./scripts/ai-lab report CELL [OTHER]`: the score, its interval, the score by army and the games left out. With a second cell, the
  one less the other, game by game on the seeds both played.
- `./scripts/ai-lab row "LABEL" CELL`: one row as the log has them. `CELL:CONTROL` takes the seeds' luck off with a control
  (on some hundreds of games: on fewer the figure is noise), `CELLS --minus CELLS` is a difference, `CELL/B` reads B's side,
  `CELL@ARMY` one army's games.
- Anything else, in Python: `lab.games(CELL)` and `lab.summary`, as `scripts/AiLab/AGENTS.md` → The games and code in the repository
  shows, with how two parts of a cell are compared.
- A split found by looking through the games was chosen on those seeds. It is a lead. It becomes a result when it holds on seeds
  nobody looked at.

## 3. A new experiment

1. **Write the question and the bar before a game is played,** as the *Asks* of a new entry at the end of `experiments.md`. The
   log is no part of what a build reads, so writing in it changes no stamp. The log's bar: 2 points or more with z of 2 or more, on
   seeds the change was not chosen on, in both games (Grimdark Future and Age of Fantasy), and against another opponent than its
   own twin.
2. **Make the change a setting.** A weight that exists is tried with `--weights` and no code: `Marker=40/58/85/142` (a value for each
   round), `Taken=0.5`; `ai/Thinking/Weights.cs` has them. A new idea goes into `ai/` as a weight or switch that plays exactly as
   before at its default, with unit tests. Put it on a branch of its own, in a worktree of its own, apart from the branch that will
   take the log's entry: `--worktree DIR` builds and plays it from here. Commit it before building: a cell is stamped with its commit,
   and nobody can build uncommitted work again. The commit need not be pushed.
3. **Build and check.** `./scripts/ai-lab build`, then `./scripts/ai-lab test`. `build` prints the code it built and the
   fingerprint of its sources (`sources`): the cells in `games/cells.tsv` with the same one were played on the same game code. An
   experiment of settings alone builds main's code and goes by main's commit, and that is its check. A build with a new switch
   must still play main's games with it off: play 8 seeds without it, and `./scripts/ai-lab same` against a cell of the same
   set-up on main's code must say `0 differ`. Play that cell from a checkout of main when no packed cell has main's `sources`.
4. **Choose the name, the seeds and the size.** A name for the experiment that is not taken, and seeds no cell of this idea has been
   played on, an even count. `cut -f1,10 scripts/AiLab/games/cells.tsv` lists the names and seeds up to E25,
   `grep '^./scripts/ai-lab run' scripts/AiLab/experiments.md` those since, and this machine's other cells are under `.lab/results/`. 600 games tell a score to about ±3.7 points, 1,000 to ±2.9, 2,000 to ±2.1 and 4,000 to ±1.5.
   Decide the size first: stopping when the figure looks good finds gains that are not there. A trial of a few seeds, to see that
   the set-up plays, goes under a name of its own, and is not logged.
5. **Play a control and the cells on the same seeds.** A control is like players: the same level and army on both sides, nothing
   changed.

   ```bash
   ./scripts/ai-lab run marker/medium --seeds 7001..7120                                  # the control: 120 seeds, 600 games
   ./scripts/ai-lab run marker/lower --weights Marker=40/58/85/142 --seeds 7001..7120     # A with the change against B without
   ./scripts/ai-lab report marker/lower marker/medium
   ./scripts/ai-lab row "Marker 40/58/85/142, Medium" marker/lower:marker/medium
   ```

   Other set-ups: `--a hard --b hard`, `--b first` (another opponent), `--armies aof` (Age of Fantasy), `--armies cross` (unlike
   armies). A cell that stopped is run again with the same line, and finished chunks are skipped.
6. **Confirm what clears.** New seeds, then the other game, unlike armies, Hard, and an opponent that is not its twin. One row over
   the bar among many tried is what luck looks like.
7. **Write the entry** at the end of `experiments.md`, with the next number, also when nothing was found:

   ```markdown
   ## E26 · 2027-01-05 · `Marker` lower again

   **Asks.** The question, as it was written before the games.

   **Change.** What differs from main, and the code: a setting, or the commit of the build.

   **Played.** Who against whom, on which seeds.

   | Measured | Code | Seeds | Games | Gain | z | Cells |
   | --- | --- | --- | ---: | --- | ---: | --- |
   (each row as `ai-lab row` printed it)

   **Verdict.** What the rows say against the bar, in a sentence or two, and what stays open.

   **Checks.** The `ai-lab same` lines that show the build plays main's games with the change off. None for settings alone.

   **To run it again.** For each build a line that gets its code and builds it, and the `run` line of every cell the rows name, with
   everything written out, in a `bash` block:

   ./scripts/ai-lab code CODE ../e26 && ./scripts/ai-lab build --worktree ../e26
   ./scripts/ai-lab run marker/lower --a medium --b medium --weights Marker=40/58/85/142 --armies mirror --seeds 7001..7120 --worktree ../e26
   ```

   Another agent works from the entry alone, without the games. So say how a figure that is no row was got: what was counted, in which
   traced or recorded games, on which seeds and code.

   Then bring *Where things stand* up to date: what a reader should now believe or try next, a clause in *Closed, nothing found*
   when that is the verdict. A build that is new gets a row in *The code*, with the code and sources `build` printed. Earlier
   entries are never rewritten: a later result is a new entry that names them.
8. **Keep the code, verify, commit.** `./scripts/ai-lab patch CODE` writes the build's code into `scripts/AiLab/code/` when main has not
   got it. The games stay on the machine: do not `pack` them. `./scripts/ai-lab verify` must pass. Commit the entry and `code/`
   together. That commit changes nothing in the game: the experiment's code is in it as a patch only.
9. **A change that cleared the bar** is proposed on its own, as an issue and a pull request that change `ai/`, with the entry as its
   evidence.

## 4. Play a logged cell again, or go on from one

The same code, set-up and seed give the same game, so any logged cell can be played on any machine. From E26 on the commands are at the
end of the entry (*To run it again*), and `./scripts/ai-lab verify` then sets the log's rows against the new games. Up to E25 the games are
in the repository, and `again` plays some of a cell's seeds and compares each game:

```bash
./scripts/ai-lab code 6a1c81e0 ../patience                                                   # the cell's code (cells.tsv names it) in a worktree
./scripts/ai-lab build --worktree ../patience
./scripts/ai-lab again order3/medium.patience100 --seeds 4001..4008 --worktree ../patience   # 40 games in both; 0 differ
```

`again` plays the seeds afresh each time, and passes only when every game of the cell that counts came out the same.
`git worktree remove --force ../patience` takes the worktree away again.

A score says that a change won. To look for why, add `--trace`: the games played again also write down how each activation was
decided, a JSON line each, into the `trace.*.jsonl` files `again` names (`sim/AGENTS.md` → Computer matches has the fields). It
needs a build that writes a trace: main from #200 on, or the builds `d65bf68a` and `ef85e0aa`. Traces are not kept: the
same command gives the same lines.

To go on from a logged experiment, `run` new cells with the same `--worktree`: they carry the build's name and need no new
patch. More seeds of a logged cell's set-up go into a new cell, and a row pools the two.

## What keeps a result true

- Compare on the same seeds. Like players have scored 46% over 200 seeds, so a score on one range against a score on another is
  mostly luck.
- A setting chosen on some seeds is confirmed on others.
- One worktree for each code that is playing. `run` refuses a build that is not of the code in its folder, but a build made while
  that folder's cells are playing changes their games under them: use `--worktree` for the next code.
- Leave the machine to the games. A game slowed by its neighbours runs into the AI's time limits and is left out; `report` counts
  those. Lower `LAB_SLOTS` when there are more than a few.
- Say what was not played: the other game, the other levels, the other opponent.

## What it costs

A game takes one processor: about 2.5 s at level first, 3.5 s at Medium, and 8 to 15 s with Hard in it. Eight play at once by
default, so 600 games at Medium are about 4 minutes, 2,000 about 15, and 600 at Hard about 20. A build takes about 20 s once the
machine has the image.

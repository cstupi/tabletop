# AI experiments

What has been tried on the computer opponent (`ai/`), on which code, and what it scored. The method and the commands are in `AGENTS.md`
beside this file. The code of each build is on main or in `code/`.

- **Any entry can be played again from the log alone.** Up to E25 the games are kept too, in `games/`, and `games/cells.tsv` has each cell's set-up. From E26
  on they are not: an entry ends with *To run it again*, the commands that play its cells on its own code. The same code, set-up and seed
  give the same games, but for the few that run into a time limit on one machine and not on another, so a row can come out a little different.
- *Not packed* in an entry means that the games of a check, a trial or a count are not in the repository. What was counted in traced or
  recorded games came from scripts that are not kept either: the entry says what was counted, on which seeds and code.
  `ai-lab again CELL --seeds F..T --trace` writes a trace and `sim computer --out` a recording.
- An entry is one experiment, and it stays whether or not it found anything. Entries are added at the end and never rewritten: when a
  later result changes an earlier one, the later entry says so. Only *The code* and *Where things stand* are kept current.
- Every row of a table is what `./scripts/ai-lab row` printed, and its last column makes it again:
  `./scripts/ai-lab row "Hard" retune2/hard.clear`. `./scripts/ai-lab verify` checks every row whose games are here. A figure in the text
  is a row's, or comes from the `ai-lab same` or `ai-lab report` command given with it.
- E01 to E22 were written on 2026-12-28 from the games of that day and the day before. An earlier lab played them, which did not stamp
  its builds: their Code column is from that session's notes, not from the tool. E24 played four seeds of each of their cells again
  on the code named, bar the one of E08 whose code nobody knows, and every game came out the same.

## Reading a row

| Column | What it is |
| --- | --- |
| Gain | Points of score for A, with the 95% interval. A score is wins plus half the draws, in percent. `CELL` is A's score less 50. `CELL:CONTROL` is that, less the luck of the seeds as a control of like players shows it. `CELLS --minus CELLS` is the first cells' score less the others', game by game. |
| z | The gain over its standard error. At 2 the interval just leaves zero out. |
| Seeds, Games | The seeds played, and the games that count: a game that failed, or in which an answer ran into the AI's time limit, is left out. |
| Code | The commit of the build that played the games (*The code*, below). |
| Cells | The cells read. `CELL/B` reads one from B's side, `CELL@ARMY` only the games where the side read brings that army. |

A is the side under test. Unless an entry says otherwise, B is the same level without the change, both bring the same army, and the
armies are the five of Grimdark Future. Level first is `sim computer`'s `first`: Easy without its slips, which takes the best plan as
weighed and does not look ahead.

A change counts as real at 2 points or more with z of 2 or more, on seeds it was not chosen on, in both games (Grimdark Future and
Age of Fantasy), and against another opponent than its own twin.

**The three weights** are `Marker=60/87/127/213,Approach=0.9,BadGround=4`, where main has 90/130/190/320, 0.6 and 8. **Retuned** is
Medium and Hard with them in code.

## The code

Sources is the fingerprint of what a build of the code reads, as `ai-lab build` prints it: builds with the same one play the same
games. A patch is in `code/`, and `ai-lab code CODE DIR` puts the code in a worktree.

| Code | What it is | Sources | Where |
| --- | --- | --- | --- |
| `bd4bf0f5` | main before #193 | `051acf63d759` | main |
| `fa9b3d61` | `bd4bf0f5` and the weight `Relief` (E02) | `55ad49948723` | a patch on `bd4bf0f5` |
| `d65bf68a` | `fa9b3d61` and `LooksFrom`, `LooksUntil`, a trace of each decision (E05) | `ff2b86e3b34e` | a patch on `bd4bf0f5` |
| `fca61734` | `fa9b3d61` and `Horizon`, `Settled`, `Clearly`, `Standing` (E06) | `6d59a2490bba` | a patch on `bd4bf0f5` |
| `ff6706c1` | `fa9b3d61` and `Maims` (E07) | `23eaa31cb685` | a patch on `bd4bf0f5` |
| `3bc15147` | main after #193, which let the AI play Age of Fantasy and brought `LooksFrom` 2 | `663e01cfbe2a` | main |
| `3149f7d4` | `3bc15147` and `Relief`, `Maims` (E10) | `959466a8b533` | a patch on `3bc15147` |
| `b23f972b` | `3bc15147` and `Relief`, `Horizon`, `Settled`, `Clearly`, `Standing` (E11) | `851b448e712e` | a patch on `3bc15147` |
| `ef85e0aa` | `3bc15147` and `Relief`, `LooksUntil`, the trace (E12) | `929fce85146d` | a patch on `3bc15147` |
| `a2a3991f` | `3bc15147` and `Shuffles`, `KeepsUnit`, `SeatsAll`, `StrikesWhole` (E18, E19) | `f213bd7fe360` | a patch on `3bc15147` |
| `6a1c81e0` | `a2a3991f` and `Patience` (E21) | `a260a4acfffb` | a patch on `3bc15147` |
| `9a9de32e` | `3bc15147` retuned (E17) | `a1ccc769a4f7` | a patch on `3bc15147`; main from `b83dc7ee` to `5613c282` has the same sources |
| `770e5c94` | `6a1c81e0` retuned (E22) | `d1f887e84a1f` | a patch on `3bc15147` |
| `b83dc7ee` | main after #195, which retuned Medium and Hard | `a1ccc769a4f7` | main |
| `be57c471` | main at `5613c282` and the trace of each decision (E25) | `7cf3e58e792b` | a patch on `5613c282`; main since #200 has the same sources |
| `c8196446` | main after #199 and `CountsFatigue` (E26) | `432de7a69355` | a patch on `5613c282` |
| `2a8b40a1` | main after #199 and `Spreads`, `Anchors`, `Flanks`, `Counters`, `Scatters` (E27) | `b7ac2f933486` | a patch on `5613c282` |
| `e2df14af` | `2a8b40a1` and the rule for a unit fit for the middle and for a flank (E27) | `e5e4dab6f048` | a patch on `5613c282` |
| `bec2639c` | `e2df14af` moved onto main after #210, half strength counted in models (E27) | `b9a0bd6d405e` | a patch on `d12e8a8e` |
| `7bac49d2` | main after #210 and `Hunts`, `HuntsAhead` (E28) | `fff70b0b7b9e` | a patch on `d12e8a8e` |
| `cfeb92ca` | main after #212 and `Stages`, `Lags` (E29) | `697fed4c5fc1` | a patch on `eb2208d3` |
| `c31ed5b9` | main after #215 (E30) | `a93d2c2403fa` | main |
| `60955e65` | `cfeb92ca` moved onto main after #215 and `Baits`, `Stands` (E31) | `943ad9bcdb2e` | a patch on `c31ed5b9` |
| `776e4e53` | `60955e65` and `Styled` (E32) | `95b7a13c46bb` | a patch on `c31ed5b9` |
| `e54639a8` | main after #215 and `Pairs`, `Follows` (E33) | `d0345e958a59` | a patch on `c31ed5b9` |
| `7b37c2e8` | `e54639a8` and `Answers`, `JustAnswers`, `Snaps`, the drawn armies (E33) | `18c676b35a82` | a patch on `c31ed5b9` |
| `f99caddb` | main after #215 and the drawn armies, the figures of a matchup (E34) | `dae33c6b744f` | a patch on `c31ed5b9` |
| `1046f575` | `7b37c2e8` and `Alike` (E35) | `32e811224697` | a patch on `c31ed5b9` |
| `cbb97ba9` | `7b37c2e8` and `SetsUp`, `SetsUpAtMarkers` (E36) | `a5a965c9cb75` | a patch on `c31ed5b9` |
| `24c8ea5c` | main after #216 and `TrueBases` (E37) | `436d125d7e5c` | a patch on `f76f6068` |
| `7add718b` | `e54639a8` and `Answers`, the pairs measured at each decision (E33) | `a69633ee86e9` | a patch on `c31ed5b9` |
| `0252abf3` | `7b37c2e8`, writing down what the look-ahead's habits would do beside what Hard did (E35) | `375a9ab07d38` | a patch on `c31ed5b9` |
| `2e36095e` | `24c8ea5c` with `TrueBases` on, and `Reaches`, `DearestFirst`, `Waits`, `Firm` (E38) | `09ba4225e291` | a patch on `f76f6068` |
| `482a3a08` | main after #218 and #221, which brought E37's measuring and E38's setting down for Hard | `6071858f4d44` | main |

Every weight and switch an experiment added is off at its default, and each build was checked to play main's games with them off
(the *Checks* of its entry).

## Where things stand

As of E38, 2026-12-31. Main has the three weights since #195: it plays what the entries call *retuned*, and *as shipped* in them
is main before that, `3bc15147`. Since #218 it measures oval bases to an objective as they are (E37), and since #221 Hard sets its units down
by the objectives they can get to (E38). The entries up to E37 were played on main before those two, and E38 with oval
bases measured as #218 has it.

- **The three weights gain in Grimdark Future, and are on main.** Medium with them scores +4.8 ±1.6 against Medium as shipped over
  3,200 games on three ranges of seeds (E15), +5.8 ±3.4 between unlike armies, and Hard +8.0 ±3.5 (E16). Against level first and
  against each other the retuned levels move up by 4 to 5.5 points (E17). In Age of Fantasy Medium gains +1.6 ±1.7 and Hard
  -0.9 ±2.2: nothing that clears the bar, and no loss (E16, E17). Merged as #195.
- **As shipped, Hard did not beat Medium in Grimdark Future:** +0.1 ±3.8 over 600 games. Retuned it does, +5.6 ±3.7 (E17).
- **Open: `Patience`,** activating first the unit that loses most by waiting. It beats its twin in Grimdark Future (+3.4 ±1.5 at Medium
  over 4,000 games) and not in Age of Fantasy (-1.7 ±2.0), and against other opponents no gain is shown (E22). Not proposed.
- **Oval bases were measured to an objective as circles, and measuring them as they are gains:** about 4 points in Age of Fantasy at Hard and at Medium with the armies that have them, +1.8 ±2.9 at Hard in Grimdark
  Future (E37). A fault and not a weight; on main at every level since #218.
- **Setting units down by the objectives they can get to, the dearest first, is on main for Hard** (`Reaches` with `DearestFirst`): +2.7 ±1.9 for Hard in Age of Fantasy, +1.9 ±2.6 between unlike armies and +1.7 ±2.1 in Grimdark Future. It leans
  forward everywhere and misses the bar in Grimdark Future (E38). Merged all the same as #221, as the one switch `Reaches`. Not tried at Medium, which sets down as before.
- **The Slow style costs Dwarves points and is proposed for removal:** `Together` 3 loses them about 5 points against themselves, at Hard and at Medium,
  and is worth nothing against other armies, +1.1 ±1.6 without it (E32). The other three styles are not shown to help or to hurt.
- **Open: `Marker` lower again, in Grimdark Future only,** at 40/58/85/142: +2.2 ±2.2 at Hard (E30), and +1.5 ±1.6 at Medium against the three
  weights (E15). In Age of Fantasy it gains Hard nothing, and neither does more in the last rounds or next to nothing in the first (E30).
- **The look-ahead's first round.** On the shipped weights, looking ahead from round 1 gains +2.8 ±1.9 (E12). With the three weights in,
  it gains +0.0 ±1.9 (E15). `LooksFrom` stays 2.
- **Which unit activates matters:** a random one costs about 6 points (E19).
- **Where units are set down matters:** setting down anywhere costs Medium 7.4 ±3.5 points. `Spreads`, which
  leaves no objective without a unit across from it, gains Hard +2.2 ±2.2 in Grimdark Future and -0.3 ±2.0 in Age of Fantasy: it does not
  clear the bar. Sending units to the middle, to the flanks and across from enemies they can take out adds nothing to it (E27).
- **Going for the threats it can take out gains Hard nothing:** -0.4 ±1.6 over both games. Three in four of the shots at Age of Fantasy's
  targets that take nobody out, and two in three in Grimdark Future, are by units with no better target in reach (E28).
- **Keeping units out of the enemy's reach while the lines close loses:** -2.9 ±2.1 and -4.1 ±2.2 for Hard in Age of Fantasy. The side that
  held back had fewer units at the objectives and no more good charges (E29).
- **Two units judged as one move gain Hard nothing in Age of Fantasy:** the best pair started, with or without the friend following it through, is worth -1.6 to
  +0.5 (each ±3.0), and charging back at once at an enemy that has just charged -0.2 ±2.1 (E33). What the look-ahead foresees of the enemy's next move is
  poor: a charge it is all but sure of comes less than half the time.
- **A better guess of the next move does not make Hard better:** with the look-ahead's habits fitted to Hard's own moves it names 41% of them and not 35%, and scores -0.8 ±2.0 and +0.5 ±2.0 (E35).
- **Setting the board in round 1 for a charge back in round 2 loses:** a unit in front at an objective to take the charge and one behind to hit back score -2.8 ±2.0 for Hard in Age of Fantasy (E36).
- **The better way to play does not change with the matchup:** aggressive play loses to cautious play by about 3 points whatever the two armies are to each other, and both lose to Hard's one set of weights (E34).
- **Closed, nothing found:** `Relief` (E02, E10), `Maims` (E07, E10), shorter or graded plays in the look-ahead (E06, E11), `Instinct`
  (E12), `ActNow` (E20), `StrikesWhole` (E18), `SeatsAll` and `KeepsUnit` (E19), the screen's five further weights (E04, E13), `Approach`
  above 0.9 and `BadGround` below 4 (E14), `CountsFatigue` (E26), `Anchors`, `Flanks` and `Counters` (E27), `Hunts` (E28), `Stages` and
  `Lags` (E29, a loss), `Baits` and `Stands` (E31), `Pairs`, `Follows` and `Snaps` (E33), `Alike` (E35), `SetsUp` (E36, a loss), `Waits` (E38, a loss) and `Firm` (E38), and in the armies that only fight hand to hand `Routed`, `Taken` and `Next` (E32).
- **Luck.** 600 games tell a score to about ±3.7 points, 1,000 to ±2.9 and 2,000 to ±2.1 (E01, E09). Like players have scored 46.4% over
  200 seeds (E09): compare on the same seeds.
- **No control on main as it is.** Like players have not been played on main's code since #195: an experiment there plays its own.
- **The log is checked from a clone.** Each build's code is in the repository, and so are the games up to E25: `ai-lab verify` makes their rows again,
  and the code named for each cell plays that cell's games, none of 3,365 played again differed (E24). From E26 on it checks that the log says
  how to play each row, and makes again those whose games are on the machine.
- **How a game was decided can be read.** `ai-lab again CELL --seeds F..T --trace` writes, for each activation of the games it plays
  again, the plans ranked, what looking ahead made of the one taken and of the ranking's first, and how both sides stood. Main
  writes it since #200, as the builds of E05 and E12 do, and it changes no game (E25). Traces are not kept: they are made again.

## E01 · 2026-12-27 · Controls on the old main

**Asks.** What do like players score against each other, and how far does luck move a cell?

**Played.** A and B the same level with nothing changed, on main before #193 (the builds held E02's and E05's additions, off). The last
row is Medium against level first.

| Measured | Code | Seeds | Games | Gain | z | Cells |
| --- | --- | --- | ---: | --- | ---: | --- |
| Level first against itself | fa9b3d61 | 1001..1200, 2001..2200 | 2,000 | +0.4 ±2.1 | +0.32 | `base/first` |
| Medium against itself | fa9b3d61 | 1001..1200 | 999 | +0.3 ±3.0 | +0.20 | `base/medium` |
| Hard against itself | d65bf68a | 1001..1080 | 400 | -2.0 ±4.2 | -0.94 | `base/hard` |
| Level first against itself, seeds 101 on | fa9b3d61 | 101..220 | 600 | -0.2 ±3.8 | -0.08 | `relief/first.base` |
| Medium against itself, seeds 101 on | fa9b3d61 | 101..220 | 600 | +0.2 ±3.6 | +0.14 | `relief/medium.base` |
| Medium against level first | d65bf68a | 1001..1200 | 1,000 | +5.0 ±2.9 | +3.34 | `xray/first.v.medium/B` |

**Verdict.** Like players are at 50 inside their intervals. A cell of 600 games is good to about ±3.7 points and one of 2,000 to ±2.1,
so a change worth 2 points takes thousands of games, or a pairing that takes the seeds' luck out. Medium beats level first by
5.0 ±2.9.

**Checks.** A cell played twice gives the same games: `ai-lab same pilot/first pilot/first2` and
`ai-lab same pilot/medium pilot/medium2`, 40 games in both and 0 differ, each.

## E02 · 2026-12-27 · `Relief`: credit an attack for the danger it takes off friends

**Asks.** Does it pay to count, for an attack, the danger its target was to the rest of the side?

**Change.** A weight, `Relief`: "The share of the danger to the rest of its side that an attack takes away which counts for the attack:
0 none, 1 as much as its own." At 0 it plays as main. Code `fa9b3d61`.

**Played.** A with `Relief` 1 or 3, read against a control on the same seeds.

| Measured | Code | Seeds | Games | Gain | z | Cells |
| --- | --- | --- | ---: | --- | ---: | --- |
| `Relief` 1, level first | fa9b3d61 | 101..220 | 600 | +0.2 ±1.9 | +0.23 | `relief/first.R1:relief/first.base` |
| `Relief` 3, level first | fa9b3d61 | 101..220 | 600 | +1.9 ±2.6 | +1.46 | `relief/first.R3:relief/first.base` |
| `Relief` 1, Medium | fa9b3d61 | 101..220 | 600 | +0.9 ±2.0 | +0.86 | `relief/medium.R1:relief/medium.base` |
| `Relief` 3, Medium | fa9b3d61 | 101..220 | 600 | +0.8 ±2.6 | +0.58 | `relief/medium.R3:relief/medium.base` |

**Verdict.** Nothing shown. The most is +1.9 ±2.6, at level first with `Relief` 3. E10 plays it again on the new main.

## E03 · 2026-12-27 · A screen of 23 weights

**Asks.** Which of the ranking's weights move the score, and which way?

**Played.** Level first against level first as shipped: 24 cells of 600 games on the same 120 seeds. Each cell sets 23 weights at once,
every weight high in twelve cells and low in the other twelve (a Plackett–Burman design), so a row is the twelve cells with the weight
high less the twelve with it low. The two levels are the shipped value times 1.5 and divided by 1.5, with these exceptions:
`BadGround`, `ActNow`, `ActsFirst` and `Help` at double and half; `Shared` at its shipped 1 and at 0.5; `Shelter`, `Together` and
`Relief` at their shipped 0 and one value above.

| Measured | Code | Seeds | Games | Gain | z | Cells |
| --- | --- | --- | ---: | --- | ---: | --- |
| `Marker` 135/195/285/480 less 60/87/127/213 | fa9b3d61 | 1001..1120 | 594 | -3.8 ±1.3 | -5.63 | `--screen weights/pb Marker` |
| `Shared` 1 less 0.5 | fa9b3d61 | 1001..1120 | 594 | +3.2 ±1.4 | +4.34 | `--screen weights/pb Shared` |
| `Approach` 0.9 less 0.4 | fa9b3d61 | 1001..1120 | 594 | +2.4 ±1.4 | +3.20 | `--screen weights/pb Approach` |
| `BadGround` 16 less 4 | fa9b3d61 | 1001..1120 | 594 | -1.7 ±1.2 | -2.83 | `--screen weights/pb BadGround` |
| `Together` 2 less 0 | fa9b3d61 | 1001..1120 | 594 | -2.0 ±1.5 | -2.75 | `--screen weights/pb Together` |
| `ActNow` 0.3 less 0.075 | fa9b3d61 | 1001..1120 | 594 | +1.5 ±1.2 | +2.30 | `--screen weights/pb ActNow` |
| `Next` 0.6 less 0.267 | fa9b3d61 | 1001..1120 | 594 | -1.4 ±1.3 | -2.12 | `--screen weights/pb Next` |
| `ActsFirst` 0.5 less 0.125 | fa9b3d61 | 1001..1120 | 594 | +1.1 ±1.2 | +1.87 | `--screen weights/pb ActsFirst` |
| `Farther` 0.825 less 0.367 | fa9b3d61 | 1001..1120 | 594 | +1.5 ±1.6 | +1.78 | `--screen weights/pb Farther` |
| `Help` 1 less 0.25 | fa9b3d61 | 1001..1120 | 594 | -1.2 ±1.4 | -1.62 | `--screen weights/pb Help` |
| `ActedThreat` 0.75 less 0.333 | fa9b3d61 | 1001..1120 | 594 | -0.9 ±1.3 | -1.42 | `--screen weights/pb ActedThreat` |
| `Taken` 0.6 less 0.267 | fa9b3d61 | 1001..1120 | 594 | +0.7 ±1.2 | +1.18 | `--screen weights/pb Taken` |
| `Bold` 0.9 less 0.4 | fa9b3d61 | 1001..1120 | 594 | -0.6 ±1.2 | -1.00 | `--screen weights/pb Bold` |
| `Shelter` 0.3 less 0 | fa9b3d61 | 1001..1120 | 594 | -0.6 ±1.2 | -0.87 | `--screen weights/pb Shelter` |
| `Destroyed` 0.6 less 0.267 | fa9b3d61 | 1001..1120 | 594 | +0.6 ±1.4 | +0.81 | `--screen weights/pb Destroyed` |
| `Crowded` 0.45 less 0.2 | fa9b3d61 | 1001..1120 | 594 | +0.5 ±1.3 | +0.78 | `--screen weights/pb Crowded` |
| `Shaken` 0.45 less 0.2 | fa9b3d61 | 1001..1120 | 594 | +0.4 ±1.3 | +0.64 | `--screen weights/pb Shaken` |
| `Routed` 1.35 less 0.6 | fa9b3d61 | 1001..1120 | 594 | +0.4 ±1.3 | +0.64 | `--screen weights/pb Routed` |
| `Attention` 0.825 less 0.367 | fa9b3d61 | 1001..1120 | 594 | -0.4 ±1.3 | -0.57 | `--screen weights/pb Attention` |
| `Comes` 0.75 less 0.333 | fa9b3d61 | 1001..1120 | 594 | +0.2 ±1.2 | +0.37 | `--screen weights/pb Comes` |
| `ComesLater` 0.3 less 0.133 | fa9b3d61 | 1001..1120 | 594 | +0.2 ±1.2 | +0.37 | `--screen weights/pb ComesLater` |
| `Relief` 0.5 less 0 | fa9b3d61 | 1001..1120 | 594 | +0.2 ±1.3 | +0.32 | `--screen weights/pb Relief` |
| `LastRoundDamage` 0.525 less 0.233 | fa9b3d61 | 1001..1120 | 594 | -0.2 ±1.2 | -0.27 | `--screen weights/pb LastRoundDamage` |

**Verdict.** Five weights stand out. For `Shared` and `Together` the better level is the shipped one. For the other three it is not:
`Marker` lower (by 3.8 between the two levels), `Approach` higher (2.4) and `BadGround` lower (1.7). They became the three weights,
which E04 plays on other seeds. Five more lean, with z from 1.6 to 2.3: `ActNow`, `ActsFirst` and `Farther` up, `Next` and `Help`
down. E04 plays them too. The other thirteen show under a point each.

A row here is a weight's effect averaged over the other weights' levels, at level first only. The two levels lie on either side of
the shipped value, so a row does not say how much of its difference a move from the shipped value earns.

## E04 · 2026-12-27 · The screen's weights on other seeds

**Asks.** Do the weights E03 picked hold on seeds they were not picked on?

**Played.** Level first with the three weights, and with eight (the three and `ActNow=0.3,Next=0.3,Farther=0.7,Help=0.3,ActsFirst=0.4`),
against level first as shipped on seeds 2001..2200, read against E01's control.

| Measured | Code | Seeds | Games | Gain | z | Cells |
| --- | --- | --- | ---: | --- | ---: | --- |
| Three weights | fa9b3d61 | 2001..2200 | 998 | +6.7 ±2.5 | +5.14 | `weights/first.clear:base/first` |
| Eight weights | fa9b3d61 | 2001..2200 | 999 | +4.4 ±3.0 | +2.88 | `weights/first.gradient:base/first` |
| Eight weights less three | fa9b3d61 | 2001..2200 | 997 | -2.3 ±3.5 | -1.28 | `weights/first.gradient --minus weights/first.clear` |

**Verdict.** The three hold: +6.7 ±2.5. The other five add nothing to them: -2.3 ±3.5.

## E05 · 2026-12-27 · In which rounds the look-ahead earns

**Asks.** Medium looked ahead in every round. Which rounds is that worth?

**Change.** `LooksFrom` and `LooksUntil`, the first and the last round it looks ahead in; in any other it takes the best plan as weighed.
At 1 and 4 it plays as main did. The build also writes down how each activation was decided. Code `d65bf68a`.

**Played.** Medium with a later start or an earlier end against Medium, read against E01's control.

| Measured | Code | Seeds | Games | Gain | z | Cells |
| --- | --- | --- | ---: | --- | ---: | --- |
| Starts in round 2 | d65bf68a, fa9b3d61 | 1001..1200 | 999 | -1.6 ±2.9 | -1.06 | `xray/from2:base/medium` |
| Starts in round 3 | d65bf68a, fa9b3d61 | 1001..1200 | 999 | -4.3 ±2.9 | -2.84 | `xray/from3:base/medium` |
| Starts in round 4 | d65bf68a, fa9b3d61 | 1001..1200 | 999 | -4.2 ±2.8 | -3.00 | `xray/from4:base/medium` |
| Ends after round 1 | d65bf68a, fa9b3d61 | 1001..1200 | 999 | -2.7 ±2.7 | -1.99 | `xray/until1:base/medium` |
| Ends after round 2 | d65bf68a, fa9b3d61 | 1001..1200 | 996 | -1.7 ±2.3 | -1.40 | `xray/until2:base/medium` |
| Ends after round 3 | d65bf68a, fa9b3d61 | 1001..1200 | 912 | -0.8 ±1.6 | -0.96 | `xray/until3:base/medium` |

**Verdict.** No cut gains. Starting in round 3 or 4 loses about 4 points, most of the 5.0 that the whole look-ahead is worth (E01).
Starting in round 2 loses 1.6 ±2.9, which is not told from nothing. Main's #193 came with `LooksFrom` 2; E12 and E15 return to it.

**Checks.** With the trace on, and with everything at its default, the build plays main's games:
`ai-lab same xray/trace.medium base/medium`, 999 games in both and 0 differ; `ai-lab same xray/neutral.medium base/medium`, 200 and 0.

## E06 · 2026-12-27 · Shorter plays in the look-ahead, and graded results

**Asks.** The look-ahead plays each plan on to the game's end and counts little beside the win. Would plays of a round or two, or
results that count the size of the lead, tell plans apart better?

**Change.** `Horizon`: how many rounds a play runs, this one counted; 0 is to the game's end. `Settled`: how much of a win a lead still is
for each round left when a play stops early. `Clearly` and `Standing`: what each marker of lead, and the whole army left against none
of the enemy's, add to a play's result beside the win. At their defaults (0, 0.5, 0.04 and 0.05) it plays as main. Code `fca61734`.

**Played.** Medium with the setting against Medium, read against E01's control.

| Measured | Code | Seeds | Games | Gain | z | Cells |
| --- | --- | --- | ---: | --- | ---: | --- |
| `Horizon` 1 | fa9b3d61, fca61734 | 1001..1120 | 599 | -5.8 ±4.0 | -2.84 | `horizon/h1:base/medium` |
| `Horizon` 2 | fa9b3d61, fca61734 | 1001..1120 | 598 | -1.9 ±3.9 | -0.92 | `horizon/h2:base/medium` |
| `Horizon` 3 | fa9b3d61, fca61734 | 1001..1120 | 599 | -2.0 ±3.8 | -1.05 | `horizon/h3:base/medium` |
| `Horizon` 2, `Settled` 1 | fa9b3d61, fca61734 | 1001..1120 | 599 | -1.7 ±3.7 | -0.89 | `horizon/h2.settled1:base/medium` |
| `Clearly` 0.15 | fa9b3d61, fca61734 | 1001..1200 | 919 | +1.0 ±2.6 | +0.75 | `horizon/clear.15:base/medium` |
| `Clearly` 0.3 | fa9b3d61, fca61734 | 1001..1200 | 999 | +1.6 ±2.8 | +1.11 | `horizon/clear.3:base/medium` |
| `Standing` 0.3 | fa9b3d61, fca61734 | 1001..1120 | 598 | -1.6 ±3.3 | -0.98 | `horizon/stand.3:base/medium` |
| `Clearly` 0.15, `Standing` 0.15 | fa9b3d61, fca61734 | 1001..1120 | 599 | +2.3 ±3.4 | +1.33 | `horizon/both.15:base/medium` |

**Verdict.** Stopping the plays after one round loses 5.8 ±4.0. Two and three rounds are not told from nothing, at about -2 ±3.9.
Grading: the most is +2.3 ±3.4, with both at 0.15, over 600 games. Nothing to take. E11 plays `Horizon` again on the new main.

**Checks.** `ai-lab same horizon/neutral.medium base/medium`, 200 games in both and 0 differ.

## E07 · 2026-12-27 · `Maims`: count an enemy left weaker as a lesser threat

**Asks.** An attack that does not destroy its target still leaves it weaker. Does crediting that help?

**Change.** `Maims`: "The share of an enemy's threat that counts as removed when an attack leaves it weaker or Shaken without destroying
it, as far as it is: 0 only its destruction counts." Code `ff6706c1`, which holds `Relief` too.

**Played.** A with `Maims`, alone and with `Relief`, read against E01's controls.

| Measured | Code | Seeds | Games | Gain | z | Cells |
| --- | --- | --- | ---: | --- | ---: | --- |
| `Maims` 1, level first | fa9b3d61, ff6706c1 | 1001..1200 | 1,000 | +1.4 ±2.2 | +1.28 | `spared/first.M1:base/first` |
| `Maims` 2, level first | fa9b3d61, ff6706c1 | 1001..1120 | 600 | +1.5 ±3.3 | +0.91 | `spared/first.M2:base/first` |
| `Maims` 1, `Relief` 1, level first | fa9b3d61, ff6706c1 | 1001..1120 | 600 | +0.7 ±3.1 | +0.42 | `spared/first.M1R1:base/first` |
| `Maims` 1, `Relief` 3, level first | fa9b3d61, ff6706c1 | 1001..1200 | 999 | +1.0 ±2.6 | +0.76 | `spared/first.M1R3:base/first` |
| `Maims` 1, Medium | fa9b3d61, ff6706c1 | 1001..1120 | 599 | -0.0 ±2.9 | -0.03 | `spared/medium.M1:base/medium` |
| `Maims` 1, `Relief` 1, Medium | fa9b3d61, ff6706c1 | 1001..1200 | 919 | +1.2 ±2.3 | +1.04 | `spared/medium.M1R1:base/medium` |
| `Maims` 1, `Relief` 3, Medium | fa9b3d61, ff6706c1 | 1001..1200 | 999 | +3.4 ±2.6 | +2.55 | `spared/medium.M1R3:base/medium` |

**Verdict.** One row of the seven clears the bar: `Maims` 1 with `Relief` 3 at Medium, +3.4 ±2.6. One in seven at that z can be luck,
so E10 plays it again on other seeds, where it is +1.1 ±2.6. Not confirmed.

**Checks.** `ai-lab same spared/neutral.first base/first` and `ai-lab same spared/neutral.medium base/medium`, 200 games in both and
0 differ, each. A control between unlike armies was played for a cell that never was (`spared/cross.base.first`, 800 games).

## E08 · 2026-12-27 · A run on a stale build

200 games meant as a check for E10 were played on a build of other code than the worktree held: the code had changed and sim had not
been built again. It showed because they were not main's games: `ai-lab same spared2-oldbuild-invalid/neutral.first base2/first`,
200 games in both and 151 differ. They were set aside and played again. The lab now stamps a build with its commit and refuses a run
when the code has changed since (`AGENTS.md` → The stamp).

## E09 · 2026-12-27 · Controls on the new main

**Asks.** The same as E01, on main after #193, which also brought the five Age of Fantasy armies.

**Played.** A and B the same level with nothing changed. The last row pools these with E01's.

| Measured | Code | Seeds | Games | Gain | z | Cells |
| --- | --- | --- | ---: | --- | ---: | --- |
| Level first against itself | 3bc15147 | 3001..3200 | 1,000 | +0.4 ±2.7 | +0.29 | `base2/first` |
| Medium against itself | 3bc15147 | 3001..3200 | 996 | -3.6 ±2.7 | -2.62 | `base2/medium` |
| Medium against itself, seeds 4001 on | 3bc15147 | 4001..4200 | 1,000 | +1.8 ±2.9 | +1.22 | `base2/medium.again` |
| Medium against itself, Age of Fantasy | 3bc15147 | 3001..3200 | 973 | -1.6 ±3.0 | -1.08 | `aof2/medium` |
| Every control of E01 and E09 | 3bc15147, d65bf68a, fa9b3d61 | 101..220, 1001..1200, 2001..2200, 3001..3200, 4001..4200 | 8,568 | -0.3 ±1.1 | -0.56 | `base/first base/medium base/hard relief/first.base relief/medium.base base2/first base2/medium base2/medium.again aof2/medium` |

**Verdict.** Medium against itself on seeds 3001..3200 scored 46.4%: 2.6 standard errors from the 50 it must be, and the farthest of
the nine controls. Pooled, the nine are at -0.3 ±1.1. It is the luck of those 200 seeds, and the reason a changed Medium on them is
read against this control and not against 50.

## E10 · 2026-12-27 · `Relief` and `Maims` on the new main

**Asks.** Do E02 and E07 look any better on the new main and other seeds?

**Change.** Both weights as before, on the new main. Code `3149f7d4`.

**Played.** A with the setting, read against E09's controls.

| Measured | Code | Seeds | Games | Gain | z | Cells |
| --- | --- | --- | ---: | --- | ---: | --- |
| `Relief` 3, Medium | 3149f7d4, 3bc15147 | 3001..3200 | 995 | -1.1 ±1.9 | -1.09 | `spared2/medium.R3:base2/medium` |
| `Maims` 1, level first | 3149f7d4, 3bc15147 | 3001..3120 | 600 | -0.2 ±3.2 | -0.11 | `spared2/first.M1:base2/first` |
| `Maims` 1, Medium | 3149f7d4, 3bc15147 | 3001..3120 | 600 | -0.9 ±2.8 | -0.63 | `spared2/medium.M1:base2/medium` |
| `Maims` 1, `Relief` 3, Medium | 3149f7d4, 3bc15147 | 3001..3200 | 994 | +1.1 ±2.6 | +0.86 | `spared2/medium.M1R3:base2/medium` |
| `Maims` 1, Medium, Age of Fantasy | 3149f7d4, 3bc15147 | 3001..3120 | 577 | -0.0 ±2.3 | -0.03 | `spared2/aof.medium.M1:aof2/medium` |

**Verdict.** No. E07's +3.4 is +1.1 ±2.6 here, `Relief` 3 alone is -1.1 ±1.9, and `Maims` 1 is between -0.9 and -0.0 at both levels and
in Age of Fantasy. Neither weight is worth carrying.

**Checks.** `ai-lab same spared2/neutral.first base2/first` and `ai-lab same spared2/neutral.medium base2/medium`, 200 games in both
and 0 differ, each.

## E11 · 2026-12-27 · `Horizon` on the new main

**Asks.** E06 again, for the two shortest plays.

**Change.** As E06, on the new main. Code `b23f972b`.

**Played.** Medium with the setting against Medium, read against E09's control.

| Measured | Code | Seeds | Games | Gain | z | Cells |
| --- | --- | --- | ---: | --- | ---: | --- |
| `Horizon` 1 | 3bc15147, b23f972b | 3001..3120 | 600 | -2.2 ±3.2 | -1.38 | `horizon2/h1:base2/medium` |
| `Horizon` 2 | 3bc15147, b23f972b | 3001..3120 | 598 | -1.9 ±3.3 | -1.15 | `horizon2/h2:base2/medium` |

**Verdict.** The same sign as E06 and smaller. The plays stay as long as the game.

**Checks.** `ai-lab same horizon2/neutral.medium base2/medium`, 199 games in both and 0 differ.

## E12 · 2026-12-27 · Where the look-ahead starts, and `Instinct`, on the new main

**Asks.** Main now looks ahead from round 2. Is that the round? And should the ranking's own score count for more or less in the
look-ahead (`Instinct`, 0.4 on main: what a plan 200 points short of the best loses of its chance to win)?

**Change.** None to the play: both are main's weights. The build adds E05's `LooksUntil` and trace. Code `ef85e0aa`; the Age of Fantasy
cell was played on main itself.

**Played.** Medium with the setting against Medium, read against E09's controls.

| Measured | Code | Seeds | Games | Gain | z | Cells |
| --- | --- | --- | ---: | --- | ---: | --- |
| Starts in round 1 | 3bc15147, ef85e0aa | 3001..3200, 4001..4200 | 1,996 | +2.8 ±1.9 | +2.85 | `xray2/from1:base2/medium looks2/from1:base2/medium.again` |
| Starts in round 3 | 3bc15147, ef85e0aa | 3001..3120 | 599 | -0.5 ±3.5 | -0.29 | `xray2/from3:base2/medium` |
| Starts in round 1, Age of Fantasy | 3bc15147 | 3001..3120 | 569 | +0.3 ±3.7 | +0.16 | `aof2/from1:aof2/medium` |
| `Instinct` 1 | 3bc15147, ef85e0aa | 4001..4200 | 1,000 | +1.5 ±2.5 | +1.15 | `looks2/instinct1:base2/medium.again` |
| `Instinct` 2 | 3bc15147, ef85e0aa | 4001..4200 | 1,000 | +0.3 ±2.6 | +0.26 | `looks2/instinct2:base2/medium.again` |
| `Instinct` 4 | 3bc15147, ef85e0aa | 4001..4200 | 1,000 | +0.2 ±2.7 | +0.14 | `looks2/instinct4:base2/medium.again` |

**Verdict.** Starting in round 1 gains 2.8 ±1.9 over two ranges of seeds in Grimdark Future, and +0.3 ±3.7 over 569 games in Age of
Fantasy: over the bar in one game only. E15 plays it on new seeds, beside the three weights. Starting in round 3 is -0.5 ±3.5.
`Instinct` at 1, 2 and 4 shows nothing, +1.5 ±2.5 at most.

**Checks.** `ai-lab same xray2/trace.medium base2/medium`, 600 games in both and 0 differ;
`ai-lab same looks2/neutral base2/medium.again`, 200 and 0.

## E13 · 2026-12-27 · The three weights on the new main

**Asks.** Does E04 hold on the new main, at Medium, and in Age of Fantasy?

**Played.** As E04, on main, at level first and at Medium on seeds 3001 on, read against E09's controls.

| Measured | Code | Seeds | Games | Gain | z | Cells |
| --- | --- | --- | ---: | --- | ---: | --- |
| Three weights, level first | 3bc15147 | 3001..3200 | 1,000 | +5.8 ±2.9 | +3.97 | `weights2/first.clear:base2/first` |
| Eight weights, level first | 3bc15147 | 3001..3200 | 998 | +5.9 ±2.9 | +3.95 | `weights2/first.gradient:base2/first` |
| Eight weights less three, level first | 3bc15147 | 3001..3200 | 998 | +0.0 ±3.5 | +0.00 | `weights2/first.gradient --minus weights2/first.clear` |
| Three weights, Medium | 3bc15147 | 3001..3120 | 600 | +6.1 ±3.6 | +3.32 | `weights2/medium.clear:base2/medium` |
| Eight weights, Medium | 3bc15147 | 3001..3120 | 600 | +7.8 ±3.5 | +4.42 | `weights2/medium.gradient:base2/medium` |
| Eight weights less three, Medium | 3bc15147 | 3001..3120 | 600 | +1.9 ±3.8 | +0.98 | `weights2/medium.gradient --minus weights2/medium.clear` |
| Three weights, Medium, Age of Fantasy | 3bc15147 | 3001..3200 | 942 | +2.2 ±2.6 | +1.66 | `weights2/aof.medium.clear:aof2/medium` |

**Verdict.** The three weights hold: +5.8 ±2.9 at level first and +6.1 ±3.6 at Medium, and +2.2 ±2.6 at Medium in Age of Fantasy. The
other five again add nothing that can be told (+0.0 ±3.5 and +1.9 ±3.8) and are dropped.

## E14 · 2026-12-28 · Each of the three weights pushed further

**Asks.** Is each of the three far enough?

**Played.** Medium against Medium as shipped, on main: eight cells of 600 games on seeds 4001..4120, with `Marker` at 60/87/127/213 or
40/58/85/142, `Approach` at 0.9 or 1.0, and `BadGround` at 4 or 1. A row is the four cells with one value less the four with the
other. The first row is the cell with the three weights as they are, read against E09's control.

| Measured | Code | Seeds | Games | Gain | z | Cells |
| --- | --- | --- | ---: | --- | ---: | --- |
| The three weights as they are | 3bc15147 | 4001..4120 | 600 | +4.9 ±3.4 | +2.88 | `edge/m0a0g0:base2/medium.again` |
| `Marker` 40/58/85/142 less 60/87/127/213 | 3bc15147 | 4001..4120 | 600 | +2.1 ±3.3 | +1.27 | `edge/m1a0g0 edge/m1a0g1 edge/m1a1g0 edge/m1a1g1 --minus edge/m0a0g0 edge/m0a0g1 edge/m0a1g0 edge/m0a1g1` |
| `Approach` 1.0 less 0.9 | 3bc15147 | 4001..4120 | 600 | -1.3 ±2.0 | -1.29 | `edge/m0a1g0 edge/m0a1g1 edge/m1a1g0 edge/m1a1g1 --minus edge/m0a0g0 edge/m0a0g1 edge/m1a0g0 edge/m1a0g1` |
| `BadGround` 1 less 4 | 3bc15147 | 4001..4120 | 600 | +0.6 ±1.4 | +0.81 | `edge/m0a0g1 edge/m0a1g1 edge/m1a0g1 edge/m1a1g1 --minus edge/m0a0g0 edge/m0a1g0 edge/m1a0g0 edge/m1a1g0` |

**Verdict.** `Approach` at 1.0 is no better (-1.3 ±2.0), and `BadGround` at 1 no different (+0.6 ±1.4): both stay. `Marker` lower again
leans up, +2.1 ±3.3. E15 gives it more games.

## E15 · 2026-12-28 · The three weights, `Marker` lower again and the look-ahead's start, on new seeds

**Asks.** Three things, on seeds none of them was seen on: the three weights, `Marker` at 40/58/85/142 (E14), and the look-ahead from
round 1 (E12).

**Played.** Medium against Medium as shipped, on main: four cells of 2,000 games on seeds 5001..5400, with `Marker` at either value and
`LooksFrom` at 2 or 1, all with `Approach` 0.9 and `BadGround` 4. No control was played on these seeds, so a cell is read as its score,
and the two questions as differences between cells.

| Measured | Code | Seeds | Games | Gain | z | Cells |
| --- | --- | --- | ---: | --- | ---: | --- |
| The three weights | 3bc15147 | 5001..5400 | 2,000 | +4.5 ±2.1 | +4.23 | `confirm/clear` |
| `Marker` 40/58/85/142 with the other two | 3bc15147 | 5001..5400 | 2,000 | +5.5 ±2.1 | +5.28 | `confirm/low` |
| The three weights, look-ahead from round 1 | 3bc15147 | 5001..5400 | 2,000 | +4.0 ±2.3 | +3.50 | `confirm/clear.from1` |
| `Marker` 40/58/85/142, look-ahead from round 1 | 3bc15147 | 5001..5400 | 2,000 | +6.0 ±2.1 | +5.65 | `confirm/low.from1` |
| `Marker` 40/58/85/142 less 60/87/127/213 | 3bc15147 | 5001..5400 | 2,000 | +1.5 ±1.6 | +1.89 | `confirm/low confirm/low.from1 --minus confirm/clear confirm/clear.from1` |
| Look-ahead from round 1 less from round 2 | 3bc15147 | 5001..5400 | 2,000 | +0.0 ±1.9 | +0.01 | `confirm/clear.from1 confirm/low.from1 --minus confirm/clear confirm/low` |

Every game of the three weights at Medium against Medium as shipped, from E13, E14 and here, and the same by army:

| Measured | Code | Seeds | Games | Gain | z | Cells |
| --- | --- | --- | ---: | --- | ---: | --- |
| The three weights, every range | 3bc15147 | 3001..3120, 4001..4120, 5001..5400 | 3,200 | +4.8 ±1.6 | +5.81 | `weights2/medium.clear edge/m0a0g0 confirm/clear` |
| The same, adjusted where a control was played | 3bc15147 | 3001..3120, 4001..4120, 5001..5400 | 3,200 | +4.9 ±1.6 | +5.99 | `weights2/medium.clear:base2/medium edge/m0a0g0:base2/medium.again confirm/clear` |
| battle-brothers | 3bc15147 | 3001..3120, 4001..4120, 5001..5400 | 640 | +0.5 ±3.6 | +0.30 | `weights2/medium.clear@battle-brothers edge/m0a0g0@battle-brothers confirm/clear@battle-brothers` |
| orc-marauders | 3bc15147 | 3001..3120, 4001..4120, 5001..5400 | 640 | +4.5 ±3.4 | +2.58 | `weights2/medium.clear@orc-marauders edge/m0a0g0@orc-marauders confirm/clear@orc-marauders` |
| dark-elf-raiders | 3bc15147 | 3001..3120, 4001..4120, 5001..5400 | 640 | +8.0 ±3.5 | +4.51 | `weights2/medium.clear@dark-elf-raiders edge/m0a0g0@dark-elf-raiders confirm/clear@dark-elf-raiders` |
| alien-hives | 3bc15147 | 3001..3120, 4001..4120, 5001..5400 | 640 | +8.0 ±3.4 | +4.57 | `weights2/medium.clear@alien-hives edge/m0a0g0@alien-hives confirm/clear@alien-hives` |
| robot-legions | 3bc15147 | 3001..3120, 4001..4120, 5001..5400 | 640 | +3.0 ±3.2 | +1.85 | `weights2/medium.clear@robot-legions edge/m0a0g0@robot-legions confirm/clear@robot-legions` |

**Verdict.** The three weights: +4.8 ±1.6 over 3,200 games on three ranges of seeds. Four armies of the five carry it: alien-hives and
dark-elf-raiders +8.0, orc-marauders +4.5, robot-legions +3.0, and battle-brothers +0.5 ±3.6. `Marker` lower again: +1.5 ±1.6, under
the bar and not taken. The look-ahead from round 1: +0.0 ±1.9 with the three weights in. E12's 2.8 was on the shipped weights.
`LooksFrom` stays 2.

## E16 · 2026-12-28 · The three weights at Hard, between unlike armies and in Age of Fantasy

**Asks.** Does E15 hold beyond Medium with like armies in Grimdark Future?

**Played.** A with the three weights against the same level as shipped, on main. Unlike armies are each of the five against each of the
other four. The last five rows are the Age of Fantasy Medium games by army.

| Measured | Code | Seeds | Games | Gain | z | Cells |
| --- | --- | --- | ---: | --- | ---: | --- |
| Hard | 3bc15147 | 4001..4120 | 600 | +8.0 ±3.5 | +4.43 | `retune2/hard.clear` |
| Medium, unlike armies | 3bc15147 | 4001..4050 | 1,000 | +5.8 ±3.4 | +3.31 | `retune2/medium.clear.cross` |
| Medium, Age of Fantasy | 3bc15147 | 3001..3200, 5001..5400 | 2,953 | +1.6 ±1.7 | +1.83 | `weights2/aof.medium.clear retune2/aof.medium.clear.fresh` |
| The same, adjusted where a control was played | 3bc15147 | 3001..3200, 5001..5400 | 2,929 | +1.8 ±1.7 | +2.16 | `weights2/aof.medium.clear:aof2/medium retune2/aof.medium.clear.fresh` |
| Hard, Age of Fantasy | 3bc15147 | 3001..3400 | 1,990 | -0.9 ±2.2 | -0.82 | `retune2/aof.hard.clear` |
| Medium, human-empire | 3bc15147 | 3001..3200, 5001..5400 | 600 | +2.0 ±3.6 | +1.10 | `weights2/aof.medium.clear@human-empire retune2/aof.medium.clear.fresh@human-empire` |
| Medium, orcs | 3bc15147 | 3001..3200, 5001..5400 | 599 | +1.3 ±3.6 | +0.73 | `weights2/aof.medium.clear@orcs retune2/aof.medium.clear.fresh@orcs` |
| Medium, chivalrous-kingdoms | 3bc15147 | 3001..3200, 5001..5400 | 575 | +0.5 ±3.9 | +0.26 | `weights2/aof.medium.clear@chivalrous-kingdoms retune2/aof.medium.clear.fresh@chivalrous-kingdoms` |
| Medium, shadow-stalkers | 3bc15147 | 3001..3200, 5001..5400 | 579 | +2.8 ±3.6 | +1.52 | `weights2/aof.medium.clear@shadow-stalkers retune2/aof.medium.clear.fresh@shadow-stalkers` |
| Medium, dwarves | 3bc15147 | 3001..3200, 5001..5400 | 600 | +1.2 ±3.4 | +0.72 | `weights2/aof.medium.clear@dwarves retune2/aof.medium.clear.fresh@dwarves` |

**Verdict.** In Grimdark Future the gain is larger at Hard (+8.0 ±3.5) and holds between unlike armies (+5.8 ±3.4). In Age of Fantasy
Medium gains 1.6 ±1.7 (1.8 ±1.7 adjusted) and Hard -0.9 ±2.2, and no army there is apart from zero. A gain in one game, and no loss
shown in the other.

## E17 · 2026-12-28 · The levels against each other, as shipped and retuned

**Asks.** Beating its own twin is the weaker evidence. Do the retuned levels also do better against other opponents?

**Change.** The three weights on Medium and Hard in code; level first is left as it is. Code `9a9de32e`, with the game code of
`2b458d2b` in #195.

**Played.** 600 games a cell on seeds 3001..3120, as shipped and retuned. For Medium against level first in Grimdark Future the retuned
cell is main with the three weights as a setting. Grimdark Future:

| Measured | Code | Seeds | Games | Gain | z | Cells |
| --- | --- | --- | ---: | --- | ---: | --- |
| Medium against level first, as shipped | 3bc15147 | 3001..3120 | 600 | +7.3 ±3.7 | +3.84 | `anchor2/first.v.medium/B` |
| Medium against level first, retuned | 3bc15147 | 3001..3120 | 600 | +11.7 ±3.7 | +6.21 | `anchor2/medium.clear.v.first` |
| Medium against level first: retuned less shipped | 3bc15147 | 3001..3120 | 600 | +4.3 ±5.8 | +1.46 | `anchor2/medium.clear.v.first --minus anchor2/first.v.medium/B` |
| Hard against level first, as shipped | 3bc15147 | 3001..3120 | 600 | +10.2 ±3.9 | +5.16 | `yard/gf.hard.v.first` |
| Hard against level first, retuned | 9a9de32e | 3001..3120 | 600 | +15.4 ±3.4 | +8.83 | `yard/gf.hard.v.first.retuned` |
| Hard against level first: retuned less shipped | 3bc15147, 9a9de32e | 3001..3120 | 600 | +5.2 ±4.3 | +2.36 | `yard/gf.hard.v.first.retuned --minus yard/gf.hard.v.first` |
| Hard against Medium, as shipped | 3bc15147 | 3001..3120 | 600 | +0.1 ±3.8 | +0.04 | `yard/gf.hard.v.medium` |
| Hard against Medium, both retuned | 9a9de32e | 3001..3120 | 600 | +5.6 ±3.7 | +2.99 | `yard/gf.hard.v.medium.retuned` |
| Hard against Medium: retuned less shipped | 3bc15147, 9a9de32e | 3001..3120 | 600 | +5.5 ±4.1 | +2.61 | `yard/gf.hard.v.medium.retuned --minus yard/gf.hard.v.medium` |

Age of Fantasy:

| Measured | Code | Seeds | Games | Gain | z | Cells |
| --- | --- | --- | ---: | --- | ---: | --- |
| Medium against level first, as shipped | 3bc15147 | 3001..3120 | 597 | +6.6 ±3.9 | +3.31 | `yard/aof.medium.v.first` |
| Medium against level first, retuned | 9a9de32e | 3001..3120 | 595 | +8.8 ±4.1 | +4.23 | `yard/aof.medium.v.first.retuned` |
| Medium against level first: retuned less shipped | 3bc15147, 9a9de32e | 3001..3120 | 594 | +2.2 ±4.0 | +1.07 | `yard/aof.medium.v.first.retuned --minus yard/aof.medium.v.first` |
| Hard against level first, as shipped | 3bc15147 | 3001..3120 | 595 | +9.8 ±3.6 | +5.29 | `yard/aof.hard.v.first` |
| Hard against level first, retuned | 9a9de32e | 3001..3120 | 596 | +9.3 ±3.6 | +5.09 | `yard/aof.hard.v.first.retuned` |
| Hard against level first: retuned less shipped | 3bc15147, 9a9de32e | 3001..3120 | 593 | -0.6 ±3.4 | -0.34 | `yard/aof.hard.v.first.retuned --minus yard/aof.hard.v.first` |
| Hard against Medium, as shipped | 3bc15147 | 3001..3120 | 598 | +2.7 ±3.8 | +1.40 | `yard/aof.hard.v.medium` |
| Hard against Medium, both retuned | 9a9de32e | 3001..3120 | 594 | +0.9 ±3.5 | +0.52 | `yard/aof.hard.v.medium.retuned` |
| Hard against Medium: retuned less shipped | 3bc15147, 9a9de32e | 3001..3120 | 593 | -1.8 ±4.0 | -0.88 | `yard/aof.hard.v.medium.retuned --minus yard/aof.hard.v.medium` |

**Verdict.** In Grimdark Future every pairing moves up: Medium against level first from 57.3% to 61.7% (+4.3 ±5.8), Hard against level
first from 60.2% to 65.4% (+5.2 ±4.3), Hard against Medium from 50.1% to 55.6% (+5.5 ±4.1). As shipped, Hard does not beat Medium
there. In Age of Fantasy nothing moves that can be told: +2.2 ±4.0, -0.6 ±3.4 and -1.8 ±4.0. Proposed as #195, with this evidence in
#194.

**Checks.** The retune in code is the one tried as a setting: `ai-lab same retunecode/medium.v.first anchor2/medium.clear.v.first`,
200 games in both and 0 differ; `ai-lab same retunecode/hard.v.first retunecode/hard.clear.v.first`, 40 and 0.

## E18 · 2026-12-28 · Strike-back by the models left

**Asks.** A charge reckons the blows it takes back from the wounds its target has left. But ten models of one wound lose a tenth of
their blows with each wound, and one model of twelve strikes in full until it falls. Does reckoning by models change the play?

**Change.** A switch, `StrikesWhole`: "The blows back at a charge come from the models it is expected to leave, a single one striking in
full until it falls; else from the wounds left." Code `a2a3991f`.

**Played.** A with the switch, read against E09's controls.

| Measured | Code | Seeds | Games | Gain | z | Cells |
| --- | --- | --- | ---: | --- | ---: | --- |
| `StrikesWhole`, level first | 3bc15147, a2a3991f | 3001..3200 | 1,000 | -0.7 ±0.8 | -1.88 | `order2/first.strikes:base2/first` |
| `StrikesWhole`, Medium | 3bc15147, a2a3991f | 4001..4200 | 1,000 | -0.0 ±0.9 | -0.10 | `order2/medium.strikes:base2/medium.again` |

**Verdict.** No gain: -0.7 ±0.8 at level first and -0.0 ±0.9 at Medium. The intervals are narrow because the switch changes few
games: the two play the same game on 93% of the seeds at level first and 91% at Medium
(`ai-lab report order2/first.strikes base2/first`, `ai-lab report order2/medium.strikes base2/medium.again`).

## E19 · 2026-12-28 · Which unit activates

**Asks.** How much is the choice of the unit to activate worth, and does the look-ahead choose it well?

**Change.** Three switches. `Shuffles`: "The chance that an activation goes to a unit drawn from those offered, which then plays its own
best plan". `KeepsUnit`: "Looking ahead may change the move, but not the unit the ranking put first." `SeatsAll`: "Every unit offered
has its best plan among those it looks ahead from; else they are the top of the ranking, whosever they are." Code `a2a3991f`.

**Played.** A with the switch, read against E09's controls.

| Measured | Code | Seeds | Games | Gain | z | Cells |
| --- | --- | --- | ---: | --- | ---: | --- |
| `Shuffles` 1, level first | 3bc15147, a2a3991f | 3001..3120 | 600 | -6.4 ±3.9 | -3.22 | `order2/first.shuffle:base2/first` |
| `Shuffles` 1, Medium | 3bc15147, a2a3991f | 4001..4120 | 600 | -5.9 ±3.3 | -3.52 | `order2/medium.shuffle:base2/medium.again` |
| `KeepsUnit`, Medium | 3bc15147, a2a3991f | 4001..4200 | 1,000 | -2.3 ±2.8 | -1.58 | `order2/medium.keeps:base2/medium.again` |
| `SeatsAll`, Medium | 3bc15147, a2a3991f | 4001..4200 | 1,000 | +0.4 ±2.0 | +0.36 | `order2/medium.seats:base2/medium.again` |

**Verdict.** A unit drawn at random costs 6.4 ±3.9 at level first and 5.9 ±3.3 at Medium: the order is worth about as much as the
look-ahead. Taking the choice of unit from the look-ahead is -2.3 ±2.8, not told from nothing. A seat for every unit is +0.4 ±2.0.
E21 tries another order.

**Checks.** With the switches off the build plays main's games: `ai-lab same order2/neutral.first base2/first` and
`ai-lab same order2/neutral.medium base2/medium.again`, 200 games in both and 0 differ, each. A cell with the random draw plays the same
games twice: `ai-lab same order2/first.shuffle.again order2/first.shuffle`, 40 and 0.

## E20 · 2026-12-28 · `ActNow`

**Asks.** `ActNow` (0.15 on main) is what a unit in the enemy's reach gains by acting before it is hurt, as a share of the danger: the
one weight that speaks of the order. E03 leaned towards more of it. Is there a better value?

**Played.** On main: level first at 0, 0.45 and 1.35, and Medium at 0 and 0.45, read against E09's controls.

| Measured | Code | Seeds | Games | Gain | z | Cells |
| --- | --- | --- | ---: | --- | ---: | --- |
| `ActNow` 0, level first | 3bc15147 | 3001..3200 | 1,000 | -1.3 ±1.5 | -1.71 | `order3/first.actnow0:base2/first` |
| `ActNow` 0.45, level first | 3bc15147 | 3001..3200 | 1,000 | -0.9 ±1.7 | -1.00 | `order3/first.actnow45:base2/first` |
| `ActNow` 1.35, level first | 3bc15147 | 3001..3200 | 1,000 | -2.6 ±2.6 | -2.02 | `order3/first.actnow135:base2/first` |
| `ActNow` 0, Medium | 3bc15147 | 4001..4200 | 1,000 | -0.7 ±1.7 | -0.87 | `order3/medium.actnow0:base2/medium.again` |
| `ActNow` 0.45, Medium | 3bc15147 | 4001..4200 | 1,000 | +0.3 ±2.1 | +0.33 | `order3/medium.actnow45:base2/medium.again` |

**Verdict.** Flat. No value beats main's: the five are between -2.6 and +0.3, and the one outside its interval is the loss at 1.35.

## E21 · 2026-12-28 · `Patience`: the unit that loses most by waiting goes first

**Asks.** The unit whose best plan scores most goes first. A plan that will be as good once the enemy has acted can wait. Should the
unit that loses most by waiting go first?

**Change.** `Patience`: "The share of what its best plan would still be worth after the enemy has acted that is taken off a unit's
claim to go first: 0 the plan worth most goes first, 1 the one that loses most by waiting." Where a level looks ahead, the look-ahead
picks the unit, so `Patience` acts only in the rounds without it: every round at level first, round 1 at Medium and Hard, and every
round with `KeepsUnit` (E19). Code `6a1c81e0`.

**Played.** A with the setting, read against E09's controls.

| Measured | Code | Seeds | Games | Gain | z | Cells |
| --- | --- | --- | ---: | --- | ---: | --- |
| `Patience` 1, level first | 3bc15147, 6a1c81e0 | 3001..3200 | 1,000 | +2.9 ±2.7 | +2.15 | `order3/first.patience100:base2/first` |
| `Patience` 0.5, level first | 3bc15147, 6a1c81e0 | 3001..3200 | 1,000 | +0.1 ±2.5 | +0.08 | `order3/first.patience50:base2/first` |
| `Patience` 1, Medium | 3bc15147, 6a1c81e0 | 4001..4200 | 1,000 | +2.7 ±2.9 | +1.84 | `order3/medium.patience100:base2/medium.again` |
| `Patience` 1 with `KeepsUnit`, Medium | 3bc15147, 6a1c81e0 | 4001..4200 | 1,000 | +1.6 ±2.9 | +1.05 | `order3/medium.patience.keeps:base2/medium.again` |

**Verdict.** At level first `Patience` 1 gains 2.9 ±2.7, and half of it nothing (+0.1 ±2.5). At Medium, in round 1 alone, it is
+2.7 ±2.9, and in every round with `KeepsUnit` +1.6 ±2.9. One row is over the bar, barely. E22 plays it on new seeds.

**Checks.** `ai-lab same order3/neutral.first base2/first` and `ai-lab same order3/neutral.medium base2/medium.again`, 200 games in
both and 0 differ, each.

## E22 · 2026-12-28 · `Patience` on new seeds, beside the retune

**Asks.** Does E21 hold on new seeds, at every level, in both games, and against other opponents?

**Change.** `Patience` as in E21, on a build that is also retuned (E17). Code `770e5c94`.

**Played.** A with `Patience` 1 against the same level without it, on seeds 6001 on. Medium and Hard are retuned on both sides:

| Measured | Code | Seeds | Games | Gain | z | Cells |
| --- | --- | --- | ---: | --- | ---: | --- |
| Level first | 770e5c94 | 6001..6400 | 2,000 | +5.1 ±2.0 | +4.87 | `order4/first.patience` |
| Medium | 770e5c94 | 6001..6800 | 4,000 | +3.4 ±1.5 | +4.58 | `order4/medium.retuned.patience` |
| Hard | 770e5c94 | 6001..6400 | 2,000 | +2.1 ±2.0 | +1.97 | `order4/hard.retuned.patience` |
| Medium, unlike armies | 770e5c94 | 6001..6050 | 1,000 | +0.8 ±3.6 | +0.43 | `order4/medium.retuned.patience.cross` |
| Level first, Age of Fantasy | 770e5c94 | 6001..6400 | 1,963 | -0.0 ±2.1 | -0.02 | `order4/aof.first.patience` |
| Medium, Age of Fantasy | 770e5c94 | 6001..6400 | 1,988 | -1.7 ±2.0 | -1.70 | `order4/aof.medium.retuned.patience` |
| Hard, Age of Fantasy | 770e5c94 | 6001..6200 | 993 | -2.4 ±3.0 | -1.57 | `order4/aof.hard.retuned.patience` |

What it adds against other opponents: the score with it less the score without it, on the same seeds. Against Medium as shipped the
three weights and `Patience` are settings on E21's build.

| Measured | Code | Seeds | Games | Gain | z | Cells |
| --- | --- | --- | ---: | --- | ---: | --- |
| Medium against Medium as shipped: with `Patience` 1 less without | 3bc15147, 6a1c81e0 | 5001..5400 | 2,000 | +0.5 ±2.3 | +0.44 | `order4/medium.both.v.shipped --minus confirm/clear` |
| Medium against level first: with `Patience` 1 less without | 3bc15147, 770e5c94 | 3001..3120 | 600 | +1.5 ±4.7 | +0.63 | `yard/gf.medium.v.first.both --minus anchor2/medium.clear.v.first` |
| Hard against level first: with `Patience` 1 less without | 770e5c94, 9a9de32e | 3001..3120 | 600 | +2.6 ±3.9 | +1.30 | `yard/gf.hard.v.first.both --minus yard/gf.hard.v.first.retuned` |

Medium against its twin by army, Grimdark Future and then Age of Fantasy:

| Measured | Code | Seeds | Games | Gain | z | Cells |
| --- | --- | --- | ---: | --- | ---: | --- |
| battle-brothers | 770e5c94 | 6001..6800 | 800 | +3.9 ±3.2 | +2.39 | `order4/medium.retuned.patience@battle-brothers` |
| orc-marauders | 770e5c94 | 6001..6800 | 800 | +7.2 ±3.1 | +4.62 | `order4/medium.retuned.patience@orc-marauders` |
| dark-elf-raiders | 770e5c94 | 6001..6800 | 800 | +3.3 ±3.1 | +2.10 | `order4/medium.retuned.patience@dark-elf-raiders` |
| alien-hives | 770e5c94 | 6001..6800 | 800 | +2.5 ±3.1 | +1.58 | `order4/medium.retuned.patience@alien-hives` |
| robot-legions | 770e5c94 | 6001..6800 | 800 | +0.2 ±3.0 | +0.17 | `order4/medium.retuned.patience@robot-legions` |
| human-empire | 770e5c94 | 6001..6400 | 400 | -0.1 ±4.3 | -0.06 | `order4/aof.medium.retuned.patience@human-empire` |
| orcs | 770e5c94 | 6001..6400 | 399 | -4.3 ±4.5 | -1.86 | `order4/aof.medium.retuned.patience@orcs` |
| chivalrous-kingdoms | 770e5c94 | 6001..6400 | 389 | -3.1 ±4.6 | -1.30 | `order4/aof.medium.retuned.patience@chivalrous-kingdoms` |
| shadow-stalkers | 770e5c94 | 6001..6400 | 400 | -0.2 ±4.3 | -0.11 | `order4/aof.medium.retuned.patience@shadow-stalkers` |
| dwarves | 770e5c94 | 6001..6400 | 400 | -0.9 ±4.3 | -0.40 | `order4/aof.medium.retuned.patience@dwarves` |

**Verdict.** Against its twin it gains in Grimdark Future: 5.1 ±2.0 at level first, 3.4 ±1.5 at Medium and 2.1 ±2.0 at Hard, and
+0.8 ±3.6 between unlike armies. In Age of Fantasy it does not: -0.0 ±2.1, -1.7 ±2.0 and -2.4 ±3.0. Against other opponents nothing
is shown: +0.5 ±2.3 against Medium as shipped, +1.5 ±4.7 and +2.6 ±3.9 against level first. It misses two parts of the bar, the second
game and the second opponent. Not proposed. Whether another form of it is worth trying is open.

**Checks.** The build plays E21's `Patience` and E17's retune: `ai-lab same bothcheck/first.patience100 order3/first.patience100` and
`ai-lab same bothcheck/medium.v.first retunecode/medium.v.first`, 40 games in both and 0 differ, each.

## E23 · 2026-12-28 · The lab of this log plays the same games

The lab was made again for this log: it stamps its builds, counts intervals by seed and writes these rows. 40 games at level first and
10 at Medium, played with it on main, are E09's games: `ai-lab same labcheck/first base2/first`, 40 games in both and 0 differ;
`ai-lab same labcheck/medium base2/medium`, 10 and 0. The first 30 ran in an x64 image that the arm64 machine emulated and the rest on
arm64 itself, so a game does not hang on the processor either.

## E24 · 2026-12-28 · The log's games and code in the repository, and its cells played again

**Asks.** Can this log be checked and played again from a clone alone? Do its rows come out the same from the games as packed, and
is the code packed for each build the code its cells were played on?

**Change.** None to the AI. The lab packs a cell's games and set-up into `games/` and a build's code into `code/`, stamps a build
with a fingerprint of its sources, and plays a cell again: `ai-lab pack`, `code` and `again` (`AGENTS.md`).

**Packed.** The 161 cells this log names, 123,570 games, and as patches the eleven builds main has not got. With no other games on
the machine, `ai-lab verify` says:

```text
162 rows agree with the games, 0 differ, 0 have no games on this machine
161 packed cells are whole, 0 are not
12 builds' code is what their cells were played on, 0 are not, 0 start from a commit this clone has not got
```

- The Code of E01 to E22 was in that session's notes. It is now in each cell's line of `games/cells.tsv`, where `code_from` says
  `notes` for those 159 cells and `stamp` for the two of E23.
- Three cells were logged with their last two chunks never played, 920 games of the 1,000 asked: `xray/until3`, `horizon/clear.15`
  and `spared/medium.M1R1`. They are packed as they are, and their rows said so already (912, 919 and 919 games).
- `spared2-oldbuild-invalid/neutral.first`, the run of E08 on a stale build, is packed with code `unknown`.
- Not packed: twelve cells that no entry names (284 games: probes, pilots and runs that were stopped), the decision traces of E05 and
  E12, and full recordings, which were never kept.

**Played again.** One cell of every build, on that build's code as the repository holds it: `ai-lab code CODE DIR`,
`ai-lab build --worktree DIR`, then `ai-lab again CELL --seeds SEEDS --worktree DIR`. Each is 8 seeds, 40 games.

| Cell | Seeds | Code | The code is from | `ai-lab again` says |
| --- | --- | --- | --- | --- |
| `confirm/clear` | 5001..5008 | `3bc15147` | main's commit | 40 games in both; 0 differ |
| `relief/first.R1` | 101..108 | `fa9b3d61` | its patch on `bd4bf0f5` | 40 games in both; 0 differ |
| `xray/from3` | 1001..1008 | `d65bf68a` | its patch on `bd4bf0f5` | 40 games in both; 0 differ |
| `horizon/h2` | 1001..1008 | `fca61734` | its patch on `bd4bf0f5` | 40 games in both; 0 differ |
| `spared/medium.M1` | 1001..1008 | `ff6706c1` | its patch on `bd4bf0f5` | 40 games in both; 0 differ |
| `spared2/medium.M1R3` | 3001..3008 | `3149f7d4` | its patch on `3bc15147` | 40 games in both; 0 differ |
| `horizon2/h2` | 3001..3008 | `b23f972b` | its patch on `3bc15147` | 40 games in both; 0 differ |
| `looks2/instinct2` | 4001..4008 | `ef85e0aa` | its patch on `3bc15147` | 40 games in both; 0 differ |
| `order2/medium.keeps` | 4001..4008 | `a2a3991f` | its patch on `3bc15147` | 40 games in both; 0 differ |
| `order3/medium.patience100` | 4001..4008 | `6a1c81e0` | its patch on `3bc15147` | 40 games in both; 0 differ |
| `order4/medium.retuned.patience` | 6001..6008 | `770e5c94` | its patch on `3bc15147` | 40 games in both; 0 differ |
| `retunecode/medium.v.first` | 3001..3008 | `9a9de32e` | main as it is, `d9e27f50`, of the same sources | 40 games in both; 0 differ |

On the build of `6a1c81e0`, `ai-lab again confirm/clear --seeds 5001..5008` is refused: that cell was played on `3bc15147`, of other
sources.

**Every cell.** The same three commands for the first four seeds of each of the 160 cells whose code is known, on the code
`games/cells.tsv` names for it. Two games are the same when the sim says the same of both, how long the answers took aside.

| Code | Cells | Games in both | Differ |
| --- | ---: | ---: | ---: |
| `fa9b3d61` | 38 | 760 | 0 |
| `d65bf68a` | 10 | 200 | 0 |
| `fca61734` | 9 | 180 | 0 |
| `ff6706c1` | 10 | 260 | 0 |
| `3bc15147` | 41 | 867 | 0 |
| `3149f7d4` | 7 | 140 | 0 |
| `b23f972b` | 3 | 60 | 0 |
| `ef85e0aa` | 8 | 160 | 0 |
| `a2a3991f` | 9 | 180 | 0 |
| `6a1c81e0` | 7 | 140 | 0 |
| `9a9de32e` | 7 | 140 | 0 |
| `770e5c94` | 11 | 278 | 0 |
| All twelve | 160 | 3,365 | 0 |

Five more games on those seeds ran into a time limit when they were first played, and count nowhere. For 159 of the cells this was
played with `again` as it was before it told of a game lost the second time, so each line's count was set against the cell's own
games: none fell short. The last, `retunecode/medium.v.first`, is in the table above.

**Verdict.** Yes. The rows come out the same from the packed games, each build's code gives the fingerprint its cells were played on,
and that code plays the cells' games: 3,365 games on the first four seeds of every cell, and eight seeds of one cell of each build,
none different. So the Code column of E01 to E22, which came from notes, names code that plays those games.
`spared2-oldbuild-invalid/neutral.first` is the one cell nobody can play again.

**Checks.** Each packed cell holds the games of the folder it was packed from, 161 of 161, and the 162 rows come out the same from
those folders with nothing packed. Each patch is, byte for byte, `git diff` of its commit on the commit of main it grew from. On
Linux (Ubuntu 24.04, Python 3.12, git 2.43) the lab's tests pass, `ai-lab verify` says the same and `ai-lab code` gives the same
fingerprints. Games were built and played on macOS only.

## E25 · 2026-12-28 · The trace of each decision, on main

**Asks.** A score says that a change won, not why. The builds of E05 and E12 also wrote down how each activation was decided, and
no other build can. Can main write that, and play the same games with the trace off and with it on?

**Change.** None to how the AI plays. `ComputerPlayer` tells whoever watches how it decided each activation, and `sim computer`
writes that down when `TABLETOP_AI_TRACE` names where: the lines `d65bf68a` and `ef85e0aa` wrote, field for field (`sim/AGENTS.md` →
Computer matches). `LooksUntil`, which those builds also had, is left behind. In the lab, `ai-lab again CELL --seeds F..T --trace`
writes the trace of the games it plays again. Code `be57c471`.

**Played.** Three of E17's cells that main has played, on the new build with the trace off:

| Measured | Code | Seeds | Games | Gain | z | Cells |
| --- | --- | --- | ---: | --- | ---: | --- |
| Medium against level first | be57c471 | 3001..3040 | 200 | +9.8 ±6.1 | +3.11 | `trace/medium.v.first` |
| Hard against Medium | be57c471 | 3001..3040 | 200 | +6.0 ±7.0 | +1.69 | `trace/gf.hard.v.medium` |
| Hard against Medium, Age of Fantasy | be57c471 | 3001..3040 | 198 | -1.8 ±5.8 | -0.60 | `trace/aof.hard.v.medium` |

They are main's games: `ai-lab same trace/medium.v.first retunecode/medium.v.first`, 200 games in both and 0 differ;
`ai-lab same trace/gf.hard.v.medium yard/gf.hard.v.medium.retuned`, 200 and 0;
`ai-lab same trace/aof.hard.v.medium yard/aof.hard.v.medium.retuned`, 198 and 0. Two games of the third ran into a time limit and
count nowhere.

Then each again with the trace on, `ai-lab again CELL --seeds 3001..3040 --trace`:

| Cell | `ai-lab again` says | Decisions | Trace |
| --- | --- | ---: | ---: |
| `trace/medium.v.first` | 200 games in both; 0 differ | 8,081 | 3.9 MB |
| `trace/gf.hard.v.medium` | 200 games in both; 0 differ | 8,099 | 4.1 MB |
| `trace/aof.hard.v.medium` | 198 games in both; 0 differ | 5,523 | 2.8 MB |

- A trace holds each chunk's warm-up game too, 205 games for each cell here: 27 to 40 decisions and 14 to 20 KB a game.
- The end line of every game that counts names the winner and the margin its line in the cell has: 200 of 200, 200 of 200 and
  198 of 198.
- Played with the trace a second time, `trace/medium.v.first` wrote the same five files, byte for byte.

**The older builds' lines.** `ai-lab again xray/trace.medium --seeds 1001..1040 --trace` on `d65bf68a` from its patch, and
`ai-lab again xray2/trace.medium --seeds 3001..3040 --trace` on `ef85e0aa` from its: 200 games in both and 0 differ, each. The five
files each wrote are, byte for byte, the ones E05 and E12 left on the machine that played them, 8,544 lines and 8,342. Those two
experiments left 176 MB of traces there, which are not in the repository; this is the first chunk of one cell of each, made again
from it.

**Verdict.** Yes. With the trace off the build plays main's games, 598 of 598, and with it on the same 598. Its lines are the ones
E05's and E12's builds wrote. From this change on, any game of a cell played on main can be traced with no build of its own, and
a trace need not be kept: `again --trace` makes it again.

**Checks.** The change's code put on `3bc15147`, which E12's build grew from, wrote the trace of `xray2/trace.medium` on seeds
3001..3040 as that build did: five files, 8,342 lines, byte for byte. Eleven faults put into the trace's code one at a time each
failed a test of `ForesightTests` or `ComputerMatchTests`: the plan placed in the look-ahead's order and not the weighing's, nobody
told, the wins not counted, the two glances, the two sides, the seats or the teams the wrong way round, a pick that changes when
watched, the wrong score, no end line, and the wrong winner in it. Games were built and played on macOS, arm64, only.
## E26 · 2026-12-29 · A unit that has fought this round charges tired

**Asks.** A unit that has fought in a melee this round hits only on sixes in the next one and rolls no Impact, until the round ends. The
AI counts that when it is struck back at and not when it charges: it takes a tired unit's charge for a fresh one's, its own and the
enemy's, in the ranking, in the danger at a spot and in the look-ahead (#207). In traced games of Hard against Medium such charges came
in 38% of the Age of Fantasy games and 13% of the Grimdark Future ones, and dealt 0.73 wounds where 2.52 were expected. Does Hard play
better when it counts it? The bar is the log's: 2 points or more with z of 2 or more in both games, on seeds 8001 to 8400, which no cell
has been played on, 2,000 games in each, Hard with it against Hard without. The size is set beforehand. If both clear, it is confirmed
on seeds 8401 and up against Medium and level first and between unlike armies, before it is proposed.

**Change.** A switch, `CountsFatigue`, off by default, on main after #199: `c8196446`. With it a charge by a unit that has fought this
round is weighed at sixes to hit and without Impact, wherever a charge is weighed for this round: the ranking, the danger from an enemy
that is still to act, the look-ahead, and the charge target when the plan's own is gone. An enemy that has acted comes again next round
and is taken as fresh, as before.

**Played.** Hard with it against Hard without, seeds 8001 to 8400, in both games. No control: the plain score is the reading, as B is
the unchanged player.

| Measured | Code | Seeds | Games | Gain | z | Cells |
| --- | --- | --- | ---: | --- | ---: | --- |
| Counts fatigue, Hard, Age of Fantasy | c8196446 | 8001..8400 | 1,943 | -0.3 ±2.1 | -0.30 | `fatigue/aof.hard` |
| Counts fatigue, Hard, Grimdark Future | c8196446 | 8001..8400 | 1,993 | -0.5 ±2.1 | -0.49 | `fatigue/gf.hard` |
| Counts fatigue, Hard, both | c8196446 | 8001..8400 | 3,936 | -0.4 ±1.6 | -0.53 | `fatigue/aof.hard fatigue/gf.hard` |

57 of the Age of Fantasy games and 7 of the others ran into a time limit and are left out: the machine had other work.

**Verdict.** No gain, and nothing to confirm: both rows are at zero, and the two together leave out a gain of 2 points. The switch did
change how Hard plays. In recordings of the first 16 seeds (`sim computer --out`, 80 games of each) the side with it charged with a unit
that had fought 21 times where the other did 56 times in Age of Fantasy, and 2 times against 15 in Grimdark Future. So the estimate was
wrong and the choices it led to cost nothing that 2,000 games show. Not proposed as a gain in strength. Not played: Medium, another
opponent, unlike armies.

**Checks.** With the switch off the build plays main's games: `ai-lab same fatigue/aof.neutral yard/aof.hard.v.medium.retuned`, 39
games in both and 0 differ, and `ai-lab same fatigue/gf.neutral yard/gf.hard.v.medium.retuned`, 40 and 0. Of the 160 recorded games 156
count in the cells, and each has the winner it has there.

**To run it again.**

```bash
./scripts/ai-lab code c8196446 ../e26 && ./scripts/ai-lab build --worktree ../e26
./scripts/ai-lab run fatigue/aof.hard --a hard --b hard --weights CountsFatigue=true --armies aof --seeds 8001..8400 --worktree ../e26
./scripts/ai-lab run fatigue/aof.neutral --a hard --b medium --armies aof --seeds 3001..3008 --worktree ../e26
./scripts/ai-lab run fatigue/gf.hard --a hard --b hard --weights CountsFatigue=true --armies mirror --seeds 8001..8400 --worktree ../e26
./scripts/ai-lab run fatigue/gf.neutral --a hard --b medium --armies mirror --seeds 3001..3008 --worktree ../e26
```

## E27 · 2026-12-29 · Where units are set down

**Asks.** Every level sets its units down by one rule: the objective with the fewest of its units nearest to it, then the spot nearest
that one, less for bad ground and for each enemy that reaches it. No entry has measured what that is worth. Two parts. First, how much
does setting down matter: what does a side lose that sets its units down anywhere (`Scatters`)? Second, does any of four changes gain?

- `Spreads`: a unit counts for the objective it stands across from. As it is, it counts for the nearest, which for 738 of 1,104 units
  set down on 12 tables was another than the one it was set down for, so that 120 of the 150 sides with units enough left an objective out.
- `Anchors`: a unit that is not fast, and that lasts longer than most of its army or only fights hand to hand, goes to the objective with
  the most others about it.
- `Flanks`: a fast unit goes to the outermost objective.
- `Counters`: a unit is set down for the most threatening enemy that it can take out or cripple in one activation, with a way to it, less
  where an enemy can do that to it. Which unit goes next is the one with the least to gain by waiting for an enemy still to come.

A screen of the four at Medium, eight cells of 400 games in each game on seeds 8401 to 8480, each change on in half of them. What gains
there goes on together to Hard against Hard without, 2,000 games in each game on seeds 8601 to 9000, against the log's bar: 2 points or
more with z of 2 or more in both games. If that clears, it is played against another opponent and between unlike armies.

Added while the screen was playing, before any of its results was read: all four together with one rule more. A unit that is fast, lasts
longer than most of its army and only fights hand to hand is fit for the middle and for a flank; it goes to the one across from which it
has the better enemy to take out, and to the flank when neither is better by a point. It is played on the screen's seeds at Medium.

Added after the screen and before any game at Hard: none of the four cleared the screen (`Spreads` leaned forward in both games), and
all four with the rule more did not either. `Spreads` alone and all four with the rule more go to Hard
all the same, by choice and not because the screen sent them, each 2,000 games in each game on seeds 8601 to 9000 against the same bar.
They are played on main as it is since #203, #206, #208 and #210, with one correction: a unit of several models is at half strength when
half its models have fallen, where the screen's build counted half its wounds.

**Change.** Four switches and `Scatters`, off at every level: `2a8b40a1` for the screen, `e2df14af` with the rule more, and `bec2639c`, both
moved onto main at `d12e8a8e` with half strength counted in models, for Hard.

**Played.** Each version against the same level without it, like armies, five armies in each game. Medium on seeds 8401 to 8480, Hard on
8601 to 9000.

| Measured | Code | Seeds | Games | Gain | z | Cells |
| --- | --- | --- | ---: | --- | ---: | --- |
| Set down anywhere, Medium, Age of Fantasy | 2a8b40a1 | 8401..8480 | 397 | -8.9 ±4.3 | -4.04 | `deploy/aof.scattered` |
| Set down anywhere, Medium, Grimdark Future | 2a8b40a1 | 8401..8480 | 400 | -5.9 ±4.9 | -2.34 | `deploy/gf.scattered` |
| Set down anywhere, Medium, both | 2a8b40a1 | 8401..8480 | 797 | -7.4 ±3.5 | -4.15 | `deploy/aof.scattered deploy/gf.scattered` |
| `Spreads` on less off, Medium, Age of Fantasy | 2a8b40a1 | 8401..8480 | 361 | +1.7 ±2.0 | +1.62 | `--screen deploy/aof.screen Spreads` |
| `Anchors` on less off, Medium, Age of Fantasy | 2a8b40a1 | 8401..8480 | 361 | -1.0 ±3.5 | -0.57 | `--screen deploy/aof.screen Anchors` |
| `Flanks` on less off, Medium, Age of Fantasy | 2a8b40a1 | 8401..8480 | 361 | -0.7 ±2.5 | -0.56 | `--screen deploy/aof.screen Flanks` |
| `Counters` 0.15 less off, Medium, Age of Fantasy | 2a8b40a1 | 8401..8480 | 361 | -1.8 ±3.6 | -0.96 | `--screen deploy/aof.screen Counters` |
| `Spreads` on less off, Medium, Grimdark Future | 2a8b40a1 | 8401..8480 | 398 | +1.8 ±3.4 | +1.04 | `--screen deploy/gf.screen Spreads` |
| `Anchors` on less off, Medium, Grimdark Future | 2a8b40a1 | 8401..8480 | 398 | +2.0 ±2.7 | +1.49 | `--screen deploy/gf.screen Anchors` |
| `Flanks` on less off, Medium, Grimdark Future | 2a8b40a1 | 8401..8480 | 398 | -0.0 ±2.5 | -0.02 | `--screen deploy/gf.screen Flanks` |
| `Counters` 0.15 less off, Medium, Grimdark Future | 2a8b40a1 | 8401..8480 | 398 | +1.0 ±2.8 | +0.67 | `--screen deploy/gf.screen Counters` |
| All four, Medium, Age of Fantasy | 2a8b40a1 | 8401..8480 | 388 | +0.0 ±4.5 | +0.00 | `deploy/aof.screen.1111` |
| All four, Medium, Grimdark Future | 2a8b40a1 | 8401..8480 | 400 | +3.5 ±4.6 | +1.49 | `deploy/gf.screen.1111` |
| All four with the rule more, Medium, Age of Fantasy | e2df14af | 8401..8480 | 385 | -1.6 ±4.4 | -0.70 | `deploy/aof.combined` |
| All four with the rule more, Medium, Grimdark Future | e2df14af | 8401..8480 | 395 | +3.7 ±4.7 | +1.53 | `deploy/gf.combined` |
| All four with the rule more, Medium, both | e2df14af | 8401..8480 | 780 | +1.1 ±3.4 | +0.63 | `deploy/aof.combined deploy/gf.combined` |
| `Spreads`, Hard, Age of Fantasy | bec2639c | 8601..9000 | 1,980 | -0.3 ±2.0 | -0.25 | `deploy/aof.hard.spreads` |
| `Spreads`, Hard, Grimdark Future | bec2639c | 8601..9000 | 2,000 | +2.2 ±2.2 | +1.99 | `deploy/gf.hard.spreads` |
| `Spreads`, Hard, both | bec2639c | 8601..9000 | 3,980 | +1.0 ±1.6 | +1.19 | `deploy/aof.hard.spreads deploy/gf.hard.spreads` |
| All four with the rule more, Hard, Age of Fantasy | bec2639c | 8601..9000 | 1,968 | -0.2 ±2.1 | -0.17 | `deploy/aof.hard.combined` |
| All four with the rule more, Hard, Grimdark Future | bec2639c | 8601..9000 | 1,999 | +1.8 ±2.1 | +1.73 | `deploy/gf.hard.combined` |
| All four with the rule more, Hard, both | bec2639c | 8601..9000 | 3,967 | +0.8 ±1.6 | +1.03 | `deploy/aof.hard.combined deploy/gf.hard.combined` |

20 and 32 of Hard's Age of Fantasy games and 0 and 1 of the others ran into a time limit and are left out: the machine had other work.

**Verdict.** Setting units down matters, and none of this does it better by the bar. A side that sets down anywhere loses 6 to 9 points at
Medium. At Hard `Spreads` stands at the bar in Grimdark Future, its z just under 2, and at zero in Age of Fantasy; the bar asks for both.
The three rules on top of it add nothing in either game. `Spreads` does do what it is for: in recordings of level first against itself
(seeds 7001 to 7003, all ten armies, not packed) 9 of the 22 sides with units enough left an objective with no unit within 9 inches across
from it, and none of 22 did with the switch. So an objective left open at the start costs little that Hard does not make up by moving. Not
played: another opponent, unlike armies, `Anchors`, `Flanks` and `Counters` one by one at Hard. Open: whether `Spreads` gains in Grimdark
Future alone, which takes new seeds.

**Checks.** With the switches off each build plays main's games. The screen's build: `ai-lab same deploy/aof.neutral
yard/aof.hard.v.medium.retuned`, 38 games in both and 0 differ, and `ai-lab same deploy/gf.neutral yard/gf.hard.v.medium.retuned`, 40
games in both and 0 differ. The build with the rule more: 37 games in both and 0 differ and 38 games in both and 0 differ against the same
two. The one for Hard: 38 games in both and 0 differ, and 40 and 0, against the same set-up on main at `d12e8a8e` (seeds 3001 to 3008, not
packed).

**To run it again.**

```bash
./scripts/ai-lab code e2df14af ../e27-e2df14af && ./scripts/ai-lab build --worktree ../e27-e2df14af
./scripts/ai-lab run deploy/aof.combined --a medium --b medium --weights Spreads=true,Anchors=true,Flanks=true,Counters=0.15 --armies aof --seeds 8401..8480 --worktree ../e27-e2df14af
./scripts/ai-lab run deploy/gf.combined --a medium --b medium --weights Spreads=true,Anchors=true,Flanks=true,Counters=0.15 --armies mirror --seeds 8401..8480 --worktree ../e27-e2df14af
./scripts/ai-lab code bec2639c ../e27-bec2639c && ./scripts/ai-lab build --worktree ../e27-bec2639c
./scripts/ai-lab run deploy/aof.hard.combined --a hard --b hard --weights Spreads=true,Anchors=true,Flanks=true,Counters=0.15 --armies aof --seeds 8601..9000 --worktree ../e27-bec2639c
./scripts/ai-lab run deploy/aof.hard.spreads --a hard --b hard --weights Spreads=true --armies aof --seeds 8601..9000 --worktree ../e27-bec2639c
./scripts/ai-lab run deploy/gf.hard.combined --a hard --b hard --weights Spreads=true,Anchors=true,Flanks=true,Counters=0.15 --armies mirror --seeds 8601..9000 --worktree ../e27-bec2639c
./scripts/ai-lab run deploy/gf.hard.spreads --a hard --b hard --weights Spreads=true --armies mirror --seeds 8601..9000 --worktree ../e27-bec2639c
./scripts/ai-lab code 2a8b40a1 ../e27-2a8b40a1 && ./scripts/ai-lab build --worktree ../e27-2a8b40a1
./scripts/ai-lab run deploy/aof.neutral --a hard --b medium --armies aof --seeds 3001..3008 --worktree ../e27-2a8b40a1
./scripts/ai-lab run deploy/aof.scattered --a medium --b medium --weights Scatters=true --armies aof --seeds 8401..8480 --worktree ../e27-2a8b40a1
./scripts/ai-lab run deploy/aof.screen.0000 --a medium --b medium --weights Spreads=false,Anchors=false,Flanks=false,Counters=0 --armies aof --seeds 8401..8480 --worktree ../e27-2a8b40a1
./scripts/ai-lab run deploy/aof.screen.0011 --a medium --b medium --weights Spreads=false,Anchors=false,Flanks=true,Counters=0.15 --armies aof --seeds 8401..8480 --worktree ../e27-2a8b40a1
./scripts/ai-lab run deploy/aof.screen.0101 --a medium --b medium --weights Spreads=false,Anchors=true,Flanks=false,Counters=0.15 --armies aof --seeds 8401..8480 --worktree ../e27-2a8b40a1
./scripts/ai-lab run deploy/aof.screen.0110 --a medium --b medium --weights Spreads=false,Anchors=true,Flanks=true,Counters=0 --armies aof --seeds 8401..8480 --worktree ../e27-2a8b40a1
./scripts/ai-lab run deploy/aof.screen.1001 --a medium --b medium --weights Spreads=true,Anchors=false,Flanks=false,Counters=0.15 --armies aof --seeds 8401..8480 --worktree ../e27-2a8b40a1
./scripts/ai-lab run deploy/aof.screen.1010 --a medium --b medium --weights Spreads=true,Anchors=false,Flanks=true,Counters=0 --armies aof --seeds 8401..8480 --worktree ../e27-2a8b40a1
./scripts/ai-lab run deploy/aof.screen.1100 --a medium --b medium --weights Spreads=true,Anchors=true,Flanks=false,Counters=0 --armies aof --seeds 8401..8480 --worktree ../e27-2a8b40a1
./scripts/ai-lab run deploy/aof.screen.1111 --a medium --b medium --weights Spreads=true,Anchors=true,Flanks=true,Counters=0.15 --armies aof --seeds 8401..8480 --worktree ../e27-2a8b40a1
./scripts/ai-lab run deploy/gf.neutral --a hard --b medium --armies mirror --seeds 3001..3008 --worktree ../e27-2a8b40a1
./scripts/ai-lab run deploy/gf.scattered --a medium --b medium --weights Scatters=true --armies mirror --seeds 8401..8480 --worktree ../e27-2a8b40a1
./scripts/ai-lab run deploy/gf.screen.0000 --a medium --b medium --weights Spreads=false,Anchors=false,Flanks=false,Counters=0 --armies mirror --seeds 8401..8480 --worktree ../e27-2a8b40a1
./scripts/ai-lab run deploy/gf.screen.0011 --a medium --b medium --weights Spreads=false,Anchors=false,Flanks=true,Counters=0.15 --armies mirror --seeds 8401..8480 --worktree ../e27-2a8b40a1
./scripts/ai-lab run deploy/gf.screen.0101 --a medium --b medium --weights Spreads=false,Anchors=true,Flanks=false,Counters=0.15 --armies mirror --seeds 8401..8480 --worktree ../e27-2a8b40a1
./scripts/ai-lab run deploy/gf.screen.0110 --a medium --b medium --weights Spreads=false,Anchors=true,Flanks=true,Counters=0 --armies mirror --seeds 8401..8480 --worktree ../e27-2a8b40a1
./scripts/ai-lab run deploy/gf.screen.1001 --a medium --b medium --weights Spreads=true,Anchors=false,Flanks=false,Counters=0.15 --armies mirror --seeds 8401..8480 --worktree ../e27-2a8b40a1
./scripts/ai-lab run deploy/gf.screen.1010 --a medium --b medium --weights Spreads=true,Anchors=false,Flanks=true,Counters=0 --armies mirror --seeds 8401..8480 --worktree ../e27-2a8b40a1
./scripts/ai-lab run deploy/gf.screen.1100 --a medium --b medium --weights Spreads=true,Anchors=true,Flanks=false,Counters=0 --armies mirror --seeds 8401..8480 --worktree ../e27-2a8b40a1
./scripts/ai-lab run deploy/gf.screen.1111 --a medium --b medium --weights Spreads=true,Anchors=true,Flanks=true,Counters=0.15 --armies mirror --seeds 8401..8480 --worktree ../e27-2a8b40a1
```

## E28 · 2026-12-29 · Attacks weighed by whom they take out

**Asks.** An attack counts by the points of its target it is expected to remove, so a scratch on a dear unit scores, and what the unit
does to the army counts only as far as its price tells. In the traced games of Hard against Medium 53% of Hard's shooting in Age of
Fantasy and 16% of its charges had less than one chance in ten to bring the target to half its strength. Does Hard play better when it
goes for the most threatening unit it can take out in this activation, whole or in good part? E02, E07 and E10 added to the points a credit for the
danger a target was and for leaving it weaker; none weighed the threat instead of the points, none told a scratch from a loss of blows,
and none was played at Hard.

- `Hunts`, 0 to 1: how far an attack counts by the threat of its target (what it does to the army on average, whatever it costs) times
  how far this activation takes it out. That is the share of its models that fall, since their blows go with them (four of ten is four
  tenths; a single model strikes in full until it falls, so wounds on it that do not fell it count for nothing), and of the rest the
  chance that it is brought to half its models and fails the test, Shaken or, after a melee, routed. A target still to act counts for
  more than one that has acted, the more so the later the round, so the order follows it too.
- `HuntsAhead`: in the look-ahead both sides pick their attacks that way.

A screen at Hard against Hard, four cells of 400 games in each game on seeds 9001 to 9080: `Hunts` 0.5 and 1, each with and without
`HuntsAhead`. The best of the four over both games goes on to 2,000 games in each on seeds 9101 to 9500, against the log's bar: 2 points
or more with z of 2 or more in both games. If that clears, another opponent and unlike armies follow.

**Change.** `Hunts` and `HuntsAhead`, off at every level: `7bac49d2`, on main at `d12e8a8e`. Every model counts for an equal share of its
unit's blows, whoever carries the heavy weapon.

**Played.** Hard with it against Hard without, like armies, five armies in each game: the screen on seeds 9001 to 9080, and `Hunts` 0.5,
the best of the four over both games, on 9101 to 9500.

| Measured | Code | Seeds | Games | Gain | z | Cells |
| --- | --- | --- | ---: | --- | ---: | --- |
| `Hunts` 0.5, Hard, Age of Fantasy | 7bac49d2 | 9001..9080 | 387 | +1.4 ±4.5 | +0.62 | `kill/aof.h50` |
| `Hunts` 0.5, Hard, Grimdark Future | 7bac49d2 | 9001..9080 | 398 | +1.9 ±4.6 | +0.80 | `kill/gf.h50` |
| `Hunts` 0.5, Hard, both | 7bac49d2 | 9001..9080 | 785 | +1.7 ±3.5 | +0.93 | `kill/aof.h50 kill/gf.h50` |
| `Hunts` 1, Hard, Age of Fantasy | 7bac49d2 | 9001..9080 | 387 | -0.8 ±4.7 | -0.33 | `kill/aof.h100` |
| `Hunts` 1, Hard, Grimdark Future | 7bac49d2 | 9001..9080 | 399 | +0.9 ±4.6 | +0.38 | `kill/gf.h100` |
| `Hunts` 1, Hard, both | 7bac49d2 | 9001..9080 | 786 | +0.1 ±3.2 | +0.04 | `kill/aof.h100 kill/gf.h100` |
| `Hunts` 0.5, `HuntsAhead`, Hard, Age of Fantasy | 7bac49d2 | 9001..9080 | 394 | +0.0 ±4.5 | +0.00 | `kill/aof.h50.ahead` |
| `Hunts` 0.5, `HuntsAhead`, Hard, Grimdark Future | 7bac49d2 | 9001..9080 | 399 | +0.8 ±4.5 | +0.32 | `kill/gf.h50.ahead` |
| `Hunts` 0.5, `HuntsAhead`, Hard, both | 7bac49d2 | 9001..9080 | 793 | +0.4 ±3.3 | +0.23 | `kill/aof.h50.ahead kill/gf.h50.ahead` |
| `Hunts` 1, `HuntsAhead`, Hard, Age of Fantasy | 7bac49d2 | 9001..9080 | 393 | -1.9 ±4.4 | -0.86 | `kill/aof.h100.ahead` |
| `Hunts` 1, `HuntsAhead`, Hard, Grimdark Future | 7bac49d2 | 9001..9080 | 396 | +2.3 ±4.4 | +1.02 | `kill/gf.h100.ahead` |
| `Hunts` 1, `HuntsAhead`, Hard, both | 7bac49d2 | 9001..9080 | 789 | +0.2 ±3.1 | +0.12 | `kill/aof.h100.ahead kill/gf.h100.ahead` |
| `Hunts` 0.5, new seeds, Hard, Age of Fantasy | 7bac49d2 | 9101..9500 | 1,988 | -1.3 ±2.1 | -1.18 | `kill/aof.hard` |
| `Hunts` 0.5, new seeds, Hard, Grimdark Future | 7bac49d2 | 9101..9500 | 1,997 | +0.5 ±2.1 | +0.48 | `kill/gf.hard` |
| `Hunts` 0.5, new seeds, Hard, both | 7bac49d2 | 9101..9500 | 3,985 | -0.4 ±1.6 | -0.48 | `kill/aof.hard kill/gf.hard` |

12 of the last cells' Age of Fantasy games and 3 of the others ran into a time limit and are left out.

**Verdict.** No gain. The +1.7 the best of the four showed is gone on new seeds: Age of Fantasy leans back, Grimdark Future is at zero,
and the two together leave out a gain of 2 points. It hardly changed whom Hard attacks. The cells' first 8 seeds were played again with a
note of each attack (80 games, not packed, each of the 79 that count with the winner it has in the cell). The side without it shot with
less than one chance in ten to destroy its target or bring it to half strength 40 times of 78 in Age of Fantasy and 133 of 383 in Grimdark
Future; the side with it 39 of 76 and 120 of 368. Of the 40 and the 133, 10 and 45 were by a unit that had an enemy in reach which it
could have destroyed or brought to half one time in four, by a shot or a charge, were nothing in the way. So most of the shooting that
takes nobody out is shooting for want of a better target from where the unit is, not a wrong pick. Not played: Medium, another opponent,
unlike armies. Not tried: moving to have a better target the turn after, and two units on one target.

**Checks.** With the switches off the build plays main's games: Hard against Medium on seeds 3001 to 3008, 37 games in both and 0 differ
in Age of Fantasy, 35 and 0 in Grimdark Future, against the same set-up on main at `d12e8a8e` (not packed).

**To run it again.**

```bash
./scripts/ai-lab code 7bac49d2 ../e28 && ./scripts/ai-lab build --worktree ../e28
./scripts/ai-lab run kill/aof.h100 --a hard --b hard --weights Hunts=1,HuntsAhead=false --armies aof --seeds 9001..9080 --worktree ../e28
./scripts/ai-lab run kill/aof.h100.ahead --a hard --b hard --weights Hunts=1,HuntsAhead=true --armies aof --seeds 9001..9080 --worktree ../e28
./scripts/ai-lab run kill/aof.h50 --a hard --b hard --weights Hunts=0.5,HuntsAhead=false --armies aof --seeds 9001..9080 --worktree ../e28
./scripts/ai-lab run kill/aof.h50.ahead --a hard --b hard --weights Hunts=0.5,HuntsAhead=true --armies aof --seeds 9001..9080 --worktree ../e28
./scripts/ai-lab run kill/aof.hard --a hard --b hard --weights Hunts=0.5 --armies aof --seeds 9101..9500 --worktree ../e28
./scripts/ai-lab run kill/aof.neutral --a hard --b medium --armies aof --seeds 3001..3008 --worktree ../e28
./scripts/ai-lab run kill/gf.h100 --a hard --b hard --weights Hunts=1,HuntsAhead=false --armies mirror --seeds 9001..9080 --worktree ../e28
./scripts/ai-lab run kill/gf.h100.ahead --a hard --b hard --weights Hunts=1,HuntsAhead=true --armies mirror --seeds 9001..9080 --worktree ../e28
./scripts/ai-lab run kill/gf.h50 --a hard --b hard --weights Hunts=0.5,HuntsAhead=false --armies mirror --seeds 9001..9080 --worktree ../e28
./scripts/ai-lab run kill/gf.h50.ahead --a hard --b hard --weights Hunts=0.5,HuntsAhead=true --armies mirror --seeds 9001..9080 --worktree ../e28
./scripts/ai-lab run kill/gf.hard --a hard --b hard --weights Hunts=0.5 --armies mirror --seeds 9101..9500 --worktree ../e28
./scripts/ai-lab run kill/gf.neutral --a hard --b medium --armies mirror --seeds 3001..3008 --worktree ../e28
```

## E29 · 2026-12-29 · Where units end their moves while the lines close

**Asks.** Does Hard play better in Age of Fantasy, where most armies only fight hand to hand, when it minds who strikes first in the next
round? In 794 games of Hard against itself (seeds 9601 to 9760, a trace of where every unit stood, not packed) 44% of the units that had
moved in round 1 without charging stood, as round 2 began, where one enemy's activation had one chance in four or more to destroy them or
bring them to half strength, the weakest of an army in a charge's reach as often as the toughest. Nearly half of those had been safe when
they moved: an enemy still to act walked up to them. The side that starts round 2 is known in round 1 and makes that round's first good
charge in 72% of games, and Hard stood no differently for it.

- `Stages`: in rounds 1 and 2 a unit without a good attack loses points, by its place, for what an enemy could do to it and gains them for
  what it could do itself, held up against its other places that bring it to the same marker as soon. A blow the other side may be ahead
  of counts for half. An enemy still to act is taken to come a move nearer. The toughest unit does not mind a charge that a friend can
  answer. A unit that enemies still to act would cripple goes later than one they would not.
- `Lags`: how many moves later at its marker a unit may be for that, in round 1.

Two settings, picked by what they do and not by their score: `Stages` 1, which is never later at a marker and hardly changes where units
stand (41% at risk against 39% without it, going second, in 80 traced games), and `Stages` 3 with `Lags` 1, which does (26% against 37%).
Each plays Hard against Hard without it, 2,000 games of Age of Fantasy on seeds 9901 to 10300, against the log's bar: 2 points or more
with z of 2 or more. One that clears it goes on to Grimdark Future, then to other opponents and unlike armies.

**Change.** `Stages` and `Lags`, off at every level: `cfeb92ca`, on main at `eb2208d3`.

**Played.** Hard with it against Hard without, like armies, five armies of Age of Fantasy, seeds 9901 to 10300 for both settings.

| Measured | Code | Seeds | Games | Gain | z | Cells |
| --- | --- | --- | ---: | --- | ---: | --- |
| `Stages` 1, Hard, Age of Fantasy | cfeb92ca | 9901..10300 | 1,972 | -2.9 ±2.1 | -2.77 | `stages/aof.hard.s1` |
| `Stages` 3, `Lags` 1, Hard, Age of Fantasy | cfeb92ca | 9901..10300 | 1,962 | -4.1 ±2.2 | -3.63 | `stages/aof.hard.s3.lags1` |
| the second less the first | cfeb92ca | 9901..10300 | 1,940 | -1.2 ±2.4 | -1.03 | `stages/aof.hard.s3.lags1 --minus stages/aof.hard.s1` |

28 games of the first cell and 38 of the second ran into a time limit and are left out.

**Verdict.** A loss, with both settings and with each of the five armies. The one that keeps units out of reach did what it was built
to do and lost the most points, though the two are not told apart. The traced games (80 for each setting, seeds 9801 to 9816, not packed)
show what it gave up: as round 2 began 31 to 33% of its units stood at an objective against 41 to 50% of the other side's, a third of them
could make a good attack against 26 to 34%, and over the game it made 236 good charges against 252. What makes `Stages` 1 lose is not
shown: its units stood about as the other side's did, and it made 211 good charges against 244. Its trace was made before `Lags` was
added. So a unit at risk as round 2 begins is no sign of a mistake by itself: the place seems to be worth its price. Neither setting
went on to Grimdark Future. Not tried: the rule with the look-ahead from round 1, the toughest unit going in ahead of the others on
purpose, armies made to fight at range.

**Checks.** With the settings off the build plays main's games: Hard against Medium on seeds 3001 to 3008, 39 games in both and 0 differ
in Age of Fantasy, 40 and 0 in Grimdark Future, against the same set-up on main at `eb2208d3` (not packed).

**To run it again.**

```bash
./scripts/ai-lab code cfeb92ca ../e29 && ./scripts/ai-lab build --worktree ../e29
./scripts/ai-lab run stages/aof.hard.s1 --a hard --b hard --weights Stages=1 --armies aof --seeds 9901..10300 --worktree ../e29
./scripts/ai-lab run stages/aof.hard.s3.lags1 --a hard --b hard --weights Stages=3,Lags=1 --armies aof --seeds 9901..10300 --worktree ../e29
```

## E30 · 2026-12-29 · What an objective is worth early and late, for Hard in Age of Fantasy

**Asks.** Does Hard play better in Age of Fantasy when an objective counts for less early in the game, for more late in it, or both? The game is
won by who holds the most at its end, not by who held them longest, so early on an objective may be worth little and the last round's much.
`Marker` has a value for each round, 60/87/127/213 on main. It was chosen in Grimdark Future at level first and Medium (E03, E04, E15) and
only ever moved as a whole. In Age of Fantasy it was played only with the other two of the three weights, which gained Hard nothing there
(E16). From round 2 Hard looks ahead to the game's end and judges by who holds the most then, so there the weight only leans on that
choice; in round 1 it decides with the other weights alone.

Rounds 1 and 2 at 40/58 or 90/130, and rounds 3 and 4 at 85/142 or 190/320, two thirds of main's and one and a half times it: four cells, so
that each half is told apart from the other. 40/58/190/320 is the steep one, 90/130/85/142 its opposite, there for the comparison. Hard with
it against Hard without, like armies, 1,000 games each on seeds 10401 to 10600.

A fifth, added while the four were playing and before any of them was read, is a player's own plan for a game: round 1 to kill or to set up a
kill, round 2 to kill it and begin to think of objectives, rounds 3 and 4 for the objectives. It is 15/45/190/320, on the same seeds.

The best of the five, if it scores above zero, goes on to 2,000 games in each game on seeds 10701 to 11100, against the log's bar: 2 points or
more with z of 2 or more in both. If that clears, another opponent and unlike armies follow.

**Change.** `Marker` alone, on main at `c31ed5b9`.

**Played.** Hard with it against Hard without, like armies, five armies in each game: the five settings in Age of Fantasy on seeds
10401 to 10600, and 40/58/85/142, the best of them, in both games on 10701 to 11100.

| Measured | Code | Seeds | Games | Gain | z | Cells |
| --- | --- | --- | ---: | --- | ---: | --- |
| 40/58/85/142, lower throughout | c31ed5b9 | 10401..10600 | 982 | +1.8 ±3.2 | +1.12 | `ends/aof.lowlow` |
| 40/58/190/320, steep | c31ed5b9 | 10401..10600 | 987 | +0.3 ±3.4 | +0.15 | `ends/aof.lowhigh` |
| 90/130/85/142, the opposite | c31ed5b9 | 10401..10600 | 987 | -3.0 ±3.1 | -1.92 | `ends/aof.highlow` |
| 90/130/190/320, higher throughout | c31ed5b9 | 10401..10600 | 988 | -2.6 ±3.2 | -1.59 | `ends/aof.highhigh` |
| 15/45/190/320, the player's plan | c31ed5b9 | 10401..10600 | 983 | -2.5 ±3.4 | -1.48 | `ends/aof.phases` |
| rounds 1 and 2: 40/58 less 90/130 | c31ed5b9 | 10401..10600 | 965 | +3.9 ±3.4 | +2.23 | `ends/aof.lowlow ends/aof.lowhigh --minus ends/aof.highlow ends/aof.highhigh` |
| rounds 3 and 4: 190/320 less 85/142 | c31ed5b9 | 10401..10600 | 965 | -0.8 ±1.4 | -1.06 | `ends/aof.lowhigh ends/aof.highhigh --minus ends/aof.lowlow ends/aof.highlow` |
| the player's plan less the steep | c31ed5b9 | 10401..10600 | 974 | -2.8 ±3.1 | -1.78 | `ends/aof.phases --minus ends/aof.lowhigh` |
| 40/58/85/142, new seeds, Age of Fantasy | c31ed5b9 | 10701..11100 | 1,991 | -0.8 ±2.0 | -0.82 | `ends/aof.hard.low` |
| 40/58/85/142, new seeds, Grimdark Future | c31ed5b9 | 10701..11100 | 2,000 | +2.2 ±2.2 | +1.90 | `ends/gf.hard.low` |
| 40/58/85/142, new seeds, both | c31ed5b9 | 10701..11100 | 3,991 | +0.7 ±1.6 | +0.82 | `ends/aof.hard.low ends/gf.hard.low` |

**Verdict.** Nothing for Age of Fantasy, and nothing that clears the bar. The +1.8 of the lower setting is gone on new seeds. An objective worth more early
costs Hard points there, 90/130 against 40/58 in rounds 1 and 2, and next to nothing in round 1 leans worse than 40, so main's 60/87 is not far
from the best. More in rounds 3 and 4 earns nothing: any gain above 0.6 is outside the interval. That is what the look-ahead leads one to expect,
which plays those rounds out and judges by who holds the most at the end. The player's plan does not lose for certain (z -1.48), and is no gain
of 2 points either.

In Grimdark Future the lower setting comes just short, +2.2 with z 1.90, and it leaned the same way at Medium in E14 and E15 (+1.5 ±1.6 on new
seeds). A weight of its own for each game is not something the AI has. Open: the same in Grimdark Future on new seeds, if one is wanted there.

**Checks.** None: settings alone, on main's code.

**To run it again.**

```bash
./scripts/ai-lab code c31ed5b9 ../e30 && ./scripts/ai-lab build --worktree ../e30
./scripts/ai-lab run ends/aof.hard.low --a hard --b hard --weights Marker=40/58/85/142 --armies aof --seeds 10701..11100 --worktree ../e30
./scripts/ai-lab run ends/aof.highhigh --a hard --b hard --weights Marker=90/130/190/320 --armies aof --seeds 10401..10600 --worktree ../e30
./scripts/ai-lab run ends/aof.highlow --a hard --b hard --weights Marker=90/130/85/142 --armies aof --seeds 10401..10600 --worktree ../e30
./scripts/ai-lab run ends/aof.lowhigh --a hard --b hard --weights Marker=40/58/190/320 --armies aof --seeds 10401..10600 --worktree ../e30
./scripts/ai-lab run ends/aof.lowlow --a hard --b hard --weights Marker=40/58/85/142 --armies aof --seeds 10401..10600 --worktree ../e30
./scripts/ai-lab run ends/aof.phases --a hard --b hard --weights Marker=15/45/190/320 --armies aof --seeds 10401..10600 --worktree ../e30
./scripts/ai-lab run ends/gf.hard.low --a hard --b hard --weights Marker=40/58/85/142 --armies mirror --seeds 10701..11100 --worktree ../e30
```

## E31 · 2026-12-29 · The toughest unit in first, and fewer blows back at an objective

**Asks.** Two rules from a player of the game, for Hard in Age of Fantasy, each on its own.

- `Baits`: in round 1 the toughest unit goes in on purpose to draw the enemy out. It gains by standing where an enemy can charge it and a friend
  can then charge that enemy, by what the friend does to it less what it does to the bait, and once it has gone its friends gain by standing
  where they can answer for it. E29 only let the toughest stand in reach, and held the others back. In 794 games of Hard against itself (seeds
  9601 to 9760, not packed) the toughest stood in reach of a charge as round 2 began in 52% of the sides, and with a friend able to answer well
  in 28%.
- `Stands`: a unit that holds an objective no enemy stands at, and charges from it, minds the blows back on top of what every unit does (`Taken`,
  0.4 of their points): all of them when the charge has no chance to destroy its target or bring it to half strength, fewer the surer it is.
  In the same games 47% of the activations that began at an objective were charges, and 25% of those had less than one chance in four to do so.
  The unit that charged so stood at an objective as the next round began 57 to 61% of the time, one that did not charge 73 to 75%.

The strengths are picked by what they do in 80 traced games each (seeds 10301 to 10316, not packed) and not by their score. `Baits` 1 has the
toughest drawn out with a friend to answer in 36% of the sides against 25% without it, and `Baits` 3 does no more (31% against 19%): 1 is played.
`Stands` 1 leaves 40 such poor charges against 46 and `Stands` 3 leaves 34 against 46, so 3 is played, and a stronger one beside it if that
leaves fewer still. Each plays Hard against Hard without it, 2,000 games of Age of Fantasy on seeds 11201 to 11600, against the log's bar: 2
points or more with z of 2 or more. One that clears it goes on to Grimdark Future, then to other opponents and unlike armies.

**Change.** `Baits` and `Stands`, off at every level: `60955e65`, on main at `c31ed5b9`, with `Stages` and `Lags` of E29 below them. `Stands` 10
left 33 poor charges against 48 in 80 more traced games, no fewer than `Stands` 3, and was not played.

**Played.** Hard with it against Hard without, like armies, five armies of Age of Fantasy, seeds 11201 to 11600 for both.

| Measured | Code | Seeds | Games | Gain | z | Cells |
| --- | --- | --- | ---: | --- | ---: | --- |
| `Baits` 1, Hard, Age of Fantasy | 60955e65 | 11201..11600 | 1,971 | -1.4 ±2.0 | -1.34 | `bait/aof.hard.baits1` |
| `Stands` 3, Hard, Age of Fantasy | 60955e65 | 11201..11600 | 1,983 | -0.4 ±2.1 | -0.33 | `bait/aof.hard.stands3` |

29 games of the first cell and 17 of the second ran into a time limit and are left out.

**Verdict.** No gain from either, and one of 2 points is outside both intervals. Both did what they were built to do in the traced games. Drawing the
toughest out more often did not win more, and leaving a quarter of the poor charges from an objective out did not either. A player's sense that such a
charge is a mistake may still be right of some of them: the look-ahead had weighed each against holding. Neither goes on to Grimdark
Future. Both are weights of E32's screen, where the two armies that only fight hand to hand play them beside other changes.

**Checks.** With the settings off the build plays main's games: Hard against Medium on seeds 3001 to 3008, 38 games in both and 0 differ in
Age of Fantasy, 40 and 0 in Grimdark Future, against the same set-up on main at `c31ed5b9` (not packed).

**To run it again.**

```bash
./scripts/ai-lab code 60955e65 ../e31 && ./scripts/ai-lab build --worktree ../e31
./scripts/ai-lab run bait/aof.hard.baits1 --a hard --b hard --weights Baits=1 --armies aof --seeds 11201..11600 --worktree ../e31
./scripts/ai-lab run bait/aof.hard.stands3 --a hard --b hard --weights Stands=3 --armies aof --seeds 11201..11600 --worktree ../e31
```

## E32 · 2026-12-30 · Playing each kind of army in its own way

**Asks.** Every army the AI brings has a style, which shifts one to three weights by amounts set by hand (#192) and never measured. Does each
style help its army, and does Hard play the armies that only fight hand to hand better with weights chosen for them? Two of the styles go the
way the screen of E03 found worse, in Grimdark Future at level first: Aggressive counts next turn's attack for half as much again (`Next`),
and Slow keeps its units together (`Together`). And a style's name says little of the army: the Aggressive army of Age of Fantasy, Orcs, has no
unit that shoots, that of Grimdark Future, Orc Marauders, none that does not. In Age of Fantasy the armies with no shooting are Orcs and
Chivalrous Kingdoms; Dwarves have 20% of their points in units that shoot, Shadow Stalkers and Human Empire about half. The cells played so far
hold 200 to 400 games for each army, in which an army's own gain is known to 4 to 7 points: the differences between armies in 13 such
cells of Age of Fantasy are what luck gives in 12 of them.

- `Styled`: true at every level; false plays the army by the level's weights as they are.

First, each Age of Fantasy army that has a style other than Balanced plays without it against itself with it, Hard, 1,000 games an army on
seeds 12001 to 13000. A style that costs its army 2 points or more with z of 2 or more is a mistake to take out, one that gains as much is kept.

Second, a screen for the armies with no shooting, Orcs and Chivalrous Kingdoms, Hard without the style against Hard as it is: twelve cells of
400 games on seeds 13001 to 13200, eleven weights at two levels each (a Plackett–Burman design, as in E03). `Taken` 0.24 and 0.48, which are
the two armies' styles; `Next` 0.267 and 0.6; `Marker` 40/58/85/142 and 60/87/127/213; `Approach` 0.6 and 0.9; `ActNow` 0.075 and 0.3;
`ActsFirst` 0.125 and 0.5; `Routed` 0.6 and 1.35; `Destroyed` 0.267 and 0.6; `LooksFrom` 1 and 2; `Baits` 0 and 1; `Stands` 0 and 3. Each weight
whose two levels differ with z of 1.5 or more takes the better one and the others stay at Hard's own. That set plays Hard as it is on 2,000 new
games of the two armies, seeds 14001 to 15000, against the log's bar, and if it clears it, against the other three armies.

Third, added when the first part had been read and before a game of this one: without its style Dwarves scored +4.9 ±2.6 (z 3.67) against
themselves with it, and the other three armies nothing certain. The Slow style is `Together` 3 and `Taken` a tenth higher, and Robot Legions in
Grimdark Future has it too. Does the gain hold on seeds 15001 to 16000, for Dwarves at Hard and at Medium and for Robot Legions at Hard, 1,000
games each; does it hold against the four other armies, each on 250 seeds from 15001 and beside the same games with the style; and is it `Together`
that costs the points, which Dwarves without the style but with `Together` 3 tells? If Dwarves gain 2 points or more with z of 2 or more again,
and Robot Legions do not lose, the style's shift is proposed for removal.

The screen, read before a game of what follows: two weights pass z 1.5. `Routed` 1.35 less 0.6 is +2.8 ±2.4 and `Baits` 1 less 0 is -2.9 ±2.6, so
the set is Hard's own weights without the style and `Routed` at 1.35, where Hard has 0.9. Without their styles the two armies leaned down in the
first part (-2.1 ±2.8 and -1.3 ±3.0), so `Routed` 1.35 with the styles kept is played beside it on the same seeds.

Fourth, added when the third part had been read: Dwarves gained again against themselves (+5.2 ±2.7 at Hard, +6.2 ±2.7 at Medium) and against the
four other armies did not (+0.2 ±3.0 on 999 games). A player seldom brings the AI's own army, so the second is the one that counts. It is played
again on 1,000 new seeds for each of the four armies, 16001 to 17000, with the style and without: 8,000 games, which tell the difference to about
1.5 points. The shift is proposed for removal when that interval leaves out a loss of 2 points.

**Change.** `Styled`, true at every level: `776e4e53`, on main at `c31ed5b9`, with the settings of E29 and E31 below it.

**Played.** Hard, and Medium where it says so, with the weights named against the same level as it is: like armies, and Dwarves against the four
other armies of Age of Fantasy. A row of one weight is the six cells of the screen with it high less the six with it low.

| Measured | Code | Seeds | Games | Gain | z | Cells |
| --- | --- | --- | ---: | --- | ---: | --- |
| Orcs without the style | 776e4e53 | 12001..13000 | 997 | -2.1 ±2.8 | -1.46 | `style/aof.plain@orcs` |
| Chivalrous Kingdoms without the style | 776e4e53 | 12001..13000 | 964 | -1.3 ±3.0 | -0.89 | `style/aof.plain@chivalrous-kingdoms` |
| Shadow Stalkers without the style | 776e4e53 | 12001..13000 | 1,000 | +0.6 ±2.8 | +0.43 | `style/aof.plain@shadow-stalkers` |
| Dwarves without the style | 776e4e53 | 12001..13000 | 1,000 | +4.9 ±2.6 | +3.67 | `style/aof.plain@dwarves` |
| Dwarves without the style, new seeds | 776e4e53 | 15001..16000 | 1,000 | +5.2 ±2.7 | +3.87 | `style/dwarves.plain` |
| the same, Medium | 776e4e53 | 15001..16000 | 1,000 | +6.2 ±2.7 | +4.57 | `style/dwarves.medium.plain` |
| Dwarves without the style but with `Together` 3 | 776e4e53 | 15001..16000 | 1,000 | +0.1 ±2.7 | +0.07 | `style/dwarves.together` |
| Robot Legions without the style, Grimdark Future | 776e4e53 | 15001..16000 | 1,000 | +2.3 ±2.7 | +1.70 | `style/robots.plain` |
| Dwarves against the four others, without the style less with it | 776e4e53 | 15001..15250 | 999 | +0.2 ±3.0 | +0.10 | `style/dwarves.cross.plain --minus style/dwarves.cross.styled` |
| the same, new seeds | 776e4e53 | 16001..17000 | 3,997 | +1.1 ±1.6 | +1.32 | `style/dwarves.cross2.plain --minus style/dwarves.cross2.styled` |
| `Routed` 1.35 less 0.6 | 776e4e53 | 13001..13200 | 364 | +2.8 ±2.4 | +2.35 | `--screen melee/pb Routed` |
| `Baits` 1 less 0 | 776e4e53 | 13001..13200 | 364 | -2.9 ±2.6 | -2.18 | `--screen melee/pb Baits` |
| `LooksFrom` 2 less 1 | 776e4e53 | 13001..13200 | 364 | -1.9 ±3.2 | -1.20 | `--screen melee/pb LooksFrom` |
| `Destroyed` 0.6 less 0.267 | 776e4e53 | 13001..13200 | 364 | +1.3 ±2.4 | +1.03 | `--screen melee/pb Destroyed` |
| `ActsFirst` 0.5 less 0.125 | 776e4e53 | 13001..13200 | 364 | +1.1 ±2.2 | +0.97 | `--screen melee/pb ActsFirst` |
| `Next` 0.6 less 0.267 | 776e4e53 | 13001..13200 | 364 | +0.8 ±2.6 | +0.62 | `--screen melee/pb Next` |
| `Taken` 0.48 less 0.24 | 776e4e53 | 13001..13200 | 364 | +0.5 ±2.2 | +0.46 | `--screen melee/pb Taken` |
| `Marker` 60/87/127/213 less 40/58/85/142 | 776e4e53 | 13001..13200 | 364 | -0.5 ±2.4 | -0.43 | `--screen melee/pb Marker` |
| `ActNow` 0.3 less 0.075 | 776e4e53 | 13001..13200 | 364 | -0.5 ±2.4 | -0.43 | `--screen melee/pb ActNow` |
| `Stands` 3 less 0 | 776e4e53 | 13001..13200 | 364 | -0.5 ±2.4 | -0.39 | `--screen melee/pb Stands` |
| `Approach` 0.9 less 0.6 | 776e4e53 | 13001..13200 | 364 | -0.5 ±2.5 | -0.38 | `--screen melee/pb Approach` |
| `Routed` 1.35 without the styles, Orcs and Chivalrous Kingdoms | 776e4e53 | 14001..15000 | 1,978 | -1.3 ±2.1 | -1.22 | `melee/tuned` |
| `Routed` 1.35 with the styles, Orcs and Chivalrous Kingdoms | 776e4e53 | 14001..15000 | 1,978 | -0.8 ±2.1 | -0.73 | `melee/routed` |

**Verdict.** The Slow style costs Dwarves about 5 points against themselves, on two ranges of seeds and at both levels, and `Together` is the
whole of it: with that alone put back the gain is gone. Against the four other armies it is worth nothing either way, +1.1 ±1.6 without it on new
seeds, which leaves out a loss of 2 points, so by the bar set above its shift is proposed for removal. Robot Legions in Grimdark Future lose nothing
without it (+2.3 ±2.7); they were not played against other armies. It is no gain of 2 points against an army a player is likely to bring.

The other styles are not shown to help or to hurt. For the armies that only fight hand to hand no weight was found that does better than Hard's
own with their styles: what the screen picked, `Routed` 1.35, gains nothing on new seeds, and no cell of the screen beat Hard as it is for
certain. `Baits` lost points a second time. Not tried: a screen for one army alone, the look-ahead's own habits for each style (`Habits`), and styles
at Medium but for Dwarves.

**Checks.** With nothing set the build plays main's games: Hard against Medium on seeds 3001 to 3008, 38 games in both and 0 differ in Age of
Fantasy, 40 and 0 in Grimdark Future, against the same set-up on main at `c31ed5b9` (not packed).

**To run it again.**

```bash
./scripts/ai-lab code 776e4e53 ../e32 && ./scripts/ai-lab build --worktree ../e32
./scripts/ai-lab run melee/pb01 --a hard --b hard --weights Styled=false,Taken=0.48,Next=0.6,Marker=40/58/85/142,Approach=0.9,ActNow=0.3,ActsFirst=0.5,Routed=0.6,Destroyed=0.267,LooksFrom=1,Baits=1,Stands=0 --armies orcs:orcs,chivalrous-kingdoms:chivalrous-kingdoms --seeds 13001..13200 --worktree ../e32
./scripts/ai-lab run melee/pb02 --a hard --b hard --weights Styled=false,Taken=0.24,Next=0.6,Marker=60/87/127/213,Approach=0.6,ActNow=0.3,ActsFirst=0.5,Routed=1.35,Destroyed=0.267,LooksFrom=1,Baits=0,Stands=3 --armies orcs:orcs,chivalrous-kingdoms:chivalrous-kingdoms --seeds 13001..13200 --worktree ../e32
./scripts/ai-lab run melee/pb03 --a hard --b hard --weights Styled=false,Taken=0.48,Next=0.267,Marker=60/87/127/213,Approach=0.9,ActNow=0.075,ActsFirst=0.5,Routed=1.35,Destroyed=0.6,LooksFrom=1,Baits=0,Stands=0 --armies orcs:orcs,chivalrous-kingdoms:chivalrous-kingdoms --seeds 13001..13200 --worktree ../e32
./scripts/ai-lab run melee/pb04 --a hard --b hard --weights Styled=false,Taken=0.24,Next=0.6,Marker=40/58/85/142,Approach=0.9,ActNow=0.3,ActsFirst=0.125,Routed=1.35,Destroyed=0.6,LooksFrom=2,Baits=0,Stands=0 --armies orcs:orcs,chivalrous-kingdoms:chivalrous-kingdoms --seeds 13001..13200 --worktree ../e32
./scripts/ai-lab run melee/pb05 --a hard --b hard --weights Styled=false,Taken=0.24,Next=0.267,Marker=60/87/127/213,Approach=0.6,ActNow=0.3,ActsFirst=0.5,Routed=0.6,Destroyed=0.6,LooksFrom=2,Baits=1,Stands=0 --armies orcs:orcs,chivalrous-kingdoms:chivalrous-kingdoms --seeds 13001..13200 --worktree ../e32
./scripts/ai-lab run melee/pb06 --a hard --b hard --weights Styled=false,Taken=0.24,Next=0.267,Marker=40/58/85/142,Approach=0.9,ActNow=0.075,ActsFirst=0.5,Routed=1.35,Destroyed=0.267,LooksFrom=2,Baits=1,Stands=3 --armies orcs:orcs,chivalrous-kingdoms:chivalrous-kingdoms --seeds 13001..13200 --worktree ../e32
./scripts/ai-lab run melee/pb07 --a hard --b hard --weights Styled=false,Taken=0.48,Next=0.267,Marker=40/58/85/142,Approach=0.6,ActNow=0.3,ActsFirst=0.125,Routed=1.35,Destroyed=0.6,LooksFrom=1,Baits=1,Stands=3 --armies orcs:orcs,chivalrous-kingdoms:chivalrous-kingdoms --seeds 13001..13200 --worktree ../e32
./scripts/ai-lab run melee/pb08 --a hard --b hard --weights Styled=false,Taken=0.48,Next=0.6,Marker=40/58/85/142,Approach=0.6,ActNow=0.075,ActsFirst=0.5,Routed=0.6,Destroyed=0.6,LooksFrom=2,Baits=0,Stands=3 --armies orcs:orcs,chivalrous-kingdoms:chivalrous-kingdoms --seeds 13001..13200 --worktree ../e32
./scripts/ai-lab run melee/pb09 --a hard --b hard --weights Styled=false,Taken=0.48,Next=0.6,Marker=60/87/127/213,Approach=0.6,ActNow=0.075,ActsFirst=0.125,Routed=1.35,Destroyed=0.267,LooksFrom=2,Baits=1,Stands=0 --armies orcs:orcs,chivalrous-kingdoms:chivalrous-kingdoms --seeds 13001..13200 --worktree ../e32
./scripts/ai-lab run melee/pb10 --a hard --b hard --weights Styled=false,Taken=0.24,Next=0.6,Marker=60/87/127/213,Approach=0.9,ActNow=0.075,ActsFirst=0.125,Routed=0.6,Destroyed=0.6,LooksFrom=1,Baits=1,Stands=3 --armies orcs:orcs,chivalrous-kingdoms:chivalrous-kingdoms --seeds 13001..13200 --worktree ../e32
./scripts/ai-lab run melee/pb11 --a hard --b hard --weights Styled=false,Taken=0.48,Next=0.267,Marker=60/87/127/213,Approach=0.9,ActNow=0.3,ActsFirst=0.125,Routed=0.6,Destroyed=0.267,LooksFrom=2,Baits=0,Stands=3 --armies orcs:orcs,chivalrous-kingdoms:chivalrous-kingdoms --seeds 13001..13200 --worktree ../e32
./scripts/ai-lab run melee/pb12 --a hard --b hard --weights Styled=false,Taken=0.24,Next=0.267,Marker=40/58/85/142,Approach=0.6,ActNow=0.075,ActsFirst=0.125,Routed=0.6,Destroyed=0.267,LooksFrom=1,Baits=0,Stands=0 --armies orcs:orcs,chivalrous-kingdoms:chivalrous-kingdoms --seeds 13001..13200 --worktree ../e32
./scripts/ai-lab run melee/routed --a hard --b hard --weights Routed=1.35 --armies orcs:orcs,chivalrous-kingdoms:chivalrous-kingdoms --seeds 14001..15000 --worktree ../e32
./scripts/ai-lab run melee/tuned --a hard --b hard --weights Styled=false,Routed=1.35 --armies orcs:orcs,chivalrous-kingdoms:chivalrous-kingdoms --seeds 14001..15000 --worktree ../e32
./scripts/ai-lab run style/aof.plain --a hard --b hard --weights Styled=false --armies orcs:orcs,chivalrous-kingdoms:chivalrous-kingdoms,shadow-stalkers:shadow-stalkers,dwarves:dwarves --seeds 12001..13000 --worktree ../e32
./scripts/ai-lab run style/dwarves.cross.plain --a hard --b hard --weights Styled=false --armies dwarves:orcs,dwarves:chivalrous-kingdoms,dwarves:shadow-stalkers,dwarves:human-empire --seeds 15001..15250 --worktree ../e32
./scripts/ai-lab run style/dwarves.cross.styled --a hard --b hard --armies dwarves:orcs,dwarves:chivalrous-kingdoms,dwarves:shadow-stalkers,dwarves:human-empire --seeds 15001..15250 --worktree ../e32
./scripts/ai-lab run style/dwarves.cross2.plain --a hard --b hard --weights Styled=false --armies dwarves:orcs,dwarves:chivalrous-kingdoms,dwarves:shadow-stalkers,dwarves:human-empire --seeds 16001..17000 --worktree ../e32
./scripts/ai-lab run style/dwarves.cross2.styled --a hard --b hard --armies dwarves:orcs,dwarves:chivalrous-kingdoms,dwarves:shadow-stalkers,dwarves:human-empire --seeds 16001..17000 --worktree ../e32
./scripts/ai-lab run style/dwarves.medium.plain --a medium --b medium --weights Styled=false --armies dwarves:dwarves --seeds 15001..16000 --worktree ../e32
./scripts/ai-lab run style/dwarves.plain --a hard --b hard --weights Styled=false --armies dwarves:dwarves --seeds 15001..16000 --worktree ../e32
./scripts/ai-lab run style/dwarves.together --a hard --b hard --weights Styled=false,Together=3 --armies dwarves:dwarves --seeds 15001..16000 --worktree ../e32
./scripts/ai-lab run style/robots.plain --a hard --b hard --weights Styled=false --armies robot-legions:robot-legions --seeds 15001..16000 --worktree ../e32
```

## E33 · 2026-12-30 · Two units judged as one move

**Asks.** Hard picks one activation at a time: it plays out each plan with the rest of the game in rough, and in that rough game its own next unit
does what looks best to it then. It never asks what a friend could do because of this move. In the games of E29 half the sides that attacked twice
in a round never put two units on one enemy, and an enemy attacked by two was gone, halved or shaken by the next round far more often than by one.

First, a measurement and no change to play: at each of Hard's decisions from round 2 on with another unit still to act, every plan it looked ahead
from is played out with every charge, shot or move to an objective a friend could follow it with, the enemy's answer between them. The best pair of
each kind is told on dice it was not chosen on, beside Hard's own plan with the best that could follow that. How often is there a pair Hard did not
start, of which kind, and what does the rough play say it is worth? Seeds 17001 to 17040, the five Age of Fantasy armies against themselves, 200
games.

Then the pairs are played: Hard that starts the pair where it is told better than its own plan by a margin, and its friend then follows if it still
can, against Hard as it is. The rough play has no bodies in the way and knows few rules, so only this says whether a pair is worth what it is told
to be. The bar is the log's: 2 points or more with z of 2 or more, on seeds nothing was chosen on, in both games, then against unlike armies. If the
pairs Hard misses are told to be worth under 2 points a game all in all, it stops at the measurement.

Second, written when the measurement had been read and before a game of this part. In 200 games (3 left out for a time limit) Hard had 2,626
decisions with a friend still to act, 13 a game for both sides. In 69% of them the best pair starts with the move Hard made. In 15% another start is told better by 2 points of
chance or more, by 4.1 ±0.8 on new dice: about one such decision a side a game, 4 points in all if the rough play is right, so it goes on. What they
are is not what was looked for: two units on one enemy are 33 of those 396, and an attack to clear an objective for a friend 12, told to be worth
3.0 and 1.7. The most are a unit that does one thing so that a friend may do another: a friend goes to an objective while this one does something else
(155, +5.2 ±1.4), or attacks after this one has only moved (60, +6.6 ±2.8).

Hard with `Pairs`, the least a pair must be told better by, against Hard without, on seeds 18001 to 18200, the five armies of Age of Fantasy
against themselves, 1,000 games each: `Pairs` 0.02, `Pairs` 0.05, and `Pairs` 0.02 with `Follows`, where the friend then does its part if it still
can. The best of the three goes on to new seeds, Grimdark Future and unlike armies if it gains 1 point or more.

Third, asked by the owner while the second part was being played and before any of it was read: one unit stands in reach and takes the charge, and
a friend charges whoever did it. E31's `Baits` only paid for a tough unit out in front with a friend to answer (-1.4 ±2.0); the pairs above name the
friend's target before the enemy has moved, so they cannot say "whoever charged". In the 794 games recorded for E29 a friend charged back at
once after 965 of 6,774 charges (14%). The charger was then gone by the next round 54% of the time, and 17% when nobody hit back, and the side that
was charged scored 54% against 43%: a sign and no proof, since a side that can hit back may stand better to begin with.

`Answers` makes it a pair of its own: the plan's unit, and a friend that charges the enemy that charged it, in the side's next activation or, after
the side's last one, at the next round's start. The owner's conditions, also before a game of it: the two must be the right units, never the one that
deals the damage in the way and the tank to hit back, and the one in the way need not be tough, a cheap one does as well. So the first is a tank,
which loses no more than half of what is left of it to the enemy's charge and stands it better than the friend would, or it is cheap, worth half
of the charger or less and less than the friend; every enemy that could reach it finds one or the other. The friend takes half of the charger or more
and hurts it more than the first would. `Answers` 1 plays only those; 2 is any two units, kept to measure what the roles are worth.

First measured as before, seeds 17041 to 17080, 200 games, from round 1 on, with tanks, cheap units and any two told apart: how often each is there,
how often it is the best pair, and how often the enemy really takes the bait the rough play says it takes. It was then to be played with `Pairs` 0.02 and
`Follows` on the seeds of the second part. That was taken back before a game of it, when the second part had been read: the pairs gain nothing
(-0.1, +0.5 and -1.6, each ±3.0), so an answer among them could not be told from them.

Fourth, written when the second part and 66 of the third's 200 games had been read. Where the rough play is all but sure that the enemy charges the
unit just moved (96%), it did so 36% of the time, so a bait set by what the rough play foresees is mostly set for nobody. What can be done without
foreseeing is the second half of the owner's play: `Snaps`, where an enemy has just charged a unit and a friend, not the unit charged, can charge
it back and take half of it or more on average, that friend does so at once, whatever looking ahead prefers. Against Hard on the five armies of Age of
Fantasy against themselves, seeds 18001 to 18200, and on drawn armies, where there are cheap units to be charged, seeds 25001 to 26000: 1,000 games
each. If the two together gain 1 point or more it is played on new seeds and in Grimdark Future; the bar stays the log's. With 100 traced games on
seeds 17081 to 17100: how often such a charge back is open, and how often Hard as it is passes it by.

**Change.** All off at every level, on main at `c31ed5b9`: `Pairs` and `Follows` (`e54639a8`), `Answers` with the roles of the two units (`7add718b`), `Snaps`, `JustAnswers`
and the drawn armies (`7b37c2e8`).

**Played.** Hard with it against Hard without, the same armies on both sides.

| Measured | Code | Seeds | Games | Gain | z | Cells |
| --- | --- | --- | ---: | --- | ---: | --- |
| `Pairs` 0.02, Hard, Age of Fantasy | e54639a8 | 18001..18200 | 988 | -0.1 ±3.0 | -0.03 | `pairs/aof.p02` |
| `Pairs` 0.05, Hard, Age of Fantasy | e54639a8 | 18001..18200 | 985 | +0.5 ±3.0 | +0.33 | `pairs/aof.p05` |
| `Pairs` 0.02 with `Follows`, Hard, Age of Fantasy | e54639a8 | 18001..18200 | 989 | -1.6 ±3.0 | -1.07 | `pairs/aof.p02.follows` |
| `Snaps`, Hard, Age of Fantasy | 7b37c2e8 | 18001..18200 | 974 | +0.6 ±3.2 | +0.38 | `snap/aof` |
| `Snaps`, Hard, drawn armies of Age of Fantasy | 7b37c2e8 | 25001..26000 | 966 | -0.9 ±2.8 | -0.65 | `snap/drawn` |
| `Snaps`, the two together | 7b37c2e8 | 18001..18200, 25001..26000 | 1,940 | -0.2 ±2.1 | -0.14 | `snap/aof snap/drawn` |

12, 15 and 11 games of the pairs' cells and 26 and 34 of `Snaps`' ran into a time limit and are left out.

**Verdict.** Nothing found, and none goes on: each is under the point that was asked for.

- The pairs. The rough play told them worth 4 points a game to a side, and played they are worth nothing. Following the pair through does no better than
  starting it. What it tells of the friend's next move cannot be trusted, for the reason below.
- One unit takes the charge and a friend hits back (196 traced games, not packed). From round 2 on a tank could take it for a friend that hits at 14% of 3,310
  decisions and a cheap unit at 6%, and the rough play held that better than Hard's own plan by 2 points of chance or more 10 times in all. So `Answers` was not
  played. In round 1 there is hardly such a place: 2% of 1,203 decisions for a tank and none for a cheap one. Nobody had been put there for it (E36).
- Hitting back at once. In 99 traced games Hard as it is had 76 such charges open and made 31. Making all of them gains nothing on its own armies or on drawn ones, which have
  cheap units to be charged. So the better score of the sides that hit back in the recorded games is not shown to come from hitting back.
- The rough play does not know whom the enemy charges. In rounds 2 to 4 it told a charge at the unit just moved at 95% on average where it was
  all but sure, and it came 48% of the time (237 decisions); of 454 that came, 240 had been told at under 20%. Over all it is no better than
  always saying 16%, how often one comes. That is E35's question.

Not played: Grimdark Future, other opponents, unlike armies.

**Checks.** With the settings off `e54639a8` and `7b37c2e8` play main's games: Hard against Medium on seeds 3001 to 3008, 38 games in both and 0 differ in Age of
Fantasy, 40 and 0 in Grimdark Future, against the same set-up on main at `c31ed5b9` (not packed).

**To run it again.**

```bash
./scripts/ai-lab code e54639a8 ../e33-e54639a8 && ./scripts/ai-lab build --worktree ../e33-e54639a8
./scripts/ai-lab run pairs/aof.p02 --a hard --b hard --weights Pairs=0.02 --armies aof --seeds 18001..18200 --worktree ../e33-e54639a8
./scripts/ai-lab run pairs/aof.p02.follows --a hard --b hard --weights Pairs=0.02,Follows=true --armies aof --seeds 18001..18200 --worktree ../e33-e54639a8
./scripts/ai-lab run pairs/aof.p05 --a hard --b hard --weights Pairs=0.05 --armies aof --seeds 18001..18200 --worktree ../e33-e54639a8
./scripts/ai-lab code 7b37c2e8 ../e33-7b37c2e8 && ./scripts/ai-lab build --worktree ../e33-7b37c2e8
./scripts/ai-lab run snap/aof --a hard --b hard --weights Snaps=true --armies aof --seeds 18001..18200 --worktree ../e33-7b37c2e8
./scripts/ai-lab run snap/drawn --a hard --b hard --weights Snaps=true --armies drawn-fantasy:drawn-fantasy --seeds 25001..26000 --worktree ../e33-7b37c2e8
```

## E34 · 2026-12-30 · Whether the best way to play depends on the matchup

**Asks.** Hard's styles hang on an army's name, and E32 found none that helps against other armies. Should it play by what the two armies are to
each other instead? That can only pay if the better way to play changes with the matchup, which has not been asked: every gain so far was read over
all games together, and one that helps in half the matchups and hurts in the other half reads as nothing.

Armies are drawn, not the AI's own: four or five real priced units of Age of Fantasy for 710 to 750 points, a quarter of them of one army book and the
rest mixed (`drawn-fantasy`, 34 units; 28 more, two armies the AI never brings among them, are kept back as `drawn-fantasy-new` and not played
until something is to be judged). Two ways to play, as weights: cautious (`Taken` 0.7, `Next` 0.25, `Approach` 0.6, `Shelter` 0.5) and
aggressive (`Taken` 0.15, `Next` 0.7, `Approach` 0.95), each against Hard as it is on seeds 20001 to 24000, the same armies, table and dice for both:
8,000 games. In a trial of 40 games each they did play apart: 48% of the aggressive side's activations in round 3 are charges and 38% of the cautious
one's.

A matchup is told by four figures, each side's less the other's, read off the units before the first move: the share of the other army's points one
activation of every unit takes by shooting, and by charging; whose charges reach the other first; and the number of units. For each the games are
split into thirds, and the aggressive score less the cautious is set beside it. The matchup counts if that differs by 5 points or more between the
upper and lower third with z of 3 or more, on any of the four. If one does, the rule is chosen on seeds 20001 to 22000 alone and judged on 22001 to
24000, then on the units kept back. If none does, playing by the matchup is not worth building on these weights.

**Change.** None to play: weights that main has. The build adds the drawn armies and tells the four figures (`f99caddb`, on main at `c31ed5b9`).

**Played.** Each way of playing against Hard as it is, the two sides' armies drawn apart, and the same armies, table and dice for both ways.

| Measured | Code | Seeds | Games | Gain | z | Cells |
| --- | --- | --- | ---: | --- | ---: | --- |
| Cautious against Hard, drawn armies | f99caddb | 20001..24000 | 3,920 | -1.6 ±1.4 | -2.16 | `matchup/cautious` |
| Aggressive against Hard, drawn armies | f99caddb | 20001..24000 | 3,913 | -4.9 ±1.4 | -6.81 | `matchup/aggressive` |
| Aggressive less cautious | f99caddb | 20001..24000 | 3,847 | -3.3 ±1.7 | -3.77 | `matchup/aggressive --minus matchup/cautious` |

80 and 87 games ran into a time limit and are left out.

Aggressive less cautious over the 3,847 games clean in both, in the third of them where the side has least of a figure beside the other side, and in the third where it has most:

| Figure, its own less the other's | Least | Most | Most less least | z |
| --- | --- | --- | --- | ---: |
| What one activation of every unit takes by shooting | -3.7 ±3.1 | -2.0 ±2.9 | +1.7 ±4.2 | +0.77 |
| By charging | -3.4 ±3.0 | -3.3 ±3.1 | +0.0 ±4.3 | +0.02 |
| Whose charges reach the other first | -2.6 ±3.0 | -4.6 ±3.0 | -2.0 ±4.2 | -0.94 |
| Units | -3.5 ±3.0 | -2.0 ±3.0 | +1.4 ±4.2 | +0.67 |

**Verdict.** No. The better of the two ways to play does not change with the matchup on any of the four figures: none comes near 5 points with z of 3. Both lose to Hard's one set of weights, the
aggressive one by more, and it is the worse one in every third. So no rule was chosen and the units kept back were not played. Looked at afterwards and not asked before, by the side's own army alone and by the enemy's
alone, eight more splits: the largest is -5.0 ±4.2 (z -2.3) by how far its own units charge, and one that size among eight can well be luck. Not answered: ways to play that are other than bolder or more careful, and Grimdark Future.

**Checks.** The build plays main's games: Hard against Medium on seeds 3001 to 3008, 38 games in both and 0 differ in Age of Fantasy, 40 and 0 in Grimdark Future, against the same set-up on main at
`c31ed5b9` (not packed).

**To run it again.**

```bash
./scripts/ai-lab code f99caddb ../e34 && ./scripts/ai-lab build --worktree ../e34
./scripts/ai-lab run matchup/aggressive --a hard --b hard --weights Taken=0.15,Next=0.7,Approach=0.95 --armies drawn-fantasy:drawn-fantasy --seeds 20001..24000 --worktree ../e34
./scripts/ai-lab run matchup/cautious --a hard --b hard --weights Taken=0.7,Next=0.25,Approach=0.6,Shelter=0.5 --armies drawn-fantasy:drawn-fantasy --seeds 20001..24000 --worktree ../e34
```

## E35 · 2026-12-30 · How well the look-ahead knows what a side does next

**Asks.** From round 2 on Hard judges a plan by playing the rest of the game in rough, where both sides follow the same simple habits. E33 found those
habits wrong about the enemy's next step: where they said in rounds 2 to 4 that a unit would be charged four times in five or more (95% on average) it was 48% of the
time, and of 454 charges that came 240 had been told at under 20%. Overall they charge about as often as Hard does; it is the wrong moments. If the habits
answered as Hard does, would looking ahead be worth more?

First a measurement and no change to play. At every activation of a game of Hard against itself the habits are asked what the side to move does now,
many times over with their own luck, and the answer is set beside what Hard then did: which unit, what it does, and at which enemy or objective. Beside it is
written what the habits weigh each way by, so that other habits can be tried on the same positions without a game. The five Age of Fantasy armies against
themselves and drawn armies, 200 games each, seeds 26001 to 26040 and 27001 to 27200. How often is Hard's unit, and its whole move, the
one the habits would most often make, and what do they get wrong: the kind of action, the unit, or the target?

Then habits are fitted to Hard's moves on the first half of the seeds and judged on the second, by how likely they hold the move Hard made. If they
hold it clearly more likely there, in both kinds of game, they go into the rough play, and Hard with them plays Hard as it is: seeds 28001 to 28200, 1,000 games of the
five armies, and 1,000 of drawn armies, seeds 29001 to 30000. The bar is the log's; under 1 point in the two together it stops there.

Written when the 400 games had been read and before a game of the next part. In rounds 2 to 4 the habits' likeliest move is Hard's in 34% of 3,886 activations of the five armies and 35% of 4,034 of drawn ones, where
any choice at random makes it 22 and 20%. They are far too sure of it: where they told an enemy unit charged now at 97% it was in 43 and 49% of the
times. And they are wrong the same way in both kinds of game: in round 2 they charge 60% of the time where Hard does 42%, in round 4 14% where it does 36% (63 and 49, 18 and 35 with drawn
armies). They have an objective worth 17 points of damage in round 2 and 580 in round 4, and Hard's moves say about 70 and 115. Hard's move is hardly ever one the habits do not
know of (1%).

Weights fitted to the first half of the seeds (3,960 activations), to the same parts of a move that the habits weigh, hold Hard's move clearly more likely on the second half: -1.69
against -3.40 a move in log chance with the five armies and -1.75 against -3.41 with drawn ones, where the habits made less sure of themselves by the best amount get -2.14 and -2.19. They name Hard's move in
42 and 40% against 35 and 35%, and what they tell of a charge comes as often as told up to one in two, and less often than told above that. Letting each round have its own weights, or adding what the target could do next, adds
under 0.02. So they are played: `Alike` 1, where both sides of the rough play choose each thing as often as the weights say, and since that makes the rough play a more random one, `Alike` 2, the same
weights and twice as sure. Each on the seeds named above against Hard as it is, 1,000 games of the five armies and 1,000 of drawn ones; what is said there of the two together goes for each of them.

**Change.** `Alike`, off at every level: `1046f575`, on main at `c31ed5b9`. The 400 games it was fitted to and judged on are `0252abf3`'s, which writes down the habits' choices (traced, not packed).

**Played.** Hard with it against Hard without, the same five armies on both sides or two drawn ones.

| Measured | Code | Seeds | Games | Gain | z | Cells |
| --- | --- | --- | ---: | --- | ---: | --- |
| `Alike` 1, Hard, Age of Fantasy | 1046f575 | 28001..28200 | 988 | -2.4 ±2.9 | -1.61 | `guess/aof.alike1` |
| `Alike` 1, Hard, drawn armies of Age of Fantasy | 1046f575 | 29001..30000 | 964 | +0.7 ±2.9 | +0.50 | `guess/drawn.alike1` |
| `Alike` 1, the two together | 1046f575 | 28001..28200, 29001..30000 | 1,952 | -0.8 ±2.0 | -0.81 | `guess/aof.alike1 guess/drawn.alike1` |
| `Alike` 2, Hard, Age of Fantasy | 1046f575 | 28001..28200 | 985 | -0.5 ±2.9 | -0.35 | `guess/aof.alike2` |
| `Alike` 2, Hard, drawn armies of Age of Fantasy | 1046f575 | 29001..30000 | 967 | +1.5 ±2.8 | +1.04 | `guess/drawn.alike2` |
| `Alike` 2, the two together | 1046f575 | 28001..28200, 29001..30000 | 1,952 | +0.5 ±2.0 | +0.47 | `guess/aof.alike2 guess/drawn.alike2` |

12, 36, 15 and 33 games ran into a time limit and are left out.

**Verdict.** No gain, and it stops here: both are under the point that was asked for. The habits are a poor picture of what Hard does next, and a clearly better one, on seeds and armies it was not
fitted to, does not make Hard play better. So what looking ahead is worth does not hang on naming the next move right. One reason may be that every plan is played out against the same wrong enemy, so that what is
wrong falls on all of them alike; that was not tested. Being surer does no harm and may help (`Alike` 2 less 1: +1.7 ±2.8 and +1.5 ±2.6, neither clear of zero). Not played: Grimdark Future, `Alike` above 2,
weights fitted again to Hard as it plays with these.

**Checks.** With the setting off the build plays main's games: Hard against Medium on seeds 3001 to 3008, 38 games in both and 0 differ in Age of Fantasy, 39 and 0 in Grimdark Future, against the
same set-up on main at `c31ed5b9` (not packed).

**To run it again.**

```bash
./scripts/ai-lab code 1046f575 ../e35 && ./scripts/ai-lab build --worktree ../e35
./scripts/ai-lab run guess/aof.alike1 --a hard --b hard --weights Alike=1 --armies aof --seeds 28001..28200 --worktree ../e35
./scripts/ai-lab run guess/aof.alike2 --a hard --b hard --weights Alike=2 --armies aof --seeds 28001..28200 --worktree ../e35
./scripts/ai-lab run guess/drawn.alike1 --a hard --b hard --weights Alike=1 --armies drawn-fantasy:drawn-fantasy --seeds 29001..30000 --worktree ../e35
./scripts/ai-lab run guess/drawn.alike2 --a hard --b hard --weights Alike=2 --armies drawn-fantasy:drawn-fantasy --seeds 29001..30000 --worktree ../e35
```

## E36 · 2026-12-30 · Setting the board in round 1 for a charge back in round 2

**Asks.** From the owner: in round 1 the melee units still to act should set the board up, so that in round 2 one unit takes the charge and another
hits back. E33's answers were given in the same round, or at the start of the next only by the side's last unit, and nobody was placed for them. E31's
`Baits` did place units in round 1 (-1.4 ±2.0), but only the toughest could be in front, whether or not the other was the better one to hit back, and the
one that was to hit back was not kept out of the enemy's reach, where it is charged itself.

`SetsUp`: in round 1 a unit gains, in points, by what it adds to a set-up. In front stands one that an enemy can charge: a tank, which loses half or
less to that charge and less than the other would, or a cheap one, worth half of the enemy or less and less than the other. Behind it stands one that
can charge that enemy where it then is, takes half of it or more and hurts it more than the one in front would, and that no enemy can charge. It is worth
half of what the blow back does to the enemy less what the charge does to the one in front, and half of that again where the enemy has yet to come nearer. The
front goes first; the other gains only once it has.

The strength is picked by what it does and not by its score, `SetsUp` 1, 2 or 4 in 80 traced games each, seeds 30001 to 30016: the share of the sides
with a set-up standing as round 2 begins, with it and without. The same games say how often the enemy then charges the one in front, how often the one
behind is still there to hit back and does, and how often it had been spent on something else. Then Hard with it and with `Snaps` of E33, which makes the
charge back at once, plays Hard with neither: the five Age of Fantasy armies on seeds 31001 to 31200 and drawn armies on seeds 32001 to 33000, 1,000 games each. If the two
together gain 1 point or more it goes on to new seeds, to Grimdark Future and to each half alone. The bar is the log's.

Written when those traced games had been read and before any other. With `SetsUp` 1, 2 and 4 a set-up stands as round 2 begins in 15, 19 and 18% of 80 sides each, and in
4 to 5% of the sides without it, so the stronger ones do little more. Hard then mostly ends it itself. Of those 41, over
the three, the unit in front charged first in 18 and held or went elsewhere in 12, and the one behind went elsewhere in 2; the enemy charged the front in 9, and the one behind
charged back at once in 3 of these. The look-ahead does not know that the two belong together. So
`SetsUp` gets a second half: in round 2, while a set-up stands and the enemy it waits for has still to act, the one behind does not act and the one in front neither
leaves its place nor charges, unless one of them has a charge that takes half of its target or more; the others do as they like. The same seeds are looked at again with
it and `Snaps`, `SetsUp` 1 and 2, and 80 games of drawn armies on seeds 30101 to 30180, now with a count of what keeps the threes that could be a
set-up from being one: nobody reaches the front, the other does not reach that enemy, or it stands in reach itself. The least strength that does
about as much as the most is then played as said above.

Written when that second look had been read and before any other game. Hard still ends most of the set-ups by charging with one of the two, now where the charge takes half of its target; of 27 on the five
armies the enemy charged the front in 6, and of 27 on drawn ones in 4 before that. On the five armies a set-up stands in 15% of the sides, no more than before: 24% have no units with the right
roles (88% of the Dwarves' sides), in 36% no enemy reaches a front, in 11% the other could not answer and in 14% it stands in reach itself. On drawn armies 34% have one, against 9% without the rule. And
there the side that sets up is ahead in points left as rounds 2 and 3 begin (+14 ±13 and +20 ±33) and behind in objectives held (-0.2 ±0.3 and -0.3 ±0.4, and -0.5 ±0.4 as round 4 begins), with a score of 38% over 73 games: it seems to pay for the
trade with objectives, as E29's rule did. `SetsUp` 2 stands in no more sides that count (19%) and `SetsUp` 1 is kept.

So a third form is looked at on the same seeds, `SetsUp` 1 with `SetsUpAtMarkers`: only a front that stands at an objective counts, in both halves. The enemy then has a reason to charge it, and it costs
no objective. It is the one that is played for the score, on the seeds and with `Snaps` as said above, unless it stands in under 10% of the sides over both kinds of armies. In
that case the form before it is played.

Written when that had been read and before a game of the last part. With the front at an objective a set-up stands in 14% of 80 sides of the five armies and 20% of 80 of drawn ones, against 2% of the sides without
the rule, so this form is played. The first charge of round 2 is at the front in 11 of those 27, where it was in 11 of 39 without the condition, and the side that sets up is no longer
behind in objectives (-0.1 ±0.4 as round 4 begins with drawn armies).

**Change.** `SetsUp` and `SetsUpAtMarkers`, off at every level: `cbb97ba9`, on `7b37c2e8`.

**Played.** Hard with `SetsUp` 1, `SetsUpAtMarkers` and `Snaps` against Hard without, the same five armies on both sides or two drawn ones.

| Measured | Code | Seeds | Games | Gain | z | Cells |
| --- | --- | --- | ---: | --- | ---: | --- |
| Set-ups at an objective with `Snaps`, Hard, Age of Fantasy | cbb97ba9 | 31001..31200 | 975 | -2.8 ±2.9 | -1.91 | `setup/aof` |
| Set-ups at an objective with `Snaps`, Hard, drawn armies of Age of Fantasy | cbb97ba9 | 32001..33000 | 972 | -2.8 ±2.8 | -1.91 | `setup/drawn` |
| the two together | cbb97ba9 | 31001..31200, 32001..33000 | 1,947 | -2.8 ±2.0 | -2.71 | `setup/aof setup/drawn` |

25 and 28 games ran into a time limit and are left out.

**Verdict.** A loss, the same with the five armies and with drawn ones, and it goes no further. `Snaps` alone was worth -0.2 ±2.1 (E33), so the loss is most likely the set-up's own. Looked at afterwards: with the three armies
a set-up stood with in 12 to 31% of the traced sides (Chivalrous Kingdoms, Human Empire, Orcs) it is -5.8 ±3.9, and with the two that hardly ever have one (Dwarves, Shadow Stalkers) +1.5 ±4.6. The traced games say
what is against it: the enemy need not charge the unit put in front of it, and in 16 of 27 set-ups its first charge of round 2 was at another unit or none came; and two units of five are kept waiting for it. It is the third
rule for where units stand as the lines close that loses or gains nothing, after `Stages` (E29) and `Baits` (E31). Not played: Grimdark Future, each half alone, the look-ahead from round 1 with a
set-up among what it plays out.

**Checks.** With the settings off the build plays main's games: Hard against Medium on seeds 3001 to 3008, 38 games in both and 0 differ in Age of Fantasy, 40 and 0 in Grimdark Future, against the
same set-up on main at `c31ed5b9` (not packed).

**To run it again.**

```bash
./scripts/ai-lab code cbb97ba9 ../e36 && ./scripts/ai-lab build --worktree ../e36
./scripts/ai-lab run setup/aof --a hard --b hard --weights SetsUp=1,SetsUpAtMarkers=true,Snaps=true --armies aof --seeds 31001..31200 --worktree ../e36
./scripts/ai-lab run setup/drawn --a hard --b hard --weights SetsUp=1,SetsUpAtMarkers=true,Snaps=true --armies drawn-fantasy:drawn-fantasy --seeds 32001..33000 --worktree ../e36
```

## E37 · 2026-12-30 · A base that is not round, measured to an objective as it is

**Asks.** The AI takes every base for a circle of its long side. The rules measure an objective's 3" from the real base, so a unit on ovals (cavalry, monsters, vehicles) with its side to an
objective is up to half an inch farther from it than the AI thinks, and since the AI stops at 2.9" it can stand beside an objective it takes itself to hold. It was seen in a recorded game and counted in 64
others, Hard against Hard in Age of Fantasy (five armies on seeds 35001 to 35008, drawn ones on 35001 to 35024): of 857 units the AI takes to be at an objective at a round's end 68 are not (8%), 58 of
996 objectives stand otherwise than it thinks, in 33 of the games, and the winner would be another in 6 had they counted. Dwarves have round bases only and none of it. The shots it plans are not
touched by it: all 46 looked at were fired. Is Hard better when it measures an objective as the rules do?

This is a fault and not a weight, so the log's bar is not asked of it. Written before any game with it: it is proposed when, in 80 recorded games of the five armies with one side measuring right
(seeds 35001 to 35016), that side has 1% or fewer of its units short of an objective beside the other side's 8% or so, and no row below has its whole interval under zero. What it gains is reported whatever it is. Played as Hard with `TrueBases` against Hard without, the same army on
both sides: in Age of Fantasy the four armies that have ovals on seeds 41001 to 41250 (1,000 games), and those four against each other, unlike pairs, on seeds 41001 to 41084 (1,008); in Grimdark Future
the four that have them on seeds 41001 to 41250 (1,000). The same at Medium in Age of Fantasy, seeds 42001 to 42500 (2,000). An army on round bases only plays the same games with it as
without, which is checked on Dwarves and not played for the score, so over all five armies of a game the gain is four fifths of these rows.

**Change.** `TrueBases`, off by default: `24c8ea5c`, on main at `f76f6068`. A base that is not round keeps its outline, the distance to an objective is measured to that as the model faces (no move turns a
model), and the places weighed about an objective are as far off as the outline allows. The rough play of the look-ahead still takes a unit for a disc once it has moved, and shooting ranges are measured as before.

**Played.** Hard, and Medium in Age of Fantasy, with `TrueBases` against the same level without. The armies named in the *Asks*, the same one on both sides but in the cell of unlike pairs.

| Measured | Code | Seeds | Games | Gain | z | Cells |
| --- | --- | --- | ---: | --- | ---: | --- |
| Hard, Age of Fantasy | 24c8ea5c | 41001..41250 | 975 | +3.3 ±2.8 | +2.26 | `ovals/aof` |
| Medium, Age of Fantasy | 24c8ea5c | 42001..42500 | 1,948 | +4.0 ±2.1 | +3.78 | `ovals/aof.medium` |
| Hard, unlike armies, Age of Fantasy | 24c8ea5c | 41001..41084 | 973 | +4.6 ±3.2 | +2.82 | `ovals/cross` |
| Hard, Grimdark Future | 24c8ea5c | 41001..41250 | 996 | +1.8 ±2.9 | +1.21 | `ovals/gf` |

25, 52, 35 and 4 games ran into a time limit and are left out.

**Verdict.** It is fixed and it gains: about 4 points in Age of Fantasy with the armies that have ovals, and no loss in Grimdark Future, where the gain is not told from nothing. In the 80 recorded games the side
that measures right had 6 of 534 units short of an objective (1.1%) and the other 57 of 560 (10.2%). That is a unit over the 1% asked for: four of the six were charging or passing and not going for the
objective, one lost its nearest models after it had arrived, and one lost a model to dangerous ground on the way and ended 0.07" short. No row has its whole interval under zero. Proposed for main without the
switch. Earlier Age of Fantasy entries were played with the fault on both sides.

**Checks.** With the switch off the build plays main's games, Hard against Medium on seeds 3001 to 3008: `ai-lab same ovalsoff/aof.hard.v.medium mainnow4/aof.hard.v.medium`, 38 games in both and 0 differ, and
the same in Grimdark Future, 40 and 0 (not packed). Dwarves, on round bases only, play the same 8 games with it on and off (`ovalstry/dwarves`, not packed).

**To run it again.**

```bash
./scripts/ai-lab code 24c8ea5c ../e37 && ./scripts/ai-lab build --worktree ../e37
./scripts/ai-lab run ovals/aof --a hard --b hard --weights TrueBases=true --armies chivalrous-kingdoms:chivalrous-kingdoms,human-empire:human-empire,orcs:orcs,shadow-stalkers:shadow-stalkers --seeds 41001..41250 --worktree ../e37
./scripts/ai-lab run ovals/aof.medium --a medium --b medium --weights TrueBases=true --armies chivalrous-kingdoms:chivalrous-kingdoms,human-empire:human-empire,orcs:orcs,shadow-stalkers:shadow-stalkers --seeds 42001..42500 --worktree ../e37
./scripts/ai-lab run ovals/cross --a hard --b hard --weights TrueBases=true --armies chivalrous-kingdoms:human-empire,chivalrous-kingdoms:orcs,chivalrous-kingdoms:shadow-stalkers,human-empire:chivalrous-kingdoms,human-empire:orcs,human-empire:shadow-stalkers,orcs:chivalrous-kingdoms,orcs:human-empire,orcs:shadow-stalkers,shadow-stalkers:chivalrous-kingdoms,shadow-stalkers:human-empire,shadow-stalkers:orcs --seeds 41001..41084 --worktree ../e37
./scripts/ai-lab run ovals/gf --a hard --b hard --weights TrueBases=true --armies battle-brothers:battle-brothers,dark-elf-raiders:dark-elf-raiders,orc-marauders:orc-marauders,robot-legions:robot-legions --seeds 41001..41250 --worktree ../e37
```

## E38 · 2026-12-30 · Units set down where they can get to an objective, guns that wait, and a tank that goes for the objectives

**Asks.** Four rules from a player of the game who watched recorded games of Hard against itself in Age of Fantasy: the dearest unit was set down where it was near nothing, the
Steam Tank kept off the objectives it could have sat on, and it acted before the enemy had come into its range. Counted in 80 recorded games (five armies on seeds 35001 to 35016, not packed):

- 389 of 544 units (72%) were set down for an objective beyond the table's middle line. An objective counts as taken once it has units of the side nearest to it, and a unit set down for one that far is
  nearer to another, so it stays free and the next is sent there too. 44% of those units started more than 16" from every objective, and 1% of the others.
- The Steam Tank lost 8% of its points a game, less than any other unit but the Reapers (8%), and stood at an objective at 59% of the round ends on the side that measures real bases
  (E37) and at 30% on the side that does not. This line first said 27% for both together, from the distance to the middle of its base, which is too strict for a base of 4.7" by 3.6".
- In round 1 it had no enemy in reach when it acted for 21 of 32 tanks (16 games, one on each side), and had one by the round's end for 20 of the 21. Hard does not look ahead in round 1, and `Patience` (E21) asked only what a plan would
  still be worth with the enemy where it stood.

The rules, each on its own switch:

- `Reaches`: a unit is set down where it is soonest at all the objectives, each counting for half as much for every full move it is away and for less with its own units near. Difficult ground costs 8"
  and not 25". A unit that lasts (`Lasting`: the average attack of the enemy's units takes a fifth of it or less) goes where the most objectives are and does not mind an enemy that reaches it.
- `DearestFirst`: the dearest unit is set down first, not last.
- `Waits`: what a unit's shooting would gain by going after the enemy's units still to act, each taken to come a full move nearer, is taken off its claim to go first, in the rounds without the look-ahead.
- `Firm`: an objective is worth more to a unit that lasts.

On the 80 boards, set down once more against the units the other side had set down there, `Reaches` leaves 8% of the units unable to get to any objective in one move against 17% without it, and with
`DearestFirst` 10%; the dearest unit then starts 8" from the nearest on average against 14".

Hard with the rules against Hard without, like armies, Age of Fantasy, both sides measuring objectives as they are (E37), against the log's bar: 2 points or more with z of 2 or more. `Reaches` alone and
`Reaches` with `DearestFirst` play 2,000 games each, five armies on seeds 43001 to 43400. `Waits` and `Firm` play 800 games each with the two armies they can matter to, Human Empire and Dwarves, on seeds 44001
to 44400, at a strength picked by what the units do in recorded games and not by the score. What clears goes on to Grimdark Future, unlike armies and another opponent.

Added before the score of any cell was read. The strengths, from recorded games on 17 seeds for each of the two armies (36100 to 36116, one of them counted twice, not packed), the side with the rule beside the same side without it: `Waits` 1 leaves the Steam
Tank with nothing in reach as it acts in round 1 in 17% of games against 39%, and `Waits` 3 does no more, so 1 is played. `Firm` 0.5, 1, 2 and 4 have it at an objective at 54, 62, 67 and 65% of the round ends
against 49%, so 2 is played. `Firm` 2 also sends it early, with nothing in reach in 72% of the first rounds, against what `Waits` is for, so the two together play 800 games as well, on the same seeds. The other unit that
lasts, the Steam-Suits, hardly changes with `Firm` (36% against 31%).

Added when three of the five cells were in: `Reaches` with `DearestFirst` clears the bar in Age of Fantasy between like armies, +2.7 ±1.9, one row of three. It goes on, before any further score is read, on seeds nobody has
looked at: 2,000 games in Grimdark Future between like armies (seeds 45001 to 45400), 2,000 in Age of Fantasy between the twenty pairs of unlike armies (seeds 45001 to 45100), and 1,000 against Medium in Age of Fantasy, held up
against 1,000 of Hard without it against Medium on the same seeds (45001 to 45200). It is proposed for main when it gains 2 points or more with z of 2 or more in Grimdark Future too and the other two lean forward.

**Change.** `Reaches`, `DearestFirst`, `Waits` and `Firm`, off at every level: `2e36095e`, on `24c8ea5c` with `TrueBases` on for every level, as #218 proposes it for main.

**Played.** Hard with the rules against Hard without, but for the two rows against Medium. The same army on both sides but in the row of unlike armies.

| Measured | Code | Seeds | Games | Gain | z | Cells |
| --- | --- | --- | ---: | --- | ---: | --- |
| `Reaches`, Hard, Age of Fantasy | 2e36095e | 43001..43400 | 1,987 | +1.2 ±2.0 | +1.19 | `place/aof.reaches` |
| `Reaches` and `DearestFirst`, Hard, Age of Fantasy | 2e36095e | 43001..43400 | 1,971 | +2.7 ±1.9 | +2.76 | `place/aof.reaches.dearest` |
| the second less the first | 2e36095e | 43001..43400 | 1,960 | +1.3 ±2.2 | +1.13 | `place/aof.reaches.dearest --minus place/aof.reaches` |
| `Reaches` and `DearestFirst`, Hard, Grimdark Future | 2e36095e | 45001..45400 | 1,997 | +1.7 ±2.1 | +1.57 | `place/gf.reaches.dearest` |
| `Reaches` and `DearestFirst`, Hard, unlike armies, Age of Fantasy | 2e36095e | 45001..45100 | 1,958 | +1.9 ±2.6 | +1.38 | `place/aof.cross.reaches.dearest` |
| `Reaches` and `DearestFirst`, Hard against Medium, Age of Fantasy | 2e36095e | 45001..45200 | 987 | +5.2 ±2.7 | +3.71 | `place/aof.v.medium.reaches.dearest` |
| Hard against Medium, Age of Fantasy | 2e36095e | 45001..45200 | 985 | +0.6 ±3.0 | +0.39 | `place/aof.v.medium` |
| the first of these two less the second | 2e36095e | 45001..45200 | 974 | +4.7 ±3.5 | +2.58 | `place/aof.v.medium.reaches.dearest --minus place/aof.v.medium` |
| `Reaches` and `DearestFirst`, the two on new seeds against its twin | 2e36095e | 45001..45400 | 3,955 | +1.8 ±1.8 | +1.96 | `place/gf.reaches.dearest place/aof.cross.reaches.dearest` |
| `Waits` 1, Hard, Human Empire and Dwarves | 2e36095e | 44001..44400 | 800 | -3.2 ±3.1 | -2.04 | `place/aof.waits` |
| `Firm` 2, Hard, Human Empire and Dwarves | 2e36095e | 44001..44400 | 800 | -1.1 ±3.0 | -0.74 | `place/aof.firm` |
| `Waits` 1 and `Firm` 2, Hard, Human Empire and Dwarves | 2e36095e | 44001..44400 | 800 | -0.9 ±3.0 | -0.57 | `place/aof.waits.firm` |

Games that ran into a time limit are left out: 13, 29, 3, 42, 13 and 15 of the cells of `Reaches`, in the order of the table, and none of the others.

**Verdict.** Setting units down by what they can get to, the dearest first, does not pass what was asked of it. It gains in Age of Fantasy (+2.7 ±1.9 between like armies, and Hard scores 4.7 ±3.5 more against Medium with it), and in
Grimdark Future +1.7 ±2.1 is short of the 2 points with z of 2 that were asked for. Every row leans forward and none shows a loss, and the two cells on new seeds together stand at the edge of it (z 1.96). `Reaches` alone is not
told from nothing, nor is what the dearest going first adds to it. `Waits` loses, barely: the tank and the riflemen act with more in reach and take out no more over the game. `Firm` puts the Steam Tank at
an objective more often and gains nothing, alone or with `Waits`. Why neither pays is not shown. Not tried: `DearestFirst` alone, standing in the way to an objective, `Reaches` at Medium.

**Checks.** With the four off the build plays the games of #218's branch, Hard against itself on seeds 35001 to 35008: 40 games in both and 0 differ in Age of Fantasy, 40 and 0 in Grimdark Future (not packed).

Added 2026-12-31: `Reaches` with `DearestFirst` went onto main for Hard only, as #221 after #218, though it missed the bar: no row shows a loss, and it mends a fault that shows in the games. #221 has the two as
one switch, `Reaches`. Hard against Medium on seeds 45001 to 45008, with it and without, it plays the games of `2e36095e` in Grimdark Future (80 games, 0 differ) and all but 3 of 78 in Age of Fantasy, each of Shadow Stalkers.
The cause is not the rule: `TrueBases` left a unit that comes in from Ambush measured as a circle (`Force.Waiting`), in E37's cells and in these, and #218 measures it as it is. With that line alike, 76 games and 0 differ (none of these packed).

**To run it again.**

```bash
./scripts/ai-lab code 2e36095e ../e38 && ./scripts/ai-lab build --worktree ../e38
./scripts/ai-lab run place/aof.cross.reaches.dearest --a hard --b hard --weights Reaches=true,DearestFirst=true --armies aof-cross --seeds 45001..45100 --worktree ../e38
./scripts/ai-lab run place/aof.firm --a hard --b hard --weights Firm=2 --armies human-empire:human-empire,dwarves:dwarves --seeds 44001..44400 --worktree ../e38
./scripts/ai-lab run place/aof.reaches --a hard --b hard --weights Reaches=true --armies aof --seeds 43001..43400 --worktree ../e38
./scripts/ai-lab run place/aof.reaches.dearest --a hard --b hard --weights Reaches=true,DearestFirst=true --armies aof --seeds 43001..43400 --worktree ../e38
./scripts/ai-lab run place/aof.v.medium --a hard --b medium --armies aof --seeds 45001..45200 --worktree ../e38
./scripts/ai-lab run place/aof.v.medium.reaches.dearest --a hard --b medium --weights Reaches=true,DearestFirst=true --armies aof --seeds 45001..45200 --worktree ../e38
./scripts/ai-lab run place/aof.waits --a hard --b hard --weights Waits=1 --armies human-empire:human-empire,dwarves:dwarves --seeds 44001..44400 --worktree ../e38
./scripts/ai-lab run place/aof.waits.firm --a hard --b hard --weights Waits=1,Firm=2 --armies human-empire:human-empire,dwarves:dwarves --seeds 44001..44400 --worktree ../e38
./scripts/ai-lab run place/gf.reaches.dearest --a hard --b hard --weights Reaches=true,DearestFirst=true --armies mirror --seeds 45001..45400 --worktree ../e38
```

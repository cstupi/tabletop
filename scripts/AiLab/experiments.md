# AI experiments

What has been tried on the computer opponent (`ai/`), on which code, and what it scored. The method and the commands are in `AGENTS.md`
beside this file. The games are in `games/`, and the code of each build is on main or in `code/`.

- An entry is one experiment, and it stays whether or not it found anything. Entries are added at the end and never rewritten: when a
  later result changes an earlier one, the later entry says so. Only *The code* and *Where things stand* are kept current.
- Every row of a table is what `./scripts/ai-lab row` printed, and its last column makes it again:
  `./scripts/ai-lab row "Hard" retune2/hard.clear`. `./scripts/ai-lab verify` checks every row against the games. A figure in the text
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

Every weight and switch an experiment added is off at its default, and each build was checked to play main's games with them off
(the *Checks* of its entry).

## Where things stand

As of E25, 2026-12-28. Main has the three weights since #195: it plays what the entries call *retuned*, and *as shipped* in them
is main before that, `3bc15147`.

- **The three weights gain in Grimdark Future, and are on main.** Medium with them scores +4.8 ±1.6 against Medium as shipped over
  3,200 games on three ranges of seeds (E15), +5.8 ±3.4 between unlike armies, and Hard +8.0 ±3.5 (E16). Against level first and
  against each other the retuned levels move up by 4 to 5.5 points (E17). In Age of Fantasy Medium gains +1.6 ±1.7 and Hard
  -0.9 ±2.2: nothing that clears the bar, and no loss (E16, E17). Merged as #195.
- **As shipped, Hard did not beat Medium in Grimdark Future:** +0.1 ±3.8 over 600 games. Retuned it does, +5.6 ±3.7 (E17).
- **Open: `Patience`,** activating first the unit that loses most by waiting. It beats its twin in Grimdark Future (+3.4 ±1.5 at Medium
  over 4,000 games) and not in Age of Fantasy (-1.7 ±2.0), and against other opponents no gain is shown (E22). Not proposed.
- **Open: `Marker` lower again,** at 40/58/85/142: +1.5 ±1.6 more than the three weights, both against Medium as shipped on the same
  2,000 games (E15). Main has the three weights now, so `--weights Marker=40/58/85/142` against Medium on main measures it directly.
- **The look-ahead's first round.** On the shipped weights, looking ahead from round 1 gains +2.8 ±1.9 (E12). With the three weights in,
  it gains +0.0 ±1.9 (E15). `LooksFrom` stays 2.
- **Which unit activates matters:** a random one costs about 6 points (E19).
- **Closed, nothing found:** `Relief` (E02, E10), `Maims` (E07, E10), shorter or graded plays in the look-ahead (E06, E11), `Instinct`
  (E12), `ActNow` (E20), `StrikesWhole` (E18), `SeatsAll` and `KeepsUnit` (E19), the screen's five further weights (E04, E13),
  `Approach` above 0.9 and `BadGround` below 4 (E14).
- **Luck.** 600 games tell a score to about ±3.7 points, 1,000 to ±2.9 and 2,000 to ±2.1 (E01, E09). Like players have scored 46.4% over
  200 seeds (E09): compare on the same seeds.
- **No control on main as it is.** Like players have not been played on main's code since #195: an experiment there plays its own.
- **The log is checked from a clone.** Its games and each build's code are in the repository. `ai-lab verify` makes every row again,
  and the code named for each cell plays that cell's games: none of 3,365 played again differed (E24).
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

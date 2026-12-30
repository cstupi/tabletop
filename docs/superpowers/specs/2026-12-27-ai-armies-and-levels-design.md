# AI armies, play styles and Hard

Extends `2026-12-26-ai-opponent-design.md`; where the two disagree this one holds. Lines marked *(call)* are the author's.

## Intent

Owner: *"expand it to have a few more armies and up its difficulty for medium, add a hard with a much harder difficulty. Have it pick the army
at random and it can be any playstyle like aggressive, fast, ambush, slower"*. Games against the AI differ from one another, and a good player is tested.

## Goals

- Five armies, each exactly 1,000 points of Grimdark Future 3.6, each with a style:

| Style | Army | Plays |
| --- | --- | --- |
| Balanced | Battle Brothers | the starting weights |
| Aggressive | Orc Marauders | closes in and charges, minds losses less |
| Fast | Dark Elf Raiders | goes for markers, avoids fights it would lose |
| Ambush | Alien Hives | holds units in Ambush, brings them in on markers and weak units |
| Slow | Robot Legions | advances together, shoots, holds ground |

- The army is drawn at random when the AI is added, and stays when its level is changed. Its row shows army, style and points *(call)*.
- **Easy** plays as strongly as before.
- **Medium** (was Normal) is stronger than the Normal it replaces, and **Hard** stronger than Medium. Measured with the same army on both sides, over
  all five of a game, a draw as half: in Grimdark Future Medium beats the old Normal 59% and Hard beats it 63%; in Age of Fantasy 56% and 62%, and Hard
  scores 54% against Medium. The first aims, 65% and 75%, are not reached: between equal armies the dice settle most games.
- The AI weighs the rules of any army a player brings, and no unit of either side ends a move split in two.
- 10 seconds an activation stays the limit, on every level.

- The AI also plays Age of Fantasy 3.6, with five armies of its own, each exactly 750 points (owner: *"Fantasy is 750 pts"*; the game runs on 75% of Grimdark
  Future's points) within the rulebook's Force Organisation at that size: up to 5 units, none over 262 points (owner:
  *"add fantasy ai as well"*): Human Empire (Balanced), Orcs (Aggressive), Chivalrous Kingdoms (Fast), Shadow Stalkers (Ambush) and Dwarves (Slow)
  *(call)*. A lobby moved from one game to the other keeps the AI, with an army of the new game.

- Each faction also has a large army, 2,000 points in Grimdark Future and 1,500 in Age of Fantasy, under the same name and style (#211; owner: *"can we build out
  2k for gdf and 1.5k in aof"*), within the rulebooks' Force Organisation at those sizes: up to 10 units, 4 Heroes, 3 copies of a unit, 100 models or Tough, no unit
  over 35%. The small armies are as they were. The creator picks the size when adding the AI ("Hard · 2,000 pts") and may
  change it until play starts (owner's choice); the small size comes first. It stays large when the lobby moves to the other game. Once the AI has brought its army, while
  deployment waits, another size is Remove and Add AI.
  A Hero joins a unit only for an aura that unit wants; otherwise the points go to another unit or a better one (owner: *"if we attach hero to armies it needs to provide
  something other than toughness + attacks"*). One army has one: the Orc Marauders' Orc Leader, Gun Master to ten Orc Warriors.
  Medium against Medium, 40 games a pairing (800 in all), a draw as half: Robot Legions 66% (owner: *"keep robot legions strong"*), Battle Brothers 61%, Dark Elf Raiders
  47%, Orc Marauders 39% and Alien Hives 37%; Orcs 62%, Chivalrous Kingdoms 53%, Dwarves 51%, Shadow Stalkers 45% and Human Empire 40%. Alien Hives and Human Empire
  lose to all four others; a Hero with a Regeneration aura did not change that.

## Non-goals

A player choosing the AI's army or style, sizes other than these two, 3.5.1, team games.

## Anti-goals

Those of the first design. No level gets better dice, more points or anything a player's client is not told. `Tabletop.Ai` still references `libs/` only.

## Approaches

1. **Preferences only:** Hard is another set of weights. Cheap; never sees the reply coming.
2. **Look ahead:** Hard takes its best few activations, estimates the enemy's strongest replies and its own follow-up, and picks what holds up best. More to build and more time per activation.
3. **A handicap:** more points or better dice. Unfair rather than smarter, and spoils testing a list.

**Picked: 2** (owner approved), for Medium and Hard, with 1 for the styles.

## Design

- The look-ahead plays the rest of the game in rough, many times for each of the best plans, with dice of its own that every plan meets alike. Medium
  begins with 12 plans and 6 plays each, Hard with 60 and 40. It starts in round 2: in round 1 the rough game told too little, and the plain ranking scored better.
- A charge on Medium and Hard brings every model it can into the fight, not only the first.
- Every rule of the books that changes an attack, a defence, morale or movement is in the estimate. Each unit's rules are read once, as the game
  begins. Spells, marks and buffs laid on other units, once-a-game feats, moves after fighting and second activations are played by the server and
  not foreseen by the AI.
- A style is a set of changes to `Weights`, applied the same at every level.
- The random draw is the host's, at Add AI. The army is stored with the seat as now; the style is found from the army.
- `ambush`: before deployment the AI sets aside the units its style keeps back, and answers the arrival question by weighing places.
- An existing game's `normal` seat plays on as Medium.

## How we know it works

The scores above on seeds the weights were not chosen on; games with random book rules on every unit, and players' own armies; every army on every level ends its games with no refused answer and no fallback; no
activation over 10 seconds (the limit ends the look-ahead, and the best plan so far is played); no style army loses to all the others; one whole game in Godot and one in the browser.

## Left to the builder

The lists themselves, the weights, how many activations and replies are looked at, and the wire form of the offer.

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
- **Medium** (was Normal) beats the Normal it replaces in at least 65 of 100 games with Battle Brothers on both sides.
- **Hard** beats Medium in at least 75 of 100 on the same terms.
- 10 seconds an activation stays the limit, on every level.

## Non-goals

A player choosing the AI's army or style, other points sizes, Age of Fantasy, 3.5.1, team games.

## Anti-goals

Those of the first design. No level gets better dice, more points or anything a player's client is not told. `Tabletop.Ai` still references `libs/` only.

## Approaches

1. **Preferences only:** Hard is another set of weights. Cheap; never sees the reply coming.
2. **Look ahead:** Hard takes its best few activations, estimates the enemy's strongest replies and its own follow-up, and picks what holds up best. More to build and more time per activation.
3. **A handicap:** more points or better dice. Unfair rather than smarter, and spoils testing a list.

**Picked: 2** (owner approved), with 1 for Medium and the styles.

## Design

- Averages, not dice: the look-ahead works on copies of the AI's own `Battle`, with expected wounds removed and units moved.
- A style is a set of changes to `Weights`, applied the same at every level.
- The random draw is the host's, at Add AI. The army is stored with the seat as now; the style is found from the army.
- `ambush`: before deployment the AI sets aside the units its style keeps back, and answers the arrival question by weighing places.
- An existing game's `normal` seat plays on as Medium.

## How we know it works

The two scores above on seeds the weights were not chosen on; every army on every level ends its games with no refused answer and no fallback; no
activation over 10 seconds; no style army loses to all the others; one whole game in Godot and one in the browser.

## Left to the builder

The lists themselves, the weights, how many activations and replies are looked at, and the wire form of the offer.

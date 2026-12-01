---
name: age-of-fantasy-rules
description: Use when deciding whether an Age of Fantasy (One Page Rules) game state, move, shot, charge, morale result, deployment or terrain setup is legal or correctly resolved; when checking an engine sequence, property or test against the rulebook; or when a doc or answer needs an Age of Fantasy rulebook page cited.
---

# Age of Fantasy rules (v3.6.1)

The full rulebook text of Age of Fantasy v3.6.1, one file per printed page, zero-padded: `v3.6.1/pages/p01.md` … `v3.6.1/pages/p74.md` (PDF page = printed page, so `v3.6.1/pages/p13.md` is "AoF p.13", the form the docs cite). Image-only content is transcribed into the same files: deployment diagrams pp.21–23, mission cards pp.71–74 (their rules pp.69–70). Source `AoF - Advanced Rulebook v3.6.1`. The page numbers match `grimdark-future-rules/v3.6.1/pages/` from p.4 to p.74, except p.50 (Siege Battles here, Boarding Actions in Grimdark Future).

## Answering a rules question

0. Which game: the game's `game_rules` — `age-of-fantasy-3.6` is this book. Grimdark Future games use `grimdark-future-rules`. When the question names no game, answer for both when they differ.
1. Locate: the index below, or `grep -rn -i '<term>' .claude/skills/licensed/skills/age-of-fantasy-rules/v3.6.1/pages/`. Grep for the rule's own words too ("within 6\"", "Shaken", "roll-off"), not only its name.
2. Read the whole page, and the page either side when a section continues. Examples and notes on a page change the rule they follow.
3. Apply precedence (p.13): a special rule beats the standard rule; multiple instances of the same rule don't stack unless it has (X) or says so; simultaneous rules affecting one player are ordered by that player, affecting several by roll-off.
4. Check scope. Pages 4–15 are the core game and always apply; pages 16–68 are optional modules that apply only if the game uses them; pages 69–74 are the mission cards. A verdict that rests on one of them names the module.
5. Answer with a verdict (legal / illegal / correct / wrong, or the resolved number), the page, and the quoted sentence(s) it rests on. When the book is silent or ambiguous, say so and quote the nearest text. p.4's "most important rule" (players decide; roll-off on disagreement) is the book's answer for a real gap. It is not a verdict.

A unit's own special rules that are not in the reference on pp.13–15 come from its army book (the Army Forge snapshot), not from this book. In this repo, authored rule text is in `server/rules/opr/Content/age-of-fantasy-3.6/` (`ruleText`), and the engine's sequences are in `server/rules/opr/` and `docs/design/interpreter/opr-sequences.md`. When checking the engine, compare against the page, not against those.

Transport is not in this book; the engine plays GF p.15 (rules-diff spec, ruling 1).

## Page index

| Pages | Section |
|---|---|
| 4–12 | Core game: rules, units, battlefield and missions, actions, shooting, melee and morale (4–10), terrain placement (11), terrain types (12) |
| 13–15 | Special rules: priority & stacking, Command Groups, the special rules reference |
| 16 | Pre-made rule packs |
| 17 | Fast-Play |
| 18–20 | Advanced actions: extra actions (18), action boosting (19), hero & monster feats (20) |
| 21–23 | Deployment styles (diagrams) |
| 24–28 | Advanced missions: extra missions (24–26), side missions (27–28) |
| 29–33 | Advanced terrain: placement (29), generators (30–31), army terrain (32), solid buildings (33) |
| 34–37 | Advanced casting: winds of power (34), living spells (35), magic items (36–37) |
| 38–41 | Battlefield effects: special conditions (38), terrain & objective effects (39), random events (40–41) |
| 42–43 | Command Points, stratagems |
| 44–45 | Twists & Gambits |
| 46 | Fog of War |
| 47 | Unit Psychology |
| 48 | Brutal Damage |
| 49 | Political Intrigue |
| 50 | Siege Battles |
| 51 | Meat Grinder Battles |
| 52 | Multiplayer: free-for-all, king of the hill, team games |
| 53 | Kitchen table games |
| 54 | Small scales & multi-basing |
| 55–58 | Tournament guidelines (55–57); line of sight rules and variants: top-down, hybrid true, volumetric (58) |
| 59–60 | Solo & co-op (AI decision trees) |
| 61–62 | Horde Mode |
| 63–68 | Campaign rules (army sheet 68) |
| 69–74 | Mission cards: rules (69–70), the cards (71–74) |

### Special rules (pp.13–15)

- p.13: Command Groups (Sergeant, Musician, Banner), Ambush, AP(X), Artillery, Assault, Bane, Blast(X), Brace(X), Caster(X)
- p.14: Counter, Cumbersome, Deadly(X), Fast, Fear(X), Fearless, Flying, Furious, Hero, Immobile, Impact(X), Indirect, Limited, Parry(X)
- p.15: Regeneration, Relentless, Reliable, Rending, Scout, Shred, Slow, Spell Amplifier, Stealth, Strider, Surge, Takedown, Thrust, Tough(X), Unstoppable

## Mistakes to avoid

- Answering from memory of other OPR games (Grimdark Future, 40k). Only these pages count. Grimdark Future has Aircraft and Transport(X); this book has Brace(X), Parry(X) and Command Groups.
- Reading the rule without its example. The examples settle edge cases (Blast vs model count p.13, Brace p.13, Furious/Relentless p.14).
- Treating an optional module (Advanced Actions, Command Points, Unit Psychology…) as a core rule, or treating a core rule as optional.
- Paraphrasing. Quote the sentence. Paraphrase is how invented mechanics enter the code.
- Measuring off a diagram on pp.21–23 at a size other than the drawn one without saying so. The labels are inches on the drawn table.

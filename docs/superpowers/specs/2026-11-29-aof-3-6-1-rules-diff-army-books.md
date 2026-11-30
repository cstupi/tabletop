# Age of Fantasy 3.6.1: the army books

The army-book half of `2026-11-29-aof-3-6-1-rules-diff.md`. Printed text is the authority: every quote is the AoF dump's
(`.superpowers/armyforge/age-of-fantasy/3.6/books/*.json`, `specialRules[].description` and `spells[].effect`), and every
`ruleText` is that text byte for byte. Counts are of the committed AoF content at `6dd3ff55`: 37 core entries, 253 hand
entries, 119 generated entries (62 played, 57 text-only), 1 relic entry, 189 spells (169 played, 20 text-only).

## The hand part becomes AoF's own

`Content/age-of-fantasy-3.6/army-rules.part.json` holds only names an AoF book describes or carries, each with that
book's text. `ArmyRulesAof36Tests` (`tests/Tabletop.ArmyBooks.Tests`, over the AoF dump, skipped without it) holds both
halves, as `ArmyRules36Tests` does for GF 3.6: every hand entry's text matches an AoF book's (or `common-rules.json`),
and no hand entry names a rule no AoF book uses.

- **Moved to core** (5): Sergeant, Musician, Banner, Brace, Parry (main spec S1–S3).
- **Removed** (68 names no AoF book describes or carries; the ones marked → are carried to an AoF name in E):
  Ambush Beacon, Ambushing Piercing Shot, Anti-Cover →, Anti-Cover Aura, Anti-Cover when Shooting, Anti-Cover when
  Shooting Aura, Anti-Regen →, Bad Shot, Bane in Melee Buff, Battleborn, Bloodborn, Clan Warrior, Counter in Melee Buff,
  Darkborn, Dash, Defensive Growth, Devout, Enhanced Bloodborn, Enhanced Clan Warrior, Enhanced Darkborn, Enhanced
  Devout, Enhanced Guardian →, Enhanced Guerrilla, Enhanced Hive Bond, Enhanced Infected, Enhanced Knightborn, Enhanced
  Machine-Fog, Enhanced Rapid Blink →, Enhanced Scrapper, Enhanced Self-Repair, Enhanced Targeting Visor, Enhanced
  Watchborn, Enhanced Wolfborn, Entrenched, Fanatic →, Grounded Evasion, Grounded Precision, Guardian, Guerrilla, Hive
  Bond, Honor Code, Increased Shooting Range Buff, Infected, Infiltrating Precision Strike, Inquisitorial Agent,
  Knightborn, Machine-Fog, Martial Prowess, Piercing Debuff, Piercing Growth, Piercing Shooting Mark, Precision Fighter
  →, Predator Shooter, Primeborn, Rapid Ambush, Rapid Blink →, Scrapper, Self-Destruct, Self-Repair, Shred in Melee,
  Shred when Shooting, Speed Buff, Takedown Shot, Targeting Visor, Thrust in Melee Buff, Unstoppable when Shooting,
  Watchborn, Wolfborn.
- **Kept word for word** (152): the hand entries whose AoF text is the GF 3.6 text.
- **Re-authored** (28): A–D below.
- **New** (55): the 40 text-only rules a unit carries and the 15 rules only a spell grants (Enhanced Angelic Blessing,
  Enhanced Bestial, Enhanced Buccaneer, Enhanced Cursed Undead, Enhanced Destroyer, Enhanced Empyrean Spirit, Enhanced
  Lucky, Enhanced Ossified, Enhanced Royal Legion, Enhanced Royal Warrior, Enhanced Vale Oath, Enhanced Vinci Tech,
  Enhanced Warden, Enhanced Wave-Step, Piercing Fighter): A, B, E–G below.
- A name AoF books describe but nothing carries or grants (Brutal, Violent, Piercing Warrior, Shrouded, Valiant, Warding,
  Vicious, Nimble, Quick, Extra Reach and their Enhanced forms) gets no entry: Army Forge lists them as the bases its
  faction names alias (`aliasedRuleId`).

The generator then writes 0 text-only rules: its 17 text-only wrappers (13 *Enhanced X Aura*, Enhanced Angelic Blessing
Buff, Enhanced Cursed Undead Buff, Grounded Protection Aura, Reckless Piercing Aura) play once their base does.

## A. "The closest valid target" — engine + data

AoF replaces GF's distance bands with the closest target on eight carried rules:

| Rule | AoF text | GF 3.6 text |
| --- | --- | --- |
| Ferocious, Lucky | *"When this model shoots/charges the closest valid target, unmodified result of 6 to hit deal 1 extra hit (only the original hit counts as a 6 for special rules)."* | *"… shoots/charges enemies over 9”/6” away, …"* |
| Buccaneer | *"When this model shoots the closest valid target, unmodified result of 6 to hit deal 1 extra hit …"* | (Brutal Gunner, not carried) |
| Havocbound | *"When this model shoots/charges the closest valid target, its weapons get AP(+1)."* | *"… enemies over 9”/6” away, its weapons get AP(+1)."* |
| Warbound, Destroyer | *"When this model shoots/charges the closest valid target, unmodified results of 1 to block hits from weapons deal 1 extra wound."* | *"… enemies over 9”/6” away, …"* |
| Versatile Warrior, Vinci Tech | *"When this unit is activated, pick one effect: until the end of the activation, when shooting/charging the closest valid target, all models with this rule in it either get AP(+1) on their weapons or get +1 to hit rolls."* | *"… when shooting/charging enemies over 9”/6” away, all models with this rule in it either get AP(+1) or get +1 to hit rolls."* |

Their Enhanced forms drop the limit: *"… always takes hits on unmodified hit results of 6 from Ferocious (instead of only
when shooting/charging the closest valid target)"* (Enhanced Ferocious, Lucky, Buccaneer, Havocbound, Warbound,
Destroyer, Vinci Tech). Instinctive (*"must immediately attack the closest valid target"*) is unchanged.

- Predicate `closest_target` (main spec → Grammar, ruling 3). In each row above it replaces the `range gt 9` /
  `range gt 6` condition; the shooting row keeps `attack_kind eq shooting`, the charging row `action_taken self eq Charge`
  and `attack_kind eq melee`. A strike back is no charge and gets nothing.
- `Interaction.ClosestTarget` is set by `GfAttack.AttackInteraction` from the attack's frame: `declare-targets` writes
  `closest_<target unit>` for each declared target that is among the closest of the unit's valid shooting targets (the
  union of `GfShooting.ValidTargets` over its groups), and `charge-target` writes it when the picked unit is among the
  closest of `GfMelee.ChargeTargets`. `GfTargets.Closest(state, unit, candidates)` returns every candidate within 0.01" of
  the least `Battlefield.UnitDistance`; `GrimdarkFutureRules.Closest` (Instinctive's single pick) stays.
- The keys are written, and the Asks' `Closest` sent (main spec → Client and viewer), only when a living model of the
  acting unit carries an entry with a `closest_target` condition (`PropertySet.Reads(ConditionKind)` over the unit's
  entries, grants included), so a Grimdark Future game's log is unchanged.
- A frame without the key (a log written before) reads false.

## B. "Haven't activated and moved" — engine + data

AoF replaces GF's *"when shot/charged from over 9”/6” away"* with standing still:

| Rule | AoF text |
| --- | --- |
| Guarded, Sturdy | *"If most models in this unit have this rule, as long as they haven't activated and moved during their activation this round, they get +1 to Defense rolls."* |
| Hold the Line | *"…, as long as they haven't activated and moved during their activation this round, they get +1 to Morale Test rolls."* |
| Screened, Changebound, Empyrean Spirit | *"…, as long as they haven't activated and moved during their activation round, enemy units shooting/charging them get -1 to hit rolls."* |
| Shadowborn, Wild Veil | *"…, as long as they haven't activated and moved during their activation this round, when they are targeted by an enemy unit for shooting/charging, the enemy unit gets -4”/-2” range to a min. of 6”."* |
| Ranged Shrouding / Melee Shrouding | the same for shooting, -4” / for charging, -2” |
| Versatile Defense | *"When a unit where most models have this rule is attacked, as long as they haven't activated and moved during their activation this round, pick one effect: the unit either gets +1 to Defense rolls, or enemy units get -1 to hit rolls against it. …"* |
| Angelic Blessing | *"When a unit where most models have this rule takes wounds, roll one die for each. If the wound was from a spell, then it is ignored on a 2+. If the wound was not from a spell, and the models haven't activated and moved during their activation this round, then it is ignored on a 6+ instead."* |

Enhanced forms: *"… always get +1 to Defense rolls from Sturdy (instead of only as long as they haven't activated and
moved during their activation)"* (Enhanced Sturdy, Hold the Line, Changebound, Empyrean Spirit, Angelic Blessing: the
6+ on every non-spell wound). Enhanced Shadowborn and Enhanced Wild Veil differ from GF's Enhanced Shadowborn (*"-8”/-4”
range to a min. of 6”"*): AoF prints *"always get -4”/-2” range when targeting it from Shadowborn (instead of only as
long as they haven't activated and moved during their activation)"*.

- Unit condition `GfNames.ActivatedAndMoved` (`"activated and moved this round"`; main spec ruling 4), written under
  `OprGame.MarksActivationMoves`: `GfMoves.ApplyMove` (where `MovedThisRound` is set) adds it when the moved unit is the
  actor of the open activation frame and a model's position changed; `reposition` and `place-reserve` moves inside that
  activation go through the same write. `GfHooks.OnRoundStarted` clears it.
- Data: each row above takes `actor_state self neq [activated and moved this round]` in place of its range and
  `action_taken opponent eq Charge` conditions. The condition is the unit's whoever attacks it: a Guarded unit charged
  twice in a round keeps or lacks the +1 both times.
- Angelic Blessing: two `roll` rows with an `override_result wound` child, 2+ under `attack_kind eq spell`, 6+ under
  `attack_kind eq melee, shooting` and the `actor_state` condition.

## C. Defense re-rolls on 4–6 — data

- Fragment: AoF *"When attacking units where most models have Defense 4+ to Defense 6+, the target must re-roll
  successful unmodified Defense results of 4-6."* (GF: Defense 5+ to 6+, results of 5-6.) `most_models gte 4 [Defense]`
  and a third `force_reroll` row on a raw 4.
- Obliterate: *"… Tough(3) or higher, the target must re-roll successful unmodified Defense results of 4-6."* (GF 5-6.)
- Reap: *"When attacking units that are Shaken or Fatigued, the target must re-roll successful unmodified Defense results
  of 4-6."* (GF 5-6.)

## D. Wording only — data

Text replaced, rows kept: Mind Control (*"Each unit may only be moved once per round in this way."*), Unpredictable,
Unpredictable Fighter, Unpredictable Shooter (*"they get AP(+1) on their weapons"*), Versatile Expert (*"either get
AP(+1) on their weapons, or get +1 to hit rolls"*), and the Enhanced forms named in A and B whose rows already apply
always (Enhanced Ferocious, Enhanced Havocbound, Enhanced Warbound, Enhanced Changebound, Enhanced Hold the Line,
Enhanced Sturdy).

## E. AoF names for rules already played — data, three name reads

Each takes the rows of the GF 3.6 entry that prints the same sentence, under the AoF name and text.

| AoF name | Rows of | C# name read |
| --- | --- | --- |
| Bestial, Enhanced Bestial | Mischievous, Enhanced Mischievous | |
| Cursed Undead, Enhanced Cursed Undead | Protected, Enhanced Plaguebound (its base renamed) | |
| Ossified, Warden; Enhanced Ossified, Enhanced Warden | Fortified; Enhanced Guardian | |
| Royal Legion, Enhanced Royal Legion | Highborn, Enhanced Highborn | |
| Royal Warrior, Enhanced Royal Warrior | Predator, Enhanced Primal | |
| Wave-Step, Enhanced Wave-Step | Rapid Blink, Enhanced Rapid Blink | `GfMoves.RepositionStep.DiceCount` reads the entry's own name: none |
| Good Fighter | Precision Fighter | |
| Ignores Cover, Ignores Regeneration | Anti-Cover, Anti-Regen | |
| Surge Mark | Bane Mark, granting Surge | |
| Unmovable, Vale Oath | Steadfast (*"… Shaken at the beginning of the round, roll one die. On a 4+, it stops being Shaken."*) | `GfRules.RoundStart`'s `rally` names: add both |
| Enhanced Vale Oath | *"they stops being Shaken on rolls of 3+ from Vale Oath (instead of only on 4+)"* | `rally` reads 3+ when the unit holds the Enhanced form of the name it rallies by |
| Drakesworn | Fanatic (*"After this model is deployed, it may be placed anywhere fully within 9” of its position, over 9” away from non-Vanguard enemy units."*) | `GfAmbush`'s `after-deploy` names: add it |

## F. New rows in the existing grammar — data

| Rule | Text | Rows |
| --- | --- | --- |
| Bane in Melee | *"This model gets Bane on its weapons in melee."* | `grant_property Bane`, `attack_kind eq melee` |
| Brace in Melee | *"This model gets Brace(1) on its weapons in melee."* | `grant_property Brace 1`, `attack_kind eq melee`; `GfMelee.ImpactStep` reads it off the defender's live set |
| Takedown when Shooting | *"This model gets Takedown on its weapons when shooting."* | `grant_property Takedown`, `attack_kind eq shooting`; the `takedown_target` pick reads the grant |
| Piercing Fighter | *"This model gets AP(+1) on its weapons in melee."* | `grant_property AP 1`, melee |
| Great Sergeant | *"This model gets AP(+2) when attacking."* | Sergeant's row, amount 2 |
| Great Banner | *"Once per activation, before attacking, pick one friendly unit within 12”, which gets +1 to Morale Test rolls triggered by shooting/melee once (next time the effect would apply)."* | a pick entry (friendly unit, 12"), one `once` row: Banner's |
| Great Musician | *"… pick one friendly unit within 12”, which moves +1” when using move actions once (next time the effect would apply)."* | a pick entry, `once` rows: Musician's |
| Defense Buff | *"… pick one friendly unit within 12”, which gets +1 to Defense rolls once (next time the effect would apply)."* | a pick entry, `once` `modify_roll defense +1` |
| Piercing Fighting Mark | *"… pick one enemy unit within 18” in line of sight, which friendly units gets AP(+1) on their weapons in melee against once (next time the effect would apply)."* | a Mark pick, `once` `grant_property AP 1`, melee |
| Predator Fighter | *"For each unmodified roll of 6 to hit in melee, this model may roll +1 attack with that weapon. This rule doesn't apply to newly generated attacks."* | Predator's optional `add_hit`, `attack_kind eq melee` |
| Grounded Protection | *"If a unit where most models have this rule has most of them within 1” of terrain, when they take wounds roll one die per wound, and on a 5+ it is ignored."* | `roll` 5+ with `override_result wound`, under the `position_terrain` condition Grounded Defense uses |

The spells go live with them: 17 of the 20 text-only spells grant one of the new names (Bat Thirst: Piercing Fighter;
Seismic Shift: Grounded Protection; Natural Harmony: Enhanced Wild Veil; the other 14 an Enhanced name).

## G. Engine reads — engine + data

| Rule | Text | Design |
| --- | --- | --- |
| Traversal | *"May move through friendly and enemy units."* | `GfMoves`: a move all of whose models hold Traversal sets `MoveRegion.PassesModels` (Flying's units half); terrain, the 1" separation at the move's end and base overlap are unchanged. Applied when the path crossed a unit. |
| Ethereal | *"Once per activation, before attacking, you may place this model anywhere fully within 6” of its position. If you do, this model moves -6” when using Advance, and -6” when using Rush/Charge until the end of that activation."* | A `place 6` row at `before-attacking` (`usage_count lt 1 [activation]`) with a `set_condition ethereal` child; `reposition` sets a taken row's `set_condition` children on the placed models; three `modify_stat -6` rows under `actor_state self eq [ethereal]`; `GfHooks` clears it at the activation's end with the chosen conditions. |
| Grounded Speed | *"If most models in this unit are within 1” of terrain when activated, this model may move +2” on Advance, and +4” on Rush/Charge during this activation."* | `activation-terrain` sets the unit condition `grounded when activated` when most living models are within 1" of terrain (the reading `position_terrain` gives a lone party), cleared at the activation's end; `modify_stat` +2/+4/+4 under it. |
| Piercing Feat, Precision Feat | *"Once per game, when this unit attacks, you may use this rule so that the weapons of all models with this rule in it get AP(+1)."* / *"… so that all models with this rule in it get +1 to hit rolls."* | Rows with `usage_count lt 1 [game]`. While the entry is unused the attacking unit's team is asked `use_rule` (Yes or No, a pass is No) once per shooting or melee: the shooter at shooting's `attack-start`, the charger at `melee-start`, the defender when it strikes (`counter` before a Counter strike, else `strike-choice` once it chose to strike back; one with nothing to strike with is not asked). The answer records `use_<unit>_<entry>` on the shooting or melee frame, and on Yes the rows act on each of its attack-sequences. Protection Feat's Ask at `assign` is the model. |
| Reckless Piercing | *"When a unit where most models have this rule is activated, you may roll one die. On a 2+ their weapons get AP(+1) when attacking until the end of the round, but on a 1 enemy units get AP(+1) on their weapons when attacking them instead."* | An optional `roll` row at `activation-start` (threshold 2; `use_rule` asks first), with two `set_condition` children: `reckless piercing` on a success and, flagged `onFail`, `reckless piercing failed` on a failure (`Effect.OnFail`: a `set_condition` child of a `roll` only; column `on_fail` in migration 041). `OnRoundStarted` clears both. Rows: self `grant_property AP 1` under the first, opponent `grant_property AP 1` under the second. |
| Retreating Strike(X) | *"Once per round, when this unit ends its move within 3” of enemy units after being in melee, pick one of them and roll X dice for each model with this rule in this unit. For each 6+ the target takes one wound."* | At the `after-melee` window's end (after consolidation and any after-melee move), once per round: when an enemy unit has a model within 3" of one of the unit's, ask its team `rule_target` among those units (no pass) and push `rule-wounds` with X × the living models holding the rule (ruling 6). |
| Bloodthirsty Fighter | *"For each unmodified roll of 1 that enemies roll when blocking hits from this model's weapons in melee, this model may roll +1 attack with that weapon. This rule doesn't apply to newly generated attacks."* | An optional `add_hit` (`target_quantity attacks`) row under `roll_result eq 1 [defense, raw]` and `attack_kind eq melee`. `roll-to-block` counts the raw 1s on the dice as they stand (rerolls applied) per weapon of a holding model, asks the attacker's team `extra_attacks` (Yes or No, a pass is No) and on Yes pushes one more attack-sequence of that weapon with that many attacks at the same target, marked generated: its blocks add none. |

## Spells

- 144 played spells have names GF 3.6 lacks; 25 share a name, one with another text (Fateful Guidance, Saurians: *"Pick
  one friendly unit within 12”, which gets Steadfast once"*). Every spell is generated from the AoF dump, so each text is
  AoF's.
- Three text-only spells need the translator:
  - Ancestral Guidance (Dragon Empire) and Curse of the Huntress (Chivalrous Kingdoms): `generation` gives no attack
    type on a Mark (*"which friendly units gets Surge on their weapons against once"*). The translator writes the grant
    with no `attack_kind` condition, as it does for a weapon-rule grant.
  - Elemental Form (Human Empire, Giant Tribes): `generation` names `AP(1)`, the text *"get AP(+1) on its weapons in
    melee"*. `TextCheck.UnprintedRules` reads `AP(+N)` in the text as the rule `AP(N)` of the generation.
- After the hand part and the translator: 189 played, 0 text-only.

## How each entry is verified

Every played entry has a suite game that fires it; every re-authored or new rule and every spell has an exact check
quoting its AoF text. Expected numbers in checks are literals from the text.

| Entries | Games | Checks |
| --- | --- | --- |
| Core rules shared with GF (35) and Transport | the 3.6 core and special games' `@aof-3.6` twins | theirs |
| Sergeant, Musician, Banner, Brace, Parry | `special-command-group`, `special-brace-and-parry`, AoF only (`SuiteCatalog.SpecialAof.cs`) | exact, AoF p.13, p.14 |
| Hand rules kept word for word (152) | `KeptAof` (`SuiteCatalog.ArmyAof.cs`): the 3.6 game replayed on an AoF book that prints the rule (`BooksAof.cs`) | the 3.6 game's, quoting the same sentence |
| A: closest valid target (15) | batch `ArmyAofA.cs` | exact: the rule acts on the closest target and not on a farther one, shooting and charging; Enhanced acts on both |
| B: activated and moved (19) | batch `ArmyAofB.cs` | exact: acts before the unit's activation and after a Hold, not after its Advance, again next round; Enhanced acts after the move |
| C, D (8) | batch `ArmyAofC.cs` | exact: a raw 4 re-rolled; D replays the 3.6 game with the AoF quote (`RequoteAof`) |
| E, F (33) | batch `ArmyAofE.cs`, `ArmyAofF.cs` | exact |
| G (8) | batch `ArmyAofG.cs` | exact |
| Generated wrappers (62 + 17) | pattern games (Aura, Buff, Mark, Debuff) on an AoF book | by pattern, base covered and fired |
| Spells (189) | `spells:aof-3.6:<uid>`, 40 books | exact per spell, `SpellTablesAof` (`SuiteCatalog.SpellsAof*.cs`), four files of ten books |

A refusal a game cannot show (a Traversal move ending inside a unit, a `closest_target` tie) is an xUnit test in
`tests/Tabletop.GameServer.Tests` (`GfAof*Tests.cs`, run through `Sim.Aof(state, dice…)`).

## Text-only

None. No AoF rule or spell stays `played: false`.

## Ruling

6. **Retreating Strike's "ends its move … after being in melee".** The move is the one the melee ends with: p.10's
   consolidation, or a rule's move in the after-melee window. The rule is judged once, when that window closes, on where
   the unit then stands; a unit that did not move (the defender of a melee neither side won) is judged where it stands.

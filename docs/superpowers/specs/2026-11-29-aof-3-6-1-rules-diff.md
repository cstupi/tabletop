# Age of Fantasy 3.6.1 against Grimdark Future 3.6.1: rule differences

Sources: `AoF - Advanced Rulebook v3.6.1` (74 pages; cited `AoF p.N`) and the Grimdark Future 3.6.1 rulebook
(`.claude/skills/licensed/skills/grimdark-future-rules/v3.6.1/pages/`; cited `GF p.N`), extracted page by page and
compared word by word, pp.4–74. Army books: the Army Forge dumps `.superpowers/armyforge/age-of-fantasy/3.6/` (41 books,
`versionString` 3.6.1, `common-rules.json`) and `.superpowers/armyforge/grimdark-future/3.6/`. The army-book half (the
hand part, the 77 text-only entries, the suite batches) is `2026-11-29-aof-3-6-1-rules-diff-army-books.md`. The plan is
`docs/superpowers/plans/2026-11-30-aof-rules/index.md`.

`age-of-fantasy-3.6` plays `OprCore.V36` over AoF content (`2026-11-29-game-modules-design.md`). This spec makes that
content and the engine play the AoF book.

Each item gives both texts, the effect at the table, what carries it, and a mark: **data** (content only), **engine**
(code), **no impact**.

## Where it stands

- `Content/age-of-fantasy-3.6/core.properties.json` and `army-rules.part.json` are Grimdark Future 3.6's with the id
  changed. The core document holds Aircraft (no AoF rule) and lacks AoF's five core additions; the hand part holds 68
  entries no AoF book names, and 28 entries whose AoF book text differs from the GF text they carry (17 of them play another
  rule than the book prints: Guarded gives its +1 "when shot/charged from over 9”/6” away", AoF prints "as long as they haven't
  activated and moved during their activation this round").
- 57 AoF rules and 20 AoF spells are text-only (`played: false`).
- No AoF army or spell game has an exact check; `Coverage.Gates` exempts the set.

## Page map

The two books share their page numbers from p.4 to p.74. One page differs in subject: p.50 is Siege Battles in AoF,
Boarding Actions in GF.

## Core rules (pp.4–12)

Word for word the same but for the items below; every example names AoF units and shifts its Quality by one, which
changes nothing.

### C1. Army size and force organisation — no impact

- AoF p.6: *"we recommend playing with armies worth 750pts each … full matches with 1500pts armies each"*; *"Only 1 Hero
  per 375pts • Only 1+X copies of the same unit, where X is 1 per 750pts … • Only 1 unit per 150pts • Only 1 model or
  Tough per 15pts"*.
- GF p.6: 1000pts and 2000pts; 500pts, 1000pts, 200pts, 20pts.
- Engine: no deliverable holds a points limit or force organisation (`ArmyLimits` bounds sizes only). Army Forge applies
  both to the list.

### C2. Scale conventions — no impact

- AoF p.4 lists *"Cavalry: 40mm tall on 60mm oval bases"* and *"Giants: 100mm tall on 120mm oval bases"* where GF p.4
  lists Bikes and Large Walkers. Bases come from the Army Forge export (`bases.round`).

### C3. Everything else — no difference

Dice, quality tests, modifiers, measuring, line of sight (p.5); objectives, the mission, deployment (p.6); rounds, the
four actions, movement, coherency (p.7); shooting (p.8); melee, strike back, fatigue (p.9); melee resolution,
consolidation, morale, Shaken, Rout (p.10); terrain placement and the terrain types (pp.11–12, with Dense, Unstable,
Steep and Climbable) are identical. `OprCore.V36` stands for AoF unchanged.

## Special rules (pp.13–15)

Each reference lists 37 rules. AoF has Brace(X) and Parry(X), and the Command Groups box above the reference; GF has
Aircraft and Transport(X). The other 35 are in both.

### S1. Command Groups — data

- AoF p.13: *"When preparing your army, each unit may only have one of each of the following upgrades (even combined
  units). Sergeant: This model gets AP(+1) on its weapons when attacking. Musician: This model and its unit move by +1”
  when taking move actions. Banner: This model and its unit get +1 to Morale Test rolls triggered by shooting/melee."*
- GF: no such box. Four GF 3.6 books carry Sergeant, Musician and Banner as army-book rules, and
  `grimdark-future-3.6/army-rules.part.json` plays them.
- Table: the three upgrades are core rules of AoF; 34 of its books sell them.
- Carries it: the three entries move from the AoF hand part to the AoF core document with p.13's text; their effect rows
  are the hand part's (Sergeant: `grant_property AP 1` on melee and shooting; Musician: `modify_stat` +1 on Advance, Rush
  and Charge, `aggregation: any`; Banner: `modify_roll morale +1` under `attack_kind` melee or shooting). "One of each per
  unit" is list building, which Army Forge holds; a second Musician or Banner adds nothing (p.13 *"Effects from multiple
  instances of the same special rule or spell don’t stack"*).

### S2. Brace(X) — data

- AoF p.13: *"Enemies charging this unit get -X total Impact rolls, unless this unit is Fatigued. Example: A model with
  Impact(3) charges a unit with one model that has Brace(1), so it only makes 2 Impact rolls."*
- GF: not in the book; Army Forge's common rules give the same sentence, which `GfMelee.ImpactStep` plays under
  `OprCore.ImpactBeforeCounter`.
- Carries it: the entry moves from the AoF hand part to the AoF core document (text p.13, the Example left out as for
  every core entry). No engine change.

### S3. Parry(X) — data

- AoF p.14: *"When this unit takes hits in melee, roll X dice per model with this rule in it, up to as many dice as hits
  taken. For each 6+ one hit is ignored (defender picks which)."*
- GF: not in the book; played from the common-rules text by `GfParry` under `OprCore.HasParry`.
- Carries it: as S2. "defender picks which" stays automated (`GfParry.Parried`: the hits carrying the most grants
  first); no Ask.

### S4. Aircraft — data

- GF p.13 Aircraft: *"May only use Advance actions, moving in a straight line, and adding 30” to its total move …"*.
  AoF: no Aircraft rule, and no unit, weapon or upgrade of the 41 books carries it.
- Carries it: the AoF core document drops the entry. The engine reads Aircraft as the unit's name plus the rule set's
  entry (`GfMoves.IsAircraft`), so in AoF no carrier reaches an Aircraft path: a unit given the name plays as a normal
  unit. Suite games that give a unit Aircraft have no AoF twin (`SuiteCatalog.GrimdarkOnly`).

### S5. Transport(X) — data (ruling 1)

- GF p.15 Transport(X): *"May transport up to X friendly models or Heroes with up to Tough(6) …"*. AoF: no Transport
  rule on pp.13–15, and p.60 drops GF's AI Transport lines.
- The AoF books carry it all the same: Duchies of Vinci *Support Wagon* and Human Empire *War Wagon of Earth* are
  `Transport(11)`, and upgrades of Sky-City Dwarves and Saurians grant it. No AoF book describes it; Army Forge's common
  rule for it is not enabled for system 4.
- Carries it: the AoF core document keeps the Transport entry with GF p.15's text, and the engine plays it as in GF.

### S6. Wording of shared rules — data

- AoF capitalises Cover where GF does not: Blast(X) *"Ignores Cover, and after resolving …"*, Indirect *"ignores Cover
  from Sight Blockers"*, Takedown's note *"or provide Cover to the target model"*.
- Hero's note: AoF p.14 *"a Hero may never leave its unit or join another."*; GF p.14 *"… or join another one."*
- Every other shared entry is byte-identical. The AoF core document takes AoF's text; `CoreAofTextTests` pins each core
  entry to the AoF pages, as `Core36TextTests` does for GF.
- Twelve AoF books describe Blast as *"If the target is hit all models within 4” of it are also hit by this weapon."*
  (Army Forge rule `cU3RtuBXHyq4`, `coreType: 1`). AoF p.13 is the rule (ruling 2).

## Optional and advanced rules (pp.16–74)

| Pages | Section | Difference | Built | Mark |
| --- | --- | --- | --- | --- |
| 16 | Rule packs | "Winds of Power", "Magic Items" for Currents of Power, Relic Wargear | no | no impact |
| 17 | Fast-Play | 3000pts for 4000pts | no | no impact |
| 18–20 | Advanced actions, feats | feat points per 750pts | no | no impact |
| 21–23 | Deployment styles | none in the text; the diagrams are images | zones (`OprCore.Zones`, `ZoneStyles`) | check (plan task 1.4) |
| 24–28 | Missions, side-missions | side-mission wording only (p.28 *"Destroy the enemy unit with most models, must have 5+"*) | the p.6 mission | no impact |
| 29–33 | Advanced terrain | Planes for Planets, Voidgates for Jumpgates, Stone for Concrete; AoF p.31 adds *"4 = Sludge Field"* | no | no impact |
| 34–37 | Advanced casting | Winds of Power, Magic Items; item names (Wizarding Hat, Flying Carpet); *Banner of Eternal Flame: "The Hero and its unit may ignore all terrain effects."* is in both on p.37 | Banner of Eternal Flame (`relic-wargear.part.json`) | no impact |
| 38–41 | Battlefield effects, events | names only | no | no impact |
| 42–45 | Command points, twists | CP per 750pts; "Seize"/"Control" swapped in scoring lines | no | no impact |
| 46–49 | Fog of war, psychology, brutal damage, intrigue | Exhaustion for Suppression | no | no impact |
| 50 | Siege Battles (GF: Boarding Actions) | a different module | neither | no impact |
| 51–57 | Meat grinder, multiplayer, kitchen table, small scales, tournament | points figures | free-for-all and team zones | no impact |
| 58 | Line of sight variants | none | `line_of_sight: hybrid_true` | no impact |
| 59–74 | Solo, horde, campaign, mission cards | names, points figures, no AI Transport lines | no | no impact |

The option catalog (`GfOptions`: `unit_sight_blocking`, `line_of_sight`, `melee_separation`), terrain words and rules
(`OprCore.TerrainWords`, `TerrainRules`), coherency, marker range and zone legs go out unchanged for AoF.
`relic-wargear.part.json` keeps its file name in the AoF folder; AoF p.36 calls the section Magic Items, and no player
sees the file name.

## What carries the differences

### The OPR table

`GrimdarkFutureRules.All` stays three rows. `OprCore.V36` gains nothing: no core sequence differs. `OprGame` gains the
one switch the AoF books need (army-books spec → B):

```csharp
public sealed record OprGame(GameSystem System, bool MarksActivationMoves)
{
    public static OprGame GrimdarkFuture { get; } = new(RuleSets.GrimdarkFuture, MarksActivationMoves: false);
    public static OprGame AgeOfFantasy  { get; } = new(RuleSets.AgeOfFantasy,  MarksActivationMoves: true);
}
```

`MarksActivationMoves`: an applied move of a unit inside its own activation sets the unit condition
`GfNames.ActivatedAndMoved` (`"activated and moved this round"`), cleared at the round's start. Grimdark Future games
write no such condition, so their logs do not change.

### The AoF core document

`Content/age-of-fantasy-3.6/core.properties.json`: `name` "Age of Fantasy v3.6.1"; entries, in the book's order:
Ambush, AP, Artillery, Assault, Bane, Blast, Brace, Caster, Counter, Cumbersome, Deadly, Fast, Fear, Fearless, Flying,
Furious, Hero, Immobile, Impact, Indirect, Limited, Parry, Regeneration, Relentless, Reliable, Rending, Scout, Shred,
Slow, Spell Amplifier, Stealth, Strider, Surge, Takedown, Thrust, Tough, Unstoppable (37, AoF pp.13–15), then Sergeant,
Musician, Banner (AoF p.13 Command Groups), then Transport (S5). Stats, actions and rolls are GF 3.6's. The entries not
named in S1–S6 keep their GF 3.6 effect rows.

### The rulebook pages

A licensed skill `age-of-fantasy-rules` beside `grimdark-future-rules`: `v3.6.1/pages/p01.md` … `p74.md`, one file per
printed page, with a `SKILL.md` index. `CoreAofTextTests` and every AoF citation read it.

### Grammar

Two additions, both for army-book rules (army-books spec → A, B):

- Predicate `closest_target` (`ConditionKind.ClosestTarget`; no subject, number or values): holds when
  `Interaction.ClosestTarget` is true. Migration `041_closest_target.sql` adds the value to
  `effect_condition_kind_check`.
- `actor_state` value `activated and moved this round` (a unit condition; no grammar change).

## Client and viewer

No Ask is new for a core rule: Brace, Parry and the Command Groups act without a choice, AoF has no unit type GF lacks,
and Transport keeps its GF Asks and marks.

1. **Closest valid target on the target Asks.** Eight AoF army-book rules act only on *"the closest valid target"*. The
   `declare_targets` Ask (`Assignment`) and the `charge_target` Ask (`PieceSelection`) carry `Closest`
   (`IReadOnlyList<Guid>?`): the offered units that are the acting unit's closest valid target, sent only when a living
   model of the acting unit carries an entry with a `closest_target` condition; null otherwise. Both clients write
   `closest` after such a unit's name in the decision box (Godot `DecisionCard`, `DecisionBox.Picks.cs`; viewer
   `decisionCard.ts`, `decisionBox.ts`). Additive and nullable: `TabletopProtocol`'s version does not change.
2. **Bookkeeping condition.** `activated and moved this round` is bookkeeping, hidden like `moved this round`: added to
   `Bookkeeping.Conditions` (Godot) and `BOOKKEEPING` (viewer `rosterReserve.ts`). The combat log already names a rule on
   the roll it changed.
3. **Rule text.** Unit cards and the rules list show the set's `ruleText`; AoF games show AoF's text once the content
   lands.

The Godot client is checked by eye for 1 and 2 (`client/AGENTS.md` → Driving a game by eye) on an AoF game left at a
target Ask (`sim/AGENTS.md` → A game left at an Ask).

## Done

1. `Coverage.Gates` is gone: a full suite run fails on an uncovered entry of any set. The AoF line reads 0 uncovered,
   0 not automated.
2. `dotnet run --project sim -- suite` passes in-process on `--seed 1` … `--seed 5`, every rule set, no new pin.
3. `dotnet run --project sim -- lifecycle --only two-players-aof` passes against the stack.
4. A whole-list AoF shape, `whole-lists-aof`, passes on `TABLETOP_SIM_LIFECYCLE_SEED` 1..3: two real 1000-point Army
   Forge AoF lists (`sim/AGENTS.md` → Adding a real Army Forge list), Duchies of Vinci against Wood Elves, each with a
   Hero joined to a unit, a Sergeant, Musician and Banner, and a Caster; the Vinci list fields a Support Wagon.
5. The Grimdark Future hashes pinned by `GameModulesTests.Seeded_hashes_match_the_pins` do not move; the AoF pin moves
   with each content task.
6. `generate --rule-set age-of-fantasy-3.6` reproduces the committed output and reports 0 text-only rules and 0
   text-only spells.

## Rulings

The rulebook left these open; each is decided here.

1. **Transport in AoF.** AoF prints no Transport rule and four of its books field Transports. They play by GF p.15: it is
   the only OPR 3.6.1 text for the rule, and Army Forge shows the rule on those units.
2. **Blast's Army Forge text.** The 4" text twelve AoF books carry for Blast contradicts AoF p.13. The rulebook is the
   authority for a core rule; the AoF core entry holds p.13.
3. **"The closest valid target"** (army-books spec → A): judged for the unit, not per model. A valid target is p.8's
   (*"If at least one model in the unit has line of sight to an enemy model, and has a weapon that is within range"*) for
   shooting and p.9's for a charge; distance is p.5's unit to unit (*"from/to the closest model in each unit"*). Units
   tied for closest are all the closest.
4. **"Haven't activated and moved during their activation this round"** (army-books spec → B): false once any model of
   the unit was relocated by a move applied while the unit's own activation was open this round (its action's move, or a
   rule's move inside that activation). A Hold's turn in place (p.7 *"may not move, but may freely turn"*), a move outside
   its activation (the 3" move of a charged unit, a consolidation after another unit's charge, a spell's move) and a
   deployment do not count.
5. **Sergeant's text.** AoF books print *"This model gets AP(+1) when attacking."*; AoF p.13 prints *"… AP(+1) on its
   weapons when attacking."* The core entry holds p.13; the effect is the same.

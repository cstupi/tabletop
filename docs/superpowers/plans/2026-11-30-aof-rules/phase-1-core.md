# Phase 1: the core rules

Spec: `2026-11-29-aof-3-6-1-rules-diff.md` → Core rules, Special rules (S1–S6), What carries the differences.

---

### Task 1.1: the AoF rulebook as a licensed skill — **Sonnet**, parallel with 1.3

**Files:**
- Create: `.claude/skills/licensed/skills/age-of-fantasy-rules/SKILL.md`
- Create: `.claude/skills/licensed/skills/age-of-fantasy-rules/v3.6.1/pages/p01.md` … `p74.md`
- Source: the AoF 3.6.1 PDF and its extraction, `/tmp/claude-1000/-home-cstupi-src-tabletop/456e9a60-282a-4823-87ee-e5dd1cc15908/scratchpad/aof/rules.pdf` and `rules.txt` (`===== PAGE N =====` markers). The scratchpad is not durable: this task runs first.

**Interfaces:**
- Produces: `v3.6.1/pages/pNN.md` in the shape of `grimdark-future-rules/v3.6.1/pages/pNN.md` (a `# ` heading line per section, one paragraph per line, `Example:` paragraphs kept and starting with `Example:`, `Note` paragraphs kept), which `CoreAofTextTests` (Task 1.2) parses with `Core36TextTests`'s reader.

- [ ] **Step 1:** Write one page file per printed page from `rules.txt`, joining wrapped lines into paragraphs, fixing the extraction's breaks (`roll- off`, `multi- model`, the stray `5` before "Terrain features" on p.12). Image-only content (deployment diagrams pp.21–23, mission cards pp.71–74) is transcribed from the PDF as the GF skill transcribes its own.
- [ ] **Step 2:** Check pp.13–15 by diff against `grimdark-future-rules/v3.6.1/pages/p13.md`–`p15.md`: the only differences are the spec's S1–S6 (Command Groups box, Brace, Parry, no Aircraft, no Transport, `Cover` capitalised in Blast, Indirect and Takedown, Hero's "join another.").

  Run: `diff <(cat .claude/skills/licensed/skills/grimdark-future-rules/v3.6.1/pages/p1[345].md) <(cat .claude/skills/licensed/skills/age-of-fantasy-rules/v3.6.1/pages/p1[345].md)`
- [ ] **Step 3:** `SKILL.md`: the GF skill's structure for one edition: the answering steps, the page index (spec → Page map and Optional and advanced rules table; p.50 Siege Battles), the special rules by page (p.13: Command Groups, Ambush, AP(X), Artillery, Assault, Bane, Blast(X), Brace(X), Caster(X); p.14: Counter … Parry(X); p.15: Regeneration … Unstoppable), and "Transport is not in this book; the engine plays GF p.15 (rules-diff spec, ruling 1)".
- [ ] **Step 4:** Commit: `git add .claude/skills/licensed/skills/age-of-fantasy-rules && git commit -m "Age of Fantasy 3.6.1 rulebook pages as a licensed skill"`

---

### Task 1.2: the AoF core document — **Opus**, after 1.1

**Files:**
- Modify: `server/rules/opr/Content/age-of-fantasy-3.6/core.properties.json`
- Modify: `server/rules/opr/Content/age-of-fantasy-3.6/army-rules.part.json` (remove Sergeant, Musician, Banner, Brace, Parry)
- Modify: `tests/Tabletop.GameServer.Tests/Infrastructure/Sim.cs`, `Infrastructure/TestProperties.cs`
- Create: `tests/Tabletop.GameServer.Tests/CoreAofTextTests.cs`, `GfAofCoreTests.cs`
- Modify: `tests/Tabletop.GameServer.Tests/GameModulesTests.cs:72` (the AoF pin), `sim/Suite/SuiteCatalog.cs:16` (`GrimdarkOnly`)
- Modify: `tests/Tabletop.ArmyBooks.Tests/Fixtures/` only if a generator test reads the AoF core (it reads GF's today)

**Interfaces:**
- Produces: `Sim.Aof(GameState state, params int[] dice)` (the state `Under(RuleSets.Aof36.Id)`, `GrimdarkFutureRules.Aof36`, `TestProperties.CoreAof`); `TestProperties.CoreAof` (the composed AoF core document as a `PropertySet`, built as `Core36` is); the AoF core entry order of the spec → The AoF core document.

- [ ] **Step 1: failing text test.** `CoreAofTextTests`: `Core36TextTests`'s `Pages()` and assertions over `.claude/skills/licensed/skills/age-of-fantasy-rules/v3.6.1/pages/p13.md`–`p15.md` and `TestProperties.CoreAof`:

  ```csharp
  [Fact] public void Every_core_entry_holds_its_page_text()     // each of the 37 reference rules and Sergeant, Musician, Banner: entry.RuleText == page text, Notes in, Examples out
  [Fact] public void The_core_holds_the_book_and_Transport()    // names == the 37 + ["Sergeant", "Musician", "Banner", "Transport"], in that order
  [Fact] public void Aircraft_is_not_an_entry()                 // TestProperties.CoreAof.Entry("Aircraft") is null
  [Fact] public void Transport_holds_the_Grimdark_Future_text() // CoreAof.Entry("Transport").RuleText == Core36.Entry("Transport").RuleText
  ```

  The Command Groups paragraphs parse as three entries (`Sergeant: …`, `Musician: …`, `Banner: …`: the name before the colon, the sentence after).
- [ ] **Step 2:** Run `dotnet test tests/Tabletop.GameServer.Tests --filter "FullyQualifiedName~CoreAofTextTests"`; expected: FAIL (Aircraft present, Brace absent from core).
- [ ] **Step 3: the document.** Remove Aircraft; add Brace and Parry (`kind: weapon`, `takesParameter: true`, `effects: []`, as the hand part holds them) and Sergeant, Musician, Banner (the hand part's rows; spec S1) with the page text; replace the text of Blast, Indirect, Takedown and Hero (S6); order the entries as the spec lists them. Remove the five names from the AoF hand part (`PropertiesSeeder.Compose` refuses two entries of one name).
- [ ] **Step 4: behaviour tests** (`GfAofCoreTests`, through `Sim.Aof`), each also asserting the entry is the core's:
  - Sergeant: a model with Sergeant and a rifle AP(0) blocks at -1; a model without it at 0 (`RollModifier.Source == "AP"`, amount -1).
  - Musician: `StatReader.ActionDistance` is 7, 13, 13 for Advance, Rush, Charge with one Musician in the unit; two Musicians give the same.
  - Banner: a morale test after shooting carries a `Banner` modifier +1; a morale test with no attack (a spell's `take_test`) carries none.
  - Brace: Impact(3) against a unit with Spear Brace(1) rolls 2 dice; 3 when the defender is Fatigued.
  - Parry: 2 hits in melee against one model with Parry(3) roll 2 `Parry` dice; faces 6, 1 block one hit before `roll-to-block`.
  - A unit given `Aircraft` by name under AoF is offered Hold, Advance, Rush and Charge (no entry, no restriction).
- [ ] **Step 5: hydration.** A test in `GfAofCoreTests`: a `GameState` whose army snapshot holds `Sergeant`, `Brace` and `Parry` by name, under the pre-change AoF set, moved to the new set (`TestGames.Under`, as the games-follow-the-current-rules tests do) plays a charge to rest with the same dice.
- [ ] **Step 6: suite twins.** Add to `SuiteCatalog.GrimdarkOnly` every core or special game that runs under 3.6 and gives a unit `Aircraft` (`special-aircraft-overhead`; find the rest with `grep -n '"Aircraft"' sim/Suite/SuiteCatalog.Core*.cs sim/Suite/SuiteCatalog.Special*.cs` and each game's editions); update the set's doc comment to name both reasons.
- [ ] **Step 7:** Run `dotnet test tests/Tabletop.GameServer.Tests` (update the AoF pin from the failure's actual hash; the two Grimdark Future pins unchanged) and `dotnet run --project sim -- suite --only core,special`; expected: PASS, every `@aof-3.6` twin included.
- [ ] **Step 8:** Commit: `git commit -m "AoF core document: Command Groups, Brace, Parry in core; no Aircraft"`

---

### Task 1.3: `OprGame.MarksActivationMoves` — **Opus**, parallel with 1.1

**Files:**
- Modify: `server/rules/opr/OprGame.cs`, `server/rules/opr/GfNames.cs`, `server/rules/opr/GfMoves.cs:333-334` (`ApplyMove`), `server/rules/opr/GfHooks.cs:20` (`OnRoundStarted`)
- Modify: `tests/Tabletop.GameServer.Tests/Infrastructure/` (`FakeRules`, `WithSequences` forward `Game` already; no change expected)
- Create: `tests/Tabletop.GameServer.Tests/GfAofActivatedAndMovedTests.cs`
- Modify: `server/rules/opr/AGENTS.md` (Layout: `OprGame`'s field; How it works: one line)

**Interfaces:**
- Produces: `public sealed record OprGame(GameSystem System, bool MarksActivationMoves)`; `GfNames.ActivatedAndMoved = "activated and moved this round"` (a unit condition). Content reads it as `actor_state self neq [activated and moved this round]` (Task 2.10).

- [ ] **Step 1: failing tests** (state built without `Sim.Aof` if 1.2 has not merged: `Sim.Gf(RuleSets.Aof36Id, state, dice)`):

  ```csharp
  [Theory] [InlineData(RuleSets.Aof36Id, true)] [InlineData(RuleSets.Gf360Id, false)]
  public void An_Advance_in_its_activation_marks_the_unit(string rules, bool marked)   // after the move step: Units[a].Conditions.Contains(GfNames.ActivatedAndMoved) == marked; under 3.6 the log holds no ConditionSet naming it
  [Fact] public void A_Hold_does_not_mark()                                             // Hold, shoot: unmarked
  [Fact] public void A_charged_units_close_in_does_not_mark_it()                        // the defender moved 3" in defender-closes: unmarked; the charger marked
  [Fact] public void A_consolidation_of_the_charger_keeps_its_mark_and_gives_the_defender_none()
  [Fact] public void A_rule_move_inside_its_activation_marks()                          // a `move` row at activation-start (TestProperties entry), answered with a relocation
  [Fact] public void A_rule_move_answered_in_place_does_not_mark()                      // destinations equal to the positions
  [Fact] public void The_mark_clears_at_the_round_start()                               // RoundStarted: ConditionSet(…, false)
  [Fact] public void A_log_without_the_condition_plays_on()                             // replay a round-one log stripped of the ConditionSet into a fresh EventApplier; round two runs to rest
  ```
- [ ] **Step 2:** Run the filter `GfAofActivatedAndMoved`; expected: FAIL (no field).
- [ ] **Step 3:** `OprGame` gains the field (GF false, AoF true; the record's doc comment: "Its game system and what the game's army books need of the engine"). In `ApplyMove`, beside the `MovedThisRound` write: when `OprGame.Of(ctx.State).MarksActivationMoves`, the moved unit is the actor of the innermost open activation frame (the frame the scheduler opened for `activate`; read as `GfActivationEnd` reads the acting unit) and some `ModelRelocation` changes an `OnTable` position, add `ConditionSet(unit, GfNames.ActivatedAndMoved, true)` unless set. `OnRoundStarted` adds the name to the cleared list.
- [ ] **Step 4:** Run `dotnet test tests/Tabletop.GameServer.Tests` and `dotnet run --project sim -- suite --only core,special`; expected: PASS; `git diff --stat` shows no Grimdark Future content or pin change.
- [ ] **Step 5:** Commit: `git commit -m "OprGame.MarksActivationMoves: the activated-and-moved unit condition"`

---

### Task 1.4: the deployment diagrams — **Sonnet**, after 1.1

**Files:**
- Read: `.claude/skills/licensed/skills/age-of-fantasy-rules/v3.6.1/pages/p21.md`–`p23.md`, the GF skill's same pages, `server/rules/opr/OprCore.cs` (`Zones`, `SideBattleLong`, `SideBattleShort`), `libs/Tabletop.Geometry` `ZoneStyles`
- Create: `tests/Tabletop.GameServer.Tests/GfAofZonesTests.cs`

**Interfaces:**
- Consumes: the transcribed diagrams of Task 1.1.

- [ ] **Step 1:** Compare the AoF diagrams with GF's, label by label, at the drawn size (6" squares). Expected: identical.
- [ ] **Step 2:** `GfAofZonesTests`: `GrimdarkFutureRules.Aof36.Zones(…)` equals `GrimdarkFutureRules.V360.Zones(…)` for every `ZoneStyles` style on 72×48 (the call `GfZones36Tests` or its like makes; read it for the signature).
- [ ] **Step 3:** If a diagram differs, stop and report the style, the AoF measurements and the page; the fix is a per-game value on `OprGame` beside `MarksActivationMoves`, written as its own task.
- [ ] **Step 4:** Commit: `git commit -m "AoF deployment styles are Grimdark Future 3.6.1's: pinned"`

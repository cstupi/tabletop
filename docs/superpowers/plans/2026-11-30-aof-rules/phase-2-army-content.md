# Phase 2b: the generator and the AoF hand part

Spec: `2026-11-29-aof-3-6-1-rules-diff-army-books.md` → The hand part becomes AoF's own, A–G, Spells. Every task: Sonnet. Tasks 2.9 and 2.10 run one after the other in one worktree; both need the AoF dump at `.superpowers/armyforge/age-of-fantasy/3.6/` (`./scripts/army-books fetch --rule-set age-of-fantasy-3.6` when absent; the only network call, by hand).

A hand entry is the AoF book's text byte for byte with the rows the spec's section gives. Where a section says "rows of <GF entry>", copy that entry's `effects` from the AoF hand part as it stands (it is GF 3.6's) before the entry is removed.

---

### Task 2.8: the generator and the translator — parallel with phase 2a

**Files:**
- Create: `tests/Tabletop.ArmyBooks.Tests/ArmyRulesAof36Tests.cs`
- Modify: `scripts/ArmyBooks/SpellTranslator.cs` (`Untranslated`: an empty attack type on a Mark grant), `scripts/ArmyBooks/TextCheck.cs` (`UnprintedRules`), `tests/Tabletop.ArmyBooks.Tests/UntranslatableSpellTests.cs`, `SpellTranslatorTests.cs`
- Modify: `tests/Tabletop.ArmyBooks.Tests/Fixtures/` (the Dragon Empire and Human Empire spells as fixture books, cut from the dump)
- Modify: `scripts/ArmyBooks/AGENTS.md` (the two translator lines; Age of Fantasy 3.6 section)

**Interfaces:**
- Produces: `ArmyRulesAof36Tests` with `static readonly string[] AwaitingTheirAofText` (the 28 re-authored names of the spec's A–D, emptied by Tasks 2.9 and 2.10) and `static readonly string[] NotYetRemoved` (the 68 names, emptied by 2.9).

- [ ] **Step 1: failing tests.** `ArmyRulesAof36Tests`, the two facts of `ArmyRules36Tests` over the AoF dump and `OprModule.Part(RuleSets.Aof36.Id, "army-rules.part.json")`:

  ```csharp
  [Fact] public void Every_AoF_hand_entry_text_matches_an_AoF_book()   // differing names == AwaitingTheirAofText
  [Fact] public void No_hand_entry_names_a_rule_no_AoF_book_uses()     // unused names == NotYetRemoved
  ```

  and in the translator tests:

  ```csharp
  [Fact] public void A_Mark_with_no_attack_type_grants_with_no_attack_kind_condition()   // Curse of the Huntress: one once grant of Surge, conditions [at_point before-attacking], played
  [Fact] public void AP_plus_N_in_the_text_is_the_generations_AP_N()                      // Elemental Form: played, grant_property AP 1 under attack_kind melee
  ```
- [ ] **Step 2:** Run `dotnet test tests/Tabletop.ArmyBooks.Tests`; expected: the two translator tests FAIL, the two `ArmyRulesAof36Tests` pass against the lists as written.
- [ ] **Step 3:** Implement the two translator changes (spec → Spells). `./scripts/army-books generate --rule-set grimdark-future-3.6` and `--rule-set grimdark-future` stay byte-identical (`GeneratedOutputTests`; a 3.6 spell the change would alter is a finding to report, not to absorb).
- [ ] **Step 4:** `./scripts/army-books generate --rule-set age-of-fantasy-3.6`; the report's `text-only spells (untranslated)` is empty. Update the AoF pin.
- [ ] **Step 5:** Commit: `git commit -m "Army books: AoF hand-part tests; Marks with no attack type; AP(+N) in spell text"`

---

### Task 2.9: the hand part — remove, C, D, E — after 1.2 and 2.3

**Files:**
- Modify: `server/rules/opr/Content/age-of-fantasy-3.6/army-rules.part.json`
- Modify: `tests/Tabletop.ArmyBooks.Tests/ArmyRulesAof36Tests.cs` (the two lists), `tests/Tabletop.GameServer.Tests/GameModulesTests.cs:72`
- Create: `tests/Tabletop.GameServer.Tests/GfAofHandPartTests.cs`

**Interfaces:**
- Consumes: the rally and after-deploy names (2.3).
- Produces: the E entries under their AoF names; `TestProperties.Aof` (the composed AoF set: core, parts, books), which 2.10 and the phase-4 tests read.

- [ ] **Step 1: failing tests** (`GfAofHandPartTests`, each through `LiveProperties.Settle` or `Sim.Aof` over `TestProperties.Aof`):
  - C: Fragment against Defense 4+: block dice raw 4, 5, 6 that succeed are re-rolled; against Defense 3+ none. Obliterate against Tough(3): a successful raw 4 re-rolled. Reap against a Shaken unit: a successful raw 4 re-rolled.
  - E: for each pair of the spec's E table, the AoF entry's rows equal the GF 3.6 entry's (`TestProperties.Gf36` composed set) after the name is swapped (`[Theory]` over the pairs); `Ignores Cover` suppresses cover's +1; `Unmovable` rallies on 4; `Enhanced Vale Oath` on 3; `Drakesworn` is offered after deploying.
- [ ] **Step 2:** Run the filter `GfAofHandPart`; expected: FAIL.
- [ ] **Step 3:** Edit the part: author the 22 E entries (spec → E), then remove the 68 names (spec → Removed), replace the D texts (5 entries; the six Enhanced texts are 2.10's), and rewrite C's three entries. Empty `NotYetRemoved`; take the C and D names out of `AwaitingTheirAofText`.
- [ ] **Step 4:** `./scripts/army-books generate --rule-set age-of-fantasy-3.6`: read the report; no `no description`; the wrappers of E's bases play. `dotnet test tests/Tabletop.ArmyBooks.Tests tests/Tabletop.GameServer.Tests` (update the AoF pin); `dotnet run --project sim -- suite --only core,special`.
- [ ] **Step 5:** Commit: `git commit -m "AoF hand part: GF-only names removed; AoF names, re-rolls on 4-6, AoF wording"`

---

### Task 2.10: the hand part — A, B, F, G, regenerate — after 2.9 and 2.1–2.7

**Files:**
- Modify: `server/rules/opr/Content/age-of-fantasy-3.6/army-rules.part.json`, then the generated `army-book-rules.part.json` and `army-books/*.book.json` (by `generate`)
- Modify: `tests/Tabletop.ArmyBooks.Tests/ArmyRulesAof36Tests.cs`, `tests/Tabletop.GameServer.Tests/GameModulesTests.cs:72`, `tests/Tabletop.GameServer.Tests/GfAofHandPartTests.cs`
- Create: `tests/Tabletop.GameServer.Tests/AofContentTests.cs`

**Interfaces:**
- Consumes: `closest_target` (2.1, 2.2), `GfNames.ActivatedAndMoved` (1.3), the G reads (2.4–2.7), granted Brace and Takedown (2.3).
- Produces: the finished AoF set: every entry and spell `played`.

- [ ] **Step 1: failing content test.**

  ```csharp
  [Fact] public void Every_AoF_entry_and_spell_is_played()          // TestProperties.Aof.Entries.All(e => e.Played); every book's spells too
  [Fact] public void No_AoF_row_reads_a_distance_band_the_book_dropped()   // the A and B names hold no `range gt 9` / `range gt 6` condition
  ```
- [ ] **Step 2: failing behaviour tests** (added to `GfAofHandPartTests`; one per family is enough here, the suite batches check each rule):
  - A: Ferocious shooting the closest of two targets adds a hit on a 6, the farther none; Enhanced Ferocious adds on both. Buccaneer adds nothing on a charge.
  - B: Guarded blocks at +1 before its activation and after a Hold, at +0 after its own Advance, at +1 again next round; Enhanced Sturdy at +1 after the Advance; Angelic Blessing ignores a spell's wound on 2+ and a shot's on 6+ only while unmoved; Enhanced Shadowborn takes 4" off a shot's range after the unit moved.
  - F: Great Sergeant blocks at -2; Great Banner's picked unit tests morale at +1 once; Piercing Fighting Mark gives AP(+1) to one melee attack against the marked unit; Grounded Protection ignores on 5+ only with most models within 1" of terrain.
  - G: one test per rule that the content rows reach the engine read of 2.4–2.7 (the entry by name, no test-built entry).
- [ ] **Step 3:** Run the filters; expected: FAIL.
- [ ] **Step 4:** Author A (15 entries), B (19), F (11) and G (8) per the spec's tables; empty `AwaitingTheirAofText`.
- [ ] **Step 5:** `./scripts/army-books generate --rule-set age-of-fantasy-3.6`. Expected report: 0 text-only rules, `text-only spells` empty, no `no description`. Commit the regenerated files with the hand part.
- [ ] **Step 6:** `dotnet test tests/Tabletop.ArmyBooks.Tests tests/Tabletop.GameServer.Tests` (the AoF pin updated; `ContentFoldersTests.Counts` unchanged at 45 files, 41 books); `dotnet run --project sim -- suite --only core,special,spells:aof-3.6:VU1EFPa2uODffW8D`; expected: PASS.
- [ ] **Step 7:** Commit: `git commit -m "AoF hand part: closest valid target, activated and moved, the new rules; 0 text-only"`

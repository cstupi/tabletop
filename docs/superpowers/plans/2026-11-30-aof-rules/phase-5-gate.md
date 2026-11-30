# Phase 5: the gate, the whole-list shape, the docs

Spec: `2026-11-29-aof-3-6-1-rules-diff.md` → Done.

---

### Task 5.1: gate AoF coverage; seeds 1–5 — **Opus**, after phase 4

**Files:**
- Modify: `sim/Suite/Coverage.cs:65-70` (`Complete`; delete `Gates`), `sim/Suite/SuiteRunner.cs` and `SuiteReport.cs` (the `uncovered (reported, not gated)` line and its callers)
- Test: `tests/Tabletop.Sim.Tests/Suite/FiredAndCoverageTests.cs`

**Interfaces:**
- Produces: `Coverage.Complete(IReadOnlyList<CoverageEntry> coverage) => coverage.All(c => !c.Uncovered)`; no `Coverage.Gates`.

- [ ] **Step 1: failing tests.**

  ```csharp
  [Fact] public void A_full_run_fails_on_an_uncovered_entry_of_any_set()     // one uncovered AoF entry: Complete == false
  [Fact] public void Every_AoF_entry_is_covered_and_none_is_text_only()      // SuiteRunner.CoverageOf over SuiteCatalog.All for RuleSets.Aof36: no Uncovered, no NotAutomated; every spell and every A–G rule has an exact check
  ```
- [ ] **Step 2:** Run `dotnet test tests/Tabletop.Sim.Tests --filter "FullyQualifiedName~FiredAndCoverage"`; expected: the first FAILS; the second names every entry phase 4 missed. An entry it names gets its game in this task (a kept game where the rule is word for word GF's, else a game in the batch file of its family).
- [ ] **Step 3:** Remove the gate and the reported-not-gated line.
- [ ] **Step 4: the robustness run.**

  ```bash
  for s in 1 2 3 4 5; do dotnet run --project sim -- suite --seed $s --out recordings/seed-$s & done; wait
  ```

  Expected: `PASSED` five times; each report's `age-of-fantasy-3.6` coverage section shows 0 uncovered, 0 not automated; the Grimdark Future counts equal those of `origin/main` at `6dd3ff55`. A game failing on one seed is fixed by construction (`sim/AGENTS.md` → Writing a suite game that holds), never by its seed.
- [ ] **Step 5:** With the stack up: `dotnet run --project sim -- suite --driver socket --only spells:aof-3.6:VU1EFPa2uODffW8D,army:aof-3.6:qtuyeoRfXKlNflK0`; expected: PASSED.
- [ ] **Step 6:** Commit: `git commit -m "Suite: Age of Fantasy coverage is gated"`

---

### Task 5.2: a whole-list AoF lifecycle shape — **Opus**, beside phase 4 (after 2.10)

**Files:**
- Create: `sim/Lifecycle/Armies/aof-3.6/lists/vinci-wagons.json`, `sim/Lifecycle/Armies/aof-3.6/lists/wood-elf-host.json`
- Modify: `sim/Tabletop.Sim.csproj` (the `lists/*.json` glob covers `aof-3.6/lists/`; logical name `lifecycle-list-aof-3.6-<name>.json`), `sim/Lifecycle/LifecycleArmy.cs:58-62` (`Lists`, `List`), `sim/Lifecycle/LifecycleShape.cs` (`LifecycleShapes.All`)
- Test: `tests/Tabletop.Sim.Tests/Lifecycle/LifecycleArmyTests.cs`
- Modify: `sim/AGENTS.md` (The lifecycle suite: the shape; Adding a real Army Forge list: the per-rule-set folder)

**Interfaces:**
- Produces: `LifecycleArmy.Lists(string ruleSetId) → IReadOnlyList<string>` and `LifecycleArmy.List(string ruleSetId, string name)` (the embedded export for that rule set's `SuiteCatalog.EditionLabel`; an unknown name throws naming the known ones); shape `whole-lists-aof`: `Rules: RuleSets.Aof36.Id`, seats `new(0, 1, List: "vinci-wagons")`, `new(1, 2, List: "wood-elf-host")`.

- [ ] **Step 1: the lists.** Build two 1000-point lists in Army Forge, game system Age of Fantasy, force organisation on, and save each list's export body (the JSON management's import reads, `GET {ArmyForgeClient.BaseUrl}/api/tts?id=<list id>`; fetched by hand, never by a test):
  - `vinci-wagons` (Duchies of Vinci, `VU1EFPa2uODffW8D`): a Hero joined to a multi-model unit, one unit with Sergeant, Musician and Banner, a Caster, a Support Wagon (Transport(11)), a unit carrying Vinci Tech.
  - `wood-elf-host` (Wood Elves, `qtuyeoRfXKlNflK0`): a Hero joined to a unit, one unit with Sergeant, Musician and Banner, a Caster, a combined unit, a unit carrying Wild Veil, a unit with Ambush or Scout.

  Each export's `gameSystem` is `aof`, `listPoints` 950–1000, `pointsLimit` 1000.
- [ ] **Step 2: failing tests.** In `LifecycleArmyTests`: an `InlineData` per list (entries, units that join no other) on `A_whole_list_is_the_army_forge_export_with_joined_entries_counted_once`, taking the rule set; `Lists(RuleSets.Aof36.Id)` equals `["vinci-wagons", "wood-elf-host"]`; `Lists(RuleSets.Gf360.Id)` is the four it holds today; `List(RuleSets.Aof36.Id, "ratmen-clans")` throws.
- [ ] **Step 3:** Run `dotnet test tests/Tabletop.Sim.Tests --filter "FullyQualifiedName~LifecycleArmy"`; expected: FAIL.
- [ ] **Step 4:** Implement the per-rule-set lists and the shape (a name of at most 21 characters).
- [ ] **Step 5:** With the stack up (the worktree's servers, or after the branch is on the compose stack):

  ```bash
  for s in 1 2 3; do TABLETOP_SIM_LIFECYCLE_SEED=$s TABLETOP_SIM_MANAGEMENT=http://127.0.0.1:5173 dotnet run --project sim -- lifecycle --only whole-lists-aof,two-players-aof; done
  ```

  Expected: both shapes pass on each seed: the import gives `game_system = 'age-of-fantasy'`, edition 3.6; every unit of both lists deploys; the game ends by its rules. A refusal, stall or warning names the game, Ask and frames: that is the server's finding, fixed in `server/rules/opr` with an xUnit test in this task.
- [ ] **Step 6:** Commit: `git commit -m "Lifecycle: whole-lists-aof, two real Age of Fantasy lists"`

---

### Task 5.3: docs and AGENTS — **Sonnet**, last

**Files:**
- Modify: `server/rules/opr/AGENTS.md` (the opening paragraph: AoF plays its own core document and hand part; Layout: `OprGame.MarksActivationMoves`, `GfTargets.cs`; How it works: the lines the engine tasks added, checked against the code; Tests: `Sim.Aof`, `CoreAofTextTests`, the paired `[Theory]` over `Gf360Id` and `Aof36Id`; Conventions: the AoF hand part's rule and `ArmyRulesAof36Tests`)
- Modify: `scripts/ArmyBooks/AGENTS.md` (Age of Fantasy 3.6 section: the hand part is AoF's own; workflow step 3 for AoF), `sim/AGENTS.md` (The rules suite: AoF files `BooksAof.cs`, `SuiteCatalog.SpecialAof.cs`, `ArmyAof*.cs`, `SpellsAof*.cs`, `InAof`; Coverage: every set gated), `AGENTS.md` (root: nothing but the rule-set line if its wording changed)
- Modify: `docs/design/interpreter/opr-sequences.md` (the `retreating-strike` step, the generated attack-sequence, the attack-start `use_rule`), `docs/design/interpreter/effect-grammar.md` (`closest_target`, `onFail`), `docs/schema.md` (041), `docs/shipped.md` (the batch, with the six rulings)
- Modify: `docs/superpowers/specs/2026-11-29-game-modules-design.md` (the lines saying AoF plays the GF 3.6 core content and that its coverage is not gated: state the current fact, no history)
- Modify (local, never committed): `docs/handoff.md`

- [ ] **Step 1:** Grep for the superseded facts and fix each: `grep -rn "not gated\|Gates(\|GF 3.6 engine behaviour over\|AoF rules spec" --include="*.md" . | grep -v "/plans/"`.
- [ ] **Step 2:** Each AGENTS file gets a recipe where a recurring task changed: `server/rules/opr/AGENTS.md` → "Author an AoF army-book rule" (hand part entry with the dump's text → `generate --rule-set age-of-fantasy-3.6` → `ArmyRulesAof36Tests` → a game in its batch file → `suite --only army:aof-3.6:<uid>` on seeds 1–5).
- [ ] **Step 3:** `dotnet build && dotnet test` (docs name real members: a doc-comment `cref` or a pinned name fails the build where it is wrong); expected: PASS.
- [ ] **Step 4:** Commit: `git commit -m "Docs: Age of Fantasy 3.6.1 plays its own rules"` (without `docs/handoff.md`).

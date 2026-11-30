# Phase 5: Sim

### Task 5.1: Suite by rule set

**Files:**
- Modify: `sim/Scenarios/Scenario.cs:94`, `ScenarioBuilder.cs:25`, `Lifecycle/LifecycleShape.cs:20-36`, `Lifecycle/LifecycleScenario.cs:22`
  (defaults `RuleSets.Default.Id`), `sim/Suite/TestGame.cs:76`, `SuiteReport.cs:19`, `Coverage.cs` (field holds a rule-set id; default
  `RuleSets.Gf351.Id` stays), `sim/Scenarios/ScenarioCompiler.cs:57,132` (core document and snapshot `GameSystem` from the scenario's rule set),
  `sim/Suite/SuiteCatalog.cs:11-56` (suite ids `army:{Label}:{uid}`, `spells:{Label}:{uid}`; `EditionLabel` reads `RuleSet.Label`; the
  3.6 core games' edition list becomes `[Gf360, Aof36]`), `sim/Suite/SpellGames.cs` (AoF books), `sim/Suite/SuiteRunner.cs:33-34,80`,
  `sim/Run/HandPlacement.cs:170,177` (`GfEdition.Of(id)` for any shipped id), `sim/SimOptions.cs:100`.
- Test: `tests/Tabletop.Sim.Tests` (`FiredAndCoverageTests`, `SuiteCatalogTests`, `PatternCoverageTests`).

**Interfaces:**
- `Coverage` gains `bool Gates(string ruleSetId)`: false for `age-of-fantasy-3.6` until the AoF rules spec lands; a full run reports its
  uncovered AoF entries under `uncovered (reported, not gated): age-of-fantasy-3.6` and fails only on gated sets.

- [ ] **Step 1: Tests:** `Core_36_games_also_run_under_aof` (every catalog game whose edition is `Gf360` has an `@aof-3.6` twin);
  `Aof_spells_games_exist` (one `spells:aof-3.6:<uid>` per AoF book with a played spell); `Aof_coverage_is_reported_not_gated`;
  existing `army:3.6:` and `army:3.5:` ids unchanged (`SuiteCatalogTests`).
- [ ] **Step 2: Run** `dotnet test tests/Tabletop.Sim.Tests` → FAIL; implement; → PASS.
- [ ] **Step 3: Run the suite in-process** `dotnet run --project sim -- suite` → every GF game passes as before; AoF games pass; gated coverage
  holds. A failing AoF twin of a core game is a finding: report it with the game id and step.
- [ ] **Step 4: Commit** `Rules suite runs by rule set; 3.6 core and AoF spells games under Age of Fantasy`.

### Task 5.2: AoF lifecycle and full runs

**Files:**
- Create: `sim/Lifecycle/Armies/3.6/lifecycle-army-aof-*.json` (two `aof` TTS fixture lists from the AoF dump: one per team, books Dwarves and
  Orcs, ~750 pts each; `"gameSystem": "aof"`).
- Modify: `sim/Lifecycle/LifecycleShape.cs` (shape `two-players-aof`: `Rules = RuleSets.Aof36.Id`), `LifecycleArmy.cs:18-54` (fixtures by
  rule set, not edition), `LifecycleGame.Lobby.cs:17-20,98` (pick the set by rule-set id; compare `(gameSystem, edition)`),
  `sim/Lifecycle/ManagementApi.cs:17` (`ArmySummary` mirror gains `GameSystem`, `Edition`).
- Test: `tests/Tabletop.Sim.Tests` (lifecycle shape list).

- [ ] **Step 1: Test** `Shapes_include_two_players_aof`; run → FAIL; implement → PASS.
- [ ] **Step 2: Against a host game server and management from this worktree** (`docker compose stop game management`, then
  `./scripts/management` and `./scripts/game` from the worktree; management through `127.0.0.1:5173`'s proxy is the main checkout's, so call
  the host management directly on 5100 from WSL): `dotnet run --project sim -- lifecycle` → every shape passes, `two-players-aof` included;
  `dotnet run --project sim -- suite --driver socket --only aof` → passes. Restart the containers after (`docker compose start game management`).
- [ ] **Step 3: Commit** `AoF lifecycle shape`.

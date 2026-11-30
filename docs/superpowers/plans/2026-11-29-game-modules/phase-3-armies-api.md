# Phase 3: Armies and API

### Task 3.1: Armies by game system and edition

**Files:**
- Modify: `server/management/Content/Armies/ArmyForgeImport.cs` (drop `GameRules` map; `ToArmy(list, source, catalog, RuleSet ruleSet)`),
  `ArmyEndpoints.cs:53-61` (system from `RuleSets.ByListCode`, rule set from `Served`, catalog `kinds.For(ruleSet.Id)`; the
  `UnsupportedGameSystemException` message lists `RuleSets.Systems` names), `DevArmyImport.cs` (optional `RuleSet` id; default the served rule
  set of the list's system; 422 on an id not in `RuleSets.All`), `server/engine/Setup/ArmyLimits.cs` (`EditionBreach` → `RuleSetBreach`),
  `server/game/Session/GameSession.Lobby.cs:143-163`, `GameSession.EndSetup.cs:28`.
- Test: `tests/Tabletop.Management.Tests` (import), `tests/Tabletop.GameServer.Tests` (lobby, end setup, `ArmyLimitsTests`).

**Interfaces:**
- Produces: `public static string? ArmyLimits.RuleSetBreach(string armySystem, string armyEdition, string gameRules)`, null when
  `RuleSets.For(armySystem, armyEdition)?.Id == gameRules`, else `"the game plays {DisplayName(game)}; this army is {system name} {edition}"`
  (an unknown system prints its id).

- [ ] **Step 1: Write tests:**
  - `Aof_list_imports_as_age_of_fantasy` (management): an `aof` fixture list → army `GameSystem == "age-of-fantasy"`, `Edition == "3.6"`.
  - `Gf_list_imports_as_grimdark_future_3_6`.
  - `Unknown_list_code_is_refused` → `UnsupportedGameSystemException` naming the code.
  - `Aof_army_is_refused_in_a_gf_game` / `Gf_army_is_refused_in_an_aof_game` (game server `PickArmy` → `Refused(NotPermitted)`, detail
    "the game plays Grimdark Future 3.6; this army is Age of Fantasy 3.6").
  - `Legacy_aof_import_still_plays_gf`: an army row `("grimdark-future","3.6")` picks into a GF 3.6 game.
  - `Changing_rule_set_unpicks_other_system_armies`: `SetConfiguration` from GF 3.6 to AoF clears a GF 3.6 army.
- [ ] **Step 2: Run** → FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `dotnet test tests/Tabletop.Management.Tests tests/Tabletop.GameServer.Tests` → green.
- [ ] **Step 5: Commit** `Armies play a rule set by game system and edition; aof lists import as Age of Fantasy`.

### Task 3.2: Rule-set facts on the API

**Files:**
- Modify: `server/management/Games/GameRepository.cs:33-37,88` and `GameDtos.cs` (`PropertiesSummary`, `GameSummary`),
  `server/management/Content/Armies/ArmyRepository.cs` (`ArmySummary.DisplayName`), `libs/Tabletop.Protocol/Game.cs` (`GameInfo` adds
  `string? GameSystem`, `string? Edition`, `string? DisplayName`, optional, defaulted null), the game server's `GameInfo` builders
  (`Persistence/PostgresGameRows.cs`, `RowMapping`), `viewer/src/lib/protocol/wire.generated.ts` (regenerate:
  `TABLETOP_WRITE_GENERATED=1 dotnet test tests/Tabletop.Viewer.Tests`), `viewer/src/lib/api/types.ts`, `web/src/lib/api/types.ts`,
  `client/src/Core/ManagementDtos.cs` (fields added, optional).
- Test: `tests/Tabletop.Management.Tests` (endpoints), `tests/Tabletop.Protocol.Tests` (`Old_shape_still_reads`).

**Interfaces:**
- `PropertiesSummary(ContentHash, Name, GameRules, Default, GameSystem, Edition, DisplayName, Served)`.
- `GameSummary` adds `GameRules`, `GameSystem`, `Edition`, `DisplayName`.
- `ArmySummary` adds `DisplayName`.
- JSON names camelCase as today. A rule-set id not in `RuleSets.All` (an old set) gives null `GameSystem`/`Edition`/`DisplayName`, `Served` false.
- `ProtocolVersion` unchanged.

- [ ] **Step 1: Write tests:** `Properties_list_carries_rule_set_facts` (`GET /v1/properties` → the AoF row has `gameSystem`
  "age-of-fantasy", `edition` "3.6", `displayName` "Age of Fantasy 3.6", `served` true; GF 3.5 row `served` false); `Game_summary_carries_rule_set_facts`;
  `Army_summary_carries_display_name`; `Old_shape_still_reads` (a `GameInfo` JSON without the three fields deserializes, fields null; one with
  them round-trips).
- [ ] **Step 2: Run** → FAIL.
- [ ] **Step 3: Implement; regenerate `wire.generated.ts`.**
- [ ] **Step 4: Run** `dotnet test` and `cd viewer && npm test` and `cd web && npm test` → green.
- [ ] **Step 5: Commit** `Rule-set facts on the API and in GameInfo`.

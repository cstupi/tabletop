# Phase 2: Catalog, generator, AoF content

### Task 2.1: The rule-set catalog

**Files:**
- Modify: `libs/Tabletop.Content/RuleSets.cs`, `libs/Tabletop.Content/Army.cs:41` (doc comment: game-system id), every C# use of
  `RuleSets.Gf351`/`Gf360` as a string (append `.Id`), `RuleSets.EditionOf`/`RulesIdOf` callers.
- Test: `tests/Tabletop.Content.Tests/RuleSetsTests.cs`

**Interfaces:**
- Produces (spec → The rule-set catalog):
  ```csharp
  public sealed record ArmyForgeSystem(string ListCode, string Slug, int Id);
  public sealed record GameSystem(string Id, string Name, ArmyForgeSystem? ArmyForge);
  public sealed record RuleSet(string Id, string GameSystem, string Edition, string Label);
  public static class RuleSets
  {
      GameSystem GrimdarkFuture, AgeOfFantasy;                 // ("grimdark-future","Grimdark Future",("gf","grimdark-future",2)), ("age-of-fantasy","Age of Fantasy",("aof","age-of-fantasy",4))
      RuleSet Gf351, Gf360;                                    // ("grimdark-future","grimdark-future","3.5","3.5"), ("grimdark-future-3.6","grimdark-future","3.6","3.6")
      RuleSet Default;                                         // Gf360
      IReadOnlyList<GameSystem> Systems; IReadOnlyList<RuleSet> All;   // All: Gf351, Gf360 (Task 2.3 adds Aof36)
      RuleSet Of(string ruleSetId);                            // ArgumentException "No rule set named '<id>'."
      RuleSet? Find(string ruleSetId);
      GameSystem SystemOf(RuleSet r);
      RuleSet? Served(string gameSystemId);                    // grimdark-future → Gf360; age-of-fantasy → null until 2.3
      GameSystem? ByListCode(string listCode);                 // "gf" → GrimdarkFuture
      RuleSet? For(string gameSystemId, string edition);       // the rule set an army of that system and edition plays
      string DisplayName(RuleSet r);                           // "Grimdark Future 3.6"
  }
  ```
- `EditionOf`/`RulesIdOf` are removed; callers use `RuleSets.Of(id).Edition` and `RuleSets.For(system, edition)`.
- `ArmyForgeImport.GameRules` keeps mapping `aof` to `grimdark-future` in this task (Task 3.1 changes import).

- [ ] **Step 1: Write `RuleSetsTests`:** `Of("grimdark-future-3.6") == Gf360`; `Of("x")` throws `ArgumentException`; `ByListCode("gf") ==
  GrimdarkFuture`; `Served("grimdark-future") == Gf360`; `For("grimdark-future","3.5") == Gf351`; `DisplayName(Gf351) == "Grimdark Future 3.5"`;
  ids in `All` unique; every `All` entry's `GameSystem` is in `Systems`; `Default == Gf360`.
- [ ] **Step 2: Run** `dotnet test tests/Tabletop.Content.Tests --filter RuleSetsTests` → FAIL.
- [ ] **Step 3: Implement; update every caller** (`grep -rn "RuleSets\.\|EditionOf\|RulesIdOf" --include=*.cs` across `libs server sim scripts
  tests client/src`). The Godot client's uses stay compiling here; Task 4.1 removes them.
- [ ] **Step 4: Run** `dotnet build && dotnet test` → green.
- [ ] **Step 5: Commit** `One catalog of game systems and rule sets`.

### Task 2.2: Army books generator by rule set

**Files:**
- Modify: `scripts/ArmyBooks/Program.cs`, `ArmyForgeBook.cs` (`EditionOf` unchanged), `Generation.cs:40`, `RuleWriter.cs:65`,
  `BookWriter.cs`, `SpellTranslator.cs` (text-only fallback), `ReserveUnits.cs` (`FileName(ruleSetId)`), `scripts/ArmyBooks/AGENTS.md`,
  `scripts/army-books` (usage text).
- Rename (`git mv`): `server/management/Content/Armies/army-book-units.3.5.json` → `army-book-units.grimdark-future.json`,
  `army-book-units.3.6.json` → `army-book-units.grimdark-future-3.6.json`.
- Modify: `server/management/Content/Armies/ArmyBookReserves.cs` (keyed by rule-set id; `RequireFiles(IEnumerable<RuleSet>)`),
  `server/management/Program.cs:70`, `ArmyForgeImport.cs:38` (pass the rule-set id).
- Move dumps (outside git): `.superpowers/armyforge/3.5` → `.superpowers/armyforge/grimdark-future/3.5`, `3.6` → `grimdark-future/3.6` in the
  main checkout (`/home/cstupi/src/tabletop/.superpowers/armyforge/`); the generator walks up from the worktree to find it — if the worktree
  has none, pass `--from /home/cstupi/src/tabletop/.superpowers/armyforge/grimdark-future`.
- Test: `tests/Tabletop.ArmyBooks.Tests/` (`GeneratedOutputTests`, a new `UntranslatableSpellTests.cs`), `tests/Tabletop.Management.Tests`
  (reserve files).

**Interfaces:**
- Consumes: `RuleSets` (2.1); the OPR module's `GfEdition.Of(id).ContentFolder` for the output folder.
- Produces: `army-books fetch --rule-set <id>`, `army-books generate --rule-set <id>`; dump folder `<armyforge>/<gameSystem>/<edition>/`;
  `ReserveUnits.FileName(string ruleSetId) => $"army-book-units.{ruleSetId}.json"`; `ArmyBookReserves.Add(…, string ruleSetId)`.
- Fetch URLs: `/api/army-books?filters=official&gameSystemSlug={Slug}`, `/api/army-books/{uid}?gameSystem={Id}`, `/api/rules/common/{Id}`.

- [ ] **Step 1: Write `Untranslatable_spell_is_text_only`:** a fixture spell with an empty `attackType` on a non-weapon-grant effect and one
  whose `generation` names a rule its text lacks both come out `effects: []`, `played: false`, and the report lists
  `text-only spells (untranslated): <book>: <spell>`; the run exits 0.
- [ ] **Step 2: Run** → FAIL (today the run refuses and writes nothing).
- [ ] **Step 3: Implement the rule-set switch, dump layout, fetch URLs, the text-only fallback (the two refusal shapes the AoF run hit:
  empty `attackType`, and `generation names X; the text does not`), reserve-file keys.**
- [ ] **Step 4: Regenerate GF and prove nothing moved:** `./scripts/army-books generate --rule-set grimdark-future` and
  `--rule-set grimdark-future-3.6` → `git status` shows no change under `server/rules/opr/Content/` (the only diffs are the renamed units files).
  `GeneratedOutputTests` and both hash pins green.
- [ ] **Step 5: Run** `dotnet test tests/Tabletop.ArmyBooks.Tests tests/Tabletop.Management.Tests tests/Tabletop.GameServer.Tests` → green.
- [ ] **Step 6: Commit** `Army books generator and reserve units keyed by rule set`.

### Task 2.3: The Age of Fantasy 3.6 rule set

**Files:**
- Modify: `libs/Tabletop.Content/RuleSets.cs` (`Aof36 = ("age-of-fantasy-3.6","age-of-fantasy","3.6","aof-3.6")`, in `All`;
  `Served("age-of-fantasy") == Aof36`), `server/rules/opr/GfEdition.cs` (`Aof36` instance; `Of` reads a dictionary of the three),
  `server/rules/opr/GfRules.cs` (`GrimdarkFutureRules.Aof36`), `server/rules/opr/OprModule.cs` (plays the third id).
- Create: `server/rules/opr/Content/age-of-fantasy-3.6/core.properties.json` (GF 3.6's, `name` "Age of Fantasy v3.6.1", `gameRules`
  "age-of-fantasy-3.6"), `army-rules.part.json` and `relic-wargear.part.json` (GF 3.6's with `gameRules` changed), and through the generator
  `army-books/*.book.json`, `army-book-rules.part.json`, `server/management/Content/Armies/army-book-units.age-of-fantasy-3.6.json`.
- Test: `tests/Tabletop.GameServer.Tests/ContentFoldersTests.cs`, `GameModulesTests.cs`, `tests/Tabletop.Content.Tests/RuleSetsTests.cs`,
  `tests/Tabletop.GameServer.Tests/GfOptionsTests.cs` (every option described under the third edition).

**Interfaces:**
- `GfEdition.Aof36` = `V360 with { Id = "age-of-fantasy-3.6", Name = "Age of Fantasy v3.6.1", ContentFolder = "age-of-fantasy-3.6" }`.

- [ ] **Step 1: Write tests:** `Three_rule_sets_are_embedded_each_in_its_folder` (extends today's two-edition test: names
  "Age of Fantasy v3.6.1"; `EmbeddedPart(…, "age-of-fantasy-3.6", GeneratedPartName).GameRules == "age-of-fantasy-3.6"`; 41 AoF book
  resources); `Aof_resolves_to_the_3_6_engine` (`GameModules.Shipped.Resolve("age-of-fantasy-3.6")` is a `GrimdarkFutureRules` whose
  `GfEdition.Of(id) == GfEdition.Aof36`); `RuleSetsTests.Served_aof_is_aof36`, `For("age-of-fantasy","3.6") == Aof36`.
- [ ] **Step 2: Run** → FAIL.
- [ ] **Step 3: Fetch and generate:** `./scripts/army-books fetch --rule-set age-of-fantasy-3.6` (writes
  `.superpowers/armyforge/age-of-fantasy/3.6/`), then `generate --rule-set age-of-fantasy-3.6`. Read the report: expect four text-only spells
  (Curse of the Huntress, Ancestral Guidance, Elemental Form ×2) and the 24 AoF-only names under `no description`; record both lists in
  `scripts/ArmyBooks/AGENTS.md` → AoF.
- [ ] **Step 4: Add the catalog entry, edition, rules instance, module id, core and hand parts.**
- [ ] **Step 5: Run** `dotnet build && dotnet test` → green; the GF pins unchanged.
- [ ] **Step 6: Commit** `Age of Fantasy 3.6 rule set with its 41 army books`.

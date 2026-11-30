# Phase 4: the suite

Spec: `2026-11-29-aof-3-6-1-rules-diff-army-books.md` → How each entry is verified. Every task: Opus. Read `sim/AGENTS.md` → The rules suite and → Writing a suite game that holds first. A game's checks quote the AoF text and state the rule's number as a literal; a rule's book is one that prints it (`grep -l '"name": "<rule>"' .superpowers/armyforge/age-of-fantasy/3.6/books/*.json`). Each game passes `suite --only <game>@aof-3.6 --seed N` for N = 1..5 before its task commits. A rule the engine plays wrongly is fixed in `server/rules/opr` with an xUnit test in the same task; a game is pinned (`Pinned`) only for a defect the task cannot fix, and the report names it.

---

### Task 4.1: scaffolding, the core games, the kept games, the patterns — first, after 2.10

**Files:**
- Create: `sim/Suite/BooksAof.cs` (the 40 books with units as `(string Uid, string Army)` fields and `ByUid`, the shape of `Books36.cs`; uids and names from `.superpowers/armyforge/age-of-fantasy/3.6/index.json`)
- Create: `sim/Suite/SuiteCatalog.SpecialAof.cs`, `sim/Suite/SuiteCatalog.ArmyAof.cs`, and the empty batch files `SuiteCatalog.ArmyAofA.cs`, `B`, `C`, `E`, `F`, `G`, `SuiteCatalog.SpellsAof.cs`, `SpellsAof1.cs`–`SpellsAof4.cs`
- Modify: `sim/Suite/SuiteCatalog.cs` (`InAof`), `SuiteCatalog.Army.cs:18` (`Army()`), `SuiteCatalog.Special.cs` (`Special()`), `SuiteCatalog.Spells36.cs` (`SpellsAof36` reads `SpellTablesAof`), `SuiteCatalog.Army.Patterns.cs`
- Test: `tests/Tabletop.Sim.Tests/Suite/ArmyGamesTests.cs`, `SpecialGamesTests.cs`, `PatternCoverageTests.cs`, `SuiteSelectionTests.cs`

**Interfaces:**
- Produces:
  - `public static TestGame InAof(this TestGame game)` (`Edition = RuleSets.Aof36.Id`, no Grimdark twin; the run is named `<name>@aof-3.6`).
  - `ArmyGames.KeptAof`: `(string Name, string Uid)[]`, one row per 3.6 army game replayed on an AoF book, and `RequoteAof` (`IReadOnlyDictionary<string, (string Old, string New)[]>`), both read by `ArmyGames.ArmyAof` as `Kept36`/`Requote36` are by `Army36`.
  - `ArmyGames.ArmyAofA`, `ArmyAofB`, `ArmyAofC`, `ArmyAofE`, `ArmyAofF`, `ArmyAofG` (`IReadOnlyList<TestGame>`, empty here), all in `Army()`.
  - `SpellTablesAof.Setups`, `.Dice`, `.Checks` (`IReadOnlyDictionary<string, …>` keyed by book uid, the types of `SpellTables36`), merged from four partial tables `SpellTablesAof1`–`4` (empty here).

- [ ] **Step 1: failing tests.**

  ```csharp
  [Fact] public void Every_kept_AoF_game_plays_on_a_book_that_prints_its_rule()   // KeptAof: the 3.6 game exists; BooksAof.ByUid holds the uid; the AoF set's entry text equals the 3.6 entry's after RequoteAof
  [Fact] public void Every_hand_rule_kept_word_for_word_has_a_kept_game()         // the AoF hand names whose text equals the 3.6 hand text ⊆ covers of KeptAof games
  [Fact] public void The_AoF_set_has_a_pattern_game_per_pattern()                 // Aura, Buff, Mark, Debuff under RuleSets.Aof36.Id
  [Fact] public void An_AoF_game_is_named_with_its_label_and_has_no_twin()        // InAof: one run, "<name>@aof-3.6"
  ```
- [ ] **Step 2:** Run `dotnet test tests/Tabletop.Sim.Tests --filter "FullyQualifiedName~Suite"`; expected: FAIL.
- [ ] **Step 3:** Implement the scaffolding; fill `KeptAof` from the 3.6 army games (`Army36`'s kept and batch games) whose covered rule the AoF hand part keeps word for word, each on an AoF book that prints the rule; D's five rules (Mind Control, the three Unpredictables, Versatile Expert) are kept games with a `RequoteAof` row.
- [ ] **Step 4: the core games** (`SuiteCatalog.SpecialAof.cs`, `.InAof()`):
  - `special-command-group`: one unit with a Sergeant, a Musician and a Banner. Exact checks: `AoF p.13 Sergeant: "This model gets AP(+1) on its weapons when attacking."` (the Sergeant's shots block at -1, the others' at 0); `AoF p.13 Musician: "This model and its unit move by +1” when taking move actions."` (allowances 7, 13, 13); `AoF p.13 Banner: "This model and its unit get +1 to Morale Test rolls triggered by shooting/melee."` (the morale roll's `Banner` +1, keyed `DiceFix`).
  - `special-brace-and-parry`: `AoF p.13 Brace(X): "Enemies charging this unit get -X total Impact rolls, unless this unit is Fatigued."` (Impact(3) against Brace(1): 2 dice; charged again that round: 3); `AoF p.14 Parry(X): "… roll X dice per model with this rule in it, up to as many dice as hits taken. For each 6+ one hit is ignored"` (Parry dice count and the blocked hits).
- [ ] **Step 5: the pattern games.** One game per pattern on an AoF book carrying a wrapper of it (`with { Pattern = … }`), under `InAof`.
- [ ] **Step 6:** Run `dotnet run --project sim -- suite --only special,army:aof-3.6` on seeds 1–5 and `dotnet test tests/Tabletop.Sim.Tests`; expected: PASS. The AoF `uncovered (reported, not gated)` line now lists only the A, B, C, E, F, G rules and spells without exact checks.
- [ ] **Step 7:** Commit: `git commit -m "Suite: AoF books, core games for Command Groups, Brace and Parry, kept and pattern games"`

---

### Tasks 4.2–4.6: the army batches — parallel after 4.1

Each task fills one file (`ArmyGames.ArmyAof<X>`), adds its helper checks beside the games (a `SuiteCatalog.ArmyAof<X>.Checks.cs` when the file would pass 400 lines), and adds a row per game to `ArmyGamesTests`' catalog assertions. Steps for each:

- [ ] Write the games and exact checks for the task's rules, one `Game(...)` or `Carried(...)` per rule with `.InAof()`, covering the Enhanced form in the base's game where the spec's check needs both.
- [ ] Run `dotnet run --project sim -- suite --only <the batch's games> --seed N` for N = 1..5; expected: PASS.
- [ ] Run `dotnet test tests/Tabletop.Sim.Tests`; expected: PASS.
- [ ] Commit: `git commit -m "Suite: AoF army batch <X>"`

| Task | File | Rules (book) | The exact check shows |
| --- | --- | --- | --- |
| 4.2 | `ArmyAofA.cs` | Ferocious, Havocbound, Warbound, Versatile Warrior, Lucky (Halflings), Buccaneer (Sky-City Dwarves), Destroyer (Ogres), Vinci Tech (Duchies of Vinci) and the Enhanced form of each but Versatile Warrior | Two enemy units at fixed, different distances, both valid targets; the rule's unit shoots each in turn (two activations, `AskPicks` by unit name) and charges each: the effect on every occasion against the closest, on none against the farther (`When.Shooting`, `When.Charging` occasions, never selected by `Applied`); with the Enhanced form granted, on both. Buccaneer: nothing on a charge. |
| 4.3 | `ArmyAofB.cs` | Guarded, Sturdy, Hold the Line, Screened, Changebound, Empyrean Spirit (Ghostly Undead), Shadowborn, Wild Veil (Wood Elves), Ranged Shrouding, Melee Shrouding, Versatile Defense, Angelic Blessing (Kingdom of Angels) and Enhanced Sturdy, Hold the Line, Changebound, Empyrean Spirit, Angelic Blessing, Shadowborn, Wild Veil | The holding unit is shot (or charged) four times by scripted enemies: before its activation in round one (acts), after its Hold (acts), in round two after its Advance (does not act), in round three before its activation (acts again). With the Enhanced form granted from round two, the post-Advance occasion acts. `holdByImmobile: false`: the unit must be free to Advance. |
| 4.4 | `ArmyAofC.cs`, `ArmyAofE.cs` | C: Fragment, Obliterate, Reap. E: the 22 names of the spec's E table | C: a successful raw 4, 5 and 6 each re-rolled (keyed `DiceFix` on the block), a failed 4 not. E: the 3.6 game of the rule whose rows it takes, under the AoF name and quote; Unmovable and Vale Oath rally on a fixed 4 and not on 3; Enhanced Vale Oath on 3; Drakesworn's placement (`Evidence`: the `after-deploy` Ask and the unit's position). |
| 4.5 | `ArmyAofF.cs` | Bane in Melee, Brace in Melee, Takedown when Shooting, Piercing Fighter, Great Sergeant, Great Banner, Great Musician, Defense Buff, Piercing Fighting Mark, Predator Fighter, Grounded Protection | AP -2 on the Great Sergeant's blocks; the picked unit's next morale roll +1 and the one after +0 (Great Banner), its next move +1" (Great Musician), its next block +1 (Defense Buff); the Mark's AP(+1) on the first melee attack against the marked unit only; Impact dice less 1 (Brace in Melee); Predator Fighter's `extra_attacks` in melee and none when shooting; Grounded Protection's 5+ beside terrain and no roll in the open. |
| 4.6 | `ArmyAofG.cs` | Traversal, Ethereal, Grounded Speed, Piercing Feat, Precision Feat, Reckless Piercing, Retreating Strike, Bloodthirsty Fighter | Traversal: a path through an enemy unit accepted (the move's segments cross its perimeter). Ethereal: the placement within 6", then an Advance of 0". Grounded Speed: an 8" Advance from beside a wood, 6" from the open. Feats: `use_rule` answered Yes once, the AP or +1 on that attack, no Ask on the next. Reckless Piercing: fixed die 2 (AP +1 on its attacks this round) and, in a second game, fixed 1 (AP +1 on attacks against it). Retreating Strike(X): X × models dice after the melee, 6+ wounds unblocked, once in the round. Bloodthirsty Fighter: fixed blocks 1, 1, 5 give two more attacks; their blocks give none. |

---

### Tasks 4.7–4.10: the spell tables — parallel after 4.1

Each task writes `SpellTablesAof<n>` (`SuiteCatalog.SpellsAof<n>.cs`): for each of its ten books a `SpellSetup` where the default does not reach the check (`TargetModels`, `TargetTough`, `TargetDefense`, `Rules`, `TargetRules`, `Aimed`), the dice (`Passes`, `Blocks`, keyed fixes) and one exact check per spell quoting `spells[].effect`. A spell whose effect is a 3.6 spell's under another name reuses that spell's check helper from `SuiteCatalog.Spells36.Checks.cs` with the AoF quote; a new shape (a grant of an A, B or G rule) gets a helper in the task's file. A spell two books share is checked in each book's game.

- [ ] Write the tables; `SpellTablesAof.Setups`/`Dice`/`Checks` already merge the four.
- [ ] Run `dotnet run --project sim -- suite --only spells:aof-3.6:<uid>` for each of the ten books on seeds 1–5; expected: PASS, every spell of the book listed with an exact check in the coverage table.
- [ ] Run `dotnet test tests/Tabletop.Sim.Tests --filter "FullyQualifiedName~SpellGames"`; expected: PASS (add the AoF row to the per-set assertion that every played spell has an exact check).
- [ ] Commit: `git commit -m "Suite: AoF spell tables <n>"`

| Task | File | Books |
| --- | --- | --- |
| 4.7 | `SpellsAof1.cs` | Eternal Wardens, Giant Tribes War Disciples, Halflings, Havoc Dwarves, Orcs, Sky-City Dwarves, Saurians, Change Disciples, Daemons of Lust, Giant Tribes Plague Disciples |
| 4.8 | `SpellsAof2.cs` | Chivalrous Kingdoms, Giant Tribes, Dark Elves, Volcanic Dwarves, Giant Tribes Lust Disciples, Deep-Sea Elves, Dragon Empire, Havoc Warriors, Daemons of War, Dwarves |
| 4.9 | `SpellsAof3.cs` | Kingdom of Angels, Beastmen, War Disciples, Duchies of Vinci, Ossified Undead, High Elves, Giant Tribes Change Disciples, Shadow Stalkers, Human Empire, Ogres |
| 4.10 | `SpellsAof4.cs` | Ghostly Undead, Goblins, Vampiric Undead, Wood Elves, Mummified Undead, Ratmen, Plague Disciples, Daemons of Plague, Daemons of Change, Lust Disciples |

Rift Daemons (`iyUdWzeRKZ5I4deV`) has no unit and no spell: no game.

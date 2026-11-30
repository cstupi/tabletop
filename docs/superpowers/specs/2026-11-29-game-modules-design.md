# Game modules: engine, rules modules and one rule-set catalog

Age of Fantasy 3.6 (OPR, Army Forge game system 4) is the next rule set. StarCraft: Tabletop Miniature Game is a later,
different game. This design splits the game server so that a game is a module on a game-agnostic engine, declares every
rule set once, and adds Age of Fantasy as the first rule set built on that split. The AoF rule differences are a separate
spec (`2026-11-29-aof-3-6-1-rules-diff.md`, to write); this one carries AoF only as far as a playable rule set on the GF 3.6
engine behaviour with AoF army books.

## Why

- A rule set today is hard-coded in about fifteen places across six deliverables: `RuleSets`/`ArmyEditions`
  (`libs/Tabletop.Content`), `GameRulesRegistry.Resolve` and `GfEdition.Of` (switches), `ArmyForgeImport.GameRules`
  (`aof` → `grimdark-future`), `ArmyLimits.EditionBreach` ("Grimdark Future" text), `ArmyBookReserves` files keyed by
  edition, the Godot client (`TeamColumns`, `LobbyView`, `ManagementDtos`), the viewer (`EDITION_OF`), the web app
  (`SYSTEMS`), the sim (defaults, suite ids, `ScenarioCompiler`), and `scripts/ArmyBooks` (slug, `gameSystem=2`, folders).
- An edition is keyed by version alone ("3.5" | "3.6"); AoF 3.6 collides with GF 3.6.
- Nothing stops engine code from naming Grimdark Future: one assembly holds engine, rules and host.
- A second game (StarCraft TMG) needs a rules module beside OPR's, a client that learns a game's rule sets from the server,
  and an engine boundary the compiler enforces.

## Goals

1. Three server assemblies with a compile-enforced direction: engine ← rules modules ← host.
2. One declaration per game system and rule set, in `libs/Tabletop.Content`; every C# deliverable reads it; the Godot
   client, viewer and web app read the same facts from the API and hold no rule-set list.
3. An army plays a rule set when its game system and edition both match the rule set's.
4. Age of Fantasy 3.6 registered, its 41 official books generated, AoF lists importing as AoF, and AoF games playable.
5. No game moves property set: every content hash is byte-identical before and after the split.
   `GameModulesTests.Seeded_hashes_match_the_pins` pins the 3.5.1, 3.6 and AoF 3.6 hashes.

## Non-goals

- Runtime plugin loading or third-party modules. Modules are projects in this repo, compiled into the game server.
- Generalising `IGameRules`. Its OPR-only members (`InCover`, `DeployInside`, `MayDeployInside`, `MaySetAside`,
  `SetAsideRules`, `MarkerRange`) already default to empty, so a module that lacks the mechanic implements nothing. The
  interface is reshaped when StarCraft is designed, against its rulebook.
- Removing OPR vocabulary from the engine. Known sites, for the StarCraft design: `EffectKind.RemoveSpellTokens`,
  `TargetResult.MoraleTest`, `TargetModifier.Cover`, `TargetTerrain`, `CatalogKind.Spell` and spell targeting
  (`Properties/PropertySet.cs`, `PropertySetDocument.cs`, `PostgresPropertiesStore` `book_spell`), `AttackKind` and spell
  reach (`Effects/Interaction.cs`, `Conditions.cs`, `LiveProperties.cs`), cover in `Interpreter/Sight.cs`,
  `Battlefield.cs`, `Effects/RollEffects.cs`, `Dice/RollPlan.cs`, `Dice/Roller.cs`, OPR menu edits in
  `Dispatch/MenuTranslation.cs`, OPR stat names in `Setup/ArmyLimits.cs`, and in `libs/Tabletop.Protocol`
  `Projection.WoundsThisActivation`, `Projection.SpellTokens`, `State.Inside`, `CoverVerdict`.
- The AoF rule differences (Brace, Command Groups, no Aircraft or Transport, the 24 AoF-only rule names, the GF 3.6.1
  wording changes). Their spec follows this one.
- A points limit. No deliverable enforces one; AoF's 750/1500 scale changes nothing here.

## Anti-goals

- A refactor that repins a game or changes a content hash.
- A client release needed to add a rule set.
- Engine code that tests a rule-set id or game system.

## Approaches

1. **In-repo module assemblies with a shared catalog (chosen).** Engine, OPR rules and host become projects; rule sets
   are declared once in `libs/Tabletop.Content`; clients read rule-set facts from the API. The compiler enforces the
   boundary; deploy stays one image.
2. **Keep one assembly, add AoF through the existing switches.** Cheapest for AoF; every later game repeats the
   fifteen-site edit and nothing enforces the boundary.
3. **Runtime-loaded game DLLs.** Rejected: no in-process sandbox in .NET, replay depends on rules code the owner did not
   review, the SDK is not stable, and the Godot client cannot load server plugins.

The owner chose 1, AoF first, shaped so StarCraft fits later.

## Design

### Projects

| Project | Path | Namespace root | Holds | References |
| --- | --- | --- | --- | --- |
| `Tabletop.Engine` | `server/engine/` | `Tabletop.Engine` | `Engine/`, `Interpreter/`, `Effects/`, `Properties/` (all but `PostgresPropertiesStore`), `Dice/`, `Log/` (all but `PostgresEventLog`), `Scheduler/`, `Dispatch/`, `Setup/`, `Rules/IGameRules.cs`, `Rules/IRulesEngine.cs`, `Rules/InertEngine.cs`, new `Modules/` | Geometry, Content, Protocol |
| `Tabletop.Rules.Opr` | `server/rules/opr/` | `Tabletop.Rules.Opr` | today's `Rules/GrimdarkFuture/` and `Content/` | Engine, Geometry, Content, Protocol |
| `Tabletop.GameServer` | `server/game/` (stays) | `Tabletop.GameServer` | `Auth/`, `Configuration/`, `Session/`, `Persistence/`, `PostgresPropertiesStore`, `PostgresEventLog`, `Program.cs` | Engine, Rules.Opr, libs |

- Namespaces follow the move: `Tabletop.GameServer.<Folder>` becomes `Tabletop.Engine.<Folder>` for engine folders, and
  `Tabletop.GameServer.Rules.GrimdarkFuture` becomes `Tabletop.Rules.Opr`. Type names keep their `Gf` prefix: AoF is
  a variant of the GF engine, and renaming 58 files and 190 test files buys nothing.
- The engine's only GF reference today is `GameRulesRegistry` in `Rules/IGameRules.cs`; it moves to the host as the
  module registry (below). Engine folders reference no host folder except `Dispatch/MenuLimits.cs` → `Setup/`, and
  `Setup/` moves with the engine.
- A later game is `server/rules/<game>/Tabletop.Rules.<Game>`, referenced by the host.

### The rule-set catalog (`libs/Tabletop.Content`)

`RuleSets.cs` becomes the one declaration of game systems and rule sets, read by the servers, sim and generator:

```csharp
public sealed record ArmyForgeSystem(string ListCode, int Id);                 // "gf", 2; the Army Forge slug is GameSystem.Id
public sealed record GameSystem(string Id, string Name, ArmyForgeSystem ArmyForge, string ImportsAs);   // ImportsAs: a rule-set id
public sealed record RuleSet(string Id, string GameSystem, string Edition);
public sealed record RuleSetFacts(string Id, string GameSystem, string Edition, string DisplayName);

public static class RuleSets
{
    public const string Gf351Id = "grimdark-future", Gf360Id = "grimdark-future-3.6", Aof36Id = "age-of-fantasy-3.6";
    public const string DefaultId = Gf360Id;
    public static readonly GameSystem GrimdarkFuture = new("grimdark-future", "Grimdark Future", new("gf", 2), Gf360Id);
    public static readonly GameSystem AgeOfFantasy  = new("age-of-fantasy", "Age of Fantasy", new("aof", 4), Aof36Id);
    public static readonly RuleSet Gf351 = new(Gf351Id, "grimdark-future", "3.5");
    public static readonly RuleSet Gf360 = new(Gf360Id, "grimdark-future", "3.6");
    public static readonly RuleSet Aof36 = new(Aof36Id, "age-of-fantasy", "3.6");
    public static RuleSet Default => Gf360;
    public static IReadOnlyList<GameSystem> Systems { get; }
    public static IReadOnlyList<RuleSet> All { get; }
    public static RuleSet Of(string ruleSetId);                     // throws on an unknown id
    public static GameSystem? ByListCode(string armyForgeListCode); // "gf" | "aof"
    public static RuleSetFacts? Facts(string ruleSetId);            // null outside All
    public static string DisplayName(string gameSystem, string edition);   // "{system name} {edition}"
    public static string? Breach(string armySystem, string armyEdition, RuleSet game);   // why the army cannot play the game; null when it can
}
```

- Code names a rule set by its record (`RuleSets.Gf360`, `.Id`); constants (`RuleSets.Gf360Id`) serve attributes and default arguments.
- Ids already stored keep their values: `grimdark-future` and `grimdark-future-3.6` in `game.game_rules`,
  `properties.game_rules`; `grimdark-future` in `army.game_system`.
- Players see `RuleSets.DisplayName`: "Grimdark Future 3.5", "Grimdark Future 3.6", "Age of Fantasy 3.6". The sim's suite ids
  keep their segments (`army:3.5:<uid>`, `army:3.6:<uid>`, `army:aof-3.6:<uid>`): `SuiteCatalog.EditionLabel` gives the edition,
  after the system's Army Forge list code outside Grimdark Future.
- A rule set's display name stays its core document's `name` ("Age of Fantasy v3.6.1").
- `ArmyEditions` keeps "3.5" and "3.6" as values; an edition is read only together with a game system.

### Game modules (`Tabletop.Engine/Modules`)

```csharp
public interface IGameModule
{
    IReadOnlyList<RuleSet> RuleSets { get; }           // the records of RuleSets.All this module plays
    IGameRules Rules(string ruleSetId);                 // UnknownGameRulesException for another id
    IReadOnlyList<PropertySetDocument> Documents();     // one composed document per rule set; the module owns its resource layout
}
```

- `OprModule` (`Tabletop.Rules.Opr`) derives everything from one table, `GrimdarkFutureRules.All`: a `GrimdarkFutureRules`
  per row of `RuleSet`, `OprCore Core`, `OprGame Game` and `ContentFolder`; construction refuses a game whose system is not the
  rule set's. Adding an OPR rule set is one row there plus its content folder.
  - `OprCore` is the OPR core version: `V351` and `V36` (3.6.1, which Grimdark Future 3.6 and Age of Fantasy 3.6 both
    play), each the record of what differs between them. Rules code reads it as `OprCore.Of(state)` (`state.Rules` as
    `IOprRules`, which `GrimdarkFutureRules` implements and a wrapping rules forwards) or, inside the rules, as `Core`.
  - `OprGame` is the OPR game (`OprGame.GrimdarkFuture`, `OprGame.AgeOfFantasy`; `OprGame.Of(state)`): its `GameSystem`
    alone; per-game switches belong to the AoF rules spec.
  - `Documents()` composes each rule set's `Content/<ContentFolder>/`: `core.properties.json` with the folder's
    `*.part.json` and `army-books/*.book.json` (`PropertiesSeeder.Compose`). `OprModule.Part(ruleSetId, fileName)` reads one
    file of a folder, for tests, the sim and the generator's checks.
- `GameModules` (host): built from the module list in `Program.cs`; `Resolve(ruleSetId)` replaces
  `GameRulesRegistry.Resolve`. Construction fails unless every `RuleSets.All` record has exactly one module, every module's
  record is the catalog's, and every module gives exactly one document per rule set it plays and none for another. `GameModules.Documents`
  is every module's documents. `SessionServices.Modules` is a required parameter: the host passes its registered
  `GameModules`, tests and the sim pass `GameModules.Shipped`.
- `PropertiesSeeder` takes `GameModules.Documents`. Seeding, `CurrentProperties`, `EffectAliases` and repinning are unchanged.

### Armies and editions

- An army plays a rule set when `army.game_system == ruleSet.GameSystem` and `army.edition == ruleSet.Edition`. One
  function decides it: `RuleSets.Breach(armySystem, armyEdition, game)` answers null, or the player-facing reason
  "{army display name} list; this game plays {game display name}", plus "; re-import it from Army Forge" when the army is of
  the game's system and its edition is not that system's `ImportsAs` rule set's. The game server calls it from the host
  (`GameSession`: `PickArmy`, the waiting-for-players `PickArmy`, `EndSetup`, and the lobby's unpick of armies that do not
  play a new rule set); management calls it for `GET /v1/armies?gameRules=`. The engine holds no compatibility code.
- Import: `RuleSets.ByListCode(list.GameSystem)` gives the system; its `ImportsAs` gives the rule set and so the edition and
  the catalog (`kinds.For(ruleSet.Id)`). `aof` lists become `game_system = 'age-of-fantasy'`.
- Existing armies imported from `aof` lists carry `grimdark-future` and their units hold AoF data resolved against GF
  books; nothing stored distinguishes them. They stay as they are; the owner re-imports an AoF list to play it as AoF.
- Reserve-unit files are renamed from edition keys (`army-book-units.3.5.json`, `.3.6.json`) to rule-set keys:
  `army-book-units.grimdark-future.json`, `.grimdark-future-3.6.json`, `.age-of-fantasy-3.6.json`.
  `ArmyBookReserves.RequireFiles(IEnumerable<RuleSet>)` replaces the `ArmyEditions` call at `server/management/Program.cs:70`
  and requires one file per rule set (every game system has an Army Forge source).
- `army.game_system` and `army.edition` are unconstrained: migration `040_army_edition_unchecked.sql` drops
  `army_edition_check`, so a rule set of a new edition needs no migration; the import's catalog lookup validates the pair. Migration `039_text_only_spells.sql` drops
  `catalog_entry_played_check`: generated books carry text-only spells (`played: false`), which `PropertySet.SpellsOf` leaves out. `docs/data-model.md:349-351` and the `Army` doc comment
  (`libs/Tabletop.Content/Army.cs:41`) change from "the GameRules identifier" to the game-system id; `docs/schema.md` gains
  the column's description.

### The API carries rule-set facts

- One facts record, `RuleSetFacts(Id, GameSystem, Edition, DisplayName)` from `RuleSets.Facts(id)`, rides as a nested
  `ruleSetFacts` object (null for an id outside the catalog). The server computes it from the rule-set id each carrier already
  holds, so no caller sets or forgets it: `GameInfo.RuleSetFacts` (Welcome, `GET /v1/games/{id}`), `GameSummary.RuleSetFacts`
  (beside `gameRules`), `PropertiesSummary.RuleSetFacts`. A client reads the wire's copy: `GameInfo.RuleSetFacts` takes a
  deserialized value over its own catalog's (holding it only when it differs), and the Godot client's `GameSummary` and the
  viewer's types read the field as sent, so a rule set the client's catalog lacks still shows its name.
- `GET /v1/properties` (`PropertiesSummary`) also carries `default`, computed.
- `ArmySummary` and `Army` carry `displayName` ("Grimdark Future 3.6", computed from system and edition). `GET /v1/armies`
  takes an optional `gameRules` (422 for an id outside the catalog) and then sets each army's `disabledReason`
  (`RuleSets.Breach`; null when it plays that rule set).
- The clients decide nothing: the Godot client (`LobbyView.ArmyOptions`, `TeamColumnsPanel`, `WaitingPanel`) and the viewer
  (`armyOptions`, `TeamColumns.svelte`, `WaitingPanel.svelte`, `LobbyPage`, `SetupTools`) list armies through
  `GET /v1/armies?gameRules=<the game's>`, show `disabledReason`, and order the playable first. Where players see a game's
  rules (Godot `HeaderView.RuleSetLine`, `HomeView`, `TeamColumns`; viewer `ruleSetText`, `homeView`, `teamColumns`), they
  show the facts' `displayName`, falling back to the set's name only when the facts are null. The web app shows
  `displayName` on army cards.
- The web app's army icon stays a presentation map keyed by `gameSystem` (`age-of-fantasy` → fantasy), defaulting to the
  grimdark icon for any other system.
- `TabletopProtocol` version: `ruleSetFacts` is added and computed, so the protocol version does not change.

### Army books generator (`scripts/ArmyBooks`)

- `--rule-set <id>` replaces `--edition`; the Army Forge slug, game-system id, edition and list code come from the
  catalog; the content folder from the OPR module's table (`GrimdarkFutureRules.Of(id).RuleSet.ContentFolder`).
- Dumps live at `.superpowers/armyforge/<game-system>/<edition>/`; the two GF dumps move from
  `.superpowers/armyforge/3.5` and `3.6` (the 3.5 backup at `/home/cstupi/backups/armyforge-gf-3.5-2026-10-29/` is
  unchanged).
- Fetch reads `/api/army-books?filters=official&gameSystemSlug=<slug>`, `/api/army-books/<uid>?gameSystem=<id>`,
  `/api/rules/common/<id>`.
- `SpellTranslator`'s one translation table (Army Forge effect id → rows) decides both the translation and whether an
  effect id is known.
- `BookWriter` stamps the rule-set id; `Generation`/`RuleWriter`'s `rulesId != RulesIdOf("3.5")` tests become
  `edition != "3.5"`.
- For AoF the current run refuses four spells (Curse of the Huntress and Ancestral Guidance: empty attack type;
  Elemental Form in Giant Tribes and Human Empire: AP(1) in `generation`, absent from the text). The generator writes
  those spells text-only, the way it treats an unknown `attackType`, and lists them in its report.
- `generate --rule-set age-of-fantasy-3.6` writes `server/rules/opr/Content/age-of-fantasy-3.6/army-books/`,
  `army-book-rules.part.json`, and `server/management/Content/Armies/army-book-units.age-of-fantasy-3.6.json`.

### AoF content

`server/rules/opr/Content/age-of-fantasy-3.6/`:

- `core.properties.json`: a copy of GF 3.6's with `name` "Age of Fantasy v3.6.1" and `gameRules`
  `age-of-fantasy-3.6`. Its rule changes are the AoF rules spec's.
- `army-rules.part.json`: a copy of GF 3.6's hand part, `gameRules` `age-of-fantasy-3.6`.
- Generated books and the generated part.
- The 24 AoF-only rule names (Army Forge gives no text) are written text-only by the generator until the AoF rules spec
  authors them.

### Sim and tests

- Sim defaults read `RuleSets.Default`; suite ids use `SuiteCatalog.EditionLabel`; `ScenarioCompiler`'s static `CoreProperties`
  (`:57`, fixed to `Gf351`) and the snapshot's `GameSystem` (`:132`) read the scenario's rule set; `SuiteRunner` and
  `HandPlacement` resolve through `GameModules`, `OprModule.Part` and `GrimdarkFutureRules.Of`.
- The lifecycle (`dotnet run --project sim -- lifecycle`) gains an AoF shape: import an `aof` fixture list, create a game
  on `age-of-fantasy-3.6`, play to the end.
- The suite runs every 3.6 core game under `age-of-fantasy-3.6` as well (the core rules are identical), and
  `spells:aof-3.6:<uid>` for the AoF books (generated by `SpellGames`). Hand-written army games for AoF books belong to the
  AoF rules spec; until it lands, the coverage gate (`sim/Suite/Coverage.cs`) reports the AoF set's uncovered entries
  without failing on them.
- Tests keep one `Tabletop.GameServer.Tests` project referencing all three assemblies; they read content through
  `GameModules.Shipped.Documents` and `OprModule.Part`. `GameModulesTests` pins the 3.5.1, 3.6 and AoF 3.6 hashes; they must
  not move. `ContentFoldersTests` checks each folder's files, books and `gameRules`.
- AoF ships in the same batch as this refactor, visible to every player; the AoF rules spec follows before the batch is
  tagged.

### Build and deploy

- `Tabletop.sln` adds the two projects. `Directory.Build.props` covers them unchanged.
- `server/game/Dockerfile` also copies `server/engine/` and `server/rules/`. Compose and the deploy files keep
  `server/game/Dockerfile` and `server/game/Tabletop.GameServer.csproj`.
- `scripts/ArmyBooks` and `sim` reference `Tabletop.Rules.Opr` (and through it the engine) instead of the game server
  where they need only rules and engine types.

### Docs

- `AGENTS.md` (Where things are: `server/engine/`, `server/rules/`), new `server/engine/AGENTS.md` and
  `server/rules/opr/AGENTS.md` (with a "Add a rule set" recipe and an "Add a game module" recipe),
  `server/game/AGENTS.md` trimmed to the host.
- `docs/architecture.md` → "Where data stops, for now": AoF is a rule set of the OPR module; StarCraft TMG is the second
  game, at which `IGameRules` and the engine's OPR vocabulary are generalised. "What is actually shared" and
  "Repository layout" show the three projects.
- `docs/design/README.md`, `docs/design/game-server/design.md`, `docs/design/interpreter/design.md` layout sections.
- `scripts/ArmyBooks/AGENTS.md`: `--rule-set`, dump layout, AoF.

## Left to the builder

- Order of moves inside each phase, and whether namespace rewrites are scripted.
- Whether `GameModules` lives in `Program.cs` or its own host file.
- Test names and fixture lists for the AoF lifecycle shape.

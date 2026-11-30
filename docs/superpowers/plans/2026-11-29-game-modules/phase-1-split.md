# Phase 1: Split the game server

Behaviour does not change in this phase. Every test that passes before passes after, and no content hash moves.

### Task 1.1: Pin the 3.6 hash

**Files:**
- Modify: `tests/Tabletop.GameServer.Tests/ContentFoldersTests.cs`

**Interfaces:** Produces the 3.6 pin every later task keeps green.

- [ ] **Step 1: Compute today's 3.6 hash**

Add a temporary test that prints `PropertiesJson.Hash(PropertiesSeeder.EmbeddedDocuments().Single(d => d.GameRules == RuleSets.Gf360))`, or
read it from the dev game server's startup log line `Properties 'Grimdark Future v3.6.0' sha256:…`.

- [ ] **Step 2: Add `The_3_6_set_hash_is_pinned`** beside `The_3_5_1_set_hash_is_pinned`, asserting that value. Remove the temporary print.

- [ ] **Step 3: Run** `dotnet test tests/Tabletop.GameServer.Tests --filter ContentFoldersTests` → PASS.

- [ ] **Step 4: Commit** `Pin the 3.6 property-set hash`.

### Task 1.2: Extract `Tabletop.Engine`

**Files:**
- Create: `server/engine/Tabletop.Engine.csproj` (classlib, `net10.0`, `Nullable` enable, `ImplicitUsings` enable, `LangVersion` 12,
  `RootNamespace` `Tabletop.Engine`, `InvariantGlobalization` true; references `libs/Tabletop.Geometry`, `libs/Tabletop.Content`,
  `libs/Tabletop.Protocol`; a `FrameworkReference` to `Microsoft.AspNetCore.App` only if a moved file needs `ILogger`/hosting types; else
  `Microsoft.Extensions.Logging.Abstractions`).
- Move (`git mv`) from `server/game/` to `server/engine/`: `Engine/`, `Interpreter/`, `Effects/`, `Dice/`, `Scheduler/`, `Dispatch/`, `Setup/`,
  `Properties/` except `PostgresPropertiesStore.cs`, `Log/` except `PostgresEventLog.cs`, `Rules/IGameRules.cs`, `Rules/IRulesEngine.cs`,
  `Rules/InertEngine.cs`.
- Modify: `server/game/Tabletop.GameServer.csproj` (reference the engine), `Tabletop.sln` (add the project), every `using`/`namespace` of the moved
  namespaces across `server/`, `sim/`, `scripts/ArmyBooks/`, `tests/`.
- Move: `GameRulesRegistry` out of `Rules/IGameRules.cs` into `server/game/Rules/GameRulesRegistry.cs` (host, still a switch; Task 1.3 replaces it).

**Interfaces:**
- Produces: namespaces `Tabletop.Engine.{Engine,Interpreter,Effects,Dice,Scheduler,Dispatch,Setup,Properties,Log,Rules}` (was
  `Tabletop.GameServer.*`). `UnknownGameRulesException` stays in `Tabletop.Engine.Rules`.

- [ ] **Step 1: Move the folders and files with `git mv`; rewrite namespaces** with a scripted replace of `Tabletop.GameServer.<Folder>` →
  `Tabletop.Engine.<Folder>` for the ten moved folder namespaces only (not `Session`, `Persistence`, `Auth`, `Configuration`,
  `Rules.GrimdarkFuture`).
- [ ] **Step 2: Build** `dotnet build` → succeeds. A moved file that needs a host type is a finding: report it rather than moving host code
  into the engine. The known edge (`Dispatch/MenuLimits.cs` → `Setup/`) moves together.
- [ ] **Step 3: Check the boundary:** `grep -rn "GrimdarkFuture\|Tabletop.GameServer" server/engine --include=*.cs` prints nothing but
  comments; fix any code hit.
- [ ] **Step 4: Run** `dotnet test` → all green, both hash pins included.
- [ ] **Step 5: Commit** `Move the game-agnostic engine into Tabletop.Engine`.

### Task 1.3: OPR rules module and the module registry

**Files:**
- Create: `server/engine/Modules/IGameModule.cs`, `server/rules/opr/Tabletop.Rules.Opr.csproj`, `server/rules/opr/OprModule.cs`,
  `server/game/Modules/GameModules.cs`, `tests/Tabletop.GameServer.Tests/GameModulesTests.cs`
- Move: `server/game/Rules/GrimdarkFuture/*` → `server/rules/opr/` (flat, files keep names), `server/game/Content/` → `server/rules/opr/Content/`
- Delete: `server/game/Rules/GameRulesRegistry.cs`
- Modify: `PropertiesSeeder` (engine), `server/game/Program.cs`, `server/game/Session/Hydrator.cs`, `server/game/Session/GameSession.Lobby.cs`,
  `sim/Scenarios/ScenarioCompiler.cs`, `sim/Suite/SuiteRunner.cs`, `sim/Suite/SuiteCatalog.Core36.cs`, `sim/Run/HandPlacement.cs`,
  `sim/Tabletop.Sim.csproj`, `scripts/ArmyBooks/Tabletop.ArmyBooks.csproj` and `Program.cs` (content path),
  `tests/Tabletop.GameServer.Tests/ContentFoldersTests.cs` (resource prefix `Tabletop.Rules.Opr.Content.`), test `.csproj` references,
  `Tabletop.sln`.

**Interfaces:**
- Consumes: Task 1.2's engine namespaces.
- Produces:
  ```csharp
  namespace Tabletop.Engine.Modules;
  public interface IGameModule
  {
      IReadOnlyList<string> RuleSetIds { get; }
      IGameRules Rules(string ruleSetId);      // throws UnknownGameRulesException for an id not in RuleSetIds
      System.Reflection.Assembly Content { get; }
  }
  // Tabletop.Rules.Opr
  public sealed class OprModule : IGameModule;  // RuleSetIds: RuleSets.Gf351, RuleSets.Gf360 (strings until Task 2.1)
  // Tabletop.GameServer.Modules
  public sealed class GameModules
  {
      public GameModules(IEnumerable<IGameModule> modules, IEnumerable<string> catalog); // throws InvalidOperationException naming the id on a mismatch
      public IGameRules Resolve(string ruleSetId);                                        // UnknownGameRulesException on an unknown id
      public IReadOnlyList<System.Reflection.Assembly> ContentAssemblies { get; }
      public static GameModules Shipped { get; }   // new GameModules([new OprModule()], RuleSets.All)
  }
  // PropertiesSeeder
  public static IReadOnlyList<PropertySetDocument> EmbeddedDocuments(IEnumerable<Assembly> assemblies);
  public static PropertySetDocument? EmbeddedPart(IEnumerable<Assembly> assemblies, string contentFolder, string fileName);
  public PropertiesSeeder(IPropertiesStore store, ILogger<PropertiesSeeder> log, IReadOnlyList<Assembly> content, CurrentProperties? current = null);
  ```
- Namespace `Tabletop.GameServer.Rules.GrimdarkFuture` → `Tabletop.Rules.Opr`. The csproj embeds `Content/*/*.properties.json;Content/*/*.part.json;Content/*/army-books/*.book.json`
  with `LogicalName="Tabletop.Rules.Opr.Content.$(...)%(Filename)%(Extension)"` (same expression as today's).
- Tests and sim reach the shipped content through `GameModules.Shipped.ContentAssemblies` (or `typeof(OprModule).Assembly`).

- [ ] **Step 1: Write `GameModulesTests`**:
  - `Resolves_every_shipped_rule_set`: for each id in `RuleSets.All`, `GameModules.Shipped.Resolve(id).Id == id`.
  - `Registry_refuses_a_catalog_mismatch`: `new GameModules([new OprModule()], [..RuleSets.All, "no-such-rules"])` throws
    `InvalidOperationException` whose message contains `no-such-rules`; a module playing an id absent from the catalog throws naming it.
  - `Unknown_id_throws`: `Resolve("x")` throws `UnknownGameRulesException`.
  - `Seeded_hashes_match_the_pins`: `PropertiesSeeder.EmbeddedDocuments(GameModules.Shipped.ContentAssemblies)` hashes equal the two pins.
- [ ] **Step 2: Run** → FAIL (types missing).
- [ ] **Step 3: Create the OPR project, move rules and content with `git mv`, rewrite the namespace, implement `IGameModule`, `OprModule`
  (maps ids to `GrimdarkFutureRules.V351`/`V360`), `GameModules`, the seeder overloads; register `GameModules.Shipped` as a singleton in
  `Program.cs`; `Hydrator` and `GameSession.Lobby` resolve through it (via `SessionServices`); the seeder's DI gets
  `GameModules.ContentAssemblies`.** Remove the parameterless `EmbeddedDocuments()`/`EmbeddedPart(folder, file)` and update callers
  (`TestProperties`, `ContentFoldersTests`, `RollEffects36Tests`, sim, ArmyBooks, Viewer.Tests, Sim.Tests).
- [ ] **Step 4: Run** `dotnet build && dotnet test` → green; both pins unchanged.
- [ ] **Step 5: Run the rules suite in-process** `dotnet run --project sim -- suite` → same pass count as on `main` (record main's count first
  from a run on the main checkout, or from `docs/handoff.md`).
- [ ] **Step 6: Commit** `OPR rules module and the game-module registry`.

### Task 1.4: Build, Docker, layout docs

**Files:**
- Modify: `server/game/Dockerfile` (`COPY server/engine/ server/engine/` and `COPY server/rules/ server/rules/` beside `server/game/`),
  `docker-compose.yml` only if a watch path needs it, `AGENTS.md` (Where things are), `server/game/AGENTS.md` (host only),
  `docs/architecture.md` → Repository layout.
- Create: `server/engine/AGENTS.md` (+ `CLAUDE.md` containing `@AGENTS.md`), `server/rules/opr/AGENTS.md` (+ `CLAUDE.md`).

- [ ] **Step 1: Docker build** `docker build -f server/game/Dockerfile -t tabletop-game:modules .` → succeeds.
- [ ] **Step 2: Compose:** `docker compose up -d game` from the worktree is not possible (compose binds the main checkout); instead run
  `./scripts/game` from the worktree with `docker compose stop game` first, connect `dotnet run --project sim -- lifecycle` → passes; restart
  the container after (`docker compose start game`).
- [ ] **Step 3: Split `server/game/AGENTS.md`:** Layout and How-it-works lines for engine folders go to `server/engine/AGENTS.md`; the
  `Rules/GrimdarkFuture/` and `Content/` lines and every `Gf*` behaviour line go to `server/rules/opr/AGENTS.md`; the host keeps Program,
  Auth, Configuration, Session, Persistence, Commands, and the module registry. Paths and resource names (`Tabletop.Rules.Opr.Content.<folder>.<file>`)
  updated. Each file states which assemblies it may reference.
- [ ] **Step 4: Commit** `Docker and docs for the engine, OPR module and host projects`.

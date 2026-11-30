# server/game

`Tabletop.GameServer` (`net10.0`, ASP.NET Core): the WebSocket game server host. Clients, `sim/` and `viewer/` connect to `/ws`.
It reads management's rows, owns each game's append-only event log, and runs the engine (`server/engine/AGENTS.md`) over the game
modules (`server/rules/`). It may reference `Tabletop.Engine`, every rules module (`Tabletop.Rules.Opr`) and `libs/`; `sim/` and its tests reference it.

## Layout

- `Program.cs`: DI, `StartupGuard.Enforce`, `PropertiesSeeder` over `GameModules.Shipped.Documents` at startup (not in the `Test` environment), `/ws` (permessage-deflate with context takeover when the client offers it; `docs/architecture.md` → Transport), `/healthz`, listens on `127.0.0.1:5200` (`appsettings.json`; `Kestrel__Endpoints__Http__Url` overrides).
- `Dockerfile`: the production image (see `deploy/README.md`).
- `Auth/SessionVerification.cs`: `ISessionVerifier`, `StytchJwtVerifier`, `HttpJwksSource` (cached 10 minutes; an unknown `kid` refetches at most once per 30 s, one shared fetch, 5 s timeout; on failure the held keys serve at most 1 h past their fetch, then fail closed).
- `Configuration/`: `GameServerOptions` (from `TABLETOP_*`), `DotEnv` (the working directory's `.env`, Development only), `StartupGuard`: dev mode is
  `ASPNETCORE_ENVIRONMENT=Development` and `TABLETOP_DEV_MODE=1`; Development without the opt-in refuses to start; every other environment but `Test`
  refuses `TABLETOP_DEV_MODE`, a JWKS URL that is not Stytch's live API over https, and a dev-stack database password.
- `Session/`: `ConnectionHandshake` (with `FrameLimiter`), `SessionRegistry` (a gate per game), `Hydrator`, `GameSession` (partials Connect, Lobby, Setup, EndSetup, Frames, Facts), `SocketConnection` (bounded outbound queue, `SocketLimits`), `AccountSockets`, `TokenBucket`, `InboundText`, `PresenceLimits`, `PresenceTable`, `SessionHost`.
- `Log/PostgresEventLog.cs` (`Tabletop.GameServer.Log`): the Postgres `IEventLog`.
- `Persistence/`: `IGameRows`, `PostgresGameRows` (+ `.Writes.cs`), `RowMapping`.
- `Properties/PostgresPropertiesStore.cs` (`Tabletop.GameServer.Properties`): the Postgres `IPropertiesStore`.
- `Modules/GameModules.cs`: the game-module registry. `GameModules.Shipped` is `OprModule` over `RuleSets.All`; construction throws when a catalogued rule set has no module, two modules play one, a module's record is not the catalog's, or a module's document names a rule set that is not its own. `Resolve(ruleSetId)` gives the `IGameRules` (`UnknownGameRulesException` otherwise); `Documents` (every module's) feeds `PropertiesSeeder`.

## How it works

- `/ws` accepts a socket (`/ws?watch=1`: read-only, below); `ConnectionHandshake` reads the first frame, which must be `Connect` (8 KB, within `HandshakeTimeout`). Later frames: 64 KB, a `ReplaceDraft` 512 KB, presence 16 KB (1009 over). A frame with a control or bidi-override character in any string is refused by its command or edit id (`InboundText`). `FrameLimiter` holds commands, edits and sight queries to 20/s (burst 40; the read loop waits; dev mode admits them at machine speed, `GameServerOptions.MachineSpeed`, as `GameServerFactory` does, unless `TABLETOP_FRAME_RATE` is set) and drops pings over 3/s and presence over 30/s. An account holds at most 4 sockets (the oldest closed 1000); a socket closes 1008 at its JWT's `exp`, which a `Reauth` with a refreshed token of the same account moves on once connect's authorization holds again (still this participant; a watcher still an admin and the game still there); a token that does not verify or names another account is `Refused(ReauthId, NotPermitted)`, and one whose account no longer holds the socket is refused and closes it 1008; a replaced socket's read loop stops. Every figure: design doc → Limits.
- Handshake order: client version against `MinimumClientVersion` (`Rejected(UpgradeRequired)`), `ISessionVerifier` (`Rejected(InvalidSession)`), `IGameRows.FindParticipantAsync` (`Rejected(NotAParticipant)` unless the session is an admin and the game exists), `SessionRegistry.GetOrHydrateAsync`, `GameSession.ConnectAsync` (`WatchAsync` for an admin watcher and for any socket opened as `/ws?watch=1`), then the read loop.
- A read-only socket (`/ws?watch=1`, the client's replay) admits whoever connect admits, a participant or an admin, in any status, `ended` included, and holds it as a watcher: `Welcome.ParticipantId` `Guid.Empty`, everything it sends refused as below. Its reauth checks the account is still that participant (an admin watcher: still an admin).
- An admin watcher (session `roles` claim holds `admin`, no participant row) gets what a teamless participant gets, with `Welcome.ParticipantId` `Guid.Empty`. `GameSession` holds watchers in `_watchers`, apart from `_clients`, so lobby, presence and Asks never meet one. A watcher's sight query is answered; its command, edit, presence or ping is `Refused` with `RefusalReason.Watcher` and nothing else. From `playing` on a participant whose account holds no team is answered the same way (`GameSession.Watches`), except while deployment waits for players, and `CommandDispatcher.Dispatch` refuses every command from a teamless actor.
- A verifier or database exception closes the socket 1011; it is not a rejection. A drain that begins while a socket's game hydrates (`SessionRegistry` throws `ShuttingDownException`) closes it 1001, as a drain closes a joined socket: the client reconnects and counts no server failure.
- A handshake close (`ConnectionHandshake.CloseAsync`, after a `Rejected` too) waits up to 2 s for the peer's close frame before the socket is disposed: Node's WebSocket inflates a compressed frame asynchronously and drops it when the connection ends first.
- `StytchJwtVerifier` checks RS256 against Stytch's JWKS, issuer `stytch.com/{project}`, audience the project id, and the top-level `account_id` claim (our account UUID). The `roles` claim (Stytch role ids) becomes `VerifiedSession.Roles`; absent is none. An unknown `kid` asks `IJwksSource.RefreshAsync`.
- `SessionServices` takes `GameModules` as a required parameter (DI gives the registered `GameModules.Shipped`; tests and the sim pass it).
- `Hydrator` builds a `GameSession` from the rows, the `game.game_event` log and `GameModules.Resolve(info.GameRules)`. The engine comes from `IRulesEngineFactory.Create(rules, info)`.
- A game that has not ended runs its game rules' current set (games-follow-the-current-rules spec): `PropertiesSeeder` records each seeded hash in `CurrentProperties`, and `Hydrator` moves a game on another hash to it (`IGameRows.RepinPropertiesAsync`, one Information log line) before anything reads `info`. A loaded `PropertySet` aliases the effect rows of the other sets of its game rules by entry, position path and kind (`EffectAliases`), and `EffectById` falls back to them, so a grant minted under the old set acts. An ended game keeps its set.
- `GameSession` is one game in memory. All mutation runs on its mailbox loop (a `Channel`), so there is no lock. An account may hold several sockets on a game (`AccountSockets` closes its oldest past 4).
- Dice and modifiers are the rules' alone: no player command rerolls, sets a face or adds a modifier. `SetDice` is the rules
  suite's way to fix a roll's faces. `RulesEngine` takes it only when built with `acceptsSetDice`, which comes from
  `GameServerOptions.AcceptsSetDice`: on in dev mode (`StartupGuard.DevMode`; the compose `game` service, which the suite's socket
  driver targets), off otherwise. The sim's in-process driver and `GameServerFactory` turn it on. Off, `SetDice` is refused under
  every enforcement setting (`Judge` says `Illegal`, `Execute` refuses `NotPermitted`).
- `GameSession.RunToRestAsync` is the write path for a command, the catch-up at start and the end of setup: the command's events, then `IRulesEngine.Advance` repeatedly until it returns nothing (cap 10000 iterations), each batch applied to the projection as it comes; then one `IEventLog.AppendAsync` of every batch (one transaction, one `NpgsqlBatch`), then each batch broadcast as its own `EventsMessage`, in order. Nothing is sent before the append returns.
- A failed append faults the session before anything is sent; the projection, ahead of the log, is discarded with it. An `Advance` exception or a batch the projection cannot apply rolls the run back: nothing stored or sent, `Play` rebuilt from the stored log, the command `Refused(Unknown)` with a fixed detail. A log at `MaxEventsPerGame` refuses every command.
- A fault closes every socket 1011. Close reasons are fixed phrases cut to 123 bytes; exception text goes to the log only.
- Hydration decides from the log, not the row: an ended log over a `playing` row writes the row and advances nothing; any other log catches up through `RunToRestAsync`.
- Management's join and leave write participant rows without telling the session. In lobby, setup and play the session reads the rows again
  (`RefreshInfoAsync`, a `GameInfo` broadcast only when they differ) whenever a socket closes (the client's Leave: `POST /leave`, then the
  socket); in lobby and setup on every connect too, and `EndSetup` reads them before it snapshots, so a player who left brings no army. Lobby
  and setup edits from a sender whose row is gone or left are refused `NotPermitted` (`GameSession.Me`). From play on, Leave keeps a seat
  holding a snapshot and sets its `left_at`, read as `Participant.Left` (on the wire only when true): the seat stays in `GameInfo` with its
  name and army, `SeatsOf` leaves it out (a socket the account keeps open acts for no left seat; a self-play account's other seats still act),
  `FindParticipantAsync` skips it, so its account is not admitted and its reauth is refused until it joins again, and a connect whose row the
  session holds as left reads the rows again.
- A reserve copy (`Army.CopiedBy`: a reserve unit with its original's name and model count, Reinforcement's "new copy") is snapshotted on its original's mesh, base and height, slot for slot (`Army.WithCopiesBodied`, at `EndSetup` and `PlayableArmyAsync`); the web gives the copy none of its own.
- Lobby authority: `SetConfiguration`, `StartSetup` and `EndSetup` are the creator's. `PickTeam` takes a team for the sender, empty or held by other accounts (any number of players share a side); `PickTeam(TeamId, ParticipantId)` moves a row: the sender's own, or any row for the creator. `PickArmy` and `EndSetup` check the army against `ArmyLimits`, and its game system and edition against the game's rule set (`RuleSets.Breach`, the same decision management's army list gives: `Refused(NotPermitted)`, "Age of Fantasy 3.6 list; this game plays Grimdark Future 3.6", EndSetup's naming the participant; the waiting-for-players `PickArmy` too, through `PlayableArmyAsync`); a setup edit's asset ids must belong to a participant (`IGameRows.AssetOwnersAsync`); every setup edit's result is held to `DraftLimits` (removals always apply). A `SetConfiguration` naming another edition's hash re-resolves `Rules`, broadcasts `RulesOptionsMessage` (the new set's option catalog, `Zones`, `TerrainWords` and `MarkerRange`, shaped as `Welcome`'s) before the `GameInfoMessage` (both clients rebuild option controls, zones and terrain words on the GameInfo), and clears armies that do not play the new rule set (`RuleSets.Breach`); its options are checked against the new edition's catalog.
- Self-play (game-flow spec → One account, several teams): a participant row is a seat, one team and one army; an account holds one row per team. `GameSession.SeatsOf`/`TeamsOf` read the connection's account through its row. `PickTeam` adds a team (`TakeTeamAsync`: the teamless row takes it, else `IGameRows.AddSeatAsync` with an id after the account's others, `SeatIdAfter`), `LeaveTeam` drops one (`DropSeatAsync` keeps the oldest row), `PickArmy` names the team. `ActorFor` picks the seat a command acts as: the team `AnswerAsk.TeamId` names, else the first unanswered team of mine the Ask addresses; a `MoveModels` the team of the model it moves. `EventFilter.ForViewer` takes the viewer's set of teams.
- Team games (game-flow spec → Participants; rulebook p.50; owner ruling: "Either player from the team can take the activation across any unit in their team."): an Ask names teams only; any seat of an addressed team answers it, for any unit of the team, and any seat places the team's deploy pick (`HandMoves`). The dispatcher refuses only a seat of a team the Ask does not address, or a team's second answer. `Participant.ArmyName` comes from the army row, else the snapshot.
- Waiting for players (game-flow spec): from the end of setup, while the log is empty and `WaitingForPlayers.Holds` (a team with no participant, or no army with a unit on it), `Advance` runs no engine and commands are refused `WrongStatus`; `HandleWaitingEditAsync` accepts only `PickTeam` onto a team no one holds and `PickArmy` for a seat of mine with no army on a waiting team, which `JoinArmyAsync` snapshots (`IGameRows.JoinArmyAsync`), adds to the board in participant-id order and follows with the engine run. A teamless participant is no watcher while it waits.
- Rows written: in `lobby` and `setup`, teams, participant team/army and seat rows (`AddSeatAsync`, `RemoveSeatAsync`), configuration, `StartSetupAsync` (draft tree, status to `setup`), `WriteDraftAsync` (one write per drop), `EndSetupAsync` (final tree, `army_snapshot` per participant, status to `playing`).
- From `playing` on, the row writes are a participant's team and army while deployment waits for players (`SetParticipantTeamAsync`, `AddSeatAsync`, `JoinArmyAsync`) and `EndGameAsync` (`playing` to `ended`, guarded on `playing`), after the log ends the game. A failed write is logged and the next hydration retries it. After each run of the log and at hydration, `WriteProgressAsync` writes the row's progress columns (`GameProgress.Of`: round, acting team, the accounts an open Ask waits on, the outcome) when they differ from the session's last write; a failed write is logged and the next run retries it.

## Commands

```bash
docker compose up -d                                        # Postgres, MinIO, management :5100, game :5200
./scripts/game                                              # host run in dev mode; stop the container first: docker compose stop game
dotnet test tests/Tabletop.GameServer.Tests                 # unit; nothing running
```

- Under compose, `game` runs `dotnet watch run` over the bind-mounted repo with `TabletopBuildSlot=-game`, so it builds into `obj/Unix-game/` and `bin/-game/`. A host `dotnet build` never disturbs it.
- `game` starts after management is healthy, which has run the migrations (dev mode; in production the `--migrate` run does).
- Under compose both servers listen on the container's `0.0.0.0` and are published on `127.0.0.1` only.
- A Development run reads `.env` through `DotEnv` and needs `TABLETOP_DB_CONNECTION` and `TABLETOP_STYTCH_PROJECT_ID`. A host run the
  suite's socket driver plays against needs dev mode (`./scripts/game` sets it), or every `SetDice` is refused.

## Conventions and pitfalls

- The game server writes a game's rows only in `lobby` or `setup`, a participant's team and army while deployment waits for players, `properties_hash` at hydration until the game ends, the progress columns from `playing` on, plus `playing` to `ended` once. Management writes at creation, end, leave and delete.
- `ProjectionDesyncException` at hydration is a server bug: every reconnect replays the same event.
- The first `Connect` frame has `HandshakeTimeout` (5 s by default).
- Schema changes are management migrations, never made here.

## Tests

- `tests/Tabletop.GameServer.Tests`, xUnit. The unit suite runs over `InMemorySeeder` (`InMemoryGameRows`, `InMemoryEventLog`, `InMemoryPropertiesStore`); `GameServerFactory` serves a seeder's stores and `TestKeys`' JWKS, so nothing reaches Postgres or Stytch.
- E2E (`--settings tests/e2e.runsettings`): `PostgresGameRowsTests`, `PostgresEventLogTests`, `PropertiesStoreTests`, over `PostgresFixture` (`[Collection("Postgres")]`, `TABLETOP_DB_CONNECTION`, the Docker Postgres with management's schema).
- `Infrastructure/` holds the fixtures: `GameServerFactory`, `InMemorySeeder`, `InMemoryGameRows`, `PostgresFixture`, `SchedulerHarness`, `ScriptedStarter`, `FixedAskEngine`, `TestProperties`, `FakeRules`/`StubRules`, `RecordingClient`.
- `EventLogContract.cs` and `GameRowsContract.cs` run against both the in-memory fake and the Postgres adapter.

## Docs

- `docs/design/game-server/design.md`, `docs/design/interpreter/design.md` (an index: `properties.md`, `resolution.md`, `decisions.md`, `interfaces.md`, `operations.md`, `effect-grammar.md`, `opr-sequences.md`), `docs/design/scheduler/design.md`.
- Specs: `docs/superpowers/specs/2026-09-04-scheduler-design.md`, `2026-10-02-enforcement-engine-design.md`, `2026-10-02-army-rule-hooks-design.md`, `2026-10-02-spell-library-design.md`, `2026-08-29-effect-grammar-design.md`, `2026-09-03-action-sequences-design.md`, `2026-09-04-spell-effects-design.md`, `2026-08-28-game-flow-design.md`, `2026-08-28-resolution-design.md`, `2026-09-04-setup-phase-design.md`, `2026-09-06-ruleset-3-5-1-design.md`, `2026-10-02-objectives-design.md`, `2026-10-09-admin-watch-design.md`, `2026-10-09-army-book-rules-design.md`, `2026-10-16-passengers-design.md`, `2026-10-15-optional-rules-design.md`, `2026-10-19-games-follow-the-current-rules-design.md`, `2026-10-24-roll-off-result-design.md`, `2026-10-29-rule-set-versions-design.md`, `2026-10-29-gf-3-6-0-rules-diff.md`, `2026-10-29-gf-3-6-0-rules-diff-modules.md`.

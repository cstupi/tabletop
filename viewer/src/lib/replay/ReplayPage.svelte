<!-- viewer/src/lib/replay/ReplayPage.svelte -->
<!-- A game's log replayed from the start (client design → Replay), the play page read-only: the top bar, the board with bases and
     names, the selected unit's card, the combat log, and the replay bar at the foot. It opens a watch socket (`?watch=1`) that sends
     nothing but the connect and reauths, and never replaces the account's play socket. Like the play page it loads the geometry for the
     deployment zones, so it lives outside the playback modules. -->
<script lang="ts">
  import packedCatalog from '@builtin-catalog';
  import { untrack } from 'svelte';
  import { apiOf } from '../api/client';
  import { extentOf } from '../board/table';
  import { teamColour } from '../board/palette';
  import type { View } from '../board/transform';
  import { connectGame, type ConnectionState, type GameConnection } from '../connection/gameConnection';
  import { geometryDownload, loadGeometry, type Geometry } from '../geometry';
  import Loading from '../components/Loading.svelte';
  import { tableToolsText } from '../components/loading';
  import { waitText } from '../game/header';
  import { filter as filterEntries } from '../play/combatLog';
  import CombatLogPanel from '../play/CombatLogPanel.svelte';
  import { CombatLogCache } from '../play/combatLogState';
  import { fetchRuleTexts, RuleTexts } from '../play/ruleTexts';
  import { sceneOfPlay } from '../play/scene';
  import type { LogFilter } from '../play/settings';
  import UnitCard from '../play/UnitCard.svelte';
  import ReplayBar from './ReplayBar.svelte';
  import { replayCaption, replayTicks } from './replayBarView';
  import { followReplay } from './replayFollow';
  import type { ReplayPlayer } from './replayPlayer';
  import { replayCardOf, replayHeaderOf, terrainNamer, unitSelection } from './replayView';
  import { logFileName, replayLogText } from './replayLog';
  import { saveText } from '../shell/download';
  import { parseCatalog } from '../setup/catalog';
  import { isVehicle, KeptPathCache } from '../play/movePaths';
  import { pathsOverlay } from '../play/moveOverlays';
  import { teamOf } from '../play/sheetFocus';
  import type { Auth } from '../shell/auth';
  import { watchUrl } from '../shell/route';
  import Board from '../components/Board.svelte';

  let { gameId, socketUrl, auth }: { gameId: string; socketUrl: string; auth: Auth } = $props();

  const namer = terrainNamer((() => { try { return parseCatalog(packedCatalog); } catch { return null; } })());
  const api = apiOf(() => auth.jwt());
  const cache = new CombatLogCache();

  let snap = $state.raw<ConnectionState | null>(null);
  let player = $state.raw<ReplayPlayer | null>(null);
  /** Bumped on every change of the player (position, playing, speed) and of the log; everything below reads through it. */
  let version = $state(0);
  let geometry = $state.raw<Geometry | null>(null);
  const tools = geometryDownload();
  let rules = $state.raw(RuleTexts.empty);
  let view: View | null = $state(null);
  let selectedUnit = $state<string | null>(null);
  /** A clicked terrain piece or marker: drawn selected, which shows its name. */
  let selectedPiece = $state<string | null>(null);
  let touchedIds = $state.raw<ReadonlySet<string>>(new Set());
  let logFilter = $state<LogFilter>('all');
  let logDetailed = $state(false);
  let exporting = $state(false);
  let exportError = $state<string | null>(null);
  const admin = $derived(auth.access === 'admin');

  $effect(() => {
    const url = watchUrl(socketUrl);
    const id = gameId;
    return untrack(() => open(url, id));
  });

  /** The watch socket and, from its first board, the timeline over its log (replayFollow.ts). Returns the teardown. */
  function open(url: string, id: string): () => void {
    const connection: GameConnection = connectGame({ url, gameId: id, jwt: () => auth.jwt() });
    const stop = followReplay(connection, (p) => { player = p; }, (s) => { snap = s; version++; });
    return () => { stop(); connection.close(); };
  }

  $effect(() => {
    loadGeometry().then((g) => { geometry = g; }).catch(() => { /* zones stay undrawn */ });
  });

  const fetched = new Set<string>();
  $effect(() => {
    const hash = snap?.game?.propertiesHash;
    if (hash === undefined || fetched.has(hash)) return;
    fetched.add(hash);
    void fetchRuleTexts(api, hash).then((got) => { if (got === null) fetched.delete(hash); else rules = got.rules; });
  });

  const bar = $derived.by(() => { void version; return player?.bar ?? null; });

  // The frame loop while playing: ReplayBar._Process.
  $effect(() => {
    const p = player;
    if (p === null || bar?.playing !== true) return;
    let last = performance.now();
    let id = requestAnimationFrame(function loop(now: number) {
      p.advance(Math.min(0.5, (now - last) / 1000));
      last = now;
      id = requestAnimationFrame(loop);
    });
    return () => cancelAnimationFrame(id);
  });

  const game = $derived(snap?.game ?? null);
  const projection = $derived.by(() => { void version; return player?.timeline.projection ?? null; });
  const scene = $derived.by(() => {
    void version;
    return projection === null || game === null ? null : sceneOfPlay(projection, game, geometry?.zonePolygons ?? (() => []), namer, undefined, snap?.zones ?? undefined, snap?.markerRange ?? undefined);
  });
  const extent = $derived(scene === null ? undefined : extentOf(scene));
  // LastMovePath at the position: the last activation's move path until the next activation starts.
  const keptPaths = new KeptPathCache();
  const keptDrawn = $derived.by(() => {
    void version;
    if (geometry === null || player === null || projection === null || game === null) return [];
    const paths = keptPaths.of(geometry, player.timeline.shown, projection);
    if (paths.length === 0) return [];
    const unit = projection.models.get(paths[0]!.modelId)?.unitId;
    const shownAt = projection;
    return [pathsOverlay(paths, teamColour(unit === undefined ? 1 : teamOf(projection, game, unit)?.ordinal ?? 1), (id) => isVehicle(shownAt, id), true)];
  });
  const header = $derived.by(() => { void version; return projection === null || game === null ? null : replayHeaderOf(projection, game); });
  const card = $derived.by(() => {
    void version;
    return projection === null || game === null ? null : replayCardOf(projection, game, selectedUnit, rules, snap?.maxWounds ?? new Map());
  });
  const selectedModels = $derived.by((): ReadonlySet<string> => {
    void version;
    if (projection === null || selectedUnit === null) return new Set();
    return new Set([...projection.models.values()].filter((m) => m.unitId === selectedUnit).map((m) => m.id));
  });
  const drawnSelection = $derived(new Set([...selectedModels, ...touchedIds, ...(selectedPiece === null ? [] : [selectedPiece])]));
  const entries = $derived.by(() => {
    void version;
    if (player === null || game === null || projection === null) return [];
    const log = cache.of(player.timeline.shown, null, game, projection);
    return filterEntries(log.entries, logFilter, () => false, selectedUnit);
  });
  /** The bar's caption, the position's block header over the whole log, and a tick per round over the source. */
  const caption = $derived.by(() => {
    void version;
    if (player === null || game === null || projection === null) return '';
    return replayCaption(cache.of(player.timeline.shown, null, game, projection).entries, projection.scheduler.round);
  });
  const ticks = $derived.by(() => { void version; return player === null ? [] : replayTicks(player.timeline.source); });
  const loading = $derived(snap === null || (snap.board === null && snap.closeReason === null));

  function select(hit: { kind: string; id: string } | null): void {
    touchedIds = new Set();
    selectedPiece = hit !== null && hit.kind !== 'model' ? hit.id : null;
    if (hit?.kind !== 'model' || projection === null) { selectedUnit = null; return; }
    selectedUnit = unitSelection(projection, hit.id)?.unitId ?? null;
  }
  /** The whole game's log as text, wherever the position is, summary or detailed as the panel shows it. */
  function downloadLog(): void {
    if (player === null || game === null || snap?.board == null) return;
    saveText(logFileName(game.name, logDetailed), replayLogText(game, snap.board, player.timeline.source, logDetailed), 'text/plain');
  }
  /** Admin: the game as a file another server imports as a replay (game export spec). */
  async function downloadGame(): Promise<void> {
    exporting = true; exportError = null;
    try { const file = await api.exportGame(gameId); saveText(file.fileName, file.text, 'application/json'); }
    catch (e) { exportError = (e as Error).message; }
    exporting = false;
  }
  function pickModel(id: string): void {
    const unit = projection?.models.get(id)?.unitId;
    if (unit !== undefined) selectedUnit = unit;
  }
</script>

<div class="replay">
  <header class="top">
    <a class="back" href="#/games">← Games</a>
    <div class="title">
      <h1>{game?.name ?? 'Replay'}</h1>
      <span class="chip">Replay</span>
    </div>
    {#if header !== null}
      <div class="where">
        <span class="round">{header.topLine}</span>
        {#if header.activation !== null}<span class="activation">{header.activation}</span>{/if}
      </div>
      <div class="scores" aria-label="Scores">
        {#each header.teams as team (team.id)}
          <span class="team"><span class="swatch" style:background={teamColour(team.ordinal)}></span>{team.name}<strong>{team.score}</strong></span>
        {/each}
        {#if header.result !== null}<span class="chip ended result">{header.result}</span>{/if}
      </div>
    {/if}
    {#if player !== null}
      <div class="downloads">
        {#if exportError !== null}<span class="error" role="alert">{exportError}</span>{/if}
        <button class="small" title="The whole game's combat log as a text file" onclick={downloadLog}>Download log</button>
        {#if admin}
          <button class="small" disabled={exporting} title="The game as a file another server imports as a replay" onclick={() => void downloadGame()}>Download game</button>
        {/if}
      </div>
    {/if}
  </header>

  <div class="body">
    <div class="stage">
      {#if scene !== null && !$tools.finished}<Loading strip text={tableToolsText($tools)} done={$tools.done} total={$tools.total} />{/if}
      {#if scene !== null}
        <Board {scene} bind:view {extent} overlays={keptDrawn} models="bases" selected={drawnSelection} interaction={{ onSelect: (hit) => select(hit) }} />
      {:else if snap?.closeReason != null}
        <p class="pad" role="alert">{snap.closeReason}</p>
      {:else if loading}
        <Loading text={waitText(snap)} />
      {/if}
    </div>
    <aside class="side" aria-label="Unit and log">
      {#if card !== null}
        <div class="card-slot">
          <UnitCard {card} onPick={pickModel} />
        </div>
      {:else if scene !== null}
        <p class="hint">Click a model to see its unit.</p>
      {/if}
      <div class="log-slot">
        <h2>Combat log</h2>
        <CombatLogPanel
          {entries} filter={logFilter} detailed={logDetailed} pendingUndoTo={null} watching={true} {rules}
          onFilter={(f) => (logFilter = f)} onDetailed={(d) => (logDetailed = d)} onUndoTo={() => {}} onTouch={(ids) => { touchedIds = new Set(ids); }}
        />
      </div>
    </aside>
  </div>

  {#if player !== null && bar !== null}
    <ReplayBar {player} {bar} {ticks} {caption} />
  {/if}
</div>

<style>
  .replay { display: grid; grid-template-rows: auto minmax(0, 1fr) auto; height: 100%; min-height: 0; }
  .top {
    display: flex; align-items: center; gap: var(--space-2) var(--space-4); flex-wrap: wrap;
    padding: var(--space-2) var(--space-3); background: var(--panel-solid); border-bottom: 1px solid var(--rule);
  }
  .back { color: var(--dim); text-decoration: none; white-space: nowrap; }
  .downloads { display: flex; align-items: center; gap: var(--space-2); margin-left: auto; }
  .downloads .error { color: var(--danger-text); }
  .back:hover { color: var(--text); }
  .title { display: flex; align-items: center; gap: var(--space-2); min-width: 0; }
  h1 { margin: 0; font-size: 1.15rem; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; max-width: 22rem; }
  .where { display: flex; align-items: baseline; gap: var(--space-2); flex: 1 1 auto; min-width: 0; }
  .round { font-weight: 600; white-space: nowrap; }
  .activation { color: var(--dim); white-space: nowrap; overflow: hidden; text-overflow: ellipsis; min-width: 0; }
  .scores { display: flex; align-items: center; gap: var(--space-3); flex: none; }
  .team { display: inline-flex; align-items: center; gap: var(--space-2); white-space: nowrap; }
  .team strong { font-family: var(--font-num, inherit); font-size: 1.1rem; }
  .swatch { width: 0.75rem; height: 0.75rem; border-radius: 50%; box-shadow: 0 0 0 1px var(--rule); }
  .body { display: grid; grid-template-columns: minmax(0, 1fr) 24rem; min-height: 0; }
  .stage { position: relative; min-width: 0; min-height: 0; }
  .pad { padding: var(--space-3); margin: 0; }
  .side {
    display: flex; flex-direction: column; gap: var(--space-2); min-height: 0; overflow: hidden;
    padding: var(--space-2); border-left: 1px solid var(--rule); background: var(--panel-solid);
  }
  .card-slot { flex: 0 1 auto; min-height: 0; max-height: 55%; display: flex; flex-direction: column; }
  .card-slot :global(.card) { max-height: none; min-height: 0; }
  .hint { margin: 0; color: var(--dim); }
  .log-slot { flex: 1 1 0; min-height: 8rem; display: flex; flex-direction: column; gap: var(--space-2); }
  h2 { margin: 0; font-size: 0.8rem; text-transform: uppercase; letter-spacing: 0.08em; color: var(--dim); }
  .log-slot :global(.log) { flex: 1; min-height: 0; }
  .log-slot :global(.log .rows) { flex: 1; max-height: none; min-height: 0; }
  /* The card's and the log's text buttons read as text, not as the theme's button face. */
  .side :global(button.flat) {
    justify-content: flex-start; min-height: 0; padding: var(--space-1) var(--space-1); background: none; box-shadow: none; border: 0; clip-path: none; border-image: none;
    color: inherit; transform: none; display: block; text-align: left; overflow: hidden; text-overflow: ellipsis;
  }
  .side :global(button.flat:hover:not(:disabled)) { background: none; color: var(--accent); }
  @media (max-width: 60rem) {
    .body { grid-template-columns: minmax(0, 1fr); grid-template-rows: minmax(0, 1fr) minmax(0, 40%); }
    .side { border-left: 0; border-top: 1px solid var(--rule); }
  }
</style>

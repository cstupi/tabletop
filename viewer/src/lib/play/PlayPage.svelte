<!-- viewer/src/lib/play/PlayPage.svelte -->
<!-- A game in play (from `playing` on): the board of the projection, the decision box and the Game over modal. The page binds; the
     decisions are in decisionBox.ts, scene.ts and keys.ts. Moves and deploy placement are plan D2's. -->
<script lang="ts">
  import { untrack } from 'svelte';
  import type { Api } from '../api/client';
  import type { BoardHit, BoardInteraction, Modifiers, Overlay } from '../board/interaction';
  import { extentOf } from '../board/table';
  import type { View } from '../board/transform';
  import Board from '../components/Board.svelte';
  import type { ConnectionState, GameConnection } from '../connection/gameConnection';
  import { geometryBase, geometryDownload, loadGeometry, type Geometry } from '../geometry';
  import { MoveWorkers, areaWorkers, facadeWorker } from './moveWorkers';
  import Loading from '../components/Loading.svelte';
  import { tableToolsText } from '../components/loading';
  import { waitText } from '../game/header';
  import { acting, teamsOf } from '../lobby/seats';
  import { DecisionBox, type DecisionPanel } from './decisionBox';
  import { moveHooks } from './decisionBox.move';
  import DecisionBoxView from './DecisionBox.svelte';
  import GameOverModal from './GameOverModal.svelte';
  import Banner from './Banner.svelte';
  import { WoundFloats, WoundNumbers } from './woundNumbers';
  import UnitActions from './UnitActions.svelte';
  import { targetsOf, unitActionsOf, type Rect } from './unitActionsView';
  import { hoverOf, woundsLine } from './hoverView';
  import HeaderBar from './HeaderBar.svelte';
  import InfoColumn from './InfoColumn.svelte';
  import Roster from './Roster.svelte';
  import { Names } from './names';
  import { mine as askMine } from './askView';
  import { refusalText } from '../connection/feedback';
  import { choose, pieceMenu, rosterMenu, teamMenu, type MenuContext, type MenuStep } from './menus';
  import type { MenuItem } from './menuModel';
  import PieceMenu from './PieceMenu.svelte';
  import WaitingPanel from './WaitingPanel.svelte';
  import { heldOn, intentOf, keyTaken, overlayOpen, pressWithoutFocus } from './keys';
  import { layered, PingArrows } from './pings';
  import { isWatching } from './waiting';
  import { RangeRingCache, ringsOverlay, type RingLayer } from './rangeRings';
  import { actorOf, sheetFocusOf, teamOf } from './sheetFocus';
  import { midDeploy } from './deployView';
  import { PlacingFocus } from './setAsideView';
  import { KeepAwayCache, keepAwayFor, SHADE, SHADE_WORDS } from './keepAwayArea';
  import { dropArea } from './carriedMarkers';
  import { TargetRangeCache, targetRangeFor } from './targetRangeArea';
  import { ZoneReachCache, zoneReachOrdinal } from './zoneReachArea';
  import { AllThreatCache, ThreatRingCache, pinnedThreat, shownThreats, threatsWanted } from './threatRings';
  import { SightCheck, sightOverlay } from './sightCheck';
  import { teamColour } from '../board/palette';
  import { fetchRuleTexts, RuleTexts, type GrantChoice } from './ruleTexts';
  import { sceneOfPlay } from './scene';
  import { terrainHoverOf } from './terrainHover';
  import { terrainHoverShown } from './terrainLabel';
  import TerrainHoverPanel from './TerrainHoverPanel.svelte';
  import ObjectiveHoverPanel from './ObjectiveHoverPanel.svelte';
  import { looksOf, objectiveHoverOf } from './objectiveView';
  import packedCatalog from '@builtin-catalog';
  import { loadCatalog, nameOf, parseCatalog, type Catalog } from '../setup/catalog';
  import { conditionBadgesOf, standingIcons, standingIconsOverlay, standingPreviewOverlay } from './standingPreview';
  import { selectedModels, type Selection } from './selectionView';
  import { ModelPicks } from './modelPicks';
  import { loadSettings, saveSettings, type PlaySettings, type StorageLike } from './settings';
  import { UndoPrediction } from './undo';
  // D2: moves, deploys and hand moves
  import { MarkerLocks } from './markerLocks';
  import { PendingDrops } from './pendingDrops';
  import { relocations } from './relocations';
  import { PlayDrags } from './playDrag';
  import { Violations } from './violations';
  import { isVehicle, KeptPathCache, volumeName } from './movePaths';
  import { pathsOverlay } from './moveOverlays';
  import { EMPTY_FRAME, hudFrameOf, M, PLAY, type HudPart } from './hudFrame';

  let { connection, api, view = $bindable(null) }: { connection: GameConnection; api: Api; view?: View | null } = $props();

  let snap = $state.raw<ConnectionState | null>(null);
  let panel = $state.raw<DecisionPanel>({ seat: '', head: null, ordinal: 1, revealed: null, note: '', controls: [], refusal: null, quiet: [], visible: false });
  let box = $state.raw<DecisionBox | null>(null);
  let geometry = $state.raw<Geometry | null>(null);
  const tools = geometryDownload();
  let rules = $state.raw(RuleTexts.empty);
  let grants = $state.raw<readonly GrantChoice[]>([]);
  let selected = $state.raw<ReadonlySet<string>>(new Set());
  let settings = $state.raw<PlaySettings>(loadSettings(browserStorage()));

  // --- D3 (info): the selection and hover the card reads, the log's table highlight, the undo prediction ---
  let selection = $state.raw<Selection | null>(null);
  // The hovered unit: the one a decision-box button under the pointer names, else the one under the pointer on the board.
  let pointedUnit = $state<string | null>(null);
  const hoveredUnit = $derived.by(() => { void panel; return box?.hoveredUnit ?? pointedUnit; });
  let hoveredTerrain = $state<string | null>(null);
  let hoveredMarker = $state<string | null>(null);
  // The terrain's names and the terrain card read the catalog in use: the server's, else the packed one.
  let catalog = $state.raw<Catalog>((() => { try { return parseCatalog(packedCatalog); } catch { return { terrain: new Map(), textures: [] }; } })());
  $effect(() => { void loadCatalog(api).then((c) => { catalog = c; }).catch(() => {}); });
  let touchedIds = $state.raw<ReadonlySet<string>>(new Set());
  let infoOverlay = $state.raw<Overlay | null>(null);
  const prediction = new UndoPrediction();
  let predictionTick = $state(0);
  $effect(() => {
    const conn = connection;
    const stops = [
      prediction.subscribe(() => { predictionTick++; }),
      conn.onEvents((events) => prediction.events(events)),
      conn.subscribe((s) => { if (s.phase !== 'connected' || s.board === null) prediction.reset(); }),
    ];
    return () => { for (const stop of stops) stop(); prediction.reset(); };
  });
  // --- end D3 ---

  /** localStorage can throw (a private window, blocked site data): the settings then live for the page only. */
  function browserStorage(): StorageLike | null {
    try { return window.localStorage; } catch { return null; }
  }

  const myTeams = (s: ConnectionState): string[] => (s.game === null ? [] : teamsOf(s.game, s.participantId));

  // ---- D2: moves, deploys and hand moves ----
  // The box's move half (ghosts, gate, commit), the drag over it, and what the board draws for them. Violations, drops and locks are the
  // page's: they outlive a box, and each change of them redraws the board through `version`.
  let version = $state(0);
  const bump = (): void => { version++; };
  const violations = new Violations((id) => connection.state.projection?.models.get(id)?.slot.name ?? null,
    (id) => { const p = connection.state.projection; const m = p?.models.get(id); return m === undefined ? null : p?.units.get(m.unitId)?.definition.name ?? null; });   // the box names the model, as the server does
  const drops = new PendingDrops();
  const locks = new MarkerLocks();
  // A move Ask's areas, routes and contacts in Web Workers, started with the first move Ask (moveWorkers.ts); inline where there are none.
  const moveWork = typeof Worker === 'undefined' ? undefined
    : new MoveWorkers(() => facadeWorker(geometryBase()), areaWorkers(typeof navigator === 'undefined' ? undefined : navigator.hardwareConcurrency));
  $effect(() => () => { moveWork?.dispose(); });
  const moves = moveHooks({ geometry: () => geometry, violations, enforcement: () => connection.state.game?.enforcement ?? 'strict', drops,
    ...(moveWork === undefined ? {} : { work: moveWork }), changed: bump,
    terrainName: (v) => { const p = connection.state.projection; return p == null ? 'terrain' : volumeName(p.board.table, v, catalog); } });
  const drags = new PlayDrags({
    state: () => connection.state, box: () => box, hooks: () => moves, geometry: () => geometry, violations, drops, locks,
    send: (command) => connection.sendCommand(command),
    select: (sel) => { selectUnit(sel); },                                // a pick-up, a pick or a box: the unit, or its picked models
    selection: () => selection,
    changed: bump,
    frame: (run) => { requestAnimationFrame(run); },                       // one landing and one gate per frame, not per pointer move
  });
  $effect(() => {
    const conn = connection;
    const stops = [
      violations.subscribe(bump), locks.subscribe(bump),
      conn.onEvents((events) => {                                         // a move's event (a hand move's, or a step's for an answer) ends the hold
        for (const e of events) for (const m of relocations(e)) drops.consume(m);
        bump();
      }),
      conn.onRefused((refused) => { drags.refused(refused); }),
    ];
    return () => { for (const stop of stops) stop(); };
  });
  $effect(() => { void panel; untrack(() => drags.boxChanged()); });      // the Ask ended mid-drag: its ghosts are dropped, not sent
  // ---- end D2 ----

  // A "-1" over a model per wound it takes and survives, live batches only (woundNumbers.ts).
  const woundFloats = new WoundFloats();
  $effect(() => {
    const conn = connection;
    const numbers = new WoundNumbers();
    untrack(() => { if (conn.state.projection !== null) numbers.seed(conn.state.projection); });
    const stop = conn.onEvents((events) => {
      const s = conn.state;
      if (s.projection === null) return;
      if (s.catchingUp || events.length === 0 || events.some((e) => e.payload.kind === 'undone')) woundFloats.clear();
      woundFloats.add(numbers.onBatch(events, s.projection, s.catchingUp, s.maxWounds), performance.now());
    });
    return () => { stop(); woundFloats.clear(); };
  });

  // Every ping, mine too, in its sender's team colour; none over a replay.
  const pingArrows = new PingArrows();
  const floating = layered(woundFloats, pingArrows);
  let pointed: { x: number; y: number } | null = null;                    // the pointer's place on the table; null off the board
  $effect(() => {
    const conn = connection;
    const stop = conn.onPing((ping) => {
      const game = conn.state.game, team = game?.participants.find((x) => x.id === ping.sender)?.teamId;
      const ordinal = game?.teams.find((t) => t.id === team)?.ordinal;
      pingArrows.add(ping.point, ordinal === undefined ? '#d3d3d3' : teamColour(ordinal), performance.now());
    });
    return () => { stop(); pingArrows.clear(); };
  });

  $effect(() => {
    const conn = connection;
    const b = new DecisionBox({
      state: () => conn.state,
      myTeams: () => myTeams(conn.state),
      acting: () => { const s = conn.state; return acting(s.projection, myTeams(s), s.log); },
      rules: () => rules,
      send: (command) => conn.sendCommand(command),
      onRefused: (listener) => conn.onRefused((refused) => listener(refused)),
      selected: () => selection?.pieceId ?? null,
      geometry: () => geometry,
    }, moves);
    const stops = [
      b.subscribe((p) => { panel = p; }),
      conn.subscribe((s) => { snap = s; b.render(); }),
      conn.onEvents((events) => { b.reveal(events); b.render(); }),
    ];
    box = b;
    return () => { for (const stop of stops) stop(); b.dispose(); box = null; };
  });

  $effect(() => {
    let live = true;
    loadGeometry().then((g) => { if (!live) return; geometry = g; moveWork?.start(); }).catch(() => { /* zones stay undrawn */ });
    return () => { live = false; };
  });

  // The rule texts come once per property set, from playing on; a failure caches nothing and the next game frame tries again.
  const fetched = new Set<string>();
  $effect(() => {
    const game = snap?.game;
    if (game === null || game === undefined || (game.status !== 'playing' && game.status !== 'ended')) return;
    const hash = game.propertiesHash;
    untrack(() => {
      if (fetched.has(hash)) return;
      fetched.add(hash);
      void fetchRuleTexts(api, hash).then((got) => {
        if (got === null) { fetched.delete(hash); return; }
        rules = got.rules;
        grants = got.grants;
        box?.render();
      });
    });
  });

  const meshName = (piece: Parameters<typeof nameOf>[0]): string => nameOf(piece, catalog);
  // D2: the box's ghosts, the drops waiting for their events and the models in hand, as the board draws them.
  const ghostsDrawn = $derived.by(() => { void panel; void version; return new Map([...(box?.ghosts ?? []), ...drags.drawn()]); });
  // D3: the board and every part show the prediction while an undo travels.
  const shown = $derived.by(() => { void predictionTick; return snap === null ? null : prediction.projection(snap); });
  const pendingUndo = $derived.by(() => { void predictionTick; return prediction.pendingUndoTo; });
  // The objective standing spec: each marker's ring and chip, from the server's standing, or the mover's preview while a move is placed.
  const objectiveLooks = $derived.by(() => {
    void panel; void version;
    return shown === null || snap?.game == null ? undefined : looksOf(shown, snap.game, snap.objectives, moves.objectives() ?? undefined);
  });
  const scene = $derived(shown !== null && snap?.game != null
    ? sceneOfPlay(shown, snap.game, geometry?.zonePolygons ?? (() => []), meshName, ghostsDrawn, snap.zones ?? undefined, snap.markerRange ?? undefined, objectiveLooks) : null);
  const extent = $derived(scene === null ? undefined : extentOf(scene));
  // The box's glow and marks are not reactive: a new panel (every change of either publishes one) hands the board new ones to redraw by.
  const glow = $derived.by(() => { void panel; const b = box; return (m: string, u: string) => b?.glowOf(m, u) ?? null; });
  const marks = $derived.by(() => { void panel; return box?.marks; });
  const teams = $derived(snap === null ? [] : myTeams(snap));
  const actingTeam = $derived(snap?.projection != null ? acting(snap.projection, teams, snap.log) : null);
  // The bar over the acting unit on every step of my activation (UnitActionsNode): the box's options and foot actions, gone once the answer is sent.
  const unitActions = $derived.by(() => {
    void panel;
    const s = snap, b = box, p = snap?.projection;
    if (s === null || b === null || p == null || s.game === null) return null;
    const v = unitActionsOf(p, s.game, actingTeam, selection?.pieceId ?? null, isWatching(s), b.numbered);
    return v !== null && b.answering(v.askId) ? v : null;
  });
  // While I pick shooting targets, a target icon over each enemy unit the box's assignment may aim at now.
  const unitTargets = $derived.by(() => {
    void panel;
    const p = snap?.projection, t = box?.targets;
    return unitActions === null || p == null || t == null ? [] : targetsOf(p, t.candidates);
  });
  const unitName = (id: string): string => { const s = snap; return s?.projection != null && s.game !== null ? new Names(s.game, s.projection).unit(id) : ''; };
  // Whether the unit's name label carries a wounds line under the name (hoverOverlay), for the room the buttons leave it.
  const actionWoundLine = $derived.by(() => {
    const s = snap, p = snap?.projection, v = unitActions;
    if (s === null || p == null || s.game === null || v === null) return false;
    const info = hoverOf(null, p, s.game, new Names(s.game, p), v.unitId, null, s.maxWounds);
    return info !== null && woundsLine(info.wounds) !== null;
  });

  // D2: the board's overlays (allowance rings, rulers, landing rings, violation labels) and the models in breach.
  const warned = $derived.by(() => { void version; return new Set([...violations.marked.keys(), ...violations.warned.keys()]); });
  /** The bar over the acting unit where it stands (UnitActions), which the labels over the board keep off. */
  let unitBar = $state<Rect | null>(null);
  // The terrain standing spec: the icons of the terrain the focused unit stands in (the selected unit, and the hovered one; never the whole table),
  // and the panel over a placement's ghosts saying where it would stand.
  const standingDrawn = $derived.by((): Overlay[] => {
    void panel; void version;
    const s = snap, p = shown;
    if (scene === null || s === null || p === null) return [];
    const preview = moves.standing();
    const focus = [...new Set([selection !== null && p.units.has(selection.pieceId) ? selection.pieceId : null, hoveredUnit ?? null])]
      .filter((u): u is string => u !== null && p.units.has(u));
    // A condition badge (fatigued) stands over every unit carrying it, focused or not; the terrain only over the focused.
    const badged = [...p.units.values()].filter((u) => conditionBadgesOf(p, u.id).length > 0).map((u) => u.id);
    const icons = [...new Set([...focus, ...badged])].map((u) => standingIconsOverlay(scene, u,
      [...(focus.includes(u) ? standingIcons(s.standing.get(u), s.terrainWords) : []), ...conditionBadgesOf(p, u)], u === hoveredUnit ? 2 : 0));
    return [...icons, preview === null ? null : standingPreviewOverlay(preview)].filter((o): o is Overlay => o !== null);
  });
  const overlays = $derived.by(() => {
    void panel; void version;
    if (scene === null) return [];
    const ordinal = snap?.game?.teams.find((t) => t.id === actingTeam)?.ordinal ?? 1;
    const centreOf = (id: string) => scene.models.find((m) => m.id === id)?.centre ?? null;
    return drags.overlays(centreOf, ordinal, frame.obstacles, unitActions === null ? null : unitBar);
  });

  /** TableInput.OnLeftDown: a click on a model the open Ask offers answers (the model or its unit); any other model click selects its unit. */
  function clickModel(id: string, mods: Modifiers = { shift: false, ctrl: false, alt: false }): void {
    const b = box;
    const p = snap?.projection;
    if (b === null || p === null || p === undefined) return;
    const unit = p.models.get(id)?.unitId;
    const eligible = b.eligible;
    if (eligible.has(id)) b.model(id, false);
    if (eligible.has(id) || (unit !== undefined && eligible.has(unit))) { b.target(eligible.has(id) ? id : unit!); return; }
    if (unit === undefined) return;
    // Shift+click toggles a model of my team in the picks (PlayDrags.shiftClick); any other model selects its unit. A plain click keeps
    // the picks when it lands on a picked model, else selects the whole unit (ModelPicks.pressed).
    if (mods.shift && drags.shiftClick(id)) return;
    selectUnit(mods.shift ? { pieceId: unit, modelIds: [] } : ModelPicks.of(selection).pressed(id).selection(unit));
  }

  /** The selection is a unit, or its picked models (the picks are its model ids); the board lights them and the box follows the unit. */
  function selectUnit(sel: Selection): void {
    const p = snap?.projection ?? connection.state.projection;
    selection = sel;
    selected = new Set(p == null ? sel.modelIds : selectedModels(p, sel));
    box?.unit(sel.pieceId);
  }

  // LastMovePath: the last activation's move path, kept for every player until the next activation starts.
  const keptPaths = new KeptPathCache();
  const keptDrawn = $derived.by((): Overlay | null => {
    const p = shown, s = snap, game = snap?.game;
    if (geometry === null || p === null || s === null || game == null) return null;
    const paths = keptPaths.of(geometry, s.log, p);
    if (paths.length === 0) return null;
    const unit = p.models.get(paths[0]!.modelId)?.unitId;
    const ordinal = unit === undefined ? 1 : teamOf(p, game, unit)?.ordinal ?? 1;
    return pathsOverlay(paths, teamColour(ordinal), (id) => isVehicle(p, id), true);
  });

  // D4: range rings for my selected unit when V has them on (RangeRingNode).
  const ringCache = new RangeRingCache();
  const rangeLayer = $derived.by((): RingLayer | null => {
    const p = shown, game = snap?.game;
    if (!settings.rangeRings || geometry === null || p === null || game == null || actingTeam == null) return null;
    // mine only: my selected unit, else my team's activating unit with nothing selected (RangeRings.UnitFor)
    const unit = sheetFocusOf(p, game, actingTeam, selection?.pieceId ?? null);
    const team = unit === null ? undefined : teamOf(p, game, unit)?.id;
    if (unit === null || team !== actingTeam) return null;
    const ordinal = game.teams.find((t) => t.id === team)?.ordinal ?? 1;
    return { rings: ringCache.of(geometry, p, unit), colour: teamColour(ordinal) };
  });

  // Threat rings (RangeRingNode, ThreatRings), from the server's ModelFacts.threats, whatever V says, in deployment and play: the selected unit of
  // another team than the one I act for (kept while I select and place my own units) and the hovered one; with T on, every enemy team's areas.
  const pickedThreats = new ThreatRingCache(), hoveredThreats = new ThreatRingCache(), allThreats = new AllThreatCache();
  let allThreatsOn = $state(false);
  // ThreatRings.Pinned: the selected enemy stays while I select and place my own units; each selection or acting-team change folds into it.
  let pinnedBefore: string | null = null;
  const pinned = $derived.by((): string | null => {
    const p = shown, game = snap?.game, sel = selection?.pieceId ?? null;
    if (p === null || game == null) return null;
    return (pinnedBefore = pinnedThreat(game, p, actingTeam, sel, pinnedBefore));
  });
  const threatLayerOf = (cache: ThreatRingCache, unit: string): RingLayer | null => {
    const p = shown, game = snap?.game, threat = snap?.threats.get(unit);
    if (geometry === null || p === null || game == null || threat === undefined) return null;
    const team = game.participants.find((x) => x.id === p.units.get(unit)?.participantId)?.teamId;
    const ordinal = game.teams.find((t) => t.id === team)?.ordinal ?? 1;
    return { rings: cache.of(geometry, p, unit, threat), colour: teamColour(ordinal) };
  };
  const threatLayers = $derived.by((): RingLayer[] => {
    const p = shown, game = snap?.game;
    if (geometry === null || p === null || game == null || snap === null) return [];
    const picked = pinned, hovered = hoveredUnit ?? null;
    const ids = threatsWanted(isWatching(snap) ? null : askMine(p, game, actingTeam)?.mode ?? null) ? shownThreats(game, p, actingTeam, picked, hovered, snap.threats) : [];
    const layers = [picked !== null && ids.includes(picked) ? threatLayerOf(pickedThreats, picked) : null,
      hovered !== null && hovered !== picked && ids.includes(hovered) ? threatLayerOf(hoveredThreats, hovered) : null];
    if (allThreatsOn) for (const t of allThreats.of(geometry, game, p, actingTeam, snap.threats)) layers.push({ rings: t.rings, colour: teamColour(t.ordinal) });
    return layers.filter((l): l is RingLayer => l !== null);
  });
  // RangeRingNode's keep-away layer: while I place a unit held over a distance from enemy units (my deploy pick's or my open move Ask's KeepAway),
  // the area it may not reach, in a dark shade; rebuilt when a listed unit's models move.
  // The unit card while I place a unit (UnitCard.Placing): the unit a team of mine picked, held while the selection stands as it was at the pick.
  const placingFocus = new PlacingFocus();
  const placingUnit = $derived.by((): string | null => {
    const p = shown, s = snap;
    if (p === null || s === null || isWatching(s)) return null;
    const mid = [actingTeam, ...teams].map((t) => midDeploy(p, s.log, t)).find((m) => m !== null) ?? null;
    const game = s.game;
    return placingFocus.placing(mid?.unitId ?? (game === null ? null : actorOf(p, game, actingTeam)), selection?.pieceId ?? null);
  });
  const pickHovered = $derived.by(() => { void panel; return box?.pickHovered ?? null; });
  const keepAwayCache = new KeepAwayCache();
  const keepAwayLayer = $derived.by((): RingLayer | null => {
    const p = shown, s = snap;
    if (geometry === null || p === null || s === null || isWatching(s)) return null;
    const mid = [actingTeam, ...teams].map((t) => midDeploy(p, s.log, t)).find((m) => m !== null) ?? null;
    const move = [...p.openAsks.values()].map((o) => o.ask).find((a) => a.legal.kind === 'move_region' && a.legal.keepAway != null && a.teams.some((t) => teams.includes(t))) ?? null;
    const keep = keepAwayFor(mid, move);
    const ring = keep === null ? null : keepAwayCache.of(geometry, p, keep);
    return ring === null ? null : { rings: [ring], colour: SHADE, words: SHADE_WORDS, rim: SHADE_WORDS };
  });
  // RangeRingNode's reach layer: while I place a unit held within a reach of my zone (my deploy pick's ZoneReach: a Scout), the area it may stand
  // in, in my team colour.
  const zoneReachCache = new ZoneReachCache();
  const reachLayer = $derived.by((): RingLayer | null => {
    const p = shown, s = snap;
    if (geometry === null || p === null || s === null || s.game === null || isWatching(s)) return null;
    const mid = [actingTeam, ...teams].map((t) => midDeploy(p, s.log, t)).find((m) => m !== null) ?? null;
    if (mid === null || mid.zoneReach === null) return null;
    const ordinal = zoneReachOrdinal(p, s.game, mid);
    const ring = ordinal === null ? null : zoneReachCache.of(geometry, p, s.game, mid, s.zones);
    return ring === null || ordinal === null ? null : { rings: [ring], colour: teamColour(ordinal) };
  });
  // RangeRingNode's target layer: while my team picks a spell's or a Buff's, Mark's or Debuff's target, its range from the model it is measured
  // from (TargetRangeArea), in my team colour; else the option an expanding card looks over (DecisionPanel.preview, RangeRingNode.Preview).
  const targetRangeCache = new TargetRangeCache();
  const targetLayer = $derived.by((): RingLayer | null => {
    const p = shown, s = snap;
    if (geometry === null || p === null || s === null || s.game === null || isWatching(s) || actingTeam === null) return null;
    const ask = askMine(p, s.game, actingTeam)?.ask;
    // An expanding card's looked-over option (DecisionPanel.preview) while no target is being picked.
    const range = targetRangeFor(ask) ?? panel.preview ?? null;
    const ring = ask?.legal.kind === 'marker_placement' ? dropArea(geometry, ask.legal) : range === null ? null : targetRangeCache.of(geometry, p, range);
    const ordinal = s.game.teams.find((t) => t.id === actingTeam)?.ordinal ?? 1;
    return ring === null ? null : { rings: [ring], colour: teamColour(ordinal) };
  });
  // Every layer in one overlay, so their labels are kept apart; the target's, the reach's, the keep-away's and the threats' labels place first.
  const ringsDrawn = $derived.by((): Overlay | null => {
    const layers = [targetLayer, reachLayer, keepAwayLayer, ...threatLayers, rangeLayer].filter((l): l is RingLayer => l !== null);
    return layers.length === 0 ? null : ringsOverlay(layers, frame.obstacles);
  });

  // D4: the sight check — L held with a unit selected, or the shooter of my open target pick, over the hovered unit.
  let sightHeld = $state(false);
  let sightTick = $state(0);
  const sight = new SightCheck((observer, target) => connection.querySight(observer, target));
  $effect(() => sight.subscribe(() => { sightTick++; }));
  $effect(() => {
    void panel; void hoveredUnit; void sightHeld;
    const s = snap, b = box, sel = selection;
    untrack(() => { if (s?.projection != null && s.game !== null && b !== null) sight.update(s.projection, s.game, b, hoveredUnit, sel?.pieceId ?? null, sightHeld); });
  });
  const sightView = $derived.by(() => {
    void sightTick; void panel;
    return shown === null || snap?.game == null ? null : sight.view(shown, snap.game, new Names(snap.game, shown), box?.targets != null);
  });
  const sightDrawn = $derived.by(() => (sightView === null || scene === null ? null : sightOverlay(sightView, scene, frame.obstacles)));

  // D4: the menus (GameScreen.Play: ItemsFor, OpenTeamMenu, the roster's and the table's) and the hand actions they send.
  let menu = $state.raw<{ items: readonly MenuItem[]; at: { x: number; y: number } } | null>(null);
  let pending = $state.raw<{ item: MenuItem; what: 'piece' | 'table' } | null>(null);
  let problem = $state<string | null>(null);
  let problemTimer: ReturnType<typeof setTimeout> | undefined;
  let pointerAt = { x: 0, y: 0 };
  function report(text: string): void { problem = text; clearTimeout(problemTimer); problemTimer = setTimeout(() => { problem = null; }, 8000); }
  $effect(() => () => { clearTimeout(problemTimer); });

  function menuContext(): MenuContext | null {
    const s = snap;
    if (s === null || s.projection === null || s.game === null) return null;
    return {
      game: s.game, p: s.projection, log: s.log, watching: isWatching(s), myTeam: actingTeam,
      mine: askMine(s.projection, s.game, actingTeam), grantable: grants, deployInside: s.deployInside, maySetAside: s.maySetAside, locks,
    };
  }
  function openMenu(items: readonly MenuItem[] | null, at: { x: number; y: number }): void {
    pending = null;
    menu = items === null || items.length === 0 ? null : { items, at };
  }
  async function sendHand(command: Parameters<GameConnection['sendCommand']>[0]): Promise<void> {
    try {
      const outcome = await connection.sendCommand(command);
      if (outcome.refused !== null) report(refusalText(outcome.refused) ?? outcome.refused.detail ?? 'The server refused that.');
    } catch (e) { report(`Could not send: ${e instanceof Error ? e.message : String(e)}`); }
  }
  function onStep(item: MenuItem, step: MenuStep): void {
    switch (step.kind) {
      case 'send': void sendHand(step.command); break;
      case 'local': item.local?.(); break;
      case 'pick': pending = { item, what: step.what }; break;
      case 'invalid': report('That is not a valid value.'); break;
      case 'dialog': break;
    }
  }
  /** The pick a menu item asked for: the next piece or table click. */
  function resolvePick(hit: BoardHit | null, at: { x: number; y: number }): void {
    const wait = pending;
    pending = null;
    if (wait === null) return;
    if (wait.what === 'piece') { if (hit !== null) onStep(wait.item, choose(wait.item, hit.id)); else report('Click a piece.'); return; }
    onStep(wait.item, choose(wait.item, `${at.x},${at.y},0`));
  }
  const teamMenuAt = (teamId: string, at: { x: number; y: number }): void => {
    const c = menuContext();
    if (c !== null) openMenu(teamMenu(c, teamId, new Names(c.game, c.p)), at);
  };
  const rosterHasMenu = (unitId: string): boolean => { const c = menuContext(); return c !== null && rosterMenu(c, unitId).length > 0; };
  const rosterMenuAt = (unitId: string, at: { x: number; y: number }): void => {
    const c = menuContext();
    if (c !== null) openMenu(rosterMenu(c, unitId), at);
  };

  /** The roster's and header's unit pick selects the unit as a click on its model does. */
  function pickUnit(unit: string): void {
    const p = snap?.projection;
    if (p === null || p === undefined) return;
    selection = { pieceId: unit, modelIds: [] };
    selected = new Set([...p.models.values()].filter((m) => m.unitId === unit).map((m) => m.id));
    box?.unit(unit);
  }
  let gameOver: GameOverModal | undefined = $state();

  const interaction: BoardInteraction = {
    onSelect(hit: BoardHit | null, mods: Modifiers, at: { x: number; y: number }) {
      if (pending !== null) { resolvePick(hit, at); return; }              // D4: a menu item waits for this click
      if (drags.placeAt(at)) return;                                       // D2: a deploy's click on the table
      if (mods.shift && hit === null) return;                              // a Shift+click on the table picks nothing and keeps the picks
      if (hit?.kind === 'model') clickModel(hit.id, mods);
      else { selected = new Set(); selection = hit === null ? null : { pieceId: hit.id, modelIds: [] }; }   // D3: a marker or terrain piece is selectable too
    },
    onLeave() { pointed = null; },
    onHover(hit: BoardHit | null, at: { x: number; y: number }) {
      pointed = at;
      // D3: the hovered unit, for the enemy strip and the hover label
      const unit = hit?.kind === 'model' ? snap?.projection?.models.get(hit.id)?.unitId ?? null : null;
      if (unit !== pointedUnit) pointedUnit = unit;
      const terrain = hit?.kind === 'terrain' ? hit.id : null;
      if (terrain !== hoveredTerrain) hoveredTerrain = terrain;
      const marker = hit?.kind === 'marker' ? hit.id : null;
      if (marker !== hoveredMarker) hoveredMarker = marker;
    },
    onDragStart: (hit, at, mods) => drags.onDragStart(hit, at, mods),    // D2: a model, or a marker, in hand; anything else pans
    onDragMove: (at, mods) => { pointed = at; drags.onDragMove(at, mods); },
    onDragEnd: (at, mods) => drags.onDragEnd(at, mods),
    onDragCancel: () => drags.onDragCancel(),
    onBoxStart: (at) => drags.onBoxStart(at),                            // Shift+drag anywhere: a box that picks my team's models
    onBoxMove: (from, to) => drags.onBoxMove(from, to),
    onBoxEnd: (from, to) => drags.onBoxEnd(from, to),
    onBoxCancel: () => drags.onBoxCancel(),
    onContextMenu(hit: BoardHit | null, at: { x: number; y: number }, _screen: unknown, mods?: Modifiers) {
      pending = null;
      if (hit?.kind === 'model' && box?.eligible.has(hit.id) === true) { box.model(hit.id, true); return; }   // the casualty pick's, not a menu
      const c = menuContext();
      if (c === null) return;
      if (hit !== null && hit.kind !== 'terrain') openMenu(pieceMenu(c, hit.id, mods?.shift === true), pointerAt);
    },
  };

  // --- D3 helpers: what the card and the log hand back to the page ---
  /** The table lights the selection and what a clicked log row touched. */
  /** HoverLabels.DrawTerrain: the hovered terrain piece's panel beside the pointer, not the selected one's; never over held models, and over a
   *  placement's ghosts only with Alt held (TerrainLabel.HoverShown). */
  let altHeld = $state(false);
  const terrainHover = $derived.by(() => {
    void version; void panel;
    if (shown === null || !terrainHoverShown(drags.held !== null, (box?.proposing.size ?? 0) > 0, altHeld)) return null;
    return terrainHoverOf(shown.board.table, catalog, hoveredTerrain, selection?.pieceId ?? null, snap?.terrainWords);
  });
  let stagePointer = $state({ x: 0, y: 0 });
  /** HoverLabels.DrawObjective: the hovered marker's (or its chip's) panel, while no models are held. */
  const objectiveHover = $derived.by(() => {
    if (shown === null || snap?.game == null || hoveredMarker === null || drags.held !== null) return null;
    return objectiveHoverOf(shown, snap.game, hoveredMarker, snap.objectives.find((o) => o.markerId === hoveredMarker));
  });
  const drawnSelection = $derived(touchedIds.size === 0 ? selected : new Set([...selected, ...touchedIds]));
  const infoEligible = $derived.by(() => { void panel; return box?.eligible ?? new Set<string>(); });
  function changeSettings(change: (s: PlaySettings) => PlaySettings): void { settings = change(settings); saveSettings(browserStorage(), settings); }
  /** A card group's click: that model, selected alone (Shift's one-model selection). */
  function pickModel(id: string): void {
    const unit = snap?.projection?.models.get(id)?.unitId;
    if (unit === undefined) return;
    selection = { pieceId: unit, modelIds: [id] };
    selected = new Set([id]);
  }
  // --- end D3 helpers ---

  // The HUD frame (hudFrame.ts, Godot's HudFrame): every part placed absolutely from its rect in the page's box; the parts that measure
  // (the header, the roster, the cards, the decision box, the dice) report their height, a part whose wrapper measures nothing does not show.
  let boxW = $state(0), boxH = $state(0);
  let measured = $state.raw<ReadonlyMap<HudPart, { w: number; h: number }>>(new Map());
  let logOpen = $state(false);
  const MEASURED: readonly HudPart[] = ['header', 'roster', 'unitCard', 'decision', 'dice'];
  const hudShown = $derived.by(() => {
    // The corner's slot stays empty here (the page's strip above holds Games, the name and the status), so the columns stand as Godot's.
    const parts = new Set<HudPart>(['corner', 'logButton', 'undoButton']);
    for (const p of MEASURED) if ((measured.get(p)?.h ?? 0) > 0) parts.add(p);
    if (logOpen) parts.add('logPanel');
    if (scene !== null && !$tools.finished) parts.add('loading');
    return parts;
  });
  const frame = $derived(boxW > 0 && boxH > 0 ? hudFrameOf(boxW, boxH, hudShown, (p) => measured.get(p) ?? null) : EMPTY_FRAME);
  /** A part's wrapper style: its rect (a part that fills its slot takes its height; one that measures is capped by its slot); a part
   *  with no slot is laid out hidden at its column's width, so it can measure and come back. */
  function place(part: HudPart, width: number, fills = false): string {
    const r = frame.rects.get(part), slot = frame.slots.get(part);
    if (r === undefined || slot === undefined) return `left:0;top:0;width:${width}px;visibility:hidden;pointer-events:none`;
    const sized = PLAY.find((row) => row.part === part)?.h.kind === 'atLeast';   // as tall as it draws: its slot follows it
    return `left:${r.x}px;top:${r.y}px;width:${r.w}px;${fills ? `height:${r.h}px` : sized ? '' : `max-height:${slot.h}px`}`;
  }
  /** Reset view left of Undo, on the corner buttons' row and as tall as they are, the frame's 8 px apart as Undo and Log are. */
  const resetAt = $derived.by(() => { const u = frame.rects.get('undoButton'); return u === undefined ? null : { top: u.y, right: boxW - u.x + M, height: u.h }; });
  /** Reports the wrapper's laid-out size into `measured`, only on a change. */
  function measure(node: HTMLElement, part: HudPart) {
    const note = (): void => {
      const w = node.offsetWidth, h = node.offsetHeight, was = measured.get(part);
      if (was !== undefined && was.w === w && was.h === h) return;
      measured = new Map(measured).set(part, { w, h });
    };
    const observer = new ResizeObserver(note);
    observer.observe(node);
    note();
    return { destroy: () => { observer.disconnect(); measured = new Map([...measured].filter(([k]) => k !== part)); } };
  }

  function onKeydown(e: KeyboardEvent): void {
    if (heldOn(e.key, e.repeat)) return;                                   // a key held in a dialog or menu outlives it
    const open = overlayOpen();
    if (e.key === 'Escape' && pending !== null && !open) { pending = null; e.preventDefault(); return; }
    if (e.defaultPrevented || keyTaken(e.key, e.target, open) || box === null) return;
    const mods: Modifiers = { shift: e.shiftKey, ctrl: e.ctrlKey || e.metaKey, alt: e.altKey };
    const intent = intentOf(e.key, mods);
    if (intent === null) return;
    if (drags.onKey(intent, e.shiftKey)) { e.preventDefault(); return; }   // D2: Q/E, 1–5 and Enter while a drag is in hand
    // Tab with the pointer off the board, or in a form control, is the browser's: the next control.
    if (intent.kind === 'ping') { if (pointed !== null && snap !== null && !isWatching(snap)) { connection.ping({ x: pointed.x, y: pointed.y, z: 0 }); e.preventDefault(); } return; }
    if (intent.kind === 'sight') { sightHeld = true; e.preventDefault(); return; }
    if (intent.kind === 'toggleRangeRings') { changeSettings((x) => ({ ...x, rangeRings: !x.rangeRings })); e.preventDefault(); return; }
    if (intent.kind === 'toggleAllThreats') { allThreatsOn = !allThreatsOn; e.preventDefault(); return; }
    const used = intent.kind === 'option' ? box.number(intent.key)
      : intent.kind === 'confirm' ? box.enter()
      : intent.kind === 'cancel' ? drags.clearPicks() || box.cancel()      // Esc clears the picks first, then resets
      : intent.kind === 'stopHere' ? box.stop()
      : false;
    if (used) e.preventDefault();
  }
</script>

<!-- A mouse press on a button or link takes no focus and drops a field's or button's, so the next key is still the card's; Tab reaches them while the pointer is off the board. -->
<svelte:window onmousedown={(e) => pressWithoutFocus(e, document.activeElement, overlayOpen())} onpointerdowncapture={(e) => { pointerAt = { x: e.clientX, y: e.clientY }; }} onkeydown={(e) => { if (e.key === 'Alt') altHeld = true; onKeydown(e); }} onkeyup={(e) => { if (e.key === 'l' || e.key === 'L') sightHeld = false; if (e.key === 'Alt') altHeld = false; }} onblur={() => { sightHeld = false; altHeld = false; }} />

<div class="play" bind:clientWidth={boxW} bind:clientHeight={boxH}>
  <div class="stage" role="presentation" onpointermove={(e) => { const r = e.currentTarget.getBoundingClientRect(); stagePointer = { x: e.clientX - r.left, y: e.clientY - r.top }; }}>
    {#if scene === null || snap === null}
      <Loading text={waitText(snap)} />
    {:else}
      <Board {scene} bind:view {extent} {interaction} selected={drawnSelection} overlays={[...(keptDrawn === null ? [] : [keptDrawn]), ...overlays, ...(ringsDrawn === null ? [] : [ringsDrawn]), ...(sightDrawn === null ? [] : [sightDrawn]), ...(infoOverlay === null ? [] : [infoOverlay]), ...standingDrawn]} {warned} dimmed={sightView?.dimmed} models="bases" {glow} {marks} {floating} {resetAt}>
        {#snippet above(project, scale, size)}
          {#if unitActions !== null && box !== null}<UnitActions actions={unitActions} targets={unitTargets} {box} {panel} {scene} woundLine={actionWoundLine} {project} {scale} {size}
            names={unitName} onHoverUnit={(u) => { pointedUnit = u; }} obstacles={frame.obstacles} onPlaced={(r) => { unitBar = r; }} />{/if}
        {/snippet}
      </Board>
    {/if}
    {#if terrainHover !== null}<TerrainHoverPanel hover={terrainHover} at={stagePointer} obstacles={frame.obstacles} />{/if}
    {#if objectiveHover !== null}<ObjectiveHoverPanel hover={objectiveHover} at={stagePointer} obstacles={frame.obstacles} />{/if}
  </div>
  {#if scene !== null && !$tools.finished}
    <div class="part loading" style={place('loading', 280)}><Loading strip text={tableToolsText($tools)} done={$tools.done} total={$tools.total} /></div>
  {/if}
  {#if snap !== null && shown !== null && snap.game !== null}
    <div class="part header" style={place('header', 760)} use:measure={'header'}><HeaderBar {snap} {shown} myTeams={teams} {actingTeam} onGameOver={() => gameOver?.open()} onTeamMenu={teamMenuAt} /></div>
    <div class="part" style={place('roster', 420)} use:measure={'roster'}><Roster {snap} {shown} myTeam={actingTeam} myTeams={teams} selected={selection?.pieceId ?? null} onPick={pickUnit} onMenu={rosterMenuAt} hasMenu={rosterHasMenu} /></div>
  {/if}
  <div class="part" style={place('decision', 480)} use:measure={'decision'}>
    {#if snap !== null}<WaitingPanel {connection} {api} {snap} />{/if}
    {#if box !== null}<DecisionBoxView {box} {panel} />{/if}
  </div>
  {#if snap !== null && box !== null}
    <InfoColumn
      {connection} {snap} {shown} {scene} {prediction} pendingUndoTo={pendingUndo} {rules} {geometry}
      {selection} {hoveredUnit} {catalog} myTeam={actingTeam} eligible={infoEligible} getSettings={() => settings} updateSettings={changeSettings}
      onPickModel={pickModel} onTouch={(ids) => { touchedIds = new Set(ids); }} bind:overlay={infoOverlay} {pickHovered} placing={placingUnit}
      {frame} {place} {measure} bind:logOpen
    />
  {/if}
  <div class="part float banner" style={place('banner', 0)}><Banner {connection} /></div>
  {#if pending !== null || problem !== null}
    <div class="part float toasts" style={place('toasts', 360)}>
      {#if pending !== null}<p class="notice" role="status">{pending.item.label}: {pending.what === 'piece' ? 'click a piece' : 'click the table'}. Esc cancels.</p>{/if}
      {#if problem !== null}<p role="alert">{problem}</p>{/if}
    </div>
  {/if}
  {#if menu !== null}<PieceMenu items={menu.items} at={menu.at} {onStep} onClose={() => (menu = null)} />{/if}
  {#if snap !== null && box !== null}
    <GameOverModal bind:this={gameOver} {connection} {snap} myTeams={teams} {actingTeam} />
  {/if}
</div>

<style>
  /* The board to the page's edges, every HUD part over it at its frame rect (hudFrame.ts): no layout here but the parts' insides. */
  .play { position: relative; height: 100%; min-height: 0; overflow: hidden; }
  .stage { position: absolute; inset: 0; }
  .part { position: absolute; z-index: 2; display: flex; flex-direction: column; min-height: 0; overflow: hidden; box-sizing: border-box; }
  .part > :global(*) { flex: 0 1 auto; min-height: 0; max-height: none; margin: 0; }
  .part > :global(.roster:not(.collapsed)) { width: 100%; height: auto; }
  /* The list scrolls inside the panel and is cut a step inside its frame, not at its edge. */
  .part > :global(.roster) { border: 1px solid var(--rule); padding-bottom: var(--space-3); box-sizing: border-box; }
  .part > :global(.bar) { border: 1px solid var(--rule); }
  .header { container-type: inline-size; }
  .part > :global(:is(.decision, .waiting)) { overflow-y: auto; background: var(--panel-solid); }
  .float { pointer-events: none; z-index: 3; overflow: visible; }
  .banner { align-items: center; }
  .toasts { gap: var(--space-2); align-items: stretch; }
  .toasts p { margin: 0; padding: var(--space-2) var(--space-3); background: var(--panel-solid); box-shadow: 0 2px 10px #0000004d; }
  .loading { z-index: 3; pointer-events: none; overflow: visible; }
  .loading > :global(.strip) { position: static; transform: none; max-width: none; }
</style>

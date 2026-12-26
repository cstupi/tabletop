// viewer/src/lib/play/decisionBox.move.ts
// client/src/Hud/DecisionBox.Move.cs: the move half of the decision box (a move Ask's ghosts, allowance, contacts, gate, commit, stop,
// embark and refused commits) and deployment placement. The area drawn round each listed model is Godot's (MoveRegions.Bands, in its bands), and
// each ghost's ruler reads the path the server measures (MoveRegions.Route, the unit held to the cap once any path goes in or through difficult
// ground, MoveRegions.Allowance), both from the Ask's MoveWork (moveWork.ts): on the play page Web Workers keep the Ask's reaches and answer each
// drag frame later, a ruler reading a straight line until its route lands, so the tab never waits on them. Where the Ask offers jumps, the walk's bands draw first
// and the area with the jumps in it takes their place when it is made, and the answer says where on its path each model jumps. The spec's cuts: a target is held
// only to the allowance (and a jump) on a straight line (ModelDrag), the allowance is the Ask's and the difficult cap is the server's to judge; a disembark or a shelf placement
// starts its ghosts in rings about the container (MoveRuler.exitStart) and the server judges p.15. Every ghost is a Placement in
// `box.ghosts`: its position and the facing the player gave it, which the answer carries.

import { placed, type Geometry, type MoveBands, type XY } from '../geometry';
import type { Projection } from '../live/apply';
import type { Enforcement, KeepAway, ModelJump, ModelRelocation, MoveRegion, Placement, Point3, StandingTerms, Yaw } from '../protocol/wire.generated';
import type { AskView } from './askView';
import { allWords, move as contactsOfMove, placement as contactsOfPlacement } from './contactCheck';
import { withKeepAway } from './keepAwayArea';
import { withZoneReach } from './zoneReachArea';
import { coherencyOf, coherencyWarnings, NO_COHERENCY, withCoherency, type CoherencyPicture } from './coherencyView';
import { CommitHold } from './commitHold';
import { button, dim, type Control, type DecisionBox, type MoveHooks } from './decisionBox';
import { barJump, barOf, inches } from './decisionCard';
import { commitWord, PLACING } from './cardActions';
import { stopLabel } from './decisionView';
import { layout, type MidDeploy } from './deployView';
import { GhostStash } from './ghostStash';
import type { Held } from './modelDrag';
import { exitStart, exitWords, gate as gateOf, isDisembark, isShelfPlacement, readMove, type MoveGate, type RulerReadout } from './moveRuler';
import { lines as warningLines, marks as warningMarks, pathOf, type ModelPath } from './movePaths';
import { actionFrame } from './headerView';
import { alone, aloneBar, MoveHand, spentReason } from './moveHand';
import { jumpOf, jumps, ownOf } from './moveJumps';
import { answers, inlineMoveWork, routeAt, type MoveFrameAnswer, type MoveWork } from './moveWork';
import type { Names } from './names';
import { edgeToPointOf, forecastsOf, objectiveLines, previewsOf, type ObjectiveForecast } from './objectiveView';
import { DEPLOY_HEADING, MOVE_HEADING, standingLines, standingOf, type StandingView } from './standingPreview';
import type { PendingDrops } from './pendingDrops';
import type { Violations } from './violations';

export interface MoveDeps {
  geometry(): Geometry | null;
  violations: Violations;
  enforcement(): Enforcement;
  /** A commit's drops, drawn where they were dropped until the move's step or the answer's settling (the box unhooks on send, which clears
   *  its ghosts). */
  drops?: PendingDrops;
  /** The terrain piece a volume belongs to, by name (movePaths' volumeName), for the dangerous terrain gate line; "terrain" without it. */
  terrainName?(volumeId: string): string;
  /** The move Ask's areas, routes and contacts (moveWork.ts); without it they are worked out at once on `geometry`. */
  work?: MoveWork;
  /** An area or a frame's answer landed after the call that asked for it: the board draws again. */
  changed?(): void;
}

export type MoveBoxHooks = MoveHooks & {
  /** The rings the board draws: each listed model's start and the Ask's allowance (ShowRegions' ids). */
  allowance(): { readonly centre: XY; readonly radius: number }[];
  /** ShowRegions: each listed model's area in its bands, built once per model per Ask; empty without the geometry, and a model's missing until it
   *  is built. Where one of them may jump, their one area with the jumps in it instead, once that is built. */
  bands(): MoveBands[];
  /** One readout per held proposing model from its origin, for the rulers, with the path it is measured along when the geometry is loaded and the point of it a
   *  jump leaves from. */
  readouts(held: Held | null): { modelId: string; from: XY; to: XY; readout: RulerReadout; path?: readonly XY[]; jump?: number }[];
  /** TableInput.PickedUp: the rings follow the models now in hand. */
  picked(ids: readonly string[]): void;
  /** TableInput.Region: the open move's Ask, null outside one. */
  region(): MoveRegion | null;
  /** The open move's paths and footprints (MovePaths.Proposed), read again on every gate; empty outside one. */
  paths(): readonly ModelPath[];
  /** The placed ghosts' unit coherency (CoherencyView), read again on every gate: rings and a line per model out of it; none outside a placement. */
  coherency(): CoherencyPicture;
  /** Each marker's round-end forecast if the move lands as placed (ObjectiveReach, objective standing spec), read again on every gate; null
   *  outside a move Ask that names markers. */
  objectives(): ReadonlyMap<string, ObjectiveForecast> | null;
  /** Where the placed unit would stand (StandingPreview, terrain standing spec), read again on every gate: the panel over its ghosts; null outside
   *  a placement whose Ask carries terms, or before any ghost is down. */
  standing(): StandingView | null;
};

const xy = (p: { x: number; y: number }): XY => ({ x: p.x, y: p.y });
const reasonOf = (text: string | null): Control => ({ kind: 'reason', id: 'reason', text: text ?? '' });

/** DecisionBox.Resolve: what a table click names in a list of model ids: the clicked id itself, or the model of the clicked unit. */
function resolve(p: Projection, clicked: string, ids: readonly string[]): string | null {
  if (ids.includes(clicked)) return clicked;
  const unit = p.models.get(clicked)?.unitId;
  if (unit !== undefined && ids.includes(unit)) return unit;
  if (p.units.has(clicked)) for (const id of ids) if (p.models.get(id)?.unitId === clicked) return id;
  return null;
}

export function moveHooks(deps: MoveDeps): MoveBoxHooks {
  const hold = new CommitHold();
  const hand = new MoveHand();
  const stash = new GhostStash();
  let regate: (() => void) | null = null;
  let verdict: { models: readonly string[]; reason: string } | null = null;
  let rings: { ids: string[]; legal: MoveRegion; p: Projection } | null = null;
  let minimum: number | null = null;
  let moving: { legal: MoveRegion; p: Projection; allowance: number | null } | null = null;
  let paths: readonly ModelPath[] = [];
  let coherency: CoherencyPicture = NO_COHERENCY;
  let forecasts: ReadonlyMap<string, ObjectiveForecast> | null = null;
  let standingView: StandingView | null = null;
  /** The Ask whose reaches the work keeps: the one drawn now. */
  let kept: string | null = null;
  const work = deps.work ?? inlineMoveWork(deps.geometry);
  work.onChanged(() => { regate?.(); deps.changed?.(); });

  /** The work's answer for a ghost where it is now: its route and its contact, or nothing while that answer is being worked out. */
  const contactAt = (answer: MoveFrameAnswer | null, id: string, to: XY) => {
    const asked = answer?.targets.get(id);
    return asked !== undefined && Math.abs(asked.x - to.x) <= 1e-6 && Math.abs(asked.y - to.y) <= 1e-6 ? answer!.contacts.get(id) : undefined;
  };

  /** Every model of the unit in play where it would stand (a ghost where it is drawn, the rest where they stand), and the ghosts alone. */
  const unitWith = (p: Projection, unitId: string, ghosts: ReadonlyMap<string, Placement>) => {
    const models = [...p.models.values()].filter((m) => m.unitId === unitId).flatMap((m) => {
      const ghost = ghosts.get(m.id);
      return ghost !== undefined ? [placed(m.slot, ghost)] : m.location.kind === 'table' ? [placed(m.slot, m.location.placement)] : [];
    });
    const drawn = [...ghosts].flatMap(([id, at]) => { const m = p.models.get(id); return m === undefined ? [] : [placed(m.slot, at)]; });
    return { models, drawn };
  };

  /** The placement's terrain preview (terrain standing spec) and its lines on the card; nothing without terms or geometry. */
  const previewStanding = (box: DecisionBox, g: Geometry | null, p: Projection, terms: StandingTerms | null | undefined, unitId: string, heading: string,
    now: readonly string[] | undefined): void => {
    const st = box.host.state();
    const { models, drawn } = unitWith(p, unitId, box.ghosts);
    standingView = g === null || terms == null ? null : standingOf(g, terms, models, drawn, p.board.table.terrain, heading, now, st.terrainWords);
    box.replace('standing', { kind: 'line', id: 'standing', text: standingView === null ? '' : standingLines(standingView, st.terrainRules) });
  };

  const marked = (ids: Iterable<string>): Map<string, string> => {
    const out = new Map<string, string>();
    for (const id of ids) { const m = deps.violations.marked.get(id); if (m !== undefined) out.set(id, m); }
    return out;
  };

  const applyVerdict = (): void => {
    if (verdict === null) return;
    const v = verdict;
    verdict = null;
    deps.violations.refused(v.models, v.reason);
    regate?.();
  };

  /** The commit's disabled state and the reason line, read again after every gate. */
  const dimmed = (box: DecisionBox, id: string, off: boolean, why: string | null): void =>
    box.replace(id, (c) => { if (c.kind !== 'button') return c; const { tooltip: _t, ...rest } = c; return { ...rest, ...dim(off, why) }; });

  const show = (box: DecisionBox, gate: MoveGate, ids: readonly string[]): void => {
    for (const id of ids) dimmed(box, id, !gate.allowed, gate.reason ?? null);
    box.replace('reason', reasonOf(gate.reason));
  };

  const ghostMaps = (box: DecisionBox) => {
    const at = new Map<string, Point3>(), yaws = new Map<string, Yaw>();
    for (const [id, g] of box.ghosts) { at.set(id, g.position); yaws.set(id, g.yaw); }
    return { at, yaws };
  };

  function restore(box: DecisionBox, key: string): void {
    const kept = stash.take(key);
    if (kept === null) return;
    for (const [id, ghost] of kept) {
      const now = box.ghosts.get(id);
      if (now === undefined) continue;
      box.ghosts.set(id, { position: ghost.position, yaw: ghost.yaw ?? now.yaw });
    }
    regate?.();
  }

  function renderMove(box: DecisionBox, mine: AskView, p: Projection, n: Names): void {
    const ask = mine.ask, whole = ask.legal as MoveRegion;
    let legal = whole;
    rings = null; moving = null; minimum = null; paths = []; coherency = NO_COHERENCY; forecasts = null;
    if (legal.modelIds.length === 0) return;                               // nothing to move; the server closes the Ask
    const lead = p.models.get(legal.modelIds[0]!);
    if (lead === undefined) return;
    // With the jump in hand everything below reads the Ask as the jump alone; what it offers, the bars and the embark read the whole of it.
    const offered = barJump(whole), leaping = hand.jump(ask.id, lead.unitId, whole);
    if (leaping) legal = alone(whole);
    const key = leaping ? `${ask.id}/jump` : ask.id;                         // the reaches of each are their own
    const size = p.board.table.size;
    let allowance: number | null = null;
    let start: () => void;
    box.proposing = new Set(legal.modelIds);
    if (isDisembark(legal)) {
      // p.15 "fully within 6" of it when exiting": the server judges it; the ghosts start in rings about the container.
      const containerId = legal.containment!.exitingId!;
      const container = p.models.get(containerId);
      if (container === undefined || container.location.kind !== 'table') {
        box.setTexts({ note: 'The container is no longer on the table.' });
        box.glow([]); box.proposing = new Set();
        return;
      }
      const at = container.location.placement;
      const within = legal.containment!.exitWithin ?? 0;
      const fromShelf = isShelfPlacement(legal, p);                       // a Spawn or Split reserve: the Ask's prompt says what is placed
      const unitName = n.unit(lead.unitId);
      box.setHead(fromShelf ? { icon: 'army', title: 'Place', subject: unitName, prompt: ask.prompt }   // the Ask's prompt says what is placed
        : { icon: 'advance', title: 'Disembark', subject: unitName, prompt: `Fully within ${inches(within)} of ${n.unit(container.unitId)}` });
      box.pinned = new Set([containerId]);                                 // the transport (or the anchor) stays put: a drag over it takes a ghost or nothing
      // The ghosts start around the container, clear of it and within the exit reach (MoveRuler.ExitStart): a commit as they stand leaves it.
      start = () => {
        box.ghosts.clear();
        for (const r of exitStart(deps.geometry(), p, legal, size)) if (r.to.kind === 'table') box.ghosts.set(r.modelId, r.to.placement);
      };
    } else {
      if (lead.location.kind !== 'table') { box.proposing = new Set(); return; }
      // The Ask's allowance is already what this segment has left: never subtract `used` again.
      const remaining = Math.max(0, legal.allowance);
      allowance = remaining;
      minimum = legal.minDistance ?? null;
      rings = { ids: [lead.id], legal, p };
      if (kept !== null && kept !== key) work.close(kept);
      kept = key;
      work.open(key, legal, p);
      // Drawn and committed agree: a rebuilt Ask (a refusal) or an Esc starts from the server's positions.
      start = () => {
        box.ghosts.clear();
        for (const id of legal.modelIds) { const l = p.models.get(id)?.location; if (l?.kind === 'table') box.ghosts.set(id, l.placement); }
      };
    }
    moving = { legal, p, allowance };
    start();
    box.handlers.onCancel = () => { start(); deps.violations.clear(); regate?.(); return true; };
    box.setTexts({ note: offerEmbark(box, ask, whole, p, n) });
    // The bar: the farthest ghost over the allowance, a mark at the least; the words `Move up to 12"` go.
    if (allowance !== null && offered === undefined) box.add({ kind: 'bar', id: 'bar', bar: null });

    const relocate = (continues: boolean): void => {
      if (!current.allowed) return;
      const moves: ModelRelocation[] = legal.modelIds.map((id) => {
        const from = p.models.get(id)!.location;
        const ghost = box.ghosts.get(id) ?? (from.kind === 'table' ? from.placement : ZERO);
        return { modelId: id, from, to: { kind: 'table', placement: { position: ghost.position, yaw: facingOf(p, legal, id, ghost) } } };
      });
      const jumped = allowance === null ? [] : jumpsOf(key, legal, p, new Map(box.ghosts));
      hold.remember(ask.id, moves);
      const token = box.answer(ask, { kind: 'destinations', moves, continues, ...(jumped.length === 0 ? {} : { jumps: jumped }) });
      hold.sent(token);
      deps.drops?.add(token, moves);
    };
    box.handlers.onEnter = () => relocate(false);
    // The two distances as buttons. Picking the other ends a drag that is down as a stop, so its walk or jump stands and the next drag goes on from there.
    let spent: string | null = null;
    const dragged = (): boolean => legal.modelIds.some((id) => {
      const from = p.models.get(id)?.location, ghost = box.ghosts.get(id);
      return from?.kind === 'table' && ghost !== undefined && Math.hypot(ghost.position.x - from.placement.position.x, ghost.position.y - from.placement.position.y) > 1e-6;
    });
    const pick = (leap: boolean): void => {
      if (leap === leaping || (leap && spent !== null)) return;
      if (!dragged()) { hand.take(ask.id, leap); box.rebuild(); return; }
      if (!current.allowed) return;
      if (leap) hand.stopped(ask.id, lead.unitId);
      relocate(true);
    };
    if (offered !== undefined && allowance !== null) {
      box.add({ kind: 'distances', id: 'distances', items: [] });
      box.bind('walk', () => pick(false)); box.bind('jump', () => pick(true));
    }
    box.add(reasonOf(null));
    // The objective standing spec: what this move does to each marker's round end, informing and never holding the commit.
    const objectivesShown = legal.objectives !== undefined || legal.cannotHoldReason !== undefined;
    if (objectivesShown) box.add({ kind: 'line', id: 'objectives', text: '' });
    if (legal.standing !== undefined) box.add({ kind: 'line', id: 'standing', text: '' });   // where the unit would stand, never holding the commit
    box.add(button('commit', commitWord(ask), undefined, true, 'ready'), () => relocate(false));
    const ids = ['commit'];
    const stop = isDisembark(legal) ? null : stopLabel(p, legal);
    if (stop !== null) {
      box.handlers.onStop = () => relocate(true);
      box.add(button('stop', stop, undefined, false, stop.startsWith('Cast') ? 'cast' : 'hold'), () => relocate(true));
      ids.push('stop');
    }
    // Any ghost out of range is counted and each contact named; under strict the commit and the stop wait until none is.
    let current: MoveGate = { allowed: true, reason: null };
    regate = () => {
      const g = deps.geometry();
      const read = new Map<string, RulerReadout>();
      let unit = allowance;
      let answer: MoveFrameAnswer | null = null;
      if (allowance !== null) {
        answer = g === null ? null : work.frame(key, new Map(box.ghosts));
        if (answer !== null) unit = answer.allowance;
        // Each moved model's path and footprints, and a warning where its swept base crosses dangerous ground: never holding the commit.
        paths = legal.modelIds.flatMap((id) => {
          const m = p.models.get(id), ghost = box.ghosts.get(id);
          const route = ghost === undefined ? undefined : routeAt(answer, id, xy(ghost.position));
          return m === undefined || m.location.kind !== 'table' || route === undefined ? []
            : [pathOf(placed(m.slot, m.location.placement), route, ghost!.yaw.degrees, jumpOf(legal, id)?.rule)];
        });
        for (const id of legal.modelIds) {
          const l = p.models.get(id)?.location, ghost = box.ghosts.get(id);
          if (l?.kind !== 'table' || ghost === undefined) continue;
          read.set(id, readMove(legal, id, xy(l.placement.position), xy(ghost.position), routeAt(answer, id, xy(ghost.position)), unit!, minimum));
        }
      }
      const readouts = [...read.values()];
      // A move's contacts are the work's, each for a ghost still where it was asked; a disembark's are measured here (no path to search).
      const contacts = allowance === null ? (g === null ? null : contactsOfMove(g, p, legal, new Map(box.ghosts), size))
        : new Map([...box.ghosts].flatMap(([id, ghost]) => { const c = contactAt(answer, id, xy(ghost.position)); return c === undefined ? [] : [[id, c] as const]; }));
      // p.7 unit coherency, as the server measures it (CoherencyView): a mark where the server refuses it, else a warning.
      coherency = g === null ? NO_COHERENCY : coherencyOf(g, p, new Map(box.ghosts), box.host.state().coherency, (id) => p.models.get(id)?.slot.name ?? n.model(id), true);
      if (g !== null) {
        // A disembarking ghost the exit does not allow where it stands (p.15: beyond 6" of the transport) is marked as its contacts are.
        const words = allWords(contacts ?? new Map(), legal.separation, n.unit.bind(n));
        for (const [id, w] of exitWords(g, p, legal, new Map(box.ghosts), size, (c) => n.unit(p.models.get(c)!.unitId))) if (!words.has(id)) words.set(id, w);
        deps.violations.measure(legal.modelIds, withCoherency(withKeepAway(words, g, p, legal.keepAway ?? null, new Map(box.ghosts), n.unit.bind(n)), coherency));
      }
      deps.violations.warn(legal.modelIds, coherencyWarnings(warningMarks(paths), coherency));
      const warnings = [...warningLines(paths, (id) => p.models.get(id)?.slot.name ?? n.model(id), (v) => deps.terrainName?.(v) ?? 'terrain'),
        ...(coherency.blocks ? [] : coherency.words.values())];
      current = gateOf(readouts, deps.enforcement(), marked(legal.modelIds), warnings);
      if (unit !== null && offered === undefined) box.replace('bar', { kind: 'bar', id: 'bar', bar: barOf(readouts, unit, minimum) });
      if (unit !== null && offered !== undefined) {
        const bar = leaping ? aloneBar(whole, readouts, offered) : barOf(readouts, unit, minimum, offered), jump = bar.jump!;
        const held = current.allowed || !dragged() ? null : current.reason;   // the pick ends the drag, so it waits as the commit does
        spent = leaping ? null : spentReason(whole, read);
        const why = leaping || jump.used > 0 ? null : spent ?? held;
        box.replace('distances', { kind: 'distances', id: 'distances', items: [
          { id: 'walk', label: actionFrame(p)?.context.action ?? 'Move', fraction: bar.fraction, text: bar.text, over: bar.over, lit: !leaping, ...dim(leaping && held !== null, held) },
          { id: 'jump', label: offered.rule, fraction: jump.fraction, text: jump.text, over: false, lit: leaping || jump.used > 0, ...dim(why !== null, why) },
        ] });
      }
      show(box, current, ids);
      const st = box.host.state();
      if (legal.standing !== undefined) previewStanding(box, g, p, legal.standing, lead.unitId, MOVE_HEADING, st.standing.get(lead.unitId));
      // Each marker as it would stand after the move (ObjectiveReach over the Ask's two outcomes), on the board and as lines here.
      if (objectivesShown && g !== null && st.markerRange != null && st.game != null) {
        const unitId = lead.unitId;
        const models = [...p.models.values()].filter((m) => m.unitId === unitId).flatMap((m) => {
          const ghost = box.ghosts.get(m.id);
          return ghost !== undefined ? [placed(m.slot, ghost)] : m.location.kind === 'table' ? [placed(m.slot, m.location.placement)] : [];
        });
        const edge = edgeToPointOf(g);
        const previews = previewsOf(p, st.game, legal, models, st.markerRange, st.objectives, edge);
        forecasts = forecastsOf(previews);
        box.replace('objectives', { kind: 'line', id: 'objectives', text: objectiveLines(p, st.game, legal, previews, st.objectives, models, st.markerRange, edge).join('\n') });
      }
    };
    regate();
    restore(box, ask.id);
    applyVerdict();
  }

  /** AskAnswers.Jumps: where each model that jumps does so on the path its ghost shows. The server rests each end on its open surface nearest the height given:
   *  the start's where it leaves, the ghost's where it lands. A commit made before the work has answered for these ghosts works its paths out here and now. */
  function jumpsOf(key: string, legal: MoveRegion, p: Projection, ghosts: ReadonlyMap<string, Placement>): ModelJump[] {
    if (!jumps(legal, legal.modelIds)) return [];
    let answer = work.frame(key, ghosts);
    if (!answers(answer, ghosts)) {
      const now = inlineMoveWork(deps.geometry);
      now.open(key, legal, p);
      answer = now.frame(key, ghosts, false);
      now.close(key);
    }
    return legal.modelIds.flatMap((id) => {
      const at = p.models.get(id)?.location, ghost = ghosts.get(id), offer = jumpOf(legal, id);
      if (at?.kind !== 'table' || ghost === undefined || offer === undefined) return [];
      const route = routeAt(answer, id, xy(ghost.position));
      if (route?.jump === undefined) return [];
      const on = (point: XY, z: number): Placement => ({ position: { x: point.x, y: point.y, z }, yaw: at.placement.yaw });
      return [{ modelId: id, rule: offer.rule, from: on(route.points[route.jump]!, at.placement.position.z), to: on(route.points[route.jump + 1]!, ghost.position.z) }];
    });
  }

  /** AskAnswers.FacingOf: a model on the table takes its ghost's facing; a disembarking one whatever fits at the drop (p.7; the container's facing
   *  when none does or the geometry is not loaded); a reserve placed from the shelf its ghost's. */
  function facingOf(p: Projection, legal: MoveRegion, id: string, ghost: Placement): Yaw {
    const model = p.models.get(id)!;
    switch (model.location.kind) {
      case 'table': return ghost.yaw;
      case 'shelf': return ghost.yaw;
      case 'inside': {
        const container = p.models.get(model.location.containerId);
        if (container === undefined || container.location.kind !== 'table') return { degrees: 0 };
        const g = deps.geometry();
        if (g === null) return container.location.placement.yaw;
        const body = (m: typeof model) => ({ base: m.slot.base, height: m.slot.height });
        return g.exitYaw(body(model), { body: body(container), placement: container.location.placement }, legal.containment?.exitWithin ?? 0,
          xy(ghost.position), p.board.table.terrain, legal.impassableVolumeIds, p.board.table.size) ?? container.location.placement.yaw;
      }
    }
  }

  /** p.15: "only one model needs to reach the Transport for everyone to embark". A click on a listed container answers the whole unit into it. */
  function offerEmbark(box: DecisionBox, ask: AskView['ask'], legal: MoveRegion, p: Projection, n: Names): string {
    const enterable = legal.containment?.enterable ?? [];
    if (enterable.length === 0) return '';
    box.eligible = new Set(enterable);
    box.handlers.onTarget = (clicked) => {
      const container = resolve(p, clicked, enterable);
      if (container === null || !p.models.has(container)) return;
      box.answer(ask, {
        kind: 'destinations', continues: false,
        moves: legal.modelIds.map((id): ModelRelocation => ({ modelId: id, from: p.models.get(id)!.location, to: { kind: 'inside', containerId: container } })),
      });
    };
    return `Click to embark: ${enterable.map((id) => n.piece(id)).join(', ')}`;
  }

  // ---- deployment placement ----

  let deployKeep: KeepAway | null = null;   // the pick's distance from enemy units (an Ambusher, a 3.6 Scout or Reinforcement copy)
  let deployMid: MidDeploy | null = null;   // the pick, for its reach from the zone (a Scout's, zoneReachArea)

  function startDeploy(box: DecisionBox, mid: MidDeploy, n: Names): void {
    const unit = mid.unitId;
    box.deployUnit = unit; deployKeep = mid.keepAway; deployMid = mid;
    box.setHead({ icon: 'army', title: 'Place', subject: n.unit(unit), prompt: 'Click the table where the unit goes' });
    box.placementPoint = (at) => dropDeploy(box, unit, at);                // its own slot: a menu point pick cannot take it
    const p = box.host.state().projection;
    const kept = stash.take(unit);
    if (kept !== null && p !== null) {                                     // the placement a reconnect interrupted, for the models still on the shelf
      const back: ModelRelocation[] = [...kept]
        .filter(([id]) => p.models.get(id)?.unitId === unit && p.models.get(id)?.location.kind === 'shelf')
        .map(([id, g]) => ({ modelId: id, from: { kind: 'shelf' }, to: { kind: 'table', placement: { position: g.position, yaw: g.yaw ?? { degrees: 0 } } } }));
      if (back.length > 0) showDeploy(box, back);
    }
  }

  function dropDeploy(box: DecisionBox, unit: string, at: { x: number; y: number; z: number }): void {
    const p = box.host.state().projection;
    if (box.deployUnit !== unit || p === null) return;                     // the deploy moved on before the click
    const models = [...p.models.values()].filter((m) => m.unitId === unit && m.location.kind === 'shelf').sort((a, b) => a.slot.ordinal - b.slot.ordinal);
    const placed = layout(models, at, p.board.table.size);
    if (placed.length === 0) return;                                       // nothing fits there: the pick stands for another click
    showDeploy(box, placed);
  }

  function showDeploy(box: DecisionBox, placed: readonly ModelRelocation[]): void {
    box.placementPoint = null;
    box.ghosts.clear();
    for (const r of placed) if (r.to.kind === 'table') box.ghosts.set(r.modelId, r.to.placement);
    box.proposing = new Set(placed.map((r) => r.modelId));
    const head = box.head;
    if (head !== null) box.setHead({ ...head, prompt: null });          // the ghosts are down: the card is the Place button
    let current: MoveGate = { allowed: true, reason: null };
    const place = (): void => {
      const st = box.host.state();
      const unit = box.deployUnit;
      if (st.projection === null || unit === null || !current.allowed) return;
      const p = st.projection;
      const moves: ModelRelocation[] = [...box.ghosts].map(([id, placement]) => ({ modelId: id, from: p.models.get(id)!.location, to: { kind: 'table', placement } }));
      hold.remember(unit, moves);
      hold.sent(box.sendCommand({ kind: 'move_models', moves }, (message) => `Could not place the models: ${message}`));
    };
    box.handlers.onEnter = place;
    box.handlers.onCancel = () => { box.rebuild(); return true; };          // the rebuild drops the deploy unit, so the render arms a fresh click
    box.add(reasonOf(null));
    box.cardActions = PLACING;
    if (deployMid?.standing != null) box.add({ kind: 'line', id: 'standing', text: '' });
    box.add(button('place', 'Place', undefined, true, 'ready'), place);
    // A ghost on another model's base is named; under strict Place waits until none is.
    regate = () => {
      const st = box.host.state();
      const g = deps.geometry();
      if (st.projection === null || st.game === null) return;
      const ids = [...box.ghosts.keys()];
      const unitName = (id: string): string => st.projection!.units.get(id)?.definition.name ?? id;
      if (g !== null) deps.violations.measure(ids, withZoneReach(withKeepAway(allWords(contactsOfPlacement(g, st.projection, new Map(box.ghosts)), undefined, unitName),
        g, st.projection, deployKeep, new Map(box.ghosts), unitName), g, st.projection, st.game, deployMid, st.zones, new Map(box.ghosts)));
      // p.7 unit coherency of the ghosts: the server does not judge a deployment's, so it warns and never holds Place.
      coherency = g === null ? NO_COHERENCY : coherencyOf(g, st.projection, new Map(box.ghosts), st.coherency, (id) => st.projection!.models.get(id)?.slot.name ?? id, false);
      deps.violations.warn(ids, coherency.words);
      current = gateOf([], deps.enforcement(), marked(ids), [...coherency.words.values()]);
      show(box, current, ['place']);
      if (deployMid?.standing != null) previewStanding(box, g, st.projection, deployMid.standing, deployMid.unitId, DEPLOY_HEADING, undefined);
    };
    regate();
    applyVerdict();
    box.render();
  }

  return {
    renderMove,
    startDeploy,
    keepGhosts(box) {
      const { at, yaws } = ghostMaps(box);
      if (at.size === 0) return;
      if (box.renderedAsk !== null) stash.keep(box.renderedAsk, at, yaws);
      else if (box.deployUnit !== null) stash.keep(box.deployUnit, at, yaws);
    },
    refused(_box, token, detail) {
      deps.drops?.refuse(token);
      const held = hold.refused(token);
      if (held === null) return;
      hand.refused();
      stash.keep(held.key, held.at, held.yaws);                              // the re-render puts them back and marks them
      verdict = { models: held.moved, reason: detail };
    },
    failed(_box, token) { deps.drops?.refuse(token); },
    settled(_box, token) { deps.drops?.refuse(token); },                    // a model the step did not move (a zero move, a landing it dropped) is held no longer
    dragged(_box, modelIds) {
      deps.violations.moved(modelIds);                                      // a refused commit's reason lapses once its models move
      regate?.();
    },
    unhook() {
      regate = null; rings = null; moving = null; minimum = null; paths = []; coherency = NO_COHERENCY; forecasts = null; standingView = null;
      deps.violations.clear();                                              // a refused commit's marks come back with its ghosts (applyVerdict)
    },
    allowance() {
      if (rings === null || moving === null || moving.allowance === null) return [];
      const r = rings;
      return r.ids.flatMap((id) => {
        const l = r.p.models.get(id)?.location;
        return l?.kind === 'table' ? [{ centre: xy(l.placement.position), radius: ownOf(r.legal, id) }] : [];
      });
    },
    bands() {
      if (rings === null || moving === null || moving.allowance === null || kept === null) return [];
      const key = kept;
      const whole = jumps(rings.legal, rings.ids) ? work.jumpArea(key, rings.ids) : null;
      if (whole !== null) return [whole];
      return rings.ids.flatMap((id) => { const b = work.area(key, id); return b === null ? [] : [b]; });
    },
    readouts(held) {
      if (held === null || moving === null || moving.allowance === null || kept === null) return [];
      const m = moving;
      const ends = new Map(held.ids.flatMap((id) => { const end = held.ends.get(id); return end === undefined || !m.legal.modelIds.includes(id) ? [] : [[id, xy(end.lands)] as const]; }));
      // A read only: the drag frame's gate asks the work for the ghosts where they land, and the ruler takes each route that answer has.
      const answer = deps.geometry() === null ? null
        : work.frame(kept, new Map([...ends].map(([id, to]) => [id, { position: { x: to.x, y: to.y, z: 0 }, yaw: { degrees: 0 } }])), false);
      const unit = answer?.allowance ?? moving.allowance;
      return held.ids.flatMap((id) => {
        const origin = held.origins.get(id), to = ends.get(id);
        if (origin === undefined || to === undefined) return [];
        const from = xy(origin.position), route = routeAt(answer, id, to);
        return [{ modelId: id, from, to, readout: readMove(m.legal, id, from, to, route, unit, minimum),
          ...(route === undefined ? {} : { path: route.points, ...(route.jump === undefined ? {} : { jump: route.jump }) }) }];
      });
    },
    region() { return moving?.legal ?? null; },
    paths() { return moving === null ? [] : paths; },
    coherency() { return coherency; },
    objectives() { return moving === null ? null : forecasts; },
    standing() { return standingView; },
    picked(ids) {
      if (rings !== null) rings = { ...rings, ids: [...new Set([...rings.ids.slice(0, 1), ...ids])].filter((id) => rings!.legal.modelIds.includes(id)) };
    },
  };
}

const ZERO: Placement = { position: { x: 0, y: 0, z: 0 }, yaw: { degrees: 0 } };

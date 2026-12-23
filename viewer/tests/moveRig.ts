// A decision box with D2's move hooks over a scripted connection: the sends wait until the test settles them.
import type { ConnectionState, SendOutcome } from '../src/lib/connection/gameConnection';
import type { Contact, Geometry } from '../src/lib/geometry';
import { Applier } from '../src/lib/live/apply';
import { acting, teamsOf } from '../src/lib/lobby/seats';
import { DecisionBox, type Control, type DecisionPanel } from '../src/lib/play/decisionBox';
import { moveHooks } from '../src/lib/play/decisionBox.move';
import type { askRequest, MoveWork } from '../src/lib/play/moveWork';
import { PendingDrops } from '../src/lib/play/pendingDrops';
import { RuleTexts } from '../src/lib/play/ruleTexts';
import { Violations } from '../src/lib/play/violations';
import type { Command, Enforcement, Yaw, EventPayload, GameInfo, Location, MoveRegion, Participant, Placement, Refused } from '../src/lib/protocol/wire.generated';
import { P1, P2, askOf, boardOf, emptyTable, gameOf, slotOf, unitOf } from './play';

type AskRequest = ReturnType<typeof askRequest>;

export const at = (x: number, y: number, yaw = 0): Placement => ({ position: { x, y, z: 0 }, yaw: { degrees: yaw } });
export const onTable = (x: number, y: number): Location => ({ kind: 'table', placement: at(x, y) });

export function region(over: Partial<MoveRegion> & { modelIds: string[] }): MoveRegion {
  return { kind: 'move_region', allowance: 6, impassableVolumeIds: [], difficultVolumeIds: [], stoppable: false, passesModels: false, ignoresTerrain: false, ...over };
}

export function moveRig(over: { enforcement?: Enforcement; squad?: number; participantId?: string; participants?: Participant[]; work?: MoveWork } = {}) {
  const squad = unitOf('Squad', Array.from({ length: over.squad ?? 2 }, (_, i) => slotOf({ name: `S${i + 1}`, ordinal: i + 1 })));
  const rivals = unitOf('Rivals', [slotOf({ name: 'Rival' })]);
  const transport = unitOf('Truck', [slotOf({ name: 'Truck', base: { shape: 'circle', a: 4, b: 4 } })]);
  const reserve = unitOf('Reserve', [slotOf({ name: 'R1', ordinal: 1 }), slotOf({ name: 'R2', ordinal: 2 })]);
  const game: GameInfo = gameOf({ enforcement: over.enforcement ?? 'warn' }, over.participants);
  const me = over.participantId ?? P1;
  const board = boardOf([{ participantId: P1, units: [squad, transport, reserve] }, { participantId: P2, units: [rivals] }], emptyTable());
  const applier = new Applier(board, game);
  let seq = 0;
  const apply = (...payloads: EventPayload[]): void => { for (const p of payloads) applier.apply({ seq: ++seq, actor: P1, payload: p } as never); };
  const ids = squad.models.map((m) => m.id);
  apply({ kind: 'models_moved', moves: [
    ...ids.map((id, i) => ({ modelId: id, from: { kind: 'shelf' } as const, to: onTable(10 + 2 * i, 10) })),
    { modelId: rivals.models[0]!.id, from: { kind: 'shelf' }, to: onTable(40, 30) },
    { modelId: transport.models[0]!.id, from: { kind: 'shelf' }, to: onTable(20, 10) },
  ] });

  const sent: Command[] = [];
  const pending: { id: string; resolve: (o: SendOutcome) => void; reject: (e: unknown) => void }[] = [];
  const listeners = new Set<(r: Refused) => void>();
  const violations = new Violations();
  const drops = new PendingDrops();
  let found = new Map<string, Contact>();
  const contactCalls: unknown[][] = [];
  let exit: Yaw | null = { degrees: 0 };
  const exitCalls: unknown[][] = [];
  const areaCalls: { request: AskRequest; id?: string; ids?: string[] }[] = [];
  const routeCalls: { dangerous?: string[]; capped: boolean; models: { id: string; to: { x: number; y: number } }[] }[] = [];
  const kept = new Map<string, AskRequest>();
  let jumpAt: number | undefined;
  // Each route bends 1" east of the straight line and is that much longer; one ending at x > 30 goes in difficult ground.
  const routeOf = (m: { id: string; from: { x: number; y: number }; to: { x: number; y: number } }) => {
    const from = m.from, mid = { x: (from.x + m.to.x) / 2 + 1, y: (from.y + m.to.y) / 2 };
    const legs = [Math.hypot(mid.x - from.x, mid.y - from.y), Math.hypot(m.to.x - mid.x, m.to.y - mid.y)];
    return { id: m.id, points: [{ x: from.x, y: from.y }, mid, m.to], distance: legs.reduce((sum, leg, i) => sum + (i === jumpAt ? 0 : leg), 0),
      entersDifficult: m.to.x > 30, footprints: [{ at: { x: from.x, y: from.y }, dangerous: false }, { at: m.to, dangerous: m.to.x > 40 }], dangerous: m.to.x > 40 ? ['smog'] : [], stretches: [],
      ...(jumpAt === undefined ? {} : { jump: jumpAt }) };
  };
  const area = { clear: [0, 0, 1, 0, 0, 1], difficult: [], dangerous: [] };
  /** The facade's kept Asks (Tabletop.Geometry.Wasm's MoveAsk) as the box asks them. */
  const facade: Record<string, (r: never) => unknown> = {
    MoveAskOpen: (r: AskRequest) => { kept.set(r.key, r); return true; },
    MoveAskClose: (r: { key: string }) => kept.delete(r.key),
    MoveAskArea: (r: { key: string; id: string }) => { areaCalls.push({ request: kept.get(r.key)!, id: r.id }); return area; },
    MoveAskJumpArea: (r: { key: string; ids: string[] }) => { areaCalls.push({ request: kept.get(r.key)!, ids: r.ids }); return { ...area, jump: [5, 5, 6, 5, 5, 6] }; },
    MoveAskFrame: (r: { key: string; proposed: Record<string, Placement>; contacts: boolean }) => {
      const ask = kept.get(r.key)!;
      const models = Object.entries(r.proposed).flatMap(([id, g]) => {
        const from = ask.models.find((m) => m.id === id)?.start.placement.position, to = { x: g.position.x, y: g.position.y };
        return from === undefined || Math.hypot(to.x - from.x, to.y - from.y) <= 1e-6 ? [] : [{ id, from: { x: from.x, y: from.y }, to }];
      });
      const routes = models.map(routeOf);
      const capped = ask.difficultCap !== undefined && ask.difficultCap < ask.allowance && routes.some((x) => x.entersDifficult);
      if (models.length > 0) routeCalls.push({ ...(ask.dangerous === undefined ? {} : { dangerous: [...ask.dangerous] }), capped, models: models.map(({ id, to }) => ({ id, to })) });
      if (r.contacts) contactCalls.push([ask.bodies, new Map(Object.entries(r.proposed))]);
      return { allowance: capped ? ask.difficultCap : ask.allowance, routes, contacts: r.contacts ? [...found.values()] : [] };
    },
  };
  const geometry = {
    contacts: (...args: unknown[]) => { contactCalls.push(args); return found; },
    exitYaw: (...args: unknown[]) => { exitCalls.push(args); return exit; },
    tableHoldsBase: () => true,
    call: (method: string, json: string) => JSON.stringify(facade[method]!(JSON.parse(json) as never)),
  } as unknown as Geometry;
  let reconnecting = false;
  let enforcement = game.enforcement;
  const state = (): ConnectionState => (reconnecting
    ? { phase: 'reconnecting', game: null, participantId: me, board: null, projection: null, log: [], maxWounds: new Map() }
    : { phase: 'connected', game, participantId: me, board: applier.projection.board, projection: applier.projection, log: applier.log, maxWounds: new Map(), maySetAside: new Set(), setAsideRules: new Map() }) as unknown as ConnectionState;
  const hooks = moveHooks({ geometry: () => geometry, violations, enforcement: () => enforcement, drops, ...(over.work === undefined ? {} : { work: over.work }) });
  const box = new DecisionBox({
    state, myTeams: () => teamsOf(game, me), acting: () => acting(applier.projection, teamsOf(game, me), applier.log),
    rules: () => RuleTexts.empty,
    send: (command) => new Promise<SendOutcome>((resolve, reject) => { sent.push(command); pending.push({ id: `m${sent.length}`, resolve, reject }); }),
    onRefused: (l) => { listeners.add(l); return () => { listeners.delete(l); }; },
  }, hooks);

  const r = {
    game, applier, box, hooks, violations, drops, sent, squad, rivals, transport, reserve, ids, apply,
    rival: rivals.models[0]!.id, truck: transport.models[0]!.id, reserveIds: reserve.models.map((m) => m.id),
    contactCalls, exitCalls, areaCalls, routeCalls,
    /** Every route from here on jumps from this point of it to the next. */
    setJump(at: number | undefined) { jumpAt = at; },
    setExit(next: Yaw | null) { exit = next; },
    setFound(next: Map<string, Contact>) { found = next; },
    setEnforcement(e: Enforcement) { enforcement = e; },
    reconnect(on: boolean) { reconnecting = on; },
    openMove(legal: MoveRegion, over: Parameters<typeof askOf>[1] = {}) {
      const ask = askOf(legal, { question: 'advance', prompt: 'Advance', ...over });
      apply({ kind: 'ask_opened', ask });
      box.render();
      return ask;
    },
    /** A deploy pick of the Reserve unit for team 1 that has closed: the unit's models are still on the shelf. */
    openDeployPick() {
      const ask = askOf({ kind: 'pieces', eligible: [reserve.id], min: 1, max: 1 }, { question: 'deploy', prompt: 'Deploy a unit' });
      apply({ kind: 'ask_opened', ask });
      apply({ kind: 'ask_closed', askId: ask.id, answers: [{ teamId: ask.teams[0]!, answer: { kind: 'selected_pieces', pieceIds: [reserve.id] } }] } as never);
      box.render();
      return ask;
    },
    get panel(): DecisionPanel { return box.panel; },
    control(id: string): Control | undefined { return box.panel.controls.find((c) => 'id' in c && c.id === id); },
    disabled(id: string): boolean { const c = r.control(id); return c?.kind === 'button' ? c.disabled : false; },
    reason(): string { const c = r.control('reason'); return c?.kind === 'reason' ? c.text : ''; },
    accept(i = pending.length - 1) { pending[i]!.resolve({ id: pending[i]!.id, refused: null }); },
    refuse(i: number, detail: string) {
      const frame: Refused = { kind: 'refused', messageId: pending[i]!.id, reason: 'illegal', detail };
      pending[i]!.resolve({ id: pending[i]!.id, refused: frame });
      for (const l of listeners) l(frame);
    },
    fail(i: number, e: unknown) { pending[i]!.reject(e); },
  };
  return r;
}

export const tick = async (): Promise<void> => { for (let i = 0; i < 6; i++) await Promise.resolve(); };

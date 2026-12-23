// viewer/src/lib/play/moveWorkers.ts
// The play page's MoveWork: each move Ask's reaches kept in Web Workers (geometry/moveWorker.ts, Tabletop.Geometry's MoveAsk), so no area build,
// path search or contact test runs on the tab's thread. One worker answers the drag frames (its reaches built as the Ask opens, the latest ghosts
// asked when the last answer lands, the rest dropped); the others walk the areas, each split in shares (MoveReach.Bands' quarter cells q ≡ k mod n,
// several a walker) that an idle walker takes the next of: the models a drag holds first, then the lead, then the rest of the unit. Where the Ask offers
// jumps, the held models' area with them follows their walks', and the whole unit's, which a plain drag picks up, is made after everything else.
// The runtimes start with the page (`start`), so an Ask's first answers do not wait on them.

import type { MoveBands, XY } from '../geometry';
import type { Projection } from '../live/apply';
import type { MoveRegion, Placement } from '../protocol/wire.generated';
import { outlineOf } from './areaOutline';
import { jumps } from './moveJumps';
import { answerOf, answers, askRequest, bandsOf, memoOf, onTable, setOf, unmoved, type FlatBands, type FrameFound, type MoveFrameAnswer, type MoveWork } from './moveWork';

/** A worker that answers facade calls by id. */
export interface FacadeWorker {
  call(method: string, json: string): Promise<string>;
  terminate(): void;
}

/** A module worker over geometry/moveWorker.ts. */
export function facadeWorker(base: string): FacadeWorker {
  const worker = new Worker(new URL('../geometry/moveWorker.ts', import.meta.url), { type: 'module' });
  const waiting = new Map<number, { resolve: (s: string) => void; reject: (e: Error) => void }>();
  let next = 0;
  worker.onmessage = (e: MessageEvent<{ id: number; result?: string; error?: string }>) => {
    const w = waiting.get(e.data.id);
    if (w === undefined) return;
    waiting.delete(e.data.id);
    if (e.data.error !== undefined) w.reject(new Error(e.data.error)); else w.resolve(e.data.result!);
  };
  worker.onerror = (e) => { for (const w of waiting.values()) w.reject(new Error(e.message)); waiting.clear(); };
  return {
    call(method, json) {
      const id = ++next;
      return new Promise((resolve, reject) => { waiting.set(id, { resolve, reject }); worker.postMessage({ id, base, method, json }); });
    },
    terminate() { worker.terminate(); for (const w of waiting.values()) w.reject(new Error('terminated')); waiting.clear(); },
  };
}

/** An area being walked: a model's (`ids` it alone), or with `jumps` several models' as one with the jumps in it. `asked`: when it was first wanted on the board,
 *  counting up; 0 for one made ahead. */
interface Area { readonly ids: readonly string[]; readonly jumps: boolean; readonly shares: (FlatBands | null)[]; started: number; asked: number; done: MoveBands | null }

/** Shares a walker: enough that the walkers finish a model together however its work lies across the table. */
const SHARES_PER_WALKER = 4;

interface Ask {
  readonly legal: MoveRegion;
  readonly p: Projection;
  /** By model, then by set of models (setOf, joined), in the order they are made ahead. */
  readonly areas: Map<string, Area>;
  latest: MoveFrameAnswer | null;
  /** The ghosts of the frame in flight, and the latest ghosts still to ask. */
  asked: string | null;
  pending: { readonly memo: string; readonly ghosts: ReadonlyMap<string, Placement> } | null;
  failed: boolean;
}

/** The next share to walk: an area the board waits for, a walk before a jump and the latest set first, since a drag holds it now; then those made ahead. */
function next(areas: Iterable<Area>): Area | undefined {
  const open = [...areas].filter((a) => a.started < a.shares.length);
  const asked = open.filter((a) => a.asked > 0);
  return asked.find((a) => !a.jumps) ?? asked.reduce<Area | undefined>((last, a) => (last === undefined || a.asked > last.asked ? a : last), undefined) ?? open[0];
}

/** How many workers walk the areas: the machine's cores less the tab's and the frame worker's, two to four. */
export function areaWorkers(cores: number | undefined): number {
  return Math.max(2, Math.min(4, (cores ?? 4) - 2));
}

export class MoveWorkers implements MoveWork {
  readonly #make: () => FacadeWorker;
  readonly #count: number;
  #frames: FacadeWorker | null = null;
  #disposed = false;
  #walkers: FacadeWorker[] = [];
  #busy: boolean[] = [];
  readonly #asks = new Map<string, Ask>();
  readonly #listeners = new Set<() => void>();
  #turn = 0;

  /** `make` starts one worker; `count` workers walk the areas. Nothing starts until the first Ask opens. */
  constructor(make: () => FacadeWorker, count: number) { this.#make = make; this.#count = Math.max(1, count); }

  onChanged(listener: () => void): () => void { this.#listeners.add(listener); return () => { this.#listeners.delete(listener); }; }
  #changed(): void { for (const l of this.#listeners) l(); }

  /** Starts the workers' runtimes now (each loads on its first message); nothing once disposed. */
  start(): void {
    if (this.#frames !== null || this.#disposed) return;
    this.#frames = this.#make();
    this.#walkers = Array.from({ length: this.#count }, () => this.#make());
    this.#busy = this.#walkers.map(() => false);
    const none = JSON.stringify({ key: '' });
    for (const w of [this.#frames, ...this.#walkers]) void w.call('MoveAskClose', none).catch(() => {});
  }

  open(key: string, legal: MoveRegion, p: Projection): void {
    if (this.#disposed || this.#asks.get(key)?.legal === legal) return;
    this.start();
    const ask: Ask = { legal, p, areas: new Map(), latest: null, asked: null, pending: null, failed: false };
    this.#asks.set(key, ask);
    const request = askRequest(key, legal, p);
    const fail = (e: unknown): void => { ask.failed = true; console.error('move area worker', e); };
    void this.#frames!.call('MoveAskOpen', JSON.stringify({ ...request, prepare: true })).catch(fail);
    for (const w of this.#walkers) void w.call('MoveAskOpen', JSON.stringify(request)).catch(fail);
    const unit = onTable(legal, p);
    for (const id of unit) this.#areaOf(ask, [id], false);
    if (jumps(legal, unit)) this.#areaOf(ask, setOf(legal, p, unit), true);
    this.#pump();
  }

  close(key: string): void {
    if (!this.#asks.delete(key) || this.#frames === null) return;
    const json = JSON.stringify({ key });
    for (const w of [this.#frames, ...this.#walkers]) void w.call('MoveAskClose', json).catch(() => {});
  }

  #areaOf(ask: Ask, ids: readonly string[], jumps: boolean): Area {
    const name = jumps ? `${ids.join()}+` : ids[0]!;
    let area = ask.areas.get(name);
    if (area === undefined) {
      area = { ids, jumps, shares: Array.from({ length: this.#walkers.length * SHARES_PER_WALKER }, () => null), started: 0, asked: 0, done: null };
      ask.areas.set(name, area);
    }
    return area;
  }

  /** The board waits for this area: walked before those made ahead. */
  #asked(area: Area): MoveBands | null {
    if (area.asked === 0) area.asked = ++this.#turn;
    return area.done;
  }

  area(key: string, id: string): MoveBands | null {
    const area = this.#asks.get(key)?.areas.get(id);
    return area === undefined ? null : this.#asked(area);
  }

  jumpArea(key: string, ids: readonly string[]): MoveBands | null {
    const ask = this.#asks.get(key);
    if (ask === undefined) return null;
    const set = setOf(ask.legal, ask.p, ids);
    if (set.length === 0) return null;
    const area = this.#areaOf(ask, set, true);
    const done = this.#asked(area);
    if (area.started === 0) this.#pump();                                  // a set not made ahead: every walker may be idle
    return done;
  }

  /** Each idle walker takes the next share (next) of the newest Ask with one left. */
  #pump(): void {
    const asks = [...this.#asks].reverse();
    this.#walkers.forEach((w, k) => {
      if (this.#busy[k]) return;
      for (const [key, ask] of asks) {
        const area = ask.failed ? undefined : next(ask.areas.values());
        if (area === undefined) continue;
        const part = area.started++, parts = area.shares.length;
        this.#busy[k] = true;
        (area.jumps ? w.call('MoveAskJumpArea', JSON.stringify({ key, ids: area.ids, part, parts })) : w.call('MoveAskArea', JSON.stringify({ key, id: area.ids[0], part, parts }))).then((json) => {
          area.shares[part] = JSON.parse(json) as FlatBands;
          if (area.shares.every((s) => s !== null)) {
            area.done = bandsOf(area.shares as FlatBands[]);
            for (const band of Object.values(area.done) as (readonly XY[])[]) outlineOf(band);   // now, not in the frame that first draws it
            if (this.#asks.get(key) === ask) this.#changed();
          }
        }, (e) => { ask.failed = true; console.error('move area worker', e); }).finally(() => { this.#busy[k] = false; this.#pump(); });
        return;
      }
    });
  }

  frame(key: string, ghosts: ReadonlyMap<string, Placement>, ask = true): MoveFrameAnswer | null {
    const kept = this.#asks.get(key);
    if (kept === undefined) return null;
    if (!ask || answers(kept.latest, ghosts)) return kept.latest;
    if (unmoved(kept.p, ghosts)) {                                         // every ghost where it stands: nothing moved, nothing to ask
      kept.latest = answerOf({ allowance: Math.max(0, kept.legal.allowance), routes: [], contacts: [] }, ghosts);
      kept.pending = null;
      return kept.latest;
    }
    const memo = memoOf(ghosts);
    if (memo !== kept.asked) kept.pending = { memo, ghosts: new Map(ghosts) };
    this.#ask(key, kept);
    return kept.latest;
  }

  /** The frame worker asks one frame at a time: the latest ghosts once the answer in flight lands. */
  #ask(key: string, kept: Ask): void {
    if (kept.asked !== null || kept.pending === null || this.#frames === null || kept.failed) return;
    const { memo, ghosts } = kept.pending;
    kept.pending = null;
    kept.asked = memo;
    const proposed = Object.fromEntries(ghosts);
    this.#frames.call('MoveAskFrame', JSON.stringify({ key, proposed })).then((json) => {
      kept.latest = answerOf(JSON.parse(json) as FrameFound, ghosts);
      kept.asked = null;
      if (this.#asks.get(key) === kept) this.#changed();
      this.#ask(key, kept);
    }, (e) => { kept.asked = null; kept.failed = true; console.error('move frame worker', e); });
  }

  /** Every worker stopped (the page is gone). */
  dispose(): void {
    this.#disposed = true;
    for (const w of [...(this.#frames === null ? [] : [this.#frames]), ...this.#walkers]) w.terminate();
    this.#frames = null; this.#walkers = []; this.#asks.clear(); this.#listeners.clear();
  }
}

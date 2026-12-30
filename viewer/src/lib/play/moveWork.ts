// viewer/src/lib/play/moveWork.ts
// The move Ask's geometry the decision box reads (Godot's MoveRegions): each listed model's area in its bands, the held models' area with the jumps the Ask
// offers in it, and each drag frame's routes, the unit's allowance (p.11's cap once any route goes in difficult ground) and the ghosts' contacts, all from the
// Ask's reaches kept by the facade (Tabletop.Geometry.Wasm's MoveAsk). `inlineMoveWork` asks the page's Geometry at once; the play page's `MoveWorkers`
// (moveWorkers.ts) keeps them in Web Workers and answers later, so the tab never waits on them.

import { placed, type Point3, type Contact, type Geometry, type MoveBands, type RouteFound, type RoutesRequest, type TerrainPlacement, type XY } from '../geometry';
import type { Projection } from '../live/apply';
import type { MoveRegion, Placement } from '../protocol/wire.generated';
import { bodiesOf } from './contactCheck';
import { stationary, stationaryUnits, unitsOf } from './modelDrag';
import { jumpOf } from './moveJumps';

/** One frame's answer: the unit's allowance, each moved model's route, the ghosts' contacts, and where each ghost was when asked (`targets`), so a
 *  reader takes a route only for a ghost still there (`routeAt`). */
export interface MoveFrameAnswer {
  readonly allowance: number;
  readonly routes: ReadonlyMap<string, RouteFound>;
  readonly contacts: ReadonlyMap<string, Contact>;
  readonly targets: ReadonlyMap<string, Point3>;
}

export interface MoveWork {
  /** The Ask is drawn: keep its reaches under `key` (its id). Opening the key again with the same region keeps them. */
  open(key: string, legal: MoveRegion, p: Projection): void;
  /** The Ask is no longer drawn. */
  close(key: string): void;
  /** The model's area in its bands, built once per Ask; null until it is built (`onChanged` then fires). */
  area(key: string, id: string): MoveBands | null;
  /** These models' area as one, their jumps in it (MoveRegions.JumpArea), for an Ask that offers any of them one; null until it is built, which takes several
   *  times as long as their walks' areas. */
  jumpArea(key: string, ids: readonly string[]): MoveBands | null;
  /** The answer for the ghosts at these placements, or the latest one while that is being worked out (null before the first). `ask` false
   *  only reads: nothing is worked out for these placements. */
  frame(key: string, ghosts: ReadonlyMap<string, Placement>, ask?: boolean): MoveFrameAnswer | null;
  /** An area or a frame answer landed. */
  onChanged(listener: () => void): () => void;
}

/** At the same place, its height with it: a ghost over where it stands on another level has moved. */
export const same = (a: Point3, b: Point3): boolean => Math.hypot(a.x - b.x, a.y - b.y, a.z - b.z) <= 1e-6;

/** The answer's route for a ghost at `to`, when the answer was worked out with it there; undefined otherwise (a straight line reads it then). */
export function routeAt(answer: MoveFrameAnswer | null, id: string, to: Point3): RouteFound | undefined {
  const asked = answer?.targets.get(id);
  return asked !== undefined && same(asked, to) ? answer!.routes.get(id) : undefined;
}

/** Whether the answer was worked out for exactly these ghosts. */
export function answers(answer: MoveFrameAnswer | null, ghosts: ReadonlyMap<string, Placement>): boolean {
  if (answer === null || answer.targets.size !== ghosts.size) return false;
  for (const [id, g] of ghosts) { const t = answer.targets.get(id); if (t === undefined || !same(t, g.position)) return false; }
  return true;
}

/** Whether every ghost is where its model stands on the table: nothing has moved. */
export function unmoved(p: Projection, ghosts: ReadonlyMap<string, Placement>): boolean {
  return [...ghosts].every(([id, g]) => { const at = p.models.get(id)?.location; return at?.kind !== 'table' || same(g.position, at.placement.position); });
}

/** The Ask's parameters the routes and areas read (MoveRegion's volume ids, cap, dangers), the standing models with their units (none when the Ask
 *  passes models; DragBodies.Units). */
export function regionTerms(legal: MoveRegion, p: Projection): Omit<RoutesRequest, 'models'> {
  return {
    allowance: Math.max(0, legal.allowance), impassable: legal.impassableVolumeIds, difficult: legal.difficultVolumeIds, size: p.board.table.size,
    stationary: legal.passesModels ? [] : stationary(p, new Set(legal.modelIds)),
    ...(legal.passesModels ? {} : { units: unitsOf(p, legal, stationaryUnits(p, new Set(legal.modelIds))) }),
    ...(legal.difficultCap === undefined ? {} : { difficultCap: legal.difficultCap }),
    ...(legal.steepVolumeIds === undefined ? {} : { steep: legal.steepVolumeIds }),
    ...(legal.dangerousVolumeIds === undefined ? {} : { dangerous: legal.dangerousVolumeIds }),
    ...(legal.unstableVolumeIds === undefined ? {} : { unstable: legal.unstableVolumeIds }),
    ...(legal.unstableOver === undefined ? {} : { unstableOver: legal.unstableOver }),
    ...(legal.climb === undefined ? {} : { climb: legal.climb }),
  };
}

const pieces = (terrain: readonly TerrainPlacement[]) => terrain.map((t) => ({ id: t.id, position: t.position, yaw: t.yaw, scale: t.scale, volumes: t.volumes }));

/** The Ask's models on the table, in its order. */
export const onTable = (legal: MoveRegion, p: Projection): string[] => legal.modelIds.filter((id) => p.models.get(id)?.location.kind === 'table');

/** MoveAskOpen's request: the Ask, each of its models with the jump it may take and what an earlier one took off its walk, and the board about them. */
export function askRequest(key: string, legal: MoveRegion, p: Projection) {
  const models = onTable(legal, p).map((id) => {
    const m = p.models.get(id)!, jump = jumpOf(legal, id), slowed = legal.slowed?.[id];
    return {
      id, start: placed(m.slot, (m.location as { placement: Placement }).placement), ...(slowed === undefined ? {} : { slowed }),
      ...(jump === undefined ? {} : { jump: { within: jump.within, less: jump.less, ...(jump.walkOver === undefined ? {} : { walkOver: jump.walkOver }) } }),
    };
  });
  return {
    key, models, ...regionTerms(legal, p), terrain: pieces(p.board.table.terrain), bodies: bodiesOf(p),
    ...(legal.separation === undefined ? {} : { separation: legal.separation }), passesModels: legal.passesModels, landing: !legal.ignoresTerrain,
    ...(legal.minDistance === undefined ? {} : { minDistance: legal.minDistance }),
  };
}

/** An area as the facade sends it, x then y, or one share of it. */
export interface FlatBands { readonly clear: number[]; readonly difficult: number[]; readonly dangerous: number[]; readonly jump?: number[] }

/** An area from its shares. */
export function bandsOf(shares: readonly FlatBands[]): MoveBands {
  const points = (of: (s: FlatBands) => readonly number[]): XY[] => {
    const out: XY[] = [];
    for (const s of shares) { const flat = of(s); for (let i = 0; i + 1 < flat.length; i += 2) out.push({ x: flat[i]!, y: flat[i + 1]! }); }
    return out;
  };
  return {
    clear: points((s) => s.clear), difficult: points((s) => s.difficult), dangerous: points((s) => s.dangerous),
    ...(shares.some((s) => s.jump !== undefined) ? { jump: points((s) => s.jump ?? []) } : {}),
  };
}

/** A frame as the facade sends it. */
export interface FrameFound { readonly allowance: number; readonly routes: readonly RouteFound[]; readonly contacts: readonly Contact[] }

/** The frame's answer for these ghosts. */
export const answerOf = (found: FrameFound, ghosts: ReadonlyMap<string, Placement>): MoveFrameAnswer => ({
  allowance: found.allowance, routes: new Map(found.routes.map((r) => [r.id, r])), contacts: new Map(found.contacts.map((c) => [c.modelId, c])),
  targets: new Map([...ghosts].map(([id, at]) => [id, at.position])),
});

export const memoOf = (ghosts: ReadonlyMap<string, Placement>): string =>
  JSON.stringify([...ghosts].map(([id, g]) => [id, g.position.x, g.position.y, g.position.z, g.yaw.degrees]));

/** Every answer worked out at once on the page's Geometry, from the Ask's reaches kept there as a worker keeps them; the last frame kept for the same ghosts.
 *  The tests' box, a page without Web Workers, and a commit made before the workers have answered. */
export function inlineMoveWork(geometry: () => Geometry | null): MoveWork {
  interface Ask { readonly legal: MoveRegion; readonly p: Projection; readonly areas: Map<string, MoveBands>; opened: boolean; last: { key: string; answer: MoveFrameAnswer } | null }
  const asks = new Map<string, Ask>();
  /** The Ask with its reaches kept, on its first question; null before the geometry has loaded. */
  const opened = (key: string): { ask: Ask; g: Geometry } | null => {
    const ask = asks.get(key), g = geometry();
    if (ask === undefined || g === null) return null;
    if (!ask.opened) { g.call('MoveAskOpen', JSON.stringify(askRequest(key, ask.legal, ask.p))); ask.opened = true; }
    return { ask, g };
  };
  const area = (key: string, name: string, method: string, request: object): MoveBands | null => {
    const open = opened(key);
    if (open === null) return null;
    const known = open.ask.areas.get(name);
    if (known !== undefined) return known;
    const made = bandsOf([JSON.parse(open.g.call(method, JSON.stringify({ key, ...request }))) as FlatBands]);
    open.ask.areas.set(name, made);
    return made;
  };
  return {
    open(key, legal, p) {
      const kept = asks.get(key);
      if (kept === undefined || kept.legal !== legal || kept.p !== p) asks.set(key, { legal, p, areas: kept?.legal === legal ? kept.areas : new Map(), opened: false, last: null });
    },
    close(key) {
      if (asks.get(key)?.opened === true) geometry()?.call('MoveAskClose', JSON.stringify({ key }));
      asks.delete(key);
    },
    area(key, id) {
      const ask = asks.get(key);
      return ask === undefined || !onTable(ask.legal, ask.p).includes(id) ? null : area(key, id, 'MoveAskArea', { id });
    },
    jumpArea(key, ids) {
      const ask = asks.get(key);
      if (ask === undefined) return null;
      const set = setOf(ask.legal, ask.p, ids);
      return area(key, `${set.join()}+`, 'MoveAskJumpArea', { ids: set });
    },
    frame(key, ghosts, ask = true) {
      const open = opened(key);
      if (open === null) return null;
      const memo = memoOf(ghosts);
      if (open.ask.last !== null && open.ask.last.key === memo) return open.ask.last.answer;
      const answer = answerOf(JSON.parse(open.g.call('MoveAskFrame', JSON.stringify({ key, proposed: Object.fromEntries(ghosts), contacts: ask }))) as FrameFound, ghosts);
      if (ask) open.ask.last = { key: memo, answer };                      // a read (a ruler's) works out no contacts: it is not the frame's answer
      return answer;
    },
    onChanged() { return () => {}; },
  };
}

/** The models of a set the Ask moves, once each and by id: one set is one area, in whatever order its models were picked up. */
export const setOf = (legal: MoveRegion, p: Projection, ids: readonly string[]): string[] => {
  const moved = onTable(legal, p);
  return [...new Set(ids)].filter((id) => moved.includes(id)).sort();
};

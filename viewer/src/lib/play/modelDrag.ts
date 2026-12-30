// viewer/src/lib/play/modelDrag.ts
// TableInput's model drag (OnLeftDown's pick-up, Place, Arrange, Turn, OnLeftUp) over DragBodies, in the browser: held models are always
// lifted, each landed by Geometry.landModels against the stationary models, the walls and the terrain, on the open surface nearest the height it
// keeps to (`homes`): the deck the pointer is on, else the one it was picked up at (carriedTo); PageUp and PageDown step the held models to the next
// surface, which then holds wherever the pointer goes (`step`). Alt places freely: straight to the cursor, on that same surface. In a charge Ask a landing within the Ask's ContactGrace of a target
// model is drawn flush against it (abutmentOf, Collision.Abut); in any other move a landing keeps the Ask's separation from other units where a
// spot does (gapOf). The drag is not held to the reach (the area in its bands is drawn, decisionBox.move.ts): inside a move's Ask (not a
// disembark or a shelf placement) each held model's target is held to the Ask's allowance from its origin on the straight line (clampToReach),
// or to as far as its walk and the jump the Ask offers it go together, before it lands.

import type { Abutment, Geometry, HeldEnd, HeldModel, LandGap, MoveUnits, PlacedModel, Placement, Point3, UnitBody, XY } from '../geometry';
import { landingWallsOf } from '../geometry';
import type { Projection } from '../live/apply';
import type { MoveRegion } from '../protocol/wire.generated';
import { carriedTo } from './floorPick';
import { arrange as formation } from './formation';
import { farthestOf } from './moveJumps';
import { isDisembark } from './moveRuler';

const wrap = (degrees: number): number => ((degrees % 360) + 360) % 360;
const EPS = 1e-6;

/** MoveRegions.Clamp without paths: the target, or the point `allowance` from the origin on the straight line towards it. Exact on open
 *  ground; never farther than the server allows. */
export function clampToReach(origin: XY, target: XY, allowance: number): XY {
  const dx = target.x - origin.x, dy = target.y - origin.y, d = Math.hypot(dx, dy), reach = Math.max(0, allowance);
  if (d <= reach) return target;
  return { x: origin.x + (dx / d) * reach, y: origin.y + (dy / d) * reach };
}

/** DragBodies.Stationary: every model not held, where it stands: a ghost where it is drawn, any other model on the table. */
export function stationary(p: Projection, held: ReadonlySet<string>, ghosts: ReadonlyMap<string, Placement> = new Map()): PlacedModel[] {
  const out: PlacedModel[] = [];
  for (const m of p.models.values()) {
    if (held.has(m.id)) continue;
    const at = ghosts.get(m.id) ?? (m.location.kind === 'table' ? m.location.placement : undefined);
    if (at !== undefined) out.push({ body: { base: m.slot.base, height: m.slot.height }, placement: at });
  }
  return out;
}

/** DragBodies.StationaryUnits: the unit of each of stationary's models, in its order. */
export function stationaryUnits(p: Projection, held: ReadonlySet<string>, ghosts: ReadonlyMap<string, Placement> = new Map()): string[] {
  const out: string[] = [];
  for (const m of p.models.values()) if (!held.has(m.id) && (ghosts.has(m.id) || m.location.kind === 'table')) out.push(m.unitId);
  return out;
}

/** DragBodies.Units: p.7 as the server's GfMoves.Route holds a move Ask's paths: the Ask's unit and its ContactWith models' units (a charge's target)
 *  as their models' bases, every other unit of `standingUnits` as its perimeter. */
export function unitsOf(p: Projection, legal: MoveRegion, standingUnits: readonly string[]): MoveUnits {
  const own = legal.modelIds.map((id) => p.models.get(id)?.unitId).find((u) => u !== undefined) ?? '00000000-0000-0000-0000-000000000000';
  const bases = legal.contactWith !== undefined && legal.contactWith.length > 0
    ? [...new Set(legal.contactWith.flatMap((id) => { const u = p.models.get(id)?.unitId; return u === undefined ? [] : [u]; }))] : undefined;
  return { of: standingUnits, own, ...(bases === undefined ? {} : { bases }) };
}

/** DragBodies.Abutment: a charge's landing pull, the Ask's ContactWith models where they stand, its ContactGrace and its ContactVertical (a
 *  landing resting farther above or below a model's base is not drawn against it); undefined for any other move (and a disembark). */
export function abutmentOf(p: Projection, region: MoveRegion | null): Abutment | undefined {
  if (region === null || region.contactWith === undefined || region.contactWith.length === 0 || region.contactGrace === undefined || isDisembark(region))
    return undefined;
  const models: PlacedModel[] = [];
  for (const id of region.contactWith) {
    const m = p.models.get(id);
    if (m?.location.kind === 'table') models.push({ body: { base: m.slot.base, height: m.slot.height }, placement: m.location.placement });
  }
  return region.contactVertical === undefined ? { models, within: region.contactGrace } : { models, within: region.contactGrace, vertical: region.contactVertical };
}

/** DragBodies.Gap: what a move's landings keep from other units: the Ask's separation, the other units where they stand and where each held model
 *  began; undefined for an Ask with none (a charge) or a held model the Ask does not move. The drag is not held to the reach here, so the gap
 *  carries how far each goes, its jump with it (farthestOf; none for a disembark or a shelf placement, which have no start). */
export function gapOf(p: Projection, region: MoveRegion | null, held: readonly string[]): LandGap | undefined {
  if (region === null || region.separation === undefined || !held.every((id) => region.modelIds.includes(id) && p.models.has(id))) return undefined;
  const own = new Set(held.map((id) => p.models.get(id)!.unitId));
  const standing = (id: string): PlacedModel | null => {
    const m = p.models.get(id)!;
    return m.location.kind === 'table' ? { body: { base: m.slot.base, height: m.slot.height }, placement: m.location.placement } : null;
  };
  const others: UnitBody[] = [];
  for (const m of p.models.values()) {
    const at = own.has(m.unitId) ? null : standing(m.id);
    if (at !== null) others.push({ unitId: m.unitId, at });
  }
  const gap = { within: region.separation, starts: held.map(standing), others };
  return isDisembark(region) ? gap : { ...gap, farthest: held.map((id) => farthestOf(region, id)) };
}

/** DragBodies.Grabs: where each picked-up model starts: a proposed model where it is drawn, anything else where the projection has it. */
export function grabs(
  models: readonly string[], proposing: ReadonlySet<string>, drawn: (id: string) => Placement | null, projected: (id: string) => Placement,
): Map<string, Placement> {
  return new Map(models.map((id) => [id, (proposing.has(id) ? drawn(id) : null) ?? projected(id)] as const));
}

export interface Held {
  readonly ids: readonly string[];                       // drag order
  readonly grabs: ReadonlyMap<string, Placement>;        // where each stood when picked up (a ghost where it is drawn)
  readonly origins: ReadonlyMap<string, Placement>;      // the projection's placements: rulers and allowance (none off the table)
  readonly yaws: ReadonlyMap<string, { readonly degrees: number }>; readonly rows: number;   // rows 0: no formation
  readonly homes: ReadonlyMap<string, number>;           // the height each keeps to
  readonly ends: ReadonlyMap<string, HeldEnd>;           // where each is drawn and lands now
}

export class ModelDrag {
  readonly #geometry: Geometry;
  #held: Held | null = null;
  #start: XY = { x: 0, y: 0 };
  #cursor: XY = { x: 0, y: 0 };
  #proposing: ReadonlySet<string> = new Set();
  #turn = 0;
  #moved = false;
  #stepped = false;                                                            // PageUp or PageDown chose the level: the pointer no longer does

  constructor(geometry: Geometry) { this.#geometry = geometry; }

  get held(): Held | null { return this.#held; }

  /** The picked models (ModelPicks.holds) when `picks` is given, else every model of the clicked one's unit; either way only those the board
   *  draws (on the table, or ghosts; a pick also when proposed, as a disembark's). The unheld rest of the unit stays and blocks as any stationary model. */
  start(p: Projection, modelId: string, at: XY, picks: readonly string[] | null, proposing: ReadonlySet<string>, ghosts: ReadonlyMap<string, Placement>): Held {
    const clicked = p.models.get(modelId);
    const drawn = (id: string): boolean => { const m = p.models.get(id); return m !== undefined && (m.location.kind === 'table' || ghosts.has(id)); };
    const ids = picks !== null ? picks.filter((id) => drawn(id) || proposing.has(id))
      : clicked === undefined ? [modelId]
      : [...p.models.values()].filter((m) => m.unitId === clicked.unitId && drawn(m.id)).map((m) => m.id);
    const projected = (id: string): Placement | null => {
      const m = p.models.get(id);
      if (m === undefined) return null;
      if (m.location.kind === 'table') return m.location.placement;
      return m.location.kind === 'inside' ? placementOf(p, m.location.containerId) : null;   // a disembark ghost starts on the container
    };
    const grabbed = grabs(ids, proposing, (id) => ghosts.get(id) ?? null, (id) => projected(id) ?? ORIGIN);
    const origins = new Map<string, Placement>();
    for (const id of ids) {
      const o = p.models.get(id)?.location;
      if (o?.kind === 'table') origins.set(id, o.placement);
    }
    this.#start = at; this.#cursor = at; this.#proposing = proposing; this.#turn = 0; this.#moved = false; this.#stepped = false;
    this.#held = {
      ids, grabs: grabbed, origins, yaws: new Map([...grabbed].map(([id, g]) => [id, g.yaw] as const)), rows: 0,
      homes: new Map([...grabbed].map(([id, g]) => [id, g.position.z] as const)),
      ends: new Map([...grabbed].map(([id, g]) => [id, { id, drawn: g.position, lands: g.position }] as const)),
    };
    return this.#held;
  }

  /** Each held model to its grab plus the cursor's travel (or its formation spot), landed by landModels against stationary(p, held, ghosts),
   *  walls (landingWallsOf(terrain, region): a flyer goes over an Impassable wall but never lands in it) and terrain; with Alt, straight there and restModel. */
  move(p: Projection, at: XY, alt: boolean, region: MoveRegion | null, ghosts: ReadonlyMap<string, Placement>): Held | null {
    if (this.#held === null) return null;
    this.#cursor = at;
    this.#moved = true;
    const terrain = p.board.table.terrain;
    if (!this.#stepped) this.#held = { ...this.#held, homes: new Map([...this.#held.grabs].map(([id, g]) => [id, carriedTo(terrain, at, g.position.z)] as const)) };
    const dx = at.x - this.#start.x, dy = at.y - this.#start.y;
    return this.#place(p, alt, region, ghosts, () => this.#targets(p, (id) => {
      const g = this.#held!.grabs.get(id)!.position;
      return { x: g.x + dx, y: g.y + dy };
    }));
  }

  /** Q/E: each held model about its own centre, or with rows the formation; ±15°, Shift ±30° (the caller's `degrees`). */
  turn(p: Projection, degrees: number, region: MoveRegion | null, ghosts: ReadonlyMap<string, Placement>): Held | null {
    const held = this.#held;
    if (held === null) return null;
    this.#moved = true;
    if (held.rows > 0) this.#turn += degrees;
    else this.#held = { ...held, yaws: new Map([...held.yaws].map(([id, y]) => [id, { degrees: wrap(y.degrees + degrees) }] as const)) };
    return this.#place(p, false, region, ghosts, () => this.#targets(p, (id) => {
      const l = this.#held!.ends.get(id)!.lands;
      return { x: l.x, y: l.y };
    }));
  }

  /** PageUp/PageDown while holding (HoldLevel): every held model keeps to the next open surface above or below the one nearest the first model's height where it
   *  would land; with none that way nothing changes. */
  step(p: Projection, up: boolean, region: MoveRegion | null, ghosts: ReadonlyMap<string, Placement>): Held | null {
    const held = this.#held;
    if (held === null) return null;
    const lead = held.ids[0]!, slot = p.models.get(lead)?.slot, home = held.homes.get(lead)!;
    if (slot !== undefined) {
      const at = { body: { base: slot.base, height: slot.height }, placement: { position: held.ends.get(lead)!.lands, yaw: held.yaws.get(lead)! } };
      const surfaces = this.#geometry.modelSurfaces(at, p.board.table.terrain);
      const on = surfaces.reduce((best, s) => (Math.abs(s - home) <= Math.abs(best - home) + EPS ? s : best), surfaces[0] ?? home);
      const next = up ? surfaces.find((s) => s > on + EPS) : surfaces.filter((s) => s < on - EPS).at(-1);
      if (next !== undefined) { this.#held = { ...held, homes: new Map(held.ids.map((id) => [id, next] as const)) }; this.#moved = true; this.#stepped = true; }
    }
    return this.#place(p, false, region, ghosts, () => this.#targets(p, (id) => {
      const g = this.#held!.grabs.get(id)!.position;
      return { x: g.x + this.#cursor.x - this.#start.x, y: g.y + this.#cursor.y - this.#start.y };
    }));
  }

  /** 1–5 while holding: Formation.arrange about the cursor, facing yaw 0 turned by Q/E. */
  arrange(p: Projection, rows: number, region: MoveRegion | null, ghosts: ReadonlyMap<string, Placement>): Held | null {
    if (this.#held === null) return null;
    this.#held = { ...this.#held, rows };
    this.#moved = true;
    return this.#place(p, false, region, ghosts, () => this.#targets(p, () => this.#cursor));
  }

  /** The landings with their yaws; null when nothing moved (DragBodies' `moved` test). Ends the drag. */
  end(): Map<string, Placement> | null {
    const held = this.#held;
    this.cancel();
    if (held === null) return null;
    const out = new Map<string, Placement>();
    let moved = false;
    for (const id of held.ids) {
      const lands = held.ends.get(id)!.lands, yaw = held.yaws.get(id)!, grab = held.grabs.get(id)!;
      out.set(id, { position: lands, yaw });
      if (Math.abs(lands.x - grab.position.x) > EPS || Math.abs(lands.y - grab.position.y) > EPS || Math.abs(lands.z - grab.position.z) > EPS
        || wrap(yaw.degrees) !== wrap(grab.yaw.degrees)) moved = true;
    }
    return moved ? out : null;
  }

  cancel(): void { this.#held = null; this.#moved = false; this.#stepped = false; this.#turn = 0; }

  /** The targets: the formation about the cursor when rows are set (each model takes its facing), else `free`'s. */
  #targets(p: Projection, free: (id: string) => XY): Map<string, XY> {
    const held = this.#held!;
    if (held.rows === 0) return new Map(held.ids.map((id) => [id, free(id)] as const));
    const yaw = { degrees: this.#turn };
    this.#held = { ...held, yaws: new Map(held.ids.map((id) => [id, yaw] as const)) };
    const bases = held.ids.map((id) => p.models.get(id)!.slot.base);
    const at = formation(this.#geometry, bases, held.rows, { x: this.#cursor.x, y: this.#cursor.y, z: 0 }, yaw);
    return new Map(held.ids.map((id, i) => [id, { x: at[i]!.x, y: at[i]!.y }] as const));
  }

  #place(p: Projection, alt: boolean, region: MoveRegion | null, ghosts: ReadonlyMap<string, Placement>, targets: () => Map<string, XY>): Held | null {
    const held = this.#held!;
    // A held model the projection no longer has, or that left the table outside a proposal, cancels the drag.
    for (const id of held.ids) {
      const m = p.models.get(id);
      if (m === undefined || (m.location.kind !== 'table' && !this.#proposing.has(id))) { this.cancel(); return null; }
    }
    const to = targets();
    const now = this.#held!;                                                    // formation targets set the yaws
    if (!alt && region !== null && !isDisembark(region))
      for (const [id, target] of to) {
        const origin = now.origins.get(id);
        if (origin !== undefined) to.set(id, clampToReach(origin.position, target, farthestOf(region, id)));
      }
    const terrain = p.board.table.terrain;
    const bodyOf = (id: string, at: Point3): PlacedModel => {
      const slot = p.models.get(id)!.slot;
      return { body: { base: slot.base, height: slot.height }, placement: { position: at, yaw: now.yaws.get(id)! } };
    };
    let ends: HeldEnd[];
    if (alt) {
      ends = now.ids.map((id) => {
        const t = to.get(id)!;
        const z = this.#geometry.restModel(bodyOf(id, { x: t.x, y: t.y, z: 0 }), terrain, now.homes.get(id));
        const end = { x: t.x, y: t.y, z };
        return { id, drawn: end, lands: end };
      });
    } else {
      const heldModels: HeldModel[] = now.ids.map((id) => ({ id, at: bodyOf(id, now.ends.get(id)!.lands), to: to.get(id)!, home: now.homes.get(id)! }));
      // In a charge every held model is the Ask's: a landing near the target is drawn flush against it, as the server ends the charge.
      const abut = now.ids.every((id) => this.#proposing.has(id)) ? abutmentOf(p, region) : undefined;
      ends = this.#geometry.landModels(heldModels, stationary(p, new Set(now.ids), ghosts), landingWallsOf(terrain, region), terrain, abut, gapOf(p, region, now.ids));
    }
    this.#held = { ...now, ends: new Map(ends.map((e) => [e.id, e] as const)) };
    return this.#held;
  }
}

const ORIGIN: Placement = { position: { x: 0, y: 0, z: 0 }, yaw: { degrees: 0 } };
const placementOf = (p: Projection, id: string): Placement | null => {
  const l = p.models.get(id)?.location;
  return l?.kind === 'table' ? l.placement : null;
};

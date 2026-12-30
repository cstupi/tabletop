// viewer/src/lib/play/moveRuler.ts
// client/src/Core/MoveRuler.cs, the parts the spec keeps: the displacement readout (GF p.7), the commit's gate, the distance used inside a
// frame, and the two region tests. No reach outline: the browser's ruler is straight and the allowance is the Ask's.

import type { Geometry, RouteFound, XY } from '../geometry';
import type { Frame, ModelInPlay, Projection } from '../live/apply';
import type { Enforcement, ModelRelocation, MoveRegion, Placement, TableSize } from '../protocol/wire.generated';
import { around } from './deployView';
import { jumpOf, ownOf } from './moveJumps';

/** A jump taken in a move: the rule it is by and how far it goes. */
export interface RulerJump { readonly rule: string; readonly length: number }

/** Distance is the base's displacement from where it started (GF p.7); remaining is what the allowance leaves; underMinimum is short of a
 *  minimum move the Ask set (MoveRegion.minDistance). `own`: what this model may walk, where that is less than the unit's allowance (a jump that takes
 *  inches off the walk, taken now or earlier in the move); `jump`: the jump in the move, no part of the distance. */
export interface RulerReadout {
  readonly distance: number; readonly remaining: number | null; readonly overAllowance: boolean;
  readonly underMinimum: boolean; readonly outOfRange: boolean;
  readonly own?: number; readonly jump?: RulerJump;
}

/** Whether a move's commit may go, and the line that says how many models are out of range. */
export interface MoveGate { readonly allowed: boolean; readonly reason: string | null }

const EPS = 1e-6;

export function read(start: XY, current: XY, allowance: number | null, minimum: number | null = null): RulerReadout {
  return readDistance(Math.hypot(current.x - start.x, current.y - start.y), allowance, minimum);
}

/** MoveRuler.Read over a distance already measured (the path the move takes, a jump's length left out); `own` what the model may walk of the allowance, where
 *  it is less. */
export function readDistance(distance: number, allowance: number | null, minimum: number | null = null, jump?: RulerJump, own?: number): RulerReadout {
  const held = own !== undefined && allowance !== null && own < allowance ? own : undefined;
  const walks = held ?? allowance;
  const overAllowance = walks !== null && distance > walks + EPS;
  const underMinimum = minimum !== null && distance < minimum - EPS;
  return {
    distance, remaining: walks === null ? null : Math.max(0, walks - distance), overAllowance, underMinimum, outOfRange: overAllowance || underMinimum,
    ...(held === undefined ? {} : { own: held }), ...(jump === undefined ? {} : { jump }),
  };
}

/** MoveRegions.Readout: what a move of this model reads, its walk against what it may walk of `unit` (the unit's allowance as it stands) and the jump it takes.
 *  Until its `route` lands, along the straight line: the walk is what a whole jump would leave of a line longer than it walks. */
export function readMove(legal: MoveRegion, id: string, from: XY, to: XY, route: RouteFound | undefined, unit: number, minimum: number | null): RulerReadout {
  const own = ownOf(legal, id), offer = jumpOf(legal, id);
  const jumped = (distance: number, length: number): RulerReadout =>
    readDistance(distance, unit, minimum, { rule: offer!.rule, length }, Math.max(0, own - offer!.less));
  if (route !== undefined) {
    const at = route.jump;
    if (at === undefined || offer === undefined) return readDistance(route.distance, unit, minimum, undefined, own);
    const a = route.points[at]!, b = route.points[at + 1]!;
    return jumped(route.distance, Math.hypot(b.x - a.x, b.y - a.y));
  }
  const line = Math.hypot(to.x - from.x, to.y - from.y);
  if (offer === undefined || line <= Math.min(unit, own) + EPS) return readDistance(line, unit, minimum, undefined, own);
  const length = Math.min(offer.within, line);
  return jumped(line - length, length);
}

/** The commit against every held model's readout and its contact marks: the models out of range are counted, each contact reason named
 *  once with its count, and under strict any of them disables it; under warn and silent it goes and the server judges. `warnings` (movePaths'
 *  lines: a dangerous terrain test a model's path owes) are named after them and never hold it: the move is legal. */
export function gate(readouts: readonly RulerReadout[], enforcement: Enforcement, marked?: ReadonlyMap<string, string>, warnings: readonly string[] = []): MoveGate {
  const over = readouts.filter((r) => r.overAllowance).length, under = readouts.filter((r) => r.underMinimum).length;
  const contacts = new Map<string, number>();
  for (const reason of marked?.values() ?? []) contacts.set(reason, (contacts.get(reason) ?? 0) + 1);
  if (over + under + contacts.size === 0) return { allowed: true, reason: warnings.length === 0 ? null : `${warnings.join(' · ')}.` };
  const models = (n: number, what: string): string => (n === 1 ? `1 model ${what} its` : `${n} models ${what} their`);
  const parts: string[] = [];
  if (over > 0) parts.push(`${models(over, 'past')} allowance`);
  if (under > 0) parts.push(`${models(under, 'short of')} minimum`);
  for (const [reason, n] of contacts) parts.push(n === 1 ? reason : `${reason} (${n} models)`);
  parts.push(...warnings);
  return { allowed: enforcement !== 'strict', reason: `${parts.join(' · ')}.` };
}

/** Distance a model has already moved inside a frame: the sum of its logged table-to-table relocations in the frame's completed steps, those a rule placed (a
 *  jump) left out. */
export function usedInFrame(frame: Frame, modelId: string): number {
  let sum = 0;
  for (const step of frame.steps)
    for (const change of step.changes)
      if (change.kind === 'models_moved' && change.rule === undefined)
        for (const r of change.moves)
          if (r.modelId === modelId && r.from.kind === 'table' && r.to.kind === 'table')
            sum += Math.hypot(r.to.placement.position.x - r.from.placement.position.x, r.to.placement.position.y - r.from.placement.position.y);
  return sum;
}

/** The unit is inside a container, so this move is a disembark. */
export function isDisembark(legal: MoveRegion): boolean { return legal.containment?.exitingId !== undefined; }

/** The same anchored region over models on the shelf (a Spawn or Split reserve placed within 6" of its anchor model). */
export function isShelfPlacement(legal: MoveRegion, p: Projection): boolean {
  return isDisembark(legal) && legal.modelIds.length > 0 && p.models.get(legal.modelIds[0]!)?.location.kind === 'shelf';
}

/** Containment.ExitYaws: how many facings a non-circular base is tried at. */
const EXIT_YAWS = 8;

/** MoveRuler.ExitStart: a disembark's ghosts (or a Spawn or Split reserve's) in rings about the container, clear of it by the Ask's separation,
 *  each at a spot and facing the exit allows (exitYaw against the volumes the Ask names Impassable), so every ghost stands beside the transport,
 *  never under it; where the reach has no room for every model the rest ring on outward unfitted. Empty when the container is off the table. */
export function exitStart(g: Geometry | null, p: Projection, legal: MoveRegion, size: TableSize): ModelRelocation[] {
  const containerId = legal.containment?.exitingId;
  const container = containerId === undefined ? undefined : p.models.get(containerId);
  if (container === undefined || container.location.kind !== 'table') return [];
  const at = container.location.placement, b = container.slot.base;
  const within = legal.containment?.exitWithin ?? 0;
  const anchor = { body: { base: b, height: container.slot.height }, placement: at };
  const models = legal.modelIds.map((id) => p.models.get(id)!);
  const farthest = Math.sqrt(b.a * b.a + b.b * b.b) / 2 + within;
  const fit = g === null ? undefined : (m: ModelInPlay, spot: XY) =>
    g.exitYaw({ base: m.slot.base, height: m.slot.height }, anchor, within, spot, p.board.table.terrain, legal.impassableVolumeIds, size);
  const fitted = around(models, at, b, size, legal.separation, fit, farthest);
  if (fitted.length === models.length) return fitted;
  const placed = new Set(fitted.map((r) => r.modelId));
  const rest = around(models.filter((m) => !placed.has(m.id)), at, b, size, farthest - Math.max(b.a, b.b) / 2);
  const all = new Map([...fitted, ...rest].map((r) => [r.modelId, r]));
  return legal.modelIds.filter((id) => all.has(id)).map((id) => all.get(id)!);
}

/** MoveRuler.ExitWords: each disembarking ghost no facing of which the exit allows where it stands, as the server's move_exit reads it: off the
 *  table at every facing, `would leave the table`; else not fully within the exit distance at any facing on the table, `beyond 6" of
 *  {container}`; impassable terrain is contactCheck's mark. A ghost of a model on the table is not judged. */
export function exitWords(g: Geometry, p: Projection, legal: MoveRegion, placed: ReadonlyMap<string, Placement>, size: TableSize,
  pieceName: (id: string) => string): Map<string, string> {
  const words = new Map<string, string>();
  const containerId = legal.containment?.exitingId;
  const container = containerId === undefined ? undefined : p.models.get(containerId);
  if (containerId === undefined || container === undefined || container.location.kind !== 'table') return words;
  const within = legal.containment?.exitWithin ?? 0;
  const anchor = { body: { base: container.slot.base, height: container.slot.height }, placement: container.location.placement };
  const terrain = p.board.table.terrain;
  for (const [id, ghost] of placed) {
    const m = p.models.get(id);
    if (m === undefined || m.location.kind === 'table') continue;
    const body = { base: m.slot.base, height: m.slot.height }, spot = { x: ghost.position.x, y: ghost.position.y };
    if (g.exitYaw(body, anchor, within, spot, terrain, legal.impassableVolumeIds, size, ghost.position.z) !== null) continue;
    const yaws = m.slot.base.shape === 'circle' ? 1 : EXIT_YAWS;
    const onTable = Array.from({ length: yaws }, (_, k) => k).some((k) => g.tableHoldsBase(size, { body, placement: { position: ghost.position, yaw: { degrees: 360 * k / yaws } } }));
    if (!onTable) words.set(id, 'would leave the table');
    else if (g.exitYaw(body, anchor, within, spot, terrain, [], size) === null) words.set(id, `beyond ${inchesOf(within)}" of ${pieceName(containerId)}`);
  }
  return words;
}

/** C#'s `{0:0.#}`. */
const inchesOf = (v: number): string => String(Math.round(v * 10) / 10);

/** RulerReadout.Text: `6.0"  (1.5" left)`, or `6.0"` without an allowance; nothing for a jump alone, which walks nothing and whose own label says how far
 *  it goes. */
export function readoutText(r: RulerReadout): string {
  const d = `${r.distance.toFixed(1)}"`;
  if (r.remaining !== null && r.distance + r.remaining <= 1e-9 && !r.overAllowance) return '';
  return r.remaining === null ? d : `${d}  (${r.remaining.toFixed(1)}" left)`;
}

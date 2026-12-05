// viewer/src/lib/play/pathMarks.ts
// client/src/Core/PathMarks.cs: the marks a move path is drawn with (owner, 2026-11-22: "little footprints instead of traces of the base and
// lines… Vehicles should show treads for their path"; "a line of a pair of footprints" per model). A model leaves one trail of prints alternating
// left and right a stride apart, GAIT either side of the route, stride, gait and print size scaled with the base (sizeOf), following the measured
// route and turning in place at each bend and where the model pivots at either end; a vehicle leaves two
// tracks of tread links a TREAD_PITCH apart at the base's width, following the route; a mark on a stretch where the base touches dangerous ground
// is dangerous.
// Inches; the shapes are drawn about the mark, +Y along its facing.

import type { Base } from '../protocol/wire.generated';
import type { PathStretch, XY } from '../geometry';

export type MarkKind = 'foot' | 'tread';
/** One mark: where it stands, its facing in degrees (yaw 0 faces +Y, counter-clockwise), a left print or on the left track, dangerous, its
 *  station, the walked length along the route, and its size, how many times the shape's own size it draws. */
export interface PathMark {
  readonly kind: MarkKind; readonly at: XY; readonly facing: number; readonly left: boolean; readonly dangerous: boolean; readonly station: number;
  readonly size: number;
}

/** An infantryman's (a 32 mm base, REFERENCE across) prints STRIDE apart, GAIT either side of the route. */
export const STRIDE = 0.4, GAIT = 0.07, REFERENCE = 32 / 25.4;
export const TREAD_PITCH = 0.22, TRACK_WIDTH = 0.32;

/** A base's print size against an infantryman's: the square root of its mean width over REFERENCE, held to 0.8–2. */
export const sizeOf = (b: Base): number => Math.min(2, Math.max(0.8, Math.sqrt(Math.sqrt(b.a * b.b) / REFERENCE)));
export const strideOf = (b: Base): number => STRIDE * sizeOf(b);
export const gaitOf = (b: Base): number => GAIT * sizeOf(b);

const oval = (c: XY, rx: number, ry: number, n: number): XY[] =>
  Array.from({ length: n }, (_, i) => { const t = (2 * Math.PI * i) / n; return { x: c.x + rx * Math.cos(t), y: c.y + ry * Math.sin(t) }; });
/** A right boot print as two outlines, sole then heel, toe along +Y; a left print is it mirrored in X. */
export const BOOT: readonly (readonly XY[])[] = [oval({ x: 0.004, y: 0.05 }, 0.055, 0.1, 12), oval({ x: 0, y: -0.1 }, 0.045, 0.05, 10)];
/** One tread link: a bar across the track with a chevron's point along the facing. */
export const TREAD_LINK: readonly XY[] = [
  { x: -TRACK_WIDTH / 2, y: -0.06 }, { x: 0, y: -0.02 }, { x: TRACK_WIDTH / 2, y: -0.06 }, { x: TRACK_WIDTH / 2, y: 0.02 }, { x: 0, y: 0.06 }, { x: -TRACK_WIDTH / 2, y: 0.02 },
];

const rotate = (p: XY, degrees: number): XY => {
  const r = (degrees * Math.PI) / 180, c = Math.cos(r), s = Math.sin(r);
  return { x: p.x * c - p.y * s, y: p.x * s + p.y * c };
};

/** A vehicle's two tracks' offsets across the path (+ to the left), their links inside its width. */
function tracks(w: number): number[] {
  const track = w / 2 - TRACK_WIDTH / 2;
  return track > TRACK_WIDTH / 2 ? [-track, track] : [-w / 4, w / 4];
}

const dangerousAt = (station: number, stretches: readonly PathStretch[]): boolean =>
  stretches.some((s) => station >= s.from - 1e-9 && station <= s.to + 1e-9);

/** A pivot or bend of feet: a print every TURN_STEP radians of it at most; a turn under PIVOT_MIN radians shows none. */
export const TURN_STEP = Math.PI / 4, PIVOT_MIN = Math.PI / 18;

/** The direction a facing in degrees points: 0 along +Y, counter-clockwise. */
const facingDir = (degrees: number): XY => { const r = (degrees * Math.PI) / 180; return { x: -Math.sin(r), y: Math.cos(r) }; };

const yawOf = (dir: XY): number => (Math.atan2(-dir.x, dir.y) * 180) / Math.PI;
const turned = (d: XY, radians: number): XY => rotate(d, (radians * 180) / Math.PI);
const leftOf = (d: XY): XY => ({ x: -d.y, y: d.x });
const cross = (a: XY, b: XY): number => a.x * b.y - a.y * b.x;
const dot = (a: XY, b: XY): number => a.x * b.x + a.y * b.y;

/** A route's marks. Each leg's prints face along it and the feet turn in place at a bend; given the model's `start` and `end` facings in degrees,
 *  they pivot in place at either end where they differ from the route's. A vehicle's tracks follow the route (treads): its facing at either end
 *  is its ghost's, not the treads'. */
export function marksOf(route: readonly XY[], b: Base, stretches: readonly PathStretch[], vehicle: boolean, start?: number, end?: number): PathMark[] {
  if (vehicle) return treads(route, b, stretches);
  const marks: PathMark[] = [];
  let walked = 0;
  const step = strideOf(b);
  const size = sizeOf(b);
  const gait = gaitOf(b);
  // The next print's station and how many have been laid, carried over corners.
  let station = step / 2, count = 0;
  const mark = (on: XY, dir: XY, n: number, at: number): PathMark => {
    const isLeft = n % 2 === 0;
    const side = isLeft ? gait : -gait;
    return { kind: 'foot', at: { x: on.x - dir.y * side, y: on.y + dir.x * side }, facing: yawOf(dir), left: isLeft, dangerous: dangerousAt(at, stretches), station: at, size };
  };
  // Turning in place at `at` from one direction to another, a print every TURN_STEP: the start's pivot lays its first facing and stops short of
  // the route's, a bend lays only the facings between, the end's pivot runs on to the end's facing.
  const pivot = (at: XY, from: XY, to: XY, st: number, first: boolean, last = true): void => {
    const turn = Math.atan2(cross(from, to), dot(from, to));
    if (Math.abs(turn) < PIVOT_MIN) return;
    const n = Math.ceil(Math.abs(turn) / TURN_STEP);
    const [lo, hi] = first ? [0, n - 1] : last ? [1, n] : [1, n - 1];
    for (let k = lo; k <= hi; k++) marks.push(mark(at, turned(from, (turn * k) / n), count++, st));
  };
  let before: XY | null = null;
  for (let i = 1; i < route.length; i++) {
    const from = route[i - 1]!, to = route[i]!;
    const length = Math.hypot(to.x - from.x, to.y - from.y);
    if (length <= 1e-9) continue;
    const dir = { x: (to.x - from.x) / length, y: (to.y - from.y) / length };
    if (before === null && start !== undefined) pivot(from, facingDir(start), dir, walked, true);
    if (before !== null) pivot(from, before, dir, walked, false, false);
    for (; station <= walked + length + 1e-9; station += step, count++)
      marks.push(mark({ x: from.x + dir.x * (station - walked), y: from.y + dir.y * (station - walked) }, dir, count, station));
    before = dir;
    walked += length;
  }
  if (before !== null && end !== undefined) pivot(route[route.length - 1]!, before, facingDir(end), walked, false);
  return marks;
}

interface Leg { readonly from: XY; readonly to: XY; readonly dir: XY; readonly length: number; readonly station: number }

/** A vehicle's two tracks (owner, 2026-12-05: "The treads should follow the vehicle's path"; a tracked vehicle's turn print): the hull's centre
 *  runs the route with each corner turned on a curve of radius the gauge, so the outer track swings round and the inner track all but stops, the
 *  hull pivoting on it (a corner whose legs are too short for that takes the tightest curve that fits, and the inner track draws nothing while it
 *  backs round). Each track a link every TREAD_PITCH along it, facing its way along. No link turns in place at either end: the ghost shows the
 *  facing. */
function treads(route: readonly XY[], b: Base, stretches: readonly PathStretch[]): PathMark[] {
  const legs: Leg[] = [];
  let walked = 0;
  for (let i = 1; i < route.length; i++) {
    const from = route[i - 1]!, to = route[i]!;
    const length = Math.hypot(to.x - from.x, to.y - from.y);
    if (length <= 1e-9) continue;
    legs.push({ from, to, dir: { x: (to.x - from.x) / length, y: (to.y - from.y) / length }, length, station: walked });
    walked += length;
  }
  const marks: PathMark[] = [];
  if (legs.length === 0) return marks;
  const lanes = tracks(b.b);
  const gauge = Math.max(...lanes);
  // Each corner's turn: how far back along each leg it starts, its radius and angle. A leg shared by two corners lends each half of itself.
  const turns: Turn[] = [];
  for (let i = 0; i + 1 < legs.length; i++) {
    const dir = legs[i]!.dir, next = legs[i + 1]!.dir;
    const angle = Math.atan2(cross(dir, next), dot(dir, next));
    const room = Math.min(legs[i]!.length * (i === 0 ? 1 : 0.5), legs[i + 1]!.length * (i + 2 === legs.length ? 1 : 0.5));
    const tan = Math.tan(Math.abs(angle) / 2);
    const radius = tan <= 1e-9 ? gauge : Math.min(gauge, room / tan);
    turns.push({ back: radius * tan, radius, angle });
  }
  for (const lane of lanes) {
    const line = trackLine(legs, turns, lane);
    let along = 0, at = TREAD_PITCH / 2;
    for (let k = 1; k < line.length; k++) {
      const from = line[k - 1]!, to = line[k]!;
      const length = Math.hypot(to.at.x - from.at.x, to.at.y - from.at.y);
      if (length > 1e-9) {
        if (!to.drawn) at = along + length + TREAD_PITCH / 2; // the inner track backing round a tight turn: no links
        else {
          const dir = { x: (to.at.x - from.at.x) / length, y: (to.at.y - from.at.y) / length };
          for (; at <= along + length + 1e-9; at += TREAD_PITCH) {
            const t = (at - along) / length;
            const station = from.station + (to.station - from.station) * t;
            marks.push({
              kind: 'tread', at: { x: from.at.x + dir.x * (at - along), y: from.at.y + dir.y * (at - along) }, facing: yawOf(dir), left: lane > 0,
              dangerous: dangerousAt(station, stretches), station, size: 1,
            });
          }
        }
      }
      along += length;
    }
  }
  return marks;
}

interface Turn { readonly back: number; readonly radius: number; readonly angle: number }

/** One track's line under the hull's centre path, with the route's station at each point and whether the stretch up to it is drawn: each leg's
 *  straight at `lane` (+ to the left) from it, and round each corner's turn a point every eighth of a TREAD_PITCH of the hull's turn (none for the
 *  track the hull pivots on, the inner track of a turn at the gauge or tighter, which stands still or backs round). */
function trackLine(legs: readonly Leg[], turns: readonly Turn[], lane: number): { at: XY; station: number; drawn: boolean }[] {
  const add = (p: XY, d: XY, k: number): XY => ({ x: p.x + d.x * k, y: p.y + d.y * k });
  const line = [{ at: add(legs[0]!.from, leftOf(legs[0]!.dir), lane), station: legs[0]!.station, drawn: true }];
  for (let i = 0; i < legs.length; i++) {
    const { to, dir, length, station } = legs[i]!;
    if (i === legs.length - 1) { line.push({ at: add(to, leftOf(dir), lane), station: station + length, drawn: true }); break; }
    const { back, radius, angle } = turns[i]!;
    const corner = station + length;
    if (Math.abs(angle) < 1e-9) continue;
    const start = add(to, dir, -back);
    line.push({ at: add(start, leftOf(dir), lane), station: corner - back, drawn: true });
    const side = Math.sign(angle);
    const centre = add(start, leftOf(dir), radius * side); // the hull turns about this point
    const own = radius - lane * side; // this track's radius round it: less than nothing backs round
    if (own <= TRACK_WIDTH / 2) {
      // The track the hull pivots on stands still (or backs round a tighter turn): nothing drawn until the next leg.
      const nd = legs[i + 1]!.dir;
      line.push({ at: add(add(centre, leftOf(nd), -radius * side), leftOf(nd), lane), station: corner + back, drawn: false });
      continue;
    }
    const n = Math.max(1, Math.ceil((Math.abs(angle) * Math.max(own, radius)) / (TREAD_PITCH / 8)));
    for (let k = 1; k <= n; k++) {
      const heading = turned(dir, (angle * k) / n);
      line.push({ at: add(add(centre, leftOf(heading), -radius * side), leftOf(heading), lane), station: corner - back + (2 * back * k) / n, drawn: true });
    }
  }
  return line;
}

/** A shape's outlines placed at a mark: turned to its facing, a left print mirrored, `scale` times its size (the rim under it is larger) times
 *  the mark's own size. */
export function placed(m: PathMark, scale = 1): XY[][] {
  const s = scale * m.size;
  const mirror = m.kind === 'foot' && m.left ? -s : s;
  const parts = m.kind === 'foot' ? BOOT : [TREAD_LINK];
  return parts.map((part) => part.map((p) => { const q = rotate({ x: p.x * mirror, y: p.y * s }, m.facing); return { x: q.x + m.at.x, y: q.y + m.at.y }; }));
}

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

/** A vehicle's two tracks (owner, 2026-12-05: "The treads should follow the vehicle's path"; both treads on every leg): each runs the length of
 *  every leg at its gauge, a link every TREAD_PITCH along it. On the outside of a bend a track swings round the corner; on the inside it is cut
 *  where its two legs meet, and on a turn sharper than SHARP_TURN, or one whose legs are too short to meet on, both legs run whole to the corner,
 *  crossing as a vehicle's own tracks do. No link turns in place at either end: the ghost shows the facing. */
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
  for (const lane of tracks(b.b)) {
    const line = offset(legs, lane);
    let along = 0, at = TREAD_PITCH / 2;
    for (let k = 1; k < line.length; k++) {
      const from = line[k - 1]!, to = line[k]!;
      const length = Math.hypot(to.at.x - from.at.x, to.at.y - from.at.y);
      if (length > 1e-9) {
        if (!to.drawn) at = along + length + TREAD_PITCH / 2; // across the inside of a sharp turn: no links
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

/** A turn sharper than this (120°) keeps both legs of the inner track whole: cut where they meet, they would leave a stub. */
const SHARP_TURN = (2 * Math.PI) / 3;

/** The route offset by `lane` (+ to the left) as a polyline with the route's station at each point and whether the stretch up to it is drawn:
 *  each leg's offset, an arc round a corner (a point every eighth of a TREAD_PITCH of it) on the outside of its turn, and on the inside the two
 *  legs' meeting point when it lies on both and the turn is not sharper than SHARP_TURN, else both legs whole with nothing drawn between them. */
function offset(legs: readonly Leg[], lane: number): { at: XY; station: number; drawn: boolean }[] {
  const off = (p: XY, d: XY): XY => { const l = leftOf(d); return { x: p.x + l.x * lane, y: p.y + l.y * lane }; };
  const line = [{ at: off(legs[0]!.from, legs[0]!.dir), station: legs[0]!.station, drawn: true }];
  let trimmed = 0; // how much of this leg's start the corner before it took
  for (let i = 0; i < legs.length; i++) {
    const { to, dir, length, station } = legs[i]!;
    const end = { at: off(to, dir), station: station + length, drawn: true };
    if (i === legs.length - 1) { line.push(end); break; }
    const next = legs[i + 1]!;
    const turn = Math.atan2(cross(dir, next.dir), dot(dir, next.dir));
    const before = trimmed;
    trimmed = 0;
    if (Math.abs(turn) < 1e-9) continue;
    line.push(end);
    const onto = off(to, next.dir);
    if (lane * turn < 0) {
      const n = Math.max(1, Math.ceil(Math.abs(turn * lane) / (TREAD_PITCH / 8)));
      for (let k = 1; k < n; k++) line.push({ at: off(to, turned(dir, (turn * k) / n)), station: end.station, drawn: true });
      line.push({ at: onto, station: end.station, drawn: true });
      continue;
    }
    // The inside of the turn: both legs' offsets meet this far back from the corner.
    const back = Math.abs(lane) * Math.tan(Math.abs(turn) / 2);
    if (Math.abs(turn) <= SHARP_TURN && back <= length - before && back <= next.length) {
      line[line.length - 1] = { at: { x: end.at.x - dir.x * back, y: end.at.y - dir.y * back }, station: end.station - back, drawn: true };
      line.push({ at: { x: onto.x + next.dir.x * back, y: onto.y + next.dir.y * back }, station: end.station + back, drawn: false });
      trimmed = back;
    } else line.push({ at: onto, station: end.station, drawn: false });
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

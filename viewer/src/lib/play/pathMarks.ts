// viewer/src/lib/play/pathMarks.ts
// client/src/Core/PathMarks.cs: the marks a move path is drawn with (owner, 2026-11-22: "little footprints instead of traces of the base and
// lines… Vehicles should show treads for their path"; "a line of a pair of footprints" per model). A model leaves one trail of prints alternating
// left and right a stride apart, GAIT either side of the route, stride, gait and print size scaled with the base (sizeOf), following the measured
// route and turning in place at each bend and where the model pivots at either end; a vehicle leaves two
// tracks of tread links a TREAD_PITCH apart at the base's width, following the route; a mark on a stretch where the base touches dangerous ground
// is dangerous. A jump leaves no print: a dashed line runs from where it left to where it landed.
// Inches; the shapes are drawn about the mark, +Y along its facing.

import type { Base } from '../protocol/wire.generated';
import type { PathStretch, XY } from '../geometry';

export type MarkKind = 'foot' | 'tread' | 'dash';
/** One mark: where it stands, its facing in degrees (yaw 0 faces +Y, counter-clockwise), a left print or on the left track, dangerous, its
 *  station, the walked length along the route, and its size, how many times the shape's own size it draws. */
export interface PathMark {
  readonly kind: MarkKind; readonly at: XY; readonly facing: number; readonly left: boolean; readonly dangerous: boolean; readonly station: number;
  readonly size: number;
}

/** An infantryman's (a 32 mm base, REFERENCE across) prints STRIDE apart, GAIT either side of the route. */
export const STRIDE = 0.4, GAIT = 0.07, REFERENCE = 32 / 25.4;
export const TREAD_PITCH = 0.22, TRACK_WIDTH = 0.32;
/** A jump's dashes: each this long and wide, about DASH_PITCH from one to the next. */
export const DASH_LENGTH = 0.6, DASH_WIDTH = 0.1, DASH_PITCH = 0.9;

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

/** One dash, along +Y. */
export const DASH: readonly XY[] = [
  { x: -DASH_WIDTH / 2, y: -DASH_LENGTH / 2 }, { x: DASH_WIDTH / 2, y: -DASH_LENGTH / 2 }, { x: DASH_WIDTH / 2, y: DASH_LENGTH / 2 }, { x: -DASH_WIDTH / 2, y: DASH_LENGTH / 2 },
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

/** PathMarks.Of(ModelPath): a route's marks with the jump in it from its point `jump` to the next: along the walk either side of it, and its dashes between. A
 *  model turns where its move ends and not at the jump. */
export function marksOfJump(route: readonly XY[], jump: number, b: Base, stretches: readonly PathStretch[], vehicle: boolean, start?: number, end?: number): PathMark[] {
  const before = route.slice(0, jump + 1), after = route.slice(jump + 1);
  let walked = 0;
  for (let i = 1; i < before.length; i++) walked += len(sub(before[i]!, before[i - 1]!));
  return [
    ...marksOf(before, b, stretches.filter((s) => s.from < walked), vehicle, start),
    ...dashes(route[jump]!, route[jump + 1]!, walked),
    ...marksOf(after, b, stretches.filter((s) => s.to >= walked).map((s) => ({ from: s.from - walked, to: s.to - walked })), vehicle, undefined, end)
      .map((m) => ({ ...m, station: m.station + walked })),
  ];
}

/** The dashes from one point to another, one at either end and the rest evenly between; all at the walk's `station`, which a jump adds nothing to. */
function dashes(from: XY, to: XY, station: number): PathMark[] {
  const length = len(sub(to, from));
  if (length <= 1e-9) return [];
  const dir = unit(sub(to, from)), run = Math.max(0, length - DASH_LENGTH);
  const gaps = Math.max(1, Math.round(run / DASH_PITCH));
  return Array.from({ length: gaps + 1 }, (_, k) => ({
    kind: 'dash' as const, at: add(from, dir, DASH_LENGTH / 2 + (run * k) / gaps), facing: yawOf(dir), left: false, dangerous: false, station, size: 1,
  }));
}

/** A route's marks. Each leg's prints face along it and the feet turn in place at a bend; given the model's `start` and `end` facings in degrees,
 *  they pivot in place at either end where they differ from the route's. A vehicle's tracks follow the route (treads): its facing at either end
 *  is its ghost's, not the treads'. */
export function marksOf(route: readonly XY[], b: Base, stretches: readonly PathStretch[], vehicle: boolean, start?: number, end?: number): PathMark[] {
  if (vehicle) return treads(route, b, stretches, start, end);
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

/** One leg of the hull's centre path: its ends, direction, length, the route's station at its start, and whether its end (and its start) is a
 *  point on a curve (trail's blends), which the tracks run alongside rather than turning round as a corner. */
interface Leg {
  readonly from: XY; readonly to: XY; readonly dir: XY; readonly length: number; readonly station: number;
  readonly smoothEnd: boolean; readonly smoothStart: boolean;
}
interface Turn { readonly back: number; readonly radius: number; readonly angle: number }
interface TrackPoint { at: XY; station: number; drawn: boolean; curve: boolean }

const add = (p: XY, d: XY, k: number): XY => ({ x: p.x + d.x * k, y: p.y + d.y * k });
const sub = (a: XY, b: XY): XY => ({ x: a.x - b.x, y: a.y - b.y });
const len = (v: XY): number => Math.hypot(v.x, v.y);
const unit = (v: XY): XY => { const l = len(v); return { x: v.x / l, y: v.y / l }; };

/** A vehicle's two tracks (owner, 2026-12-05: "The treads should follow the vehicle's path"; a tracked vehicle's turn print): the hull's centre
 *  runs the route with each corner turned on a curve of radius the gauge, so the outer track swings round and the inner track all but stops, the
 *  hull pivoting on it (a corner whose legs are too short for that takes the tightest curve that fits, and the inner track draws nothing while it
 *  backs round). The trail runs from the back of the hull where it stood to the back of where it stops (trail), curving onto the route and into
 *  the end's facing where they differ. Each track a link every TREAD_PITCH along it, facing its way along. */
function treads(route: readonly XY[], b: Base, stretches: readonly PathStretch[], start?: number, end?: number): PathMark[] {
  const marks: PathMark[] = [];
  const lanes = tracks(b.b);
  const gauge = Math.max(...lanes);
  const path = trail(route, b.a / 2, start, end, 2 * gauge);
  let routeLength = 0;
  for (let i = 1; i < route.length; i++) routeLength += len(sub(route[i]!, route[i - 1]!));
  const legs: Leg[] = [];
  let walked = -b.a / 2; // the route's station: the trail starts half a hull behind it
  for (let i = 1; i < path.length; i++) {
    const leg = sub(path[i]!.at, path[i - 1]!.at);
    const length = len(leg);
    if (length <= 1e-9) continue;
    legs.push({ from: path[i - 1]!.at, to: path[i]!.at, dir: { x: leg.x / length, y: leg.y / length }, length, station: walked, smoothEnd: path[i]!.smooth, smoothStart: path[i - 1]!.smooth });
    walked += length;
  }
  if (legs.length === 0) return marks;
  // Under the hull where it stops, at its facing.
  const stopAt = route[route.length - 1]!, stopAhead = end !== undefined ? facingDir(end) : legs[legs.length - 1]!.dir;
  const under = (p: XY): boolean => {
    const d = sub(p, stopAt);
    return Math.abs(dot(d, stopAhead)) < b.a / 2 - 1e-6 && Math.abs(cross(d, stopAhead)) < b.b / 2 - 1e-6;
  };
  // The ground in danger: a stretch is where the hull touched it, from its front reaching it to its back leaving it, so half a hull in from either
  // end (a graze shorter than the hull, its middle).
  const danger = stretches.map((d) => d.to - d.from > b.a ? { from: d.from + b.a / 2, to: d.to - b.a / 2 }
    : { from: (d.from + d.to) / 2 - TREAD_PITCH / 2, to: (d.from + d.to) / 2 + TREAD_PITCH / 2 });
  // Each corner's turn: how far back along each leg it starts, its radius and angle. A leg shared by two corners lends each half of itself.
  const turns: Turn[] = [];
  for (let i = 0; i + 1 < legs.length; i++) {
    const dir = legs[i]!.dir, next = legs[i + 1]!.dir;
    const angle = Math.atan2(cross(dir, next), dot(dir, next));
    if (legs[i]!.smoothEnd) { turns.push({ back: 0, radius: 0, angle }); continue; } // a point on a curve: no corner to turn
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
      const length = len(sub(to.at, from.at));
      if (length > 1e-9) {
        if (!to.drawn) at = along + length + TREAD_PITCH / 2; // the inner track backing round a tight turn: no links
        else {
          const dir = unit(sub(to.at, from.at));
          for (; at <= along + length + 1e-9; at += TREAD_PITCH) {
            const t = (at - along) / length;
            const ground = from.station + (to.station - from.station) * t;
            const on = add(from.at, dir, at - along);
            if (under(on)) continue; // the ghost stands on it
            if (to.curve && clearance(on, legs) < Math.abs(lane) - TREAD_PITCH / 2) continue; // folded back inside the hull's own path on a tight curve
            marks.push({
              kind: 'tread', at: on, facing: yawOf(dir), left: lane > 0, dangerous: dangerousAt(ground, danger),
              station: Math.min(routeLength, Math.max(0, ground)), size: 1,
            });
          }
        }
      }
      along += length;
    }
  }
  return marks;
}

/** The hull's centre path its tracks are drawn along, so the trail runs from the back of the hull where it stood to the back of the hull where it
 *  stops (owner, 2026-12-05: "The treads should always end at the back of the vehicle"): from half a hull (`half`) behind the start along its
 *  facing, along the route, into the end's facing, less the last half a hull. Where a facing differs from the route at that end, a curve blends one
 *  into the other over a hull's length of the route (one curve from the start's back to the end's where the route is shorter than that), the blend
 *  into the end finishing on a straight `approach` long along the facing; its points are smooth. A facing not given is the route's own at that end.
 *  A vehicle backing up (its route against its facing at both ends) is drawn as reversing: the trail runs from the front of where it stood to the
 *  front of where it stops. */
function trail(route: readonly XY[], half: number, start: number | undefined, end: number | undefined, approach: number): { at: XY; smooth: boolean }[] {
  const points: XY[] = [];
  for (const p of route) if (points.length === 0 || len(sub(p, points[points.length - 1]!)) > 1e-9) points.push(p);
  const path: { at: XY; smooth: boolean }[] = [];
  if (points.length < 2) return path;
  const stations = [0];
  for (let i = 1; i < points.length; i++) stations.push(stations[i - 1]! + len(sub(points[i]!, points[i - 1]!)));
  const total = stations[stations.length - 1]!;
  const first = unit(sub(points[1]!, points[0]!));
  const last = unit(sub(points[points.length - 1]!, points[points.length - 2]!));
  let from = start !== undefined ? facingDir(start) : first;
  let into = end !== undefined ? facingDir(end) : last;
  // Backing up (the route runs against the facing at both ends, by more than 120°): the vehicle reverses, its tracks run straight along the
  // route, and the trail ends at the hull's front, the end it backs away from.
  if (dot(from, first) < -0.5 && dot(into, last) < -0.5) { from = { x: -from.x, y: -from.y }; into = { x: -into.x, y: -into.y }; }
  const differs = (a: XY, b2: XY): boolean => Math.abs(Math.atan2(cross(a, b2), dot(a, b2))) > Math.PI / 90;
  const blendIn = differs(from, first), blendOut = differs(last, into);
  const back = add(points[0]!, from, -half);
  const endPoint = points[points.length - 1]!;
  const stop = add(endPoint, into, -half);
  const lineUp = add(stop, into, -approach); // a blend into the end comes in straight along the facing from here
  // A blend runs over a hull's length of the route, and twice as far again as the back stands off the route's line, so it has room to swing round.
  const joinIn = blendIn ? Math.min(2 * half + 2 * Math.abs(cross(sub(back, points[0]!), first)), total) : 0;
  const joinOut = blendOut ? Math.max(total - 2 * half - approach - 2 * Math.abs(cross(sub(stop, endPoint), last)), 0) : total;
  const on = (station: number): { at: XY; dir: XY } => {
    let i = 1;
    while (i < points.length - 1 && stations[i]! < station) i++;
    const dir = unit(sub(points[i]!, points[i - 1]!));
    return { at: add(points[i - 1]!, dir, station - stations[i - 1]!), dir };
  };
  if (blendIn && ((blendOut && joinIn >= joinOut) || joinIn > total - half - approach)) {
    // Too short a route for a blend and a straight end: one curve from the back where it stood into the facing where it stops.
    curve(path, back, from, lineUp, into);
    path.push({ at: stop, smooth: false });
    return path;
  }
  if (blendIn) { const j = on(joinIn); curve(path, back, from, j.at, j.dir); }
  else path.push({ at: back, smooth: false });
  for (let i = 0; i < points.length - 1; i++)
    if ((stations[i]! > joinIn + 1e-9 && stations[i]! < joinOut - 1e-9) || (!blendIn && i === 0)) path.push({ at: points[i]!, smooth: false });
  if (blendOut) {
    const j = on(joinOut);
    if (path.length === 0 || len(sub(path[path.length - 1]!.at, j.at)) > 1e-9) path.push({ at: j.at, smooth: true });
    curve(path, j.at, j.dir, lineUp, into, true);
    path.push({ at: stop, smooth: false });
    return path;
  }
  path.push({ at: endPoint, smooth: false });
  // The last half a hull is under it where it stops.
  for (let cut = half; cut > 1e-9 && path.length >= 2;) {
    const leg = sub(path[path.length - 1]!.at, path[path.length - 2]!.at);
    const l = len(leg);
    if (l > cut) { path[path.length - 1] = { at: add(path[path.length - 2]!.at, leg, (l - cut) / l), smooth: false }; break; }
    cut -= l; path.pop();
  }
  return path;
}

/** How far, against the chord, a blend's curve holds its facing at either end: lower turns sooner and bulges less. */
const TANGENT = 0.6;

/** A curve leaving `a` along `da` and arriving at `b` along `db` (a cubic Hermite, each tangent TANGENT of the chord), a point every quarter inch;
 *  its inner points are smooth, its ends not. */
function curve(path: { at: XY; smooth: boolean }[], a: XY, da: XY, b: XY, db: XY, skipFirst = false): void {
  const chord = len(sub(b, a));
  const reach = chord * TANGENT;
  const n = Math.max(4, Math.ceil(chord / 0.25));
  for (let k = skipFirst ? 1 : 0; k <= n; k++) {
    const t = k / n, t2 = t * t, t3 = t2 * t;
    const h00 = 2 * t3 - 3 * t2 + 1, h10 = reach * (t3 - 2 * t2 + t), h01 = -2 * t3 + 3 * t2, h11 = reach * (t3 - t2);
    path.push({ at: { x: a.x * h00 + da.x * h10 + b.x * h01 + db.x * h11, y: a.y * h00 + da.y * h10 + b.y * h01 + db.y * h11 }, smooth: k > 0 && k < n });
  }
}

/** One track's line under the hull's centre path, with the route's station at each point and whether the stretch up to it is drawn: each leg's
 *  straight at `lane` (+ to the left) from it, and round each corner's turn a point every eighth of a TREAD_PITCH of the hull's turn (none for the
 *  track the hull pivots on, the inner track of a turn at the gauge or tighter, which stands still or backs round). */
function trackLine(legs: readonly Leg[], turns: readonly Turn[], lane: number): TrackPoint[] {
  const line: TrackPoint[] = [{ at: add(legs[0]!.from, leftOf(legs[0]!.dir), lane), station: legs[0]!.station, drawn: true, curve: false }];
  for (let i = 0; i < legs.length; i++) {
    const { to, dir, length, station, smoothEnd, smoothStart } = legs[i]!;
    if (i === legs.length - 1) { line.push({ at: add(to, leftOf(dir), lane), station: station + length, drawn: true, curve: smoothStart }); break; }
    const { back, radius, angle } = turns[i]!;
    const corner = station + length;
    if (smoothEnd) {
      // A point on a curve: the track runs alongside it, offset along the bisector of the two legs; on the inside of a bend tighter than its
      // gauge it backs round, and draws nothing.
      const next = legs[i + 1]!;
      const bisector = leftOf({ x: dir.x + next.dir.x, y: dir.y + next.dir.y });
      const bend = Math.abs(angle) <= 1e-9 ? Infinity : (length + next.length) / 2 / Math.abs(angle);
      const inside = lane * angle > 0 && bend < Math.abs(lane);
      const beside = add(to, bisector, lane / Math.max(len(bisector), 1e-9) / Math.max(Math.cos(angle / 2), 0.5));
      const backwards = dot(sub(beside, line[line.length - 1]!.at), dir) < 0; // where the hull turns tighter than this track's offset, it runs backwards
      line.push({ at: beside, station: corner, drawn: !inside && !backwards, curve: true });
      continue;
    }
    if (Math.abs(angle) < 1e-9) continue;
    const start = add(to, dir, -back);
    line.push({ at: add(start, leftOf(dir), lane), station: corner - back, drawn: true, curve: smoothStart });
    const side = Math.sign(angle);
    const centre = add(start, leftOf(dir), radius * side); // the hull turns about this point
    const own = radius - lane * side; // this track's radius round it: less than nothing backs round
    if (own <= TRACK_WIDTH / 2) {
      // The track the hull pivots on stands still (or backs round a tighter turn): nothing drawn until the next leg.
      const nd = legs[i + 1]!.dir;
      line.push({ at: add(add(centre, leftOf(nd), -radius * side), leftOf(nd), lane), station: corner + back, drawn: false, curve: false });
      continue;
    }
    const n = Math.max(1, Math.ceil((Math.abs(angle) * Math.max(own, radius)) / (TREAD_PITCH / 8)));
    for (let k = 1; k <= n; k++) {
      const heading = turned(dir, (angle * k) / n);
      line.push({ at: add(add(centre, leftOf(heading), -radius * side), leftOf(heading), lane), station: corner - back + (2 * back * k) / n, drawn: true, curve: false });
    }
  }
  return line;
}

/** How far a point is from the hull's centre path: the nearest point of any leg. */
function clearance(at: XY, legs: readonly Leg[]): number {
  let best = Infinity;
  for (const l of legs) {
    const dx = l.to.x - l.from.x, dy = l.to.y - l.from.y;
    const t = Math.min(1, Math.max(0, ((at.x - l.from.x) * dx + (at.y - l.from.y) * dy) / (dx * dx + dy * dy)));
    best = Math.min(best, Math.hypot(at.x - (l.from.x + dx * t), at.y - (l.from.y + dy * t)));
  }
  return best;
}

/** A shape's outlines placed at a mark: turned to its facing, a left print mirrored, `scale` times its size (the rim under it is larger) times
 *  the mark's own size. */
export function placed(m: PathMark, scale = 1): XY[][] {
  const s = scale * m.size;
  const mirror = m.kind === 'foot' && m.left ? -s : s;
  const parts = m.kind === 'foot' ? BOOT : [m.kind === 'dash' ? DASH : TREAD_LINK];
  return parts.map((part) => part.map((p) => { const q = rotate({ x: p.x * mirror, y: p.y * s }, m.facing); return { x: q.x + m.at.x, y: q.y + m.at.y }; }));
}

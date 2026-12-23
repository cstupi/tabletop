// viewer/src/lib/play/areaOutline.ts
// A move area's triangles as closed loops, for the board to fill. An area is thousands of triangles whose edges nearly all lie between two of them, and a
// canvas takes a third of a second to fill that many the first time; the loops round it are a twentieth of the lines and fill the same ground.

import type { XY } from '../geometry';

const kept = new WeakMap<readonly XY[], readonly (readonly XY[])[]>();

/** The loops round these triangles (three points each, wound either way): each triangle is taken counter-clockwise and two edges that run opposite ways
 *  between the same points cancel, so the loops wind round every point as often as the triangles do and a nonzero fill covers the same. Worked out once per
 *  triangle list (moveWorkers.ts asks when an area lands, so no drag frame does). */
export function outlineOf(triangles: readonly XY[]): readonly (readonly XY[])[] {
  const known = kept.get(triangles);
  if (known !== undefined) return known;
  const points: XY[] = [], ids = new Map<number, number>();
  const id = (q: XY): number => {
    const key = q.x * 131071.3 + q.y;                                     // one number per point: two under a hundred-millionth of an inch apart are one
    let n = ids.get(key);
    if (n === undefined) { n = points.length; points.push(q); ids.set(key, n); }
    return n;
  };
  const corners = new Int32Array(triangles.length - (triangles.length % 3));
  for (let i = 0; i < corners.length; i++) corners[i] = id(triangles[i]!);
  const size = points.length, open = new Map<number, number>();            // from × size + to: how many edges run that way uncancelled
  const edge = (from: number, to: number): void => {
    if (from === to) return;
    const back = to * size + from, over = open.get(back);
    if (over === undefined) { const on = from * size + to; open.set(on, (open.get(on) ?? 0) + 1); }
    else if (over === 1) open.delete(back); else open.set(back, over - 1);
  };
  for (let i = 0; i < corners.length; i += 3) {
    let a = corners[i]!, b = corners[i + 1]!;
    const c = corners[i + 2]!, [p, q, r] = [points[a]!, points[b]!, points[c]!];
    if ((q.x - p.x) * (r.y - p.y) - (q.y - p.y) * (r.x - p.x) < 0) [a, b] = [b, a];
    edge(a, b); edge(b, c); edge(c, a);
  }
  // As many edges leave a point as reach it, so a walk from any of them comes back to where it began.
  const onward = new Map<number, number[]>();
  for (const [key, n] of open) {
    const from = Math.floor(key / size), to = key % size, out = onward.get(from) ?? [];
    for (let i = 0; i < n; i++) out.push(to);
    onward.set(from, out);
  }
  const loops: XY[][] = [];
  for (const [start, out] of onward)
    while (out.length > 0) {
      const loop: XY[] = [];
      for (let at = start; ;) {
        loop.push(points[at]!);
        at = onward.get(at)!.pop()!;
        if (at === start) break;
      }
      loops.push(loop);
    }
  kept.set(triangles, loops);
  return loops;
}

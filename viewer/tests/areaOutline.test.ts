// viewer/tests/areaOutline.test.ts
import { describe, expect, it } from 'vitest';
import type { XY } from '../src/lib/geometry';
import { outlineOf } from '../src/lib/play/areaOutline';

const p = (x: number, y: number): XY => ({ x, y });
/** How often a path of closed loops winds round a point (counter-clockwise counts up): what a nonzero fill reads. */
function winding(loops: readonly (readonly XY[])[], at: XY): number {
  let n = 0;
  for (const loop of loops)
    for (let i = 0; i < loop.length; i++) {
      const a = loop[i]!, b = loop[(i + 1) % loop.length]!, side = (b.x - a.x) * (at.y - a.y) - (b.y - a.y) * (at.x - a.x);
      if (a.y <= at.y ? b.y > at.y && side > 0 : b.y <= at.y && side < 0) n += a.y <= at.y ? 1 : -1;
    }
  return n;
}
/** Each triangle as its own loop, wound counter-clockwise. */
const alone = (t: readonly XY[]): XY[][] => Array.from({ length: t.length / 3 }, (_, i) => {
  const [a, b, c] = [t[3 * i]!, t[3 * i + 1]!, t[3 * i + 2]!];
  return (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x) < 0 ? [b, a, c] : [a, b, c];
});
/** A square from (x, y) as two triangles, the second wound the other way. */
const square = (x: number, y: number, s: number): XY[] => [p(x, y), p(x + s, y), p(x + s, y + s), p(x, y), p(x, y + s), p(x + s, y + s)];

describe('outlineOf', () => {
  it('joins triangles that share an edge into one loop, however each was wound', () => {
    const loops = outlineOf(square(0, 0, 2));
    expect(loops).toHaveLength(1);
    expect(loops[0]).toHaveLength(4);
    expect(winding(loops, p(1, 0.5))).toBe(1);
  });

  it('leaves a hole empty', () => {
    const ring = [...Array(9).keys()].filter((i) => i !== 4).flatMap((i) => square(i % 3, Math.floor(i / 3), 1));
    const loops = outlineOf(ring);
    expect(loops.reduce((n, l) => n + l.length, 0)).toBe(16);              // the outer and the inner edge, unit by unit
    expect(winding(loops, p(1.5, 1.5))).toBe(0);
    expect(winding(loops, p(0.5, 1.5))).toBe(1);
  });

  it('covers what the triangles cover, where a coarse cell meets fine ones and where triangles overlap', () => {
    const mesh = [...square(0, 0, 4), ...square(4, 0, 2), ...square(4, 2, 2), ...square(6, 1, 1), ...square(3, 3, 3), ...square(10, 10, 1)];
    const loops = outlineOf(mesh), triangles = alone(mesh);
    for (let x = 0.13; x < 12; x += 0.31) for (let y = 0.17; y < 12; y += 0.29) expect(winding(loops, p(x, y)), `${x},${y}`).toBe(winding(triangles, p(x, y)));
  });

  it('is worked out once for an area', () => {
    const t = square(0, 0, 2);
    expect(outlineOf(t)).toBe(outlineOf(t));
    expect(outlineOf([])).toEqual([]);
  });
});

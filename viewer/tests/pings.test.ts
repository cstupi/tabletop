import { describe, expect, it } from 'vitest';
import { layered, PingArrows, pingAlpha } from '../src/lib/play/pings';

/** A context that records where the path went. */
function pen() {
  const points: Array<[number, number]> = [];
  const ctx = new Proxy({}, { get: (_t, k) => (k === 'moveTo' || k === 'lineTo' ? (x: number, y: number) => { points.push([x, y]); } : () => {}), set: () => true });
  return { ctx: ctx as CanvasRenderingContext2D, points };
}

describe('pings (#159)', () => {
  it('holds, then fades to nothing', () => {
    expect([pingAlpha(0), pingAlpha(2500), pingAlpha(2900), pingAlpha(3300), pingAlpha(9000)]).toEqual([1, 1, 0.5, 0, 0]);
  });

  it('draws a vertical arrow with its tip on the point, and stops once it has faded', () => {
    const arrows = new PingArrows(), { ctx, points } = pen();
    let started = 0; arrows.onStart(() => { started++; });
    expect(arrows.draw(ctx, (p) => p, 1, 0)).toBe(false);
    arrows.add({ x: 10, y: 20 }, '#ff0000', 1000);
    expect(started).toBe(1);
    expect(arrows.draw(ctx, (p) => ({ x: p.x * 10, y: p.y * 10 }), 10, 1100)).toBe(true);
    expect(points[0]).toEqual([100, 200]);                                  // the tip
    expect(points.every(([, y]) => y <= 200)).toBe(true);                   // everything else above it
    expect(arrows.draw(ctx, (p) => p, 1, 1000 + 3300)).toBe(false);
  });

  it('layers go on while any of them moves, and each is drawn', () => {
    const a = new PingArrows(), b = new PingArrows(), both = layered(a, b);
    b.add({ x: 1, y: 1 }, '#fff', 0);
    expect(both.draw(pen().ctx, (p) => p, 1, 10)).toBe(true);
    expect(both.draw(pen().ctx, (p) => p, 1, 5000)).toBe(false);
  });
});

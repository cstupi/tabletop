// viewer/src/lib/play/pings.ts
// PresenceOverlay.OnPing (client/src/Table/PresenceOverlay.cs): a ping is a vertical arrow in the sender's team colour with its tip on the point and
// a ring round it. Drawn on the board's floating layer, a fixed size on screen, held and then faded.
import type { FloatingLayer } from '../board/interaction';
import type { Point } from '../board/transform';

const HOLDS = 2500, FADES = 800;                                            // ms, as Godot's PingHolds and PingFades
const HEAD = 16, LENGTH = 62, HALF = 11, SHAFT = 4, RING = 14;             // px

/** A ping's alpha `age` ms after it came: whole while it holds, then fading to nothing. */
export const pingAlpha = (age: number): number => (age <= HOLDS ? 1 : Math.max(0, 1 - (age - HOLDS) / FADES));

export class PingArrows implements FloatingLayer {
  #live: Array<{ at: Point; colour: string; start: number }> = [];
  readonly #listeners = new Set<() => void>();

  onStart(listener: () => void): () => void { this.#listeners.add(listener); return () => { this.#listeners.delete(listener); }; }

  add(at: Point, colour: string, now: number): void {
    this.#live.push({ at, colour, start: now });
    for (const listener of [...this.#listeners]) listener();
  }

  clear(): void { this.#live = []; }

  draw(ctx: CanvasRenderingContext2D, project: (p: Point) => Point, _pixelsPerInch: number, now: number): boolean {
    this.#live = this.#live.filter((p) => pingAlpha(now - p.start) > 0);
    if (this.#live.length === 0) return false;
    ctx.save();
    ctx.lineJoin = 'round'; ctx.strokeStyle = '#05080c';
    for (const { at, colour, start } of this.#live) {
      const { x, y } = project(at);
      ctx.globalAlpha = pingAlpha(now - start);
      ctx.beginPath(); ctx.arc(x, y, RING, 0, Math.PI * 2);
      ctx.lineWidth = 6; ctx.stroke();
      ctx.save(); ctx.strokeStyle = colour; ctx.lineWidth = 3; ctx.stroke(); ctx.restore();
      ctx.beginPath();
      ctx.moveTo(x, y); ctx.lineTo(x + HALF, y - HEAD); ctx.lineTo(x + SHAFT, y - HEAD); ctx.lineTo(x + SHAFT, y - LENGTH);
      ctx.lineTo(x - SHAFT, y - LENGTH); ctx.lineTo(x - SHAFT, y - HEAD); ctx.lineTo(x - HALF, y - HEAD); ctx.closePath();
      ctx.lineWidth = 4; ctx.stroke(); ctx.fillStyle = colour; ctx.fill();
    }
    ctx.restore();
    return true;
  }
}

/** Layers drawn one over another on the board's one floating canvas, the first under the rest. */
export const layered = (...layers: readonly FloatingLayer[]): FloatingLayer => ({
  onStart: (listener) => { const stops = layers.map((l) => l.onStart(listener)); return () => { for (const stop of stops) stop(); }; },
  draw: (ctx, project, scale, now) => layers.map((l) => l.draw(ctx, project, scale, now)).some((moving) => moving),
});

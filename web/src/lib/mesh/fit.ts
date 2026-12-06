// web/src/lib/mesh/fit.ts — a best guess at the base a model stands on, from where its mesh meets the table.
import type { Base, Orientation } from '#lib/api/types';
import { BASE_PRESETS } from '#lib/units/bases';
import { mmToInches } from '#lib/units/units';
import { toWorld } from './guess';

/** How far above its lowest point a mesh still counts as its base: a printed base is about 3 mm thick. */
export const BASE_SLICE = mmToInches(3);

/** The table-frame extent of the mesh's lowest BASE_SLICE (what stands on the table, without arms or weapons reaching past it)
 *  and the mesh's full height, in inches. */
export function footprint(positions: Float32Array, p: { scale: number; orientation: Orientation }): { width: number; length: number; height: number } {
  const n = positions.length / 3, world = new Float64Array(positions.length);
  let low = Infinity, high = -Infinity;
  for (let i = 0; i < n; i++) {
    const w = toWorld([positions[3 * i]!, positions[3 * i + 1]!, positions[3 * i + 2]!], p);
    world.set(w, 3 * i); low = Math.min(low, w[2]); high = Math.max(high, w[2]);
  }
  const min = [Infinity, Infinity], max = [-Infinity, -Infinity];
  for (let i = 0; i < n; i++) {
    if (world[3 * i + 2]! > low + BASE_SLICE) continue;
    for (let k = 0; k < 2; k++) { min[k] = Math.min(min[k]!, world[3 * i + k]!); max[k] = Math.max(max[k]!, world[3 * i + k]!); }
  }
  return n === 0 ? { width: 0, length: 0, height: 0 } : { width: max[0]! - min[0]!, length: max[1]! - min[1]!, height: high - low };
}

/** The published base (BASE_PRESETS) closest in proportion to a footprint, longer side against longer side. */
export function nearestBase(width: number, length: number): Base {
  const [long, short] = [Math.max(width, length, 1e-6), Math.max(Math.min(width, length), 1e-6)];
  const off = (b: Base) => Math.abs(Math.log(long / b.a)) + Math.abs(Math.log(short / b.b));
  return BASE_PRESETS.map((p) => p.base).reduce((best, b) => (off(b) < off(best) ? b : best));
}

export const fitBase = (positions: Float32Array, p: { scale: number; orientation: Orientation }): Base => {
  const f = footprint(positions, p);
  return nearestBase(f.width, f.length);
};

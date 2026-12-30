// FloorPick (client/src/Core/FloorPick.cs) seen from straight above: a click that places a unit on a deck means the deck.

import { pieceOutlines } from '../board/table';
import { contains } from '../board/pick';
import type { TerrainPlacement } from '../protocol/wire.generated';

const isFloor = (v: TerrainPlacement['volumes'][number]['volume']): boolean =>
  v.kind === 'solid' && v.bottom > 0 && !v.declarations.split(',').some((d) => d.trim() === 'impassable');

/** The height of the highest raised floor (a deck, an upper storey) at the point; 0 where there is none. */
export function floorAt(terrain: readonly TerrainPlacement[], at: { readonly x: number; readonly y: number }): number {
  let height = 0;
  for (const piece of terrain) {
    const outlines = pieceOutlines(piece, { position: piece.position, yaw: piece.yaw });
    piece.volumes.forEach(({ volume: v }, i) => {
      if (isFloor(v) && contains(outlines[i]!, at)) height = Math.max(height, piece.position.z + v.top * piece.scale);
    });
  }
  return height;
}

/** The height a held model keeps to with the pointer there (FloorPick.Carry): the floor's it is on, else the one it was picked up at, or the table's when that was a floor's. */
export function carriedTo(terrain: readonly TerrainPlacement[], at: { readonly x: number; readonly y: number }, pickedUpAt: number): number {
  const floor = floorAt(terrain, at);
  if (floor > 0) return floor;
  return terrain.some((t) => t.volumes.some(({ volume: v }) => isFloor(v) && Math.abs(t.position.z + v.top * t.scale - pickedUpAt) < 1e-6)) ? 0 : pickedUpAt;
}

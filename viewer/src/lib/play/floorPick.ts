// FloorPick (client/src/Core/FloorPick.cs) seen from straight above: a click that places a unit on a deck means the deck.

import { pieceOutlines } from '../board/table';
import { contains } from '../board/pick';
import type { TerrainPlacement } from '../protocol/wire.generated';

/** The height of the highest raised floor (a deck, an upper storey) at the point; 0 where there is none. */
export function floorAt(terrain: readonly TerrainPlacement[], at: { readonly x: number; readonly y: number }): number {
  let height = 0;
  for (const piece of terrain) {
    const outlines = pieceOutlines(piece, { position: piece.position, yaw: piece.yaw });
    piece.volumes.forEach(({ volume: v }, i) => {
      if (v.kind !== 'solid' || v.bottom <= 0 || v.declarations.split(',').some((d) => d.trim() === 'impassable')) return;
      if (contains(outlines[i]!, at)) height = Math.max(height, piece.position.z + v.top * piece.scale);
    });
  }
  return height;
}

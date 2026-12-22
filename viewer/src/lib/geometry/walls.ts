import type { Base, Placement, PlacedModel, TerrainPlacement } from './types';

/** DragBodies.Walls: inside a move Ask the ids it lists as impassable, else every volume declared Impassable. */
export function wallsOf(terrain: readonly TerrainPlacement[], impassableVolumeIds?: readonly string[]): string[] {
  const volumes = terrain.flatMap((t) => t.volumes);
  if (impassableVolumeIds) return volumes.filter((v) => impassableVolumeIds.includes(v.id)).map((v) => v.id);
  return volumes.filter((v) => declares(v.volume.declarations, 'impassable')).map((v) => v.id);
}

/** DragBodies.LandingWalls: what a lifted model may not land in. Every Impassable volume, plus the listed ids inside an Ask, whatever the move
 *  passes on the way (p.13 Flying "may move through units and terrain", so its Ask lists none; p.11 and p.7 still keep a landing out of one,
 *  as the server's LandsInImpassable does); none for an Ask that ignores terrain (Aircraft, p.13 "when moving and stopping"). */
export function landingWallsOf(terrain: readonly TerrainPlacement[], region?: { readonly impassableVolumeIds: readonly string[]; readonly ignoresTerrain?: boolean } | null): string[] {
  if (!region) return wallsOf(terrain);
  if (region.ignoresTerrain) return [];
  return terrain.flatMap((t) => t.volumes)
    .filter((v) => declares(v.volume.declarations, 'impassable') || region.impassableVolumeIds.includes(v.id)).map((v) => v.id);
}

/** The wire writes the flags as names joined by ", " ("impassable, blocks_line_of_sight"). */
function declares(declarations: unknown, name: string): boolean {
  return typeof declarations === 'string' && declarations.split(',').some((d) => d.trim() === name);
}

/** A placed model from a wire slot's base and height. */
export function placed(slot: { readonly base: Base; readonly height: number }, placement: Placement): PlacedModel {
  return { body: { base: slot.base, height: slot.height }, placement };
}

// viewer/src/lib/play/moveJumps.ts
// client/src/Core/MoveRegions.cs, what it reads of the jumps a move Ask offers (MoveRegion.jumps: a rule's name, how far, what it takes off the walk, the
// models that may take it): a model's jump, what it may walk, and how far walk and jump go together.

import type { JumpOffer, MoveRegion } from '../protocol/wire.generated';

/** The jump this model may take in the move, undefined when none; offered several, the one that carries it farthest, as the server's own search reads them. */
export function jumpOf(legal: MoveRegion, id: string): JumpOffer | undefined {
  let best: JumpOffer | undefined;
  for (const o of legal.jumps ?? []) if (o.modelIds.includes(id) && (best === undefined || o.within - o.less > best.within - best.less)) best = o;
  return best;
}

/** Whether any of these models may jump, so the area has a fourth band. */
export const jumps = (legal: MoveRegion, ids: readonly string[]): boolean => ids.some((id) => jumpOf(legal, id) !== undefined);

/** What the model may walk of the Ask's allowance: less what a jump earlier in the move took off it. */
export const ownOf = (legal: MoveRegion, id: string): number => Math.max(0, legal.allowance - (legal.slowed?.[id] ?? 0));

/** How far the model goes at most, its jump with it (MoveReach.Farthest). */
export function farthestOf(legal: MoveRegion, id: string): number {
  const own = ownOf(legal, id), jump = jumpOf(legal, id);
  return jump === undefined ? own : Math.max(own, Math.max(0, own - jump.less) + jump.within);
}

// viewer/src/lib/play/moveHand.ts
// Godot's MoveHand (client/src/Core/MoveHand.cs): which of a move's two distances the next drag spends, picked with the two bars on its card (spec
// 2026-12-22-teleport-in-one-drag-design.md → By hand): the walk, which still takes the jump where the way needs it, or the jump alone. A move opens with the
// walk. Picking the other with a drag down ends that drag as a stop (Destinations.continues), and the unit's next move Ask opens with what was picked; with
// nothing dragged the same Ask is drawn again.
import type { JumpOffer, MoveRegion } from '../protocol/wire.generated';
import { barJump, barOf, inches, type AllowanceBar } from './decisionCard';
import type { RulerReadout } from './moveRuler';

export class MoveHand {
  #jump: string | null = null;
  #stopped: { readonly unit: string; readonly ask: string } | null = null;

  /** Whether this Ask's drags spend the jump alone. */
  jump(ask: string, unit: string, legal: MoveRegion): boolean {
    if (this.#stopped !== null && this.#stopped.ask !== ask) {
      if (this.#stopped.unit === unit) this.#jump = ask;
      this.#stopped = null;
    }
    return this.#jump === ask && (legal.jumps ?? []).length > 0;
  }
  /** Picked with nothing dragged. */
  take(ask: string, jump: boolean): void { this.#jump = jump ? ask : null; this.#stopped = null; }
  /** The jump picked with a drag down: that drag went as a stop of this Ask. */
  stopped(ask: string, unit: string): void { this.#stopped = { unit, ask }; }
  /** The stop was refused: its Ask is open still, with what it had. */
  refused(): void { this.#stopped = null; }
}

/** The Ask as a drag of the jump alone reads it: no walk, and each jump at its whole length (what a jump takes off the walk is the walk's to lose). */
export function alone(legal: MoveRegion): MoveRegion {
  const { slowed: _slowed, ...rest } = legal;
  return { ...rest, allowance: 0, ...(legal.jumps === undefined ? {} : { jumps: legal.jumps.map((o) => ({ ...o, less: 0 })) }) };
}

/** Why the jump cannot be picked with the ghosts where they are; null when a model has it left. The server offers a model no jump that takes more off the
 *  walk than is left of it. */
export function spentReason(legal: MoveRegion, readouts: ReadonlyMap<string, RulerReadout>): string | null {
  const offer = barJump(legal);
  if (offer === undefined) return null;
  const left = (id: string, o: JumpOffer): boolean => { const r = readouts.get(id); return r === undefined || (r.jump === undefined && r.distance <= legal.allowance - o.less + 1e-6); };
  if (legal.jumps!.some((o) => o.modelIds.some((id) => left(id, o)))) return null;
  return [...readouts.values()].some((r) => r.jump !== undefined) ? `This drag already uses ${offer.rule}` : `${offer.rule} needs ${inches(offer.less)} of the move left`;
}

/** The bars of a drag of the jump alone: the walk untouched, less what the jump takes off it once one is taken. */
export function aloneBar(legal: MoveRegion, readouts: readonly RulerReadout[], offer: JumpOffer): AllowanceBar {
  const walk = Math.max(0, legal.allowance - (readouts.some((r) => r.jump !== undefined) ? offer.less : 0));
  return barOf(readouts.map(({ own: _own, ...r }) => ({ ...r, distance: 0, overAllowance: false })), walk, null, offer);
}

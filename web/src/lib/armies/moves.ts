import type { Army, ArmyUpgrade, Guid, ModelSlot, Unit } from '#lib/api/types';

/** The upgrades a slot holds, in the order the army lists them. */
export const slotUpgrades = (army: Army, slotId: Guid): ArmyUpgrade[] => (army.upgrades ?? []).filter((u) => u.slotId === slotId);

/** A slot's marks less what its upgrades gave: those show as the upgrades' chips. */
export function plainMarks(marks: string[], upgrades: ArmyUpgrade[]): string[] {
  const gave = new Set(upgrades.flatMap((u) => u.gave));
  return marks.filter((m) => !gave.has(m.replace(/\(\d+\)$/, '')));
}

/** An upgrade that may go to at least one other model. */
export const movable = (u: ArmyUpgrade): boolean => u.moveTo.some((t) => !t.refused);

export interface MoveRow { slot: ModelSlot; refused: string | null }

/** The move menu's rows: the unit's other models in slot order, each with the server's reason it may not take the upgrade (null when it may). */
export function moveRows(unit: Unit, u: ArmyUpgrade): MoveRow[] {
  const to = new Map(u.moveTo.map((t) => [t.slotId, t.refused ?? null]));
  return unit.models.filter((m) => to.has(m.id)).map((slot) => ({ slot, refused: to.get(slot.id)! }));
}

/** The status line after a move. */
export const movedStatus = (u: ArmyUpgrade, to: ModelSlot): string => `Moved ${u.label} to ${to.name}.`;

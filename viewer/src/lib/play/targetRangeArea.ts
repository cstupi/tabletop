// viewer/src/lib/play/targetRangeArea.ts
// client/src/Core/TargetRangeArea.cs: a spell's or pick rule's range while my team picks its target (the target question's PieceSelection.range),
// one ring at the range from the measuring model's base edge (Geometry.rangeOutline, as a weapon's printed range), labelled with the spell or rule
// and its range. Every number is the server's.

import { placed, type Geometry, type Placement } from '../geometry';
import type { Projection } from '../live/apply';
import type { Ask, TargetRange } from '../protocol/wire.generated';
import type { RangeRing } from './rangeRings';

/** The range of the open Ask, when it is a target pick that carries one. */
export function targetRangeFor(ask: Ask | null | undefined): TargetRange | null {
  return ask?.legal.kind === 'pieces' ? ask.legal.range ?? null : null;
}

/** "Precision Shooter Buff 12\"": the spell or rule and its printed range. */
export function targetRangeLabel(range: TargetRange): string {
  return `${range.name} ${Number(range.inches.toFixed(1))}"`;
}

/** The ring, or null when the model is not on the table (inside a transport) or the range is none. */
export function targetRangeRingOf(g: Geometry, p: Projection, range: TargetRange): RangeRing | null {
  const m = p.models.get(range.from);
  if (m === undefined || m.location.kind !== 'table' || range.inches <= 0) return null;
  return { inches: range.inches, label: targetRangeLabel(range), segments: g.rangeOutline([placed(m.slot, m.location.placement)], range.inches), kind: 'spell' };
}

const samePlacement = (a: Placement, b: Placement): boolean =>
  a.position.x === b.position.x && a.position.y === b.position.y && a.position.z === b.position.z && a.yaw.degrees === b.yaw.degrees;

/** The ring, built again only when the range or the measuring model's slot or placement changes. */
export class TargetRangeCache {
  #range: TargetRange | null = null;
  #at: Placement | null = null;
  #slot: unknown = null;
  #ring: RangeRing | null = null;

  of(g: Geometry, p: Projection, range: TargetRange): RangeRing | null {
    const m = p.models.get(range.from);
    const at = m !== undefined && m.location.kind === 'table' ? m.location.placement : null;
    const prev = this.#range;
    if (prev !== null && prev.name === range.name && prev.inches === range.inches && prev.from === range.from && m?.slot === this.#slot
      && (at === null ? this.#at === null : this.#at !== null && samePlacement(at, this.#at))) return this.#ring;
    this.#range = range; this.#at = at; this.#slot = m?.slot ?? null;
    this.#ring = targetRangeRingOf(g, p, range);
    return this.#ring;
  }
}

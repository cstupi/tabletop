// viewer/src/lib/play/carriedMarkers.ts
// client/src/Core/CarriedMarkers.cs: markers a unit carries (spec 2026-12-25-scoring-design.md → Carried markers): who has them, in words, and the
// area a dropped one may be placed in (the Ask's marker_placement).

import type { Geometry, PlacedModel } from '../geometry';
import type { Projection } from '../live/apply';
import type { AskAnswer, MarkerPlacement, Point3 } from '../protocol/wire.generated';
import { inches } from './decisionCard';
import { Names } from './names';
import type { RangeRing } from './rangeRings';

/** The markers a unit carries, in the table's order. */
export const carriedBy = (p: Projection, unit: string): string[] =>
  p.carriedMarkers.size === 0 ? [] : p.board.table.markers.map((m) => m.id).filter((m) => p.carriedMarkers.get(m) === unit);

/** "Carries Objective 2, Objective 3"; null for a unit that carries none. */
export function carriesText(p: Projection, unit: string): string | null {
  const held = carriedBy(p, unit);
  return held.length === 0 ? null : `Carries ${held.map((m) => Names.markerOf(p, m)).join(', ')}`;
}

/** The models a badge stands on: for each carrying unit its first model on the table, or the transport it is inside. */
export function badgedModels(p: Projection): Set<string> {
  const out = new Set<string>();
  for (const unit of new Set(p.carriedMarkers.values())) {
    const own = [...p.models.values()].filter((m) => m.unitId === unit);
    const lead = own.find((m) => m.location.kind === 'table');
    if (lead !== undefined) { out.add(lead.id); continue; }
    for (const m of own) if (m.location.kind === 'inside') { out.add(m.location.containerId); break; }
  }
  return out;
}

/** The area a dropped marker's centre may be placed in: within the Ask's distance of the bases it names. */
export const dropArea = (g: Geometry, legal: MarkerPlacement): RangeRing =>
  ({ inches: legal.within, label: inches(legal.within), segments: g.rangeOutline(legal.near as readonly PlacedModel[], legal.within), kind: 'reach' });

/** A click on the table as the answer; null outside the area, which leaves the question open. */
export const placedAt = (legal: MarkerPlacement, at: Point3, edge: (model: PlacedModel, point: { x: number; y: number }) => number): AskAnswer | null =>
  (legal.near as readonly PlacedModel[]).some((m) => edge(m, at) <= legal.within + 1e-6) ? { kind: 'marker_placed', position: at } : null;

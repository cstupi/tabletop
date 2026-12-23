// viewer/src/lib/play/moveBandLook.ts
// client/src/Core/MoveBandLook.cs: what each band of a move's area draws in. Clear: the moving team's colour. Difficult: that colour muted halfway to
// grey and fainter. Dangerous: the terrain's own dangerous colour (terrainEffects.ts), striped every STRIPE_SPACING inches. Jump, the ground only a jump
// reaches: the team colour again, dotted, so it is told from the walk's bands by its pattern and not by a hue.

import type { MoveBands, XY } from '../geometry';
import { effectOf } from './terrainEffects';

export type MoveBand = 'clear' | 'difficult' | 'dangerous' | 'jump';
/** A band's fill: even, striped or dotted. */
export type MoveBandPattern = 'plain' | 'stripes' | 'dots';

export const CLEAR_ALPHA = 0.25, DIFFICULT_ALPHA = 0.2, DANGEROUS_ALPHA = 0.4, JUMP_ALPHA = 0.4;
/** The stripes' period on the table, in inches; half of it is drawn. */
export const STRIPE_SPACING = 0.6;
/** From one dot to the next, in inches, a dot's radius as a part of that, and how much of the full colour lies between them. */
export const DOT_SPACING = 0.5, DOT_RADIUS = 0.28, DOT_GROUND = 0.3;

const rgb = (hex: string): [number, number, number] => [1, 3, 5].map((i) => parseInt(hex.slice(i, i + 2), 16)) as [number, number, number];

/** The band's colour as a CSS rgba(), for a team colour given as #rrggbb. */
export function bandColour(band: MoveBand, team: string): string {
  if (band === 'dangerous') { const [r, g, b] = rgb(effectOf('dangerous').colour); return `rgba(${r}, ${g}, ${b}, ${DANGEROUS_ALPHA})`; }
  const [r, g, b] = rgb(team);
  if (band === 'clear') return `rgba(${r}, ${g}, ${b}, ${CLEAR_ALPHA})`;
  if (band === 'jump') return `rgba(${r}, ${g}, ${b}, ${JUMP_ALPHA})`;
  const mid = (c: number): number => Math.round((c + 127.5) / 2);
  return `rgba(${mid(r)}, ${mid(g)}, ${mid(b)}, ${DIFFICULT_ALPHA})`;
}

export const patternOf = (band: MoveBand): MoveBandPattern => (band === 'dangerous' ? 'stripes' : band === 'jump' ? 'dots' : 'plain');

/** The bands in drawing order, each with its triangles from every model's area; the jump's once an area has it (moveWork's jumpArea). */
export function layers(areas: readonly MoveBands[]): { band: MoveBand; areas: (readonly XY[])[] }[] {
  return [
    { band: 'clear', areas: areas.map((a) => a.clear) },
    { band: 'difficult', areas: areas.map((a) => a.difficult) },
    { band: 'dangerous', areas: areas.map((a) => a.dangerous) },
    ...(areas.some((a) => a.jump !== undefined) ? [{ band: 'jump' as const, areas: areas.flatMap((a) => (a.jump === undefined ? [] : [a.jump])) }] : []),
  ];
}

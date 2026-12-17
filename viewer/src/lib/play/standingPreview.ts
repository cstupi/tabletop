// viewer/src/lib/play/standingPreview.ts
// client/src/Core/StandingPreview.cs and the terrain half of UnitMarkers.cs (terrain standing spec): the terrain a unit stands in, as icons over
// the selected or hovered unit (ModelFacts.standing), and the preview over a placement's ghosts, the server's StandingTerms measured by the
// WebAssembly Geometry (Standing.Measure), with the card's lines. The browser decides no rule: the volumes and the count needed are the server's.

import type { Scene } from '../board/frame';
import type { Overlay } from '../board/interaction';
import type { Geometry, PlacedModel } from '../geometry';
import type { StandingMeasure } from '../geometry/types';
import type { StandingTerms, TerrainPlacement } from '../protocol/wire.generated';
import { declarationWords, type TerrainWords } from '../setup/terrainCard';
import { HUD_ICONS, type HudIconName } from './hudIcons';
import { effectOf, OPEN_GROUND, type TerrainRules } from './terrainEffects';

/** A chip's kind: an effect it would stand in, one it stands in now and would leave, cover tested and short of the count, or none of these. */
export type StandingKind = 'gains' | 'leaves' | 'short' | 'open';

export interface StandingChip {
  readonly kind: StandingKind; readonly name: string | null; readonly icon: string; readonly colour: string; readonly word: string;
  readonly inside?: number; readonly of?: number; readonly needed?: number;
}

/** The preview over the ghosts: its chips, the ghosts' centroid (table inches) and its heading. */
export interface StandingView { readonly chips: readonly StandingChip[]; readonly anchor: { readonly x: number; readonly y: number }; readonly heading: string }

export const MOVE_HEADING = 'Ends here', DEPLOY_HEADING = 'Placed here';
export const OPEN_WORD = 'Open ground';
const COVER = 'cover';
/** The three a unit can stand in, in TerrainEffects' order. */
const STANDING = ['cover', 'difficult', 'dangerous'] as const;

const wordOf = (name: string, words?: TerrainWords | null): string => new Map(declarationWords(words)).get(name) ?? name;

/** StandingChip.Text: "In cover · 3 of 5", "Difficult", "Leaves cover", "Leaves difficult ground", "Not in cover · 2 of 5, needs 3", "Open ground". */
export function chipText(c: StandingChip): string {
  const lower = c.word.toLowerCase();
  switch (c.kind) {
    case 'gains': return c.inside !== undefined ? `In ${lower} · ${c.inside} of ${c.of}` : c.word;
    case 'leaves': return c.name === COVER ? `Leaves ${lower}` : `Leaves ${lower} ground`;
    case 'short': return `Not in ${lower} · ${c.inside} of ${c.of}, needs ${c.needed}`;
    default: return c.word;
  }
}

function chip(kind: StandingKind, name: string, words?: TerrainWords | null): StandingChip {
  const e = effectOf(name);
  return { kind, name, icon: e.icon, colour: kind === 'gains' ? e.colour : OPEN_GROUND.colour, word: wordOf(name, words) };
}

/**
 * StandingPreview.Read: the chips from a measure of every model of the unit in play where it would stand (`count` of them), set against `now`, the
 * unit's standing before the placement (none for a deployment). Gains in TerrainEffects' order, then what it leaves; Short when cover was tested and
 * some models but too few are inside; Open alone when nothing else applies. Null with no ghosts.
 */
export function readStanding(terms: StandingTerms, measure: StandingMeasure, count: number, ghosts: readonly PlacedModel[], heading: string,
  now: readonly string[] = [], words?: TerrainWords | null): StandingView | null {
  if (ghosts.length === 0) return null;
  const reached: string[] = [];
  if (terms.coverVolumeIds.length > 0 && measure.coverInside >= terms.coverNeeded) reached.push(COVER);
  if (measure.difficult) reached.push('difficult');
  if (measure.dangerous) reached.push('dangerous');
  const chips: StandingChip[] = reached.map((n) => n === COVER ? { ...chip('gains', n, words), inside: measure.coverInside, of: count } : chip('gains', n, words));
  for (const n of now) if (!reached.includes(n)) chips.push(chip('leaves', n, words));
  if (!reached.includes(COVER) && measure.coverInside > 0 && !now.includes(COVER))
    chips.push({ ...chip('short', COVER, words), inside: measure.coverInside, of: count, needed: terms.coverNeeded });
  if (chips.length === 0) chips.push({ kind: 'open', name: null, icon: OPEN_GROUND.icon, colour: OPEN_GROUND.colour, word: OPEN_WORD });
  const n = ghosts.length;
  return { chips, heading, anchor: { x: ghosts.reduce((s, g) => s + g.placement.position.x, 0) / n, y: ghosts.reduce((s, g) => s + g.placement.position.y, 0) / n } };
}

/** StandingPreview.Of: measure `models` against the terms' volumes of `terrain`, then read the chips. */
export function standingOf(g: Geometry, terms: StandingTerms, models: readonly PlacedModel[], ghosts: readonly PlacedModel[], terrain: readonly TerrainPlacement[],
  heading: string, now?: readonly string[], words?: TerrainWords | null): StandingView | null {
  if (ghosts.length === 0) return null;
  const measure = g.standingMeasure(models, terms.coverVolumeIds, terms.coverWholeBase, terms.difficultVolumeIds, terms.dangerousVolumeIds, terrain);
  return readStanding(terms, measure, models.length, ghosts, heading, now, words);
}

/** StandingPreview.Lines: the card's heading, then one line per chip, with the server's sentence where it gains the declaration. */
export function standingLines(view: StandingView, rules?: TerrainRules | null): string {
  const title = view.heading === MOVE_HEADING ? 'Where it ends' : 'Where it lands';
  return [title, ...view.chips.map((c) => {
    const rule = c.kind === 'gains' && c.name !== null ? rules?.[c.name] : undefined;
    return rule ? `${chipText(c)}: ${rule}` : chipText(c);
  })].join('\n');
}

/** UnitMarkers' terrain icons: the unit's standing (ModelFacts.standing) in TerrainEffects' order, icon, word and colour. */
export function standingIcons(standing: readonly string[] | undefined, words?: TerrainWords | null): StandingChip[] {
  return STANDING.filter((n) => standing?.includes(n) === true).map((n) => chip('gains', n, words));
}

/** ICON: a chip's icon with words (the preview panel); TERRAIN_ICON: the focused unit's icons alone (UnitMarkers.TerrainIconSize). */
const ICON = 16, PAD = 4, GAP = 8, LINE = 16;
export const TERRAIN_ICON = 24;
const FONT = '600 12px system-ui, sans-serif';

function drawIcon(ctx: CanvasRenderingContext2D, name: string, x: number, y: number, colour: string, size: number): void {
  const paths = HUD_ICONS[name as HudIconName] as readonly string[] | undefined;
  if (paths === undefined || typeof Path2D === 'undefined') return;
  ctx.save();
  ctx.translate(x, y);
  ctx.scale(size / 32, size / 32);
  ctx.strokeStyle = colour; ctx.lineWidth = 2.5; ctx.lineCap = 'round'; ctx.lineJoin = 'round';
  for (const d of paths) ctx.stroke(new Path2D(d));
  ctx.restore();
}

/** Chips in a row centred on `x`, their bottom at `bottom`, icons `size` px; with `text` each draws its words after its icon. */
function drawChips(ctx: CanvasRenderingContext2D, chips: readonly StandingChip[], x: number, bottom: number, text: boolean, size = ICON): number {
  ctx.font = FONT;
  const widths = chips.map((c) => size + (text ? PAD + ctx.measureText(chipText(c)).width : 0) + 2 * PAD);
  const total = widths.reduce((s, w) => s + w, 0) + GAP * (chips.length - 1);
  let left = x - total / 2;
  const top = bottom - (size + 2 * PAD);
  chips.forEach((c, i) => {
    ctx.fillStyle = 'rgba(12, 14, 20, 0.85)';
    ctx.strokeStyle = c.kind === 'gains' ? c.colour : 'rgba(139, 147, 161, 0.6)';
    ctx.lineWidth = 1;
    ctx.beginPath(); ctx.roundRect?.(left, top, widths[i]!, size + 2 * PAD, 4); ctx.fill(); ctx.stroke();
    drawIcon(ctx, c.icon, left + PAD, top + PAD, c.colour, size);
    if (text) { ctx.fillStyle = c.colour; ctx.textAlign = 'left'; ctx.textBaseline = 'middle'; ctx.fillText(chipText(c), left + PAD + size + PAD, top + PAD + size / 2); }
    left += widths[i]! + GAP;
  });
  return top;
}

/** The terrain icons over the focused unit (UnitMarkerNodes: only the selected or hovered unit), above its first model and the name label. */
export function standingIconsOverlay(scene: Scene, unitId: string, icons: readonly StandingChip[], labelLines: number): Overlay | null {
  if (icons.length === 0) return null;
  return (ctx, project, pixelsPerInch) => {
    const first = scene.models.find((m) => m.unitId === unitId);
    if (first === undefined) return;
    const at = project(first.centre);
    const r = (first.circle.kind === 'circle' ? first.circle.radius : 0.5) * pixelsPerInch;
    ctx.save();
    drawChips(ctx, icons, at.x, at.y - r - 8 - labelLines * LINE - PAD, false, TERRAIN_ICON);
    ctx.restore();
  };
}

/** The preview panel over the ghosts' centroid: the heading, then its chips with their words. Always drawn while the ghosts are down. */
export function standingPreviewOverlay(view: StandingView): Overlay {
  return (ctx, project) => {
    const at = project(view.anchor);
    ctx.save();
    const top = drawChips(ctx, view.chips, at.x, at.y - 24, true);
    ctx.font = FONT; ctx.textAlign = 'center'; ctx.textBaseline = 'bottom';
    ctx.lineWidth = 3; ctx.strokeStyle = 'rgba(0, 0, 0, 0.85)'; ctx.strokeText(view.heading, at.x, top - PAD);
    ctx.fillStyle = '#c9ced8'; ctx.fillText(view.heading, at.x, top - PAD);
    ctx.restore();
  };
}

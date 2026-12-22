// viewer/src/lib/play/standingPreview.ts
// client/src/Core/StandingPreview.cs and the terrain half of UnitMarkers.cs (terrain standing spec): the terrain a unit stands in, as icons over
// the selected or hovered unit (ModelFacts.standing), and the preview over a placement's ghosts, the server's StandingTerms measured by the
// WebAssembly Geometry (Standing.Measure), with the card's lines. The browser decides no rule: the volumes and the count needed are the server's.

import type { Scene } from '../board/frame';
import type { Overlay } from '../board/interaction';
import type { Geometry, PlacedModel } from '../geometry';
import type { Projection } from '../live/apply';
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

/** UnitMarkers.BadgeInk: a badge's dark edge and glyph. */
export const BADGE_INK = '#101418';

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

/** UnitMarkers.ConditionBadges: the conditions drawn as a badge, as the terrain's are, over every unit carrying one (focused or not), with the
 *  badge's fill. Fatigued is Paul Tol's grey, a colour-blind-safe neutral no terrain effect uses, behind the hourglass. */
export const CONDITION_BADGES: Readonly<Record<string, { readonly colour: string; readonly word: string }>> = {
  fatigued: { colour: '#BBBBBB', word: 'Fatigued' },
};

/** UnitMarkers.Condition: the badges of a unit's conditions (its own and its models'), in name order. */
export function conditionBadges(conditions: Iterable<string>): StandingChip[] {
  return [...new Set(conditions)].filter((c) => c in CONDITION_BADGES).sort()
    .map((c) => ({ kind: 'gains', name: c, icon: c, colour: CONDITION_BADGES[c]!.colour, word: CONDITION_BADGES[c]!.word }));
}

/** conditionBadges of a unit in the projection: its own conditions and those of its models on the table. */
export function conditionBadgesOf(p: Projection, unitId: string): StandingChip[] {
  const u = p.units.get(unitId);
  if (u === undefined) return [];
  return conditionBadges([...u.conditions, ...[...p.models.values()].filter((m) => m.unitId === unitId && m.location.kind === 'table').flatMap((m) => [...m.conditions])]);
}

/** The terrain badges' icon, over a focused unit and over a placement's ghosts (UnitMarkers.TerrainIconSize). */
export const TERRAIN_ICON = 18;
const PAD = 4, GAP = 8, LINE = 16;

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

/** Ui.TerrainBadge: badges in a row centred on `x`, their bottom at `bottom`, each filled with its colour, a dark edge and glyph and a soft shadow, so
 *  it reads over any terrain, zone or model. */
function drawBadges(ctx: CanvasRenderingContext2D, chips: readonly StandingChip[], x: number, bottom: number): void {
  const side = TERRAIN_ICON + 2 * PAD;
  let left = x - (chips.length * side + GAP * (chips.length - 1)) / 2;
  const top = bottom - side;
  for (const c of chips) {
    ctx.save();
    ctx.shadowColor = 'rgba(0, 0, 0, 0.55)'; ctx.shadowBlur = 3;
    ctx.fillStyle = c.colour; ctx.strokeStyle = BADGE_INK; ctx.lineWidth = 2;
    ctx.beginPath(); ctx.roundRect?.(left, top, side, side, 6); ctx.fill();
    ctx.shadowColor = 'transparent'; ctx.stroke();
    ctx.restore();
    drawIcon(ctx, c.icon, left + PAD, top + PAD, BADGE_INK, TERRAIN_ICON);
    left += side + GAP;
  }
}

/** A unit's badges (UnitMarkerNodes): the terrain it stands in while focused, then its condition badges, above its first model and the name label. */
export function standingIconsOverlay(scene: Scene, unitId: string, icons: readonly StandingChip[], labelLines: number): Overlay | null {
  if (icons.length === 0) return null;
  return (ctx, project, pixelsPerInch) => {
    const first = scene.models.find((m) => m.unitId === unitId);
    if (first === undefined) return;
    const at = project(first.centre);
    const r = (first.circle.kind === 'circle' ? first.circle.radius : 0.5) * pixelsPerInch;
    ctx.save();
    drawBadges(ctx, icons, at.x, at.y - r - 8 - labelLines * LINE - PAD);
    ctx.restore();
  };
}

/** The preview over the ghosts' centroid: a badge per effect they would stand in, the same as over a unit; none when they would stand in none. What
 *  it would leave, cover short of its count and open ground are the card's lines (standingLines). Always drawn while the ghosts are down. */
export function standingPreviewOverlay(view: StandingView): Overlay | null {
  const gains = view.chips.filter((c) => c.kind === 'gains');
  if (gains.length === 0) return null;
  return (ctx, project) => {
    const at = project(view.anchor);
    ctx.save();
    drawBadges(ctx, gains, at.x, at.y - 24);
    ctx.restore();
  };
}

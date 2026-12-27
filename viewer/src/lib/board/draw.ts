import { around, circle, haloText, line, path, ringOutside, shapeCentre, SMALL_FONT } from './canvas';
import { chipOf, type MarkerShape, type Scene } from './frame';
import type { Overlay } from './interaction';
import { GLOW, teamColour } from './palette';
import { BOARD_DEFAULTS, type BoardColours, LABEL_SCALE, labelText, terrainStyle, withAlpha } from './style';
import type { Glow } from '../play/decisionBox';
import { type View, type Point, type Viewport, gridStep, toScreen } from './transform';

const WARNING = '#ffc44e';
const RIM = 'rgba(0, 0, 0, 0.45)';
/** The activated ring's width in inches beyond the base (Godot's ModelMarks.BandGap + BandWidth). */
const ACTIVATED_WIDTH = 0.2;

export type DrawOptions = {
  readonly selected: ReadonlySet<string>;
  readonly hovered?: string | undefined;
  /** A model's real base outline, or a circle as wide as its longer side. */
  readonly models: 'bases' | 'circles';
  /** Drawn after the scene, in table inches. */
  readonly overlays?: readonly Overlay[];
  readonly showGrid: boolean;
  readonly showZones: boolean;
  /** Terrain and marker names (when zoomed in or selected) and a model's wound and condition tags. */
  readonly showLabels: boolean;
  /** What a model glows in (the open Ask's pieces, a hovered option's, a pick's ghost); null draws none. */
  readonly glow?: ((modelId: string, unitId: string) => Glow | null) | undefined;
  /** A label over a model's base: a casualty pick's ✕. */
  readonly marks?: ReadonlyMap<string, string> | undefined;
  /** Models in breach (PieceNode.SetWarning): their circle in the warning colour. */
  readonly warned?: ReadonlySet<string> | undefined;
  /** Models that cannot shoot the sight check's target: drawn darkened. */
  readonly dimmed?: ReadonlySet<string> | undefined;
  /** The theme's board colours (style.ts boardColoursOf); default Sci-fi's. */
  readonly colours?: BoardColours | undefined;
};

type Ctx = CanvasRenderingContext2D;
type At = (x: number, y: number) => { x: number; y: number };

export function draw(ctx: Ctx, scene: Scene, view: View, viewport: Viewport, options: DrawOptions): void {
  const c = options.colours ?? BOARD_DEFAULTS;
  const at: At = (x, y) => toScreen(view, scene.table, { x, y });
  const named = options.showLabels && view.scale >= LABEL_SCALE;

  ctx.save();
  ctx.clearRect(0, 0, viewport.width, viewport.height);
  table(ctx, scene, view, at, c, options.showGrid);
  if (options.showZones) zones(ctx, scene, view);
  terrain(ctx, scene, view, at, c, options, named);
  markers(ctx, scene, view, at, c, options, named);
  for (const model of scene.models) if (model.activated) drawActivated(ctx, model, scene, view, c, options);  // every band under every base
  for (const model of scene.models) drawModel(ctx, model, scene, view, at, c, options);
  for (const overlay of options.overlays ?? []) {
    ctx.save();
    overlay(ctx, (p) => toScreen(view, scene.table, p), view.scale);
    ctx.restore();
  }
  ctx.restore();
}

function table(ctx: Ctx, scene: Scene, view: View, at: At, c: BoardColours, grid: boolean): void {
  const { width, length } = scene.table;
  const origin = at(0, length);
  ctx.fillStyle = c.bg;
  ctx.fillRect(origin.x, origin.y, width * view.scale, length * view.scale);
  if (grid) {
    const step = gridStep(view);
    ctx.lineWidth = 1;
    for (let x = step; x < width - 1e-9; x += step) {
      ctx.strokeStyle = x % 12 === 0 ? c.gridMajor : c.grid;
      line(ctx, at(x, 0), at(x, length));
    }
    for (let y = step; y < length - 1e-9; y += step) {
      ctx.strokeStyle = y % 12 === 0 ? c.gridMajor : c.grid;
      line(ctx, at(0, y), at(width, y));
    }
  }
  ctx.strokeStyle = c.edge;
  ctx.lineWidth = 1.5;
  ctx.strokeRect(origin.x, origin.y, width * view.scale, length * view.scale);
}

/** A deployment zone: a tinted band in its team's colour with a solid edge. */
function zones(ctx: Ctx, scene: Scene, view: View): void {
  for (const zone of scene.zones) {
    const colour = teamColour(zone.teamOrdinal);
    for (const polygon of zone.polygons) {
      path(ctx, polygon, view, scene.table);
      ctx.fillStyle = withAlpha(colour, 0.12);
      ctx.fill();
      ctx.strokeStyle = withAlpha(colour, 0.7);
      ctx.lineWidth = 1.5;
      ctx.stroke();
    }
  }
}

function terrain(ctx: Ctx, scene: Scene, view: View, at: At, c: BoardColours, o: DrawOptions, named: boolean): void {
  for (const piece of scene.terrain) {
    const style = terrainStyle(piece.kind, piece.declarations);
    const picked = o.selected.has(piece.id);
    path(ctx, piece.shape, view, scene.table);
    ctx.fillStyle = picked ? style.picked : style.fill;     // selected: each volume tinted in its strongest effect's colour
    ctx.fill();
    ctx.strokeStyle = RIM;                          // a dark rim under the edge separates a piece from any table colour
    ctx.lineWidth = style.width + 2;
    ctx.stroke();
    ctx.strokeStyle = picked ? c.select : style.stroke;
    ctx.lineWidth = picked ? 2.5 : style.width;
    ctx.stroke();
  }
  // One name per piece, over its first volume.
  const labelled = new Set<string>();
  for (const piece of scene.terrain) {
    if (labelled.has(piece.id) || !(named || (o.showLabels && o.selected.has(piece.id)))) continue;
    labelled.add(piece.id);
    const centre = shapeCentre(piece.shape);
    haloText(ctx, labelText(piece.label), at(centre.x, centre.y), c.label, withAlpha(c.bg, 0.75));
  }
}

/** An objective marker: a washed disc, a ring and a centre dot, in its controller's colour or neutral. */
function markers(ctx: Ctx, scene: Scene, view: View, at: At, c: BoardColours, o: DrawOptions, named: boolean): void {
  for (const marker of scene.markers) {
    const p = at(marker.centre.x, marker.centre.y);
    const radius = Math.max(5, marker.radius * view.scale);
    const colour = marker.teamOrdinal !== undefined ? teamColour(marker.teamOrdinal) : c.label;
    const picked = o.selected.has(marker.id);
    if (marker.reach !== undefined && marker.reach > 0) forecastRing(ctx, p, marker.reach * view.scale, colour, marker.look);
    circle(ctx, p, radius);
    ctx.fillStyle = withAlpha(c.bg, 0.55);
    ctx.fill();
    ctx.fillStyle = withAlpha(colour, marker.teamOrdinal !== undefined ? 0.35 : 0.14);
    ctx.fill();
    ctx.strokeStyle = picked ? c.select : colour;
    ctx.lineWidth = picked ? 3 : 2.5;
    ctx.stroke();
    circle(ctx, p, Math.max(1.5, radius * 0.5));
    ctx.lineWidth = 1.5;
    ctx.stroke();
    circle(ctx, p, Math.max(1.5, radius * 0.16));
    ctx.fillStyle = colour;
    ctx.fill();
    if (named || (o.showLabels && picked)) {
      const text = labelText(marker.label, '');
      if (text.length > 0) haloText(ctx, text, { x: p.x, y: p.y - radius - 9 }, c.label, withAlpha(c.bg, 0.75), SMALL_FONT);
    }
  }
  for (const marker of scene.markers) {                     // the chips over everything the markers drew
    const chip = chipOf(marker);
    if (chip !== null) drawChip(ctx, at(chip.centre.x, chip.centre.y), Math.max(CHIP_MIN_PX, chip.half * view.scale), marker.look!.chipTeams, c);
  }
}

/** The marker range ring (objective standing spec): thin solid in the holder's colour when nobody counts, thick in the team's colour that takes
 *  or keeps the marker, dashed with the contesting teams' colours taking turns. A base edge on the ring is in range. */
function forecastRing(ctx: Ctx, p: { x: number; y: number }, r: number, colour: string, look: MarkerShape['look']): void {
  if (look === undefined || look.ring === 'plain' || look.ringTeams.length === 0) {
    circle(ctx, p, r); ctx.strokeStyle = withAlpha(colour, 0.8); ctx.lineWidth = 1.5; ctx.stroke();
    return;
  }
  ctx.lineWidth = 4;
  if (look.ring === 'team') { circle(ctx, p, r); ctx.strokeStyle = teamColour(look.ringTeams[0]!); ctx.stroke(); return; }
  const teams = look.ringTeams;
  const dashes = Math.max(teams.length, Math.round((2 * Math.PI * r) / 15 / teams.length) * teams.length);
  const step = (2 * Math.PI) / dashes;
  for (let i = 0; i < dashes; i++) {
    ctx.beginPath(); ctx.arc(p.x, p.y, r, i * step, i * step + step * 0.66);
    ctx.strokeStyle = teamColour(teams[i % teams.length]!); ctx.stroke();
  }
}

/** The chip's smallest half-size on screen, px. */
const CHIP_MIN_PX = 11;

/** The objective icon (three rings) on a dark square framed in the label colour, in the incoming team's colour or split left and right (more
 *  teams: equal slices from the top) for a contest. */
function drawChip(ctx: Ctx, p: { x: number; y: number }, half: number, teams: readonly number[], c: BoardColours): void {
  ctx.fillStyle = withAlpha(c.bg, 0.92); ctx.strokeStyle = c.label; ctx.lineWidth = 1.5;
  ctx.beginPath(); ctx.roundRect(p.x - half, p.y - half, half * 2, half * 2, half * 0.25); ctx.fill(); ctx.stroke();
  const scale = (half * 0.82) / 13;
  const slice = (2 * Math.PI) / teams.length;
  teams.forEach((t, k) => {
    // Two teams: the left half the first, the right the second; otherwise slice k clockwise from the top.
    const [a0, a1] = teams.length === 2 ? (k === 0 ? [Math.PI / 2, Math.PI * 1.5] : [-Math.PI / 2, Math.PI / 2])
      : [-Math.PI / 2 + k * slice, -Math.PI / 2 + (k + 1) * slice];
    ctx.strokeStyle = teamColour(t); ctx.fillStyle = teamColour(t); ctx.lineWidth = Math.max(1.5, 2.2 * scale);
    for (const radius of [12, 6]) { ctx.beginPath(); ctx.arc(p.x, p.y, radius * scale, a0, a1); ctx.stroke(); }
    ctx.beginPath(); ctx.moveTo(p.x, p.y); ctx.arc(p.x, p.y, Math.max(1.5, 1.6 * scale), a0, a1); ctx.closePath(); ctx.fill();
  });
}

function drawModel(ctx: Ctx, model: Scene['models'][number], scene: Scene, view: View, at: At, c: BoardColours, o: DrawOptions): void {
  const colour = o.warned?.has(model.id) === true ? WARNING : teamColour(model.teamOrdinal);
  const circles = o.models === 'circles';
  const picked = o.selected.has(model.id);
  const centre = at(model.centre.x, model.centre.y);
  const radius = (model.circle.kind === 'circle' ? model.circle.radius : 0.5) * view.scale;
  const band = model.activated ? activatedWidth(view) : 0;         // the Ask's glow and the pick ring sit beyond the activated band
  path(ctx, circles ? model.circle : model.shape, view, scene.table);
  ctx.fillStyle = withAlpha(colour, 0.88);
  ctx.fill();
  if (o.dimmed?.has(model.id) === true) { ctx.fillStyle = 'rgba(0, 0, 0, 0.55)'; ctx.fill(); }
  ctx.strokeStyle = model.id === o.hovered && !picked ? c.label : RIM;
  ctx.lineWidth = model.elevated ? 2 : 1.25;
  if (model.elevated) ctx.setLineDash([2, 2]);
  ctx.stroke();
  ctx.setLineDash([]);
  const glow = o.glow?.(model.id, model.unitId) ?? null;
  // In circles the rings go round the circle; drawing bases, round the base itself, so touching bases never look overlapped.
  const ring = (r: number): void => { if (circles || model.shape.kind === 'circle') circle(ctx, centre, r); else around(ctx, model.shape, view, scene.table, r - radius); };
  if (glow !== null) {
    ring(Math.max(5, radius + 3 + band));
    ctx.strokeStyle = GLOW[glow];
    ctx.lineWidth = 3;
    ctx.stroke();
  }
  if (picked) {                                                    // outside an Ask's glow, so a picked model stays outlined in a move
    ring(glow === null ? radius + 2.5 + band : Math.max(5, radius + 3 + band) + 3.5);
    ctx.strokeStyle = c.select;
    ctx.lineWidth = 2;
    ctx.stroke();
  }
  if (model.facing !== null && radius >= 4) {
    const [from, to] = model.facing;
    const end = circles ? tickEnd(model) : to;
    const start = { x: from.x + (end.x - from.x) * 0.45, y: from.y + (end.y - from.y) * 0.45 };
    ctx.strokeStyle = 'rgba(0, 0, 0, 0.6)';
    ctx.lineWidth = Math.min(2.5, Math.max(1.25, radius / 5));
    ctx.lineCap = 'round';
    line(ctx, at(start.x, start.y), at(end.x, end.y));
    ctx.lineCap = 'butt';
  }
  const mark = o.marks?.get(model.id);
  if (mark !== undefined) haloText(ctx, mark, centre, '#ff6b5c', withAlpha(c.bg, 0.8), 'bold 14px system-ui, sans-serif');
  if (model.carries === true) drawCarried(ctx, { x: centre.x + radius * 0.75, y: centre.y - radius * 0.75 }, Math.max(7, radius * 0.45));
  if (view.scale > 6) {
    const tags = o.showLabels
      ? [model.wounds > 0 ? `-${model.wounds}` : '', ...model.conditions.map((x) => x[0]!.toUpperCase())].filter(Boolean).join(' ')
      : '';
    if (tags.length > 0) haloText(ctx, tags, { x: centre.x, y: centre.y - radius - 7 }, c.label, withAlpha(c.bg, 0.8), SMALL_FONT);
    if (model.z > 0.01) haloText(ctx, `${+model.z.toFixed(1)}"`, { x: centre.x, y: centre.y + radius + 7 }, c.label, withAlpha(c.bg, 0.8), SMALL_FONT);
  }
}

/** The badge of a unit that carries an objective marker: the objective icon's rings in dark ink on the neutral marker's gold (CarriedMarkers.Badge). */
function drawCarried(ctx: Ctx, at: Point, radius: number): void {
  circle(ctx, at, radius);
  ctx.fillStyle = '#F2CC33';
  ctx.fill();
  ctx.strokeStyle = '#101418';
  ctx.lineWidth = Math.max(1.25, radius * 0.14);
  ctx.stroke();
  circle(ctx, at, radius * 0.55);
  ctx.stroke();
  circle(ctx, at, radius * 0.18);
  ctx.fillStyle = '#101418';
  ctx.fill();
}

/** The activated band's width on screen: ACTIVATED_WIDTH inches, at least 2.5 px. */
function activatedWidth(view: View): number {
  return Math.max(2.5, ACTIVATED_WIDTH * view.scale);
}

/** The activated band round the outside of a model's base, drawn before any base so a neighbour's band never covers a base. */
function drawActivated(ctx: Ctx, model: Scene['models'][number], scene: Scene, view: View, c: BoardColours, o: DrawOptions): void {
  ctx.strokeStyle = c.activated;
  ringOutside(ctx, o.models === 'circles' ? model.circle : model.shape, view, scene.table, activatedWidth(view));
}

/** Where a model's facing tick ends on its circle's edge. */
function tickEnd(model: Scene['models'][number]): { x: number; y: number } {
  const [from, to] = model.facing!;
  if (model.circle.kind !== 'circle') return to;
  const length = Math.hypot(to.x - from.x, to.y - from.y);
  if (length === 0) return to;
  const k = model.circle.radius / length;
  return { x: from.x + (to.x - from.x) * k, y: from.y + (to.y - from.y) * k };
}

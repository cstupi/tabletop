// viewer/src/lib/setup/catalog.ts
// BuiltinCatalog's terrain entries and Place (client/src/Core/BuiltinCatalog.cs, libs/Tabletop.Content/BuiltinTerrain.cs), ported. A
// placement of a built-in names the terrain id as its mesh (Godot's VisualRef.OfBuiltin(name)) and copies the volumes, so a later
// catalog never changes a placed piece.

import packedCatalog from '@builtin-catalog';
import type { Api } from '../api/client';
import { DECLARATIONS } from '../board/palette';
import type { Point3, TableState, TerrainPlacement, TerrainVolume, Volume, Yaw } from '../protocol/wire.generated';

/** A built-in piece: its volumes, and the terrain list's heading it stands under where the entry names one. Another look of a piece carries
 *  that piece's id as `lookOf` and its own name as `look`. */
export interface BuiltinTerrain {
  readonly id: string; readonly label: string; readonly volumes: readonly Volume[]; readonly group?: string; readonly lookOf?: string; readonly look?: string;
  /** The board textures its mesh suits; none suits every one. */
  readonly boards?: readonly string[];
}
export interface Catalog { readonly terrain: ReadonlyMap<string, BuiltinTerrain>; readonly textures: readonly string[] }

const NAME = /^[a-z0-9][a-z0-9-]{0,63}$/;

interface Raw {
  meshes?: unknown; textures?: unknown; terrain?: unknown;
}
interface RawVolume {
  kind?: unknown; footprint?: { kind?: unknown; a?: unknown; b?: unknown }; offset?: { x?: unknown; y?: unknown }; yaw?: unknown;
  bottom?: unknown; top?: unknown; declarations?: unknown; notes?: unknown;
}
interface RawTerrain extends RawVolume {
  id?: unknown; label?: unknown; mesh?: unknown; group?: unknown; looks?: unknown; boards?: unknown; volumes?: unknown; size?: { a?: unknown; b?: unknown; top?: unknown };
}

const names = (value: unknown, what: string): string[] => {
  const list = Array.isArray(value) ? value : [];
  for (const n of list) if (typeof n !== 'string' || !NAME.test(n)) throw new Error(`The ${what} name '${String(n)}' is not a name.`);
  if (new Set(list).size !== list.length) throw new Error(`A ${what} is listed twice.`);
  return list as string[];
};
const inRange = (n: unknown, max: number): n is number => typeof n === 'number' && n > 0 && n <= max;

/** TableState.MaxVolumesPerPiece: the most volumes one piece holds. */
export const MAX_VOLUMES = 32;
/** How far past its size a volume may reach: the rounding of a turned one's corners. */
const WITHIN = 1e-6;

/** One volume of an entry; `what` names it in a fault. */
function readVolume(what: string, v: RawVolume): Volume {
  if (typeof v.notes === 'string' && v.notes.length > 500) throw new Error(`${what} has notes over 500 characters.`);
  if (v.kind !== 'solid' && v.kind !== 'area') throw new Error(`${what} has kind '${String(v.kind)}', not solid or area.`);
  const f = v.footprint;
  const footprint = f?.kind === 'circle' && inRange(f.a, 144) ? { kind: 'circle' as const, a: f.a, b: f.a }
    : f?.kind === 'rect' && inRange(f.a, 144) && inRange(f.b, 144) ? { kind: 'rect' as const, a: f.a, b: f.b }
    : fail(`${what} has no circle or rect footprint with positive sizes up to 144".`);
  if (!inRange(v.top, 144)) throw new Error(`${what} has top ${String(v.top)}, not above 0 and up to 144".`);
  const bottom = v.bottom ?? 0;
  if (typeof bottom !== 'number' || !(bottom >= 0 && bottom < v.top)) throw new Error(`${what} has bottom ${String(bottom)}, not from 0 and under its top ${v.top}.`);
  const x = v.offset?.x ?? 0, y = v.offset?.y ?? 0, yaw = v.yaw ?? 0;
  if (typeof x !== 'number' || typeof y !== 'number' || typeof yaw !== 'number') throw new Error(`${what} has an offset or a yaw that is not a number.`);
  const declared = Array.isArray(v.declarations) ? (v.declarations as unknown[]) : [];
  for (const d of declared) {
    if (!DECLARATIONS.includes(d as (typeof DECLARATIONS)[number])) throw new Error(`${what} declares '${String(d)}', which is not a terrain declaration.`);
  }
  return {
    kind: v.kind, footprint, offset: { x, y, length: Math.hypot(x, y) }, yaw: { degrees: yaw }, bottom, top: v.top,
    declarations: declarationsWire(declared as string[]), ...(typeof v.notes === 'string' ? { notes: v.notes } : {}),
  };
}

/** How far the volume, its offset and yaw counted, reaches from the piece's origin along x and y. */
function reach(v: Volume): [number, number] {
  const turn = (v.yaw.degrees * Math.PI) / 180, cos = Math.abs(Math.cos(turn)), sin = Math.abs(Math.sin(turn)), f = v.footprint;
  const [hx, hy] = f.kind === 'circle' ? [f.a, f.a] : [(cos * f.a + sin * f.b) / 2, (sin * f.a + cos * f.b) / 2];
  return [Math.abs(v.offset.x) + hx, Math.abs(v.offset.y) + hy];
}

/** The width and length of the box centred on the piece's origin that holds the volumes (TerrainSize.Around). */
export const sizeAround = (volumes: readonly Volume[]): [number, number] =>
  [2 * Math.max(...volumes.map((v) => reach(v)[0])), 2 * Math.max(...volumes.map((v) => reach(v)[1]))];

/** Whether the volume lies in a box a × b × top centred on the piece's origin. */
function inside(v: Volume, a: number, b: number, top: number): boolean {
  const [x, y] = reach(v);
  return 2 * x <= a + WITHIN && 2 * y <= b + WITHIN && v.top <= top + WITHIN;
}

/** An entry's volumes: its own shape from the table up, or its `volumes`, each inside its `size`. */
function volumesOf(id: string, t: RawTerrain): Volume[] {
  if (!Array.isArray(t.volumes) || t.volumes.length === 0) {
    if (t.size != null) throw new Error(`Terrain '${id}' has a size but no volumes.`);
    return [readVolume(`Terrain '${id}'`, { kind: t.kind, footprint: t.footprint, top: t.top, declarations: t.declarations, notes: t.notes })];
  }
  if (t.kind != null || t.footprint != null || t.top != null || t.declarations != null || t.notes != null) {
    throw new Error(`Terrain '${id}' has volumes and a shape of its own: kind, footprint, top, declarations and notes go in each volume.`);
  }
  const a = t.size?.a, b = t.size?.b, top = t.size?.top;
  if (!inRange(a, 144) || !inRange(b, 144) || !inRange(top, 144)) throw new Error(`Terrain '${id}' has volumes but no size with a, b and top above 0 and up to 144".`);
  if (t.volumes.length > MAX_VOLUMES) throw new Error(`Terrain '${id}' has ${t.volumes.length} volumes, over ${MAX_VOLUMES}.`);
  const volumes = (t.volumes as (RawVolume | null)[]).map((v, i) => readVolume(`Terrain '${id}' volume ${i + 1}`, v ?? {}));
  const out = volumes.findIndex((v) => !inside(v, a, b, top));
  if (out >= 0) throw new Error(`Terrain '${id}' volume ${out + 1} reaches outside its size.`);
  return volumes;
}

/** BuiltinCatalog.Parse's terrain and texture checks; throws Error naming the first fault (Godot's messages). */
export function parseCatalog(json: unknown): Catalog {
  if (typeof json !== 'object' || json === null) throw new Error('The catalog is empty.');
  const raw = json as Raw;
  const meshes = names(raw.meshes, 'mesh');
  const textures = names(raw.textures, 'texture');
  if (meshes.length === 0) throw new Error('The catalog names no mesh.');
  if (textures.length === 0) throw new Error('The catalog names no texture.');
  if (!Array.isArray(raw.terrain)) throw new Error('The catalog has no terrain.');
  const terrain = new Map<string, BuiltinTerrain>();
  for (const t of raw.terrain as RawTerrain[]) {
    const id = typeof t.id === 'string' && NAME.test(t.id) ? t.id : fail(`Terrain id '${String(t.id)}' is not a name.`);
    if (terrain.has(id)) throw new Error(`Terrain '${id}' is listed twice.`);
    if (typeof t.label !== 'string' || t.label.trim() === '' || t.label.length > 64) throw new Error(`Terrain '${id}' has no label, or one over 64 characters.`);
    if (typeof t.mesh !== 'string' || !meshes.includes(t.mesh)) throw new Error(`Terrain '${id}' names mesh '${String(t.mesh)}', which the catalog does not list.`);
    if (t.group != null && (typeof t.group !== 'string' || t.group.trim() === '' || t.group.length > 64)) throw new Error(`Terrain '${id}' has a blank group, or one over 64 characters.`);
    const piece: BuiltinTerrain = { id, label: t.label, volumes: volumesOf(id, t), ...(typeof t.group === 'string' ? { group: t.group } : {}), ...suited(id, t.boards) };
    terrain.set(id, piece);
    for (const l of (Array.isArray(t.looks) ? t.looks : []) as ({ id?: unknown; label?: unknown; mesh?: unknown; boards?: unknown } | null)[]) {
      const look = typeof l?.id === 'string' && NAME.test(l.id) ? l.id : fail(`Terrain '${id}' has a look whose id '${String(l?.id ?? '')}' is not a name.`);
      if (terrain.has(look)) throw new Error(`Terrain '${look}' is listed twice.`);
      if (typeof l?.label !== 'string' || l.label.trim() === '' || l.label.length > 64) throw new Error(`Terrain '${look}' has no label, or one over 64 characters.`);
      if (typeof l.mesh !== 'string' || !meshes.includes(l.mesh)) throw new Error(`Terrain '${look}' names mesh '${String(l.mesh ?? '')}', which the catalog does not list.`);
      const { boards: _, ...shared } = piece;
      terrain.set(look, { ...shared, id: look, lookOf: id, look: l.label, ...suited(look, l.boards) });
    }
  }
  if (terrain.size === 0) throw new Error('The catalog has no terrain.');
  return { terrain, textures };
}

/** The boards an entry or look names; none named suits every board. */
function suited(id: string, boards: unknown): { boards?: string[] } {
  if (!Array.isArray(boards)) return {};
  if (boards.length === 0) throw new Error(`Terrain '${id}' suits no board.`);
  for (const b of boards) if (typeof b !== 'string' || !NAME.test(b)) throw new Error(`Terrain '${id}' suits a board '${String(b ?? '')}' that is not a name.`);
  return { boards: boards as string[] };
}

function fail(message: string): never { throw new Error(message); }

/** GET /v1/builtin, else (404) the packed file: the catalog in use, as Godot's BuiltinContent. */
export async function loadCatalog(api: Api, packed: unknown = packedCatalog): Promise<Catalog> {
  return parseCatalog((await api.builtinCatalog()) ?? packed);
}

/** The wire's [Flags] string: canonical order (palette DECLARATIONS), ", "-joined, "none" when empty. */
export function declarationsWire(declared: readonly string[]): string {
  const present = DECLARATIONS.filter((d) => declared.includes(d));
  return present.length === 0 ? 'none' : present.join(', ');
}

/** BuiltinTerrain.LooksOf: the piece's looks, itself first, in the catalog's order; the same list from any of them. */
export function looksOf(id: string, catalog: Catalog): BuiltinTerrain[] {
  const piece = catalog.terrain.get(id);
  return piece === undefined ? [] : [...catalog.terrain.values()].filter((t) => (t.lookOf ?? t.id) === (piece.lookOf ?? piece.id));
}

/** BuiltinTerrain.Suits: whether the piece belongs on the board texture; a board that is not a built-in suits every piece. */
const suits = (piece: BuiltinTerrain, board: string | undefined): boolean => board === undefined || piece.boards === undefined || piece.boards.includes(board);

/** BuiltinTerrain.NextLook: of the looks that suit the board (all when none does) the one fewest pieces have, the first of those in the catalog's order. */
export function nextLook(entry: BuiltinTerrain, catalog: Catalog, table: Pick<TableState, 'texture' | 'terrain'>): BuiltinTerrain {
  const count = (l: BuiltinTerrain) => table.terrain.filter((t) => t.mesh.builtin === l.id).length;
  const looks = looksOf(entry.id, catalog), fitting = looks.filter((l) => suits(l, table.texture.builtin));
  return (fitting.length > 0 ? fitting : looks).reduce((least, l) => (count(l) < count(least) ? l : least));
}

/** BuiltinTerrain.Themed: the terrain on this board, each piece whose look does not suit it in the next that does. */
export function themed(terrain: readonly TerrainPlacement[], board: string | undefined, catalog: Catalog): TerrainPlacement[] {
  const on = [...terrain];
  on.forEach((t, i) => {
    const piece = t.mesh.builtin === undefined ? undefined : catalog.terrain.get(t.mesh.builtin);
    if (piece !== undefined && !suits(piece, board)) on[i] = { ...t, mesh: { builtin: nextLook(piece, catalog, { texture: { builtin: board }, terrain: on }).id } };
  });
  return on;
}

/** BuiltinCatalog.Place: a new placement of the built-in with the entry's volumes copied from the catalog, new ids. */
export function placeBuiltin(entry: BuiltinTerrain, position: Point3, yaw: Yaw, scale = 1): TerrainPlacement {
  return {
    id: crypto.randomUUID(), mesh: { builtin: entry.id }, position, yaw, scale,
    volumes: volumesOfBuiltin(entry),
  };
}

/** The built-in's volumes, each under a new id (Reset volumes). */
export const volumesOfBuiltin = (entry: BuiltinTerrain): TerrainVolume[] => entry.volumes.map((volume) => ({ id: crypto.randomUUID(), volume }));

/** AddLibraryTerrain: the asset's volumes with new ids, scale 1 (the asset's own scale is already in its mesh and volumes). */
export function placeAsset(assetId: string, volumes: readonly TerrainVolume[], position: Point3): TerrainPlacement {
  return {
    id: crypto.randomUUID(), mesh: { assetId }, position, yaw: { degrees: 0 }, scale: 1,
    volumes: volumes.map((v) => ({ id: crypto.randomUUID(), volume: v.volume })),
  };
}

/** TerrainLabel.NameOf: the built-in's label, else "Terrain". */
export function nameOf(piece: TerrainPlacement, catalog: Catalog): string {
  return (piece.mesh.builtin === undefined ? undefined : catalog.terrain.get(piece.mesh.builtin)?.label) ?? 'Terrain';
}

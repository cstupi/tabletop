// viewer/src/lib/setup/terrainGroups.ts
// The setup sidebar's terrain list: the catalog searched by name and grouped by what a piece does on the table, the order a table is
// balanced in (sight blockers, then impassable, dangerous, cover, difficult, then the rest); a piece whose catalog entry names a group
// stands under that heading instead, after the others. Also the words for textures and zone styles.

import { declarationsOf } from '../live/project';
import type { BuiltinTerrain, Catalog } from './catalog';
import { declarationWords, type TerrainWords } from './terrainCard';
import { effectOf, OPEN_GROUND } from '../play/terrainEffects';

export interface TerrainGroup { readonly title: string; readonly entries: readonly BuiltinTerrain[] }

/** A piece's group: the first of these declarations it carries, else Open ground. A group of one declaration is titled in the server's word. */
const GROUPS: readonly (readonly [string, readonly string[]])[] = [
  ['Blocks line of sight', ['blocks_line_of_sight']],
  ['Impassable', ['impassable']],
  ['Dangerous', ['dangerous', 'dangerous_on_rush_charge']],
  ['Cover', ['cover']],
  ['Difficult', ['difficult', 'steep']],
];
export const OPEN_GROUP = 'Open ground';

const titleOf = (title: string, given?: TerrainWords | null): string => {
  const names = GROUPS.find(([t]) => t === title)?.[1];
  return names?.length === 1 ? given?.[names[0]!] ?? title : title;
};

/** Everything any of the piece's volumes declares (BuiltinTerrain.Declarations). */
const declaredBy = (entry: BuiltinTerrain): Set<string> => new Set(entry.volumes.flatMap((v) => declarationsOf(v.declarations)));

const wordsOf = (entry: BuiltinTerrain, given?: TerrainWords | null): string[] => {
  const on = declaredBy(entry);
  return declarationWords(given).filter(([name]) => on.has(name)).map(([, word]) => word);
};

/** One line under a terrain row: its declarations in words (the server's where given), "Open" with none. */
export const terrainSummary = (entry: BuiltinTerrain, given?: TerrainWords | null): string => {
  const words = wordsOf(entry, given);
  return words.length === 0 ? 'Open' : words.join(', ');
};

/** True when every word of the query starts a word of the piece's name, its named group or its declarations. */
export function matches(entry: BuiltinTerrain, query: string, given?: TerrainWords | null): boolean {
  const wanted = query.toLowerCase().split(/\s+/).filter((w) => w !== '');
  const words = `${entry.label} ${entry.group ?? ''} ${wordsOf(entry, given).join(' ')}`.toLowerCase().split(/[^a-z0-9]+/).filter((w) => w !== '');
  return wanted.every((q) => words.some((w) => w.startsWith(q)));
}

/** The catalog's terrain matching the query, grouped and sorted by name; empty groups are left out. The groups the entries name come last, by title. */
export function terrainGroups(catalog: Catalog, query = '', given?: TerrainWords | null): TerrainGroup[] {
  const groups = new Map<string, BuiltinTerrain[]>([...GROUPS.map(([title]) => [title, []] as [string, BuiltinTerrain[]]), [OPEN_GROUP, []]]);
  const named = new Map<string, BuiltinTerrain[]>();
  for (const entry of catalog.terrain.values()) {
    if (entry.lookOf !== undefined || !matches(entry, query, given)) continue;
    if (entry.group !== undefined) { named.set(entry.group, [...(named.get(entry.group) ?? []), entry]); continue; }
    const on = declaredBy(entry);
    const title = GROUPS.find(([, names]) => names.some((n) => on.has(n)))?.[0] ?? OPEN_GROUP;
    groups.get(title)!.push(entry);
  }
  const byName = (list: BuiltinTerrain[]) => list.sort((a, b) => a.label.localeCompare(b.label));
  return [...groups].filter(([, list]) => list.length > 0).map(([title, list]) => ({ title: titleOf(title, given), entries: byName(list) }))
    .concat([...named].sort(([a], [b]) => a.localeCompare(b)).map(([title, list]) => ({ title, entries: byName(list) })));
}

/** A terrain group as a tile and legend dot (TerrainTiles.cs): its icon key, legend word and colour, its lead declaration's in TERRAIN_EFFECTS. */
export interface TerrainKind { readonly key: string; readonly legend: string; readonly colour: string }
export interface TerrainTile { readonly entry: BuiltinTerrain; readonly kind: TerrainKind; readonly summary: string }

/** A group's tile and legend dot in its lead declaration's icon and colour (terrainEffects.ts). */
const kindOfEffect = (name: string, legend: string): TerrainKind => {
  const e = name === OPEN_GROUND.name ? OPEN_GROUND : effectOf(name);
  return { key: e.icon, legend, colour: e.colour };
};

/** The six groups in the order a table is balanced; each a group of GROUPS above, then Open ground. */
export const TERRAIN_KINDS: readonly TerrainKind[] = [
  kindOfEffect('blocks_line_of_sight', 'Blocks sight'),
  kindOfEffect('impassable', 'Impassable'),
  kindOfEffect('dangerous', 'Dangerous'),
  kindOfEffect('cover', 'Cover'),
  kindOfEffect('difficult', 'Difficult'),
  kindOfEffect(OPEN_GROUND.name, 'Open'),
];

/** A piece's group: the first of GROUPS it carries a declaration of, else Open. */
export function kindOf(entry: BuiltinTerrain): TerrainKind {
  const on = declaredBy(entry);
  const at = GROUPS.findIndex(([, names]) => names.some((n) => on.has(n)));
  return TERRAIN_KINDS[at < 0 ? TERRAIN_KINDS.length - 1 : at]!;
}

/** The catalog as tiles, one for all a piece's looks: matching the query, the hidden groups left out, by group then name; the pieces of a named group last, by its title then name. */
export function terrainTiles(catalog: Catalog, query = '', hidden: ReadonlySet<string> = new Set(), given?: TerrainWords | null): TerrainTile[] {
  return [...catalog.terrain.values()].filter((e) => e.lookOf === undefined && matches(e, query, given))
    .map((entry) => ({ entry, kind: kindOf(entry), summary: terrainSummary(entry, given) }))
    .filter((t) => !hidden.has(t.kind.key))
    .sort((a, b) => Number(a.entry.group !== undefined) - Number(b.entry.group !== undefined)
      || (a.entry.group === undefined ? TERRAIN_KINDS.indexOf(a.kind) - TERRAIN_KINDS.indexOf(b.kind) : a.entry.group.localeCompare(b.entry.group!))
      || a.entry.label.localeCompare(b.entry.label));
}

/** A run of the tiles under one heading (TerrainTileSection); null for the pieces grouped by what they do. */
export interface TerrainTileSection { readonly heading: string | null; readonly tiles: readonly TerrainTile[] }

/** terrainTiles' tiles as the box lays them: those of no named group, without a heading, then each named group under its own. */
export function tileSections(tiles: readonly TerrainTile[]): TerrainTileSection[] {
  const sections = new Map<string | null, TerrainTile[]>();
  for (const t of tiles) { const key = t.entry.group ?? null; sections.set(key, [...(sections.get(key) ?? []), t]); }
  return [...sections].map(([heading, list]) => ({ heading, tiles: list }));
}

/** The legend's toggle: a dot hides its group, again shows it. */
export function toggleKind(hidden: ReadonlySet<string>, key: string): ReadonlySet<string> {
  const next = new Set(hidden);
  if (!next.delete(key)) next.add(key);
  return next;
}

/** A catalog name as words: "large-forest" → "Large forest". */
export const wordsOfName = (name: string): string => {
  const spaced = name.replaceAll('-', ' ').replaceAll('_', ' ');
  return spaced.charAt(0).toUpperCase() + spaced.slice(1);
};

/** The table textures by name: "grass" → "Grass". */
export const textureLabel = (name: string): string => wordsOfName(name);

/** Grimdark Future's deployment styles (p.22, p.50) by their rulebook names. */
const ZONE_STYLE_LABELS: Record<string, string> = {
  frontline: 'Frontline', 'ground-war': 'Ground War', 'side-battle': 'Side Battle', disordered: 'Disordered', spearhead: 'Spearhead',
  'opposing-forces': 'Opposing Forces', 'free-for-all': 'Free-for-all',
};
export const zoneStyleLabel = (style: string): string => ZONE_STYLE_LABELS[style] ?? wordsOfName(style);

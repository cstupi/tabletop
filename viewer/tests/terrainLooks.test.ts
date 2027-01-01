import { describe, expect, it } from 'vitest';
import { looksOf, nextLook, parseCatalog, placeBuiltin, themed } from '../src/lib/setup/catalog';
import { terrainGroups, terrainTiles } from '../src/lib/setup/terrainGroups';
import type { TerrainPlacement } from '../src/lib/protocol/wire.generated';

const hill = { id: 'hill', label: 'Hill', mesh: 'hill', kind: 'solid', footprint: { kind: 'circle', a: 3 }, top: 2, declarations: ['cover'] };
const pond = { ...hill, id: 'pond', label: 'Pond' };
const withLooks = (looks: unknown) => parseCatalog({ meshes: ['hill', 'rocky'], textures: ['grass'], terrain: [{ ...hill, looks }, pond] });
const catalog = withLooks([{ id: 'hill-rocky', label: 'Rocky', mesh: 'rocky' }, { id: 'hill-bare', label: 'Bare', mesh: 'hill' }]);
const entry = (id: string) => catalog.terrain.get(id)!;
const at = (id: string) => placeBuiltin(entry(id), { x: 0, y: 0, z: 0 }, { degrees: 0 });
const on = (terrain: readonly TerrainPlacement[], builtin?: string) => ({ texture: { builtin }, terrain: [...terrain] });

describe('a terrain piece\'s looks', () => {
  it('are its entry under their own ids', () => {
    expect(entry('hill-rocky')).toEqual({ ...entry('hill'), id: 'hill-rocky', lookOf: 'hill', look: 'Rocky' });
    for (const id of ['hill', 'hill-bare']) expect(looksOf(id, catalog).map((l) => l.id)).toEqual(['hill', 'hill-rocky', 'hill-bare']);
    expect(looksOf('pond', catalog).map((l) => l.id)).toEqual(['pond']);
    expect(looksOf('nothing', catalog)).toEqual([]);
  });

  it('are taken in turn by the pieces added', () => {
    const table: TerrainPlacement[] = [];
    for (let i = 0; i < 4; i++) table.push(at(nextLook(entry('hill'), catalog, on(table)).id));
    expect(table.map((t) => t.mesh.builtin)).toEqual(['hill', 'hill-rocky', 'hill-bare', 'hill']);
    expect(nextLook(entry('pond'), catalog, on([at('pond')])).id).toBe('pond');
  });

  it('follow the board', () => {
    const c = parseCatalog({ meshes: ['hill'], textures: ['grass'], terrain: [{ ...hill, boards: ['grass'], looks: [{ id: 'hill-dune', label: 'Dune', mesh: 'hill', boards: ['desert'] }, { id: 'hill-any', label: 'Any', mesh: 'hill' }] }] });
    const put = (id: string) => placeBuiltin(c.terrain.get(id)!, { x: 0, y: 0, z: 0 }, { degrees: 0 });
    expect(c.terrain.get('hill-any')!.boards).toBeUndefined();
    expect(nextLook(c.terrain.get('hill')!, c, on([], 'desert')).id).toBe('hill-dune');
    const table = [put('hill'), put('hill-any'), put('hill')];
    const next = themed(table, 'desert', c);
    expect(next.map((t) => t.mesh.builtin)).toEqual(['hill-dune', 'hill-any', 'hill-dune']);
    expect(next[1]).toBe(table[1]);
    expect(next.map((t) => t.volumes)).toEqual(table.map((t) => t.volumes));
    expect(themed(table, undefined, c)).toEqual(table);
    expect(() => parseCatalog({ meshes: ['hill'], textures: ['grass'], terrain: [{ ...hill, boards: [] }] })).toThrow("Terrain 'hill' suits no board.");
  });

  it('share one tile', () => {
    expect(terrainTiles(catalog).map((t) => t.entry.id)).toEqual(['hill', 'pond']);
    expect(terrainGroups(catalog).flatMap((g) => g.entries.map((e) => e.id))).toEqual(['hill', 'pond']);
  });

  it('are checked as Godot checks them', () => {
    expect(() => withLooks([null])).toThrow("Terrain 'hill' has a look whose id '' is not a name.");
    expect(() => withLooks([{ id: 'hill', label: 'A', mesh: 'hill' }])).toThrow("Terrain 'hill' is listed twice.");
    expect(() => withLooks([{ id: 'hill-a', label: ' ', mesh: 'hill' }])).toThrow("Terrain 'hill-a' has no label, or one over 64 characters.");
    expect(() => withLooks([{ id: 'hill-a', label: 'A', mesh: 'oak' }])).toThrow("Terrain 'hill-a' names mesh 'oak', which the catalog does not list.");
  });
});

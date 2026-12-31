import { describe, expect, it } from 'vitest';
import { looksOf, nextLook, parseCatalog, placeBuiltin } from '../src/lib/setup/catalog';
import { terrainGroups, terrainTiles } from '../src/lib/setup/terrainGroups';
import type { TerrainPlacement } from '../src/lib/protocol/wire.generated';

const hill = { id: 'hill', label: 'Hill', mesh: 'hill', kind: 'solid', footprint: { kind: 'circle', a: 3 }, top: 2, declarations: ['cover'] };
const pond = { ...hill, id: 'pond', label: 'Pond' };
const withLooks = (looks: unknown) => parseCatalog({ meshes: ['hill', 'rocky'], textures: ['grass'], terrain: [{ ...hill, looks }, pond] });
const catalog = withLooks([{ id: 'hill-rocky', label: 'Rocky', mesh: 'rocky' }, { id: 'hill-bare', label: 'Bare', mesh: 'hill' }]);
const entry = (id: string) => catalog.terrain.get(id)!;
const at = (id: string) => placeBuiltin(entry(id), { x: 0, y: 0, z: 0 }, { degrees: 0 });

describe('a terrain piece\'s looks', () => {
  it('are its entry under their own ids', () => {
    expect(entry('hill-rocky')).toEqual({ ...entry('hill'), id: 'hill-rocky', lookOf: 'hill', look: 'Rocky' });
    for (const id of ['hill', 'hill-bare']) expect(looksOf(id, catalog).map((l) => l.id)).toEqual(['hill', 'hill-rocky', 'hill-bare']);
    expect(looksOf('pond', catalog).map((l) => l.id)).toEqual(['pond']);
    expect(looksOf('nothing', catalog)).toEqual([]);
  });

  it('are taken in turn by the pieces added', () => {
    const table: TerrainPlacement[] = [];
    for (let i = 0; i < 4; i++) table.push(at(nextLook(entry('hill'), catalog, table).id));
    expect(table.map((t) => t.mesh.builtin)).toEqual(['hill', 'hill-rocky', 'hill-bare', 'hill']);
    expect(nextLook(entry('pond'), catalog, [at('pond')]).id).toBe('pond');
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

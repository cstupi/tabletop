import { describe, expect, it } from 'vitest';
import packed from '@builtin-catalog';
import levels from '../../tests/Tabletop.Content.Tests/level-pieces.json';
import type { Api } from '../src/lib/api/client';
import { declarationsWire, loadCatalog, nameOf, parseCatalog, placeAsset, placeBuiltin, volumesOfBuiltin } from '../src/lib/setup/catalog';

const base = (terrain: unknown[]) => ({ meshes: ['m'], textures: ['grass'], terrain });
const piece = (over: object = {}) => ({ id: 'x', label: 'X', mesh: 'm', kind: 'solid', footprint: { kind: 'rect', a: 2, b: 3 }, top: 1, declarations: [], ...over });

describe('the built-in catalog', () => {
  it('parses the packed catalog', () => {
    const c = parseCatalog(packed);
    expect([...c.terrain.values()].filter((t) => t.lookOf === undefined).length).toBe(61);
    expect(c.textures[0]).toBe('grass');
    expect(c.terrain.get('barricade')!.volumes[0]).toMatchObject({
      kind: 'solid', footprint: { kind: 'rect', a: 3, b: 1 }, bottom: 0, top: 1, declarations: 'cover, difficult',
    });
  });

  it('a circle keeps a as the radius', () => {
    const v = parseCatalog(packed).terrain.get('hill')!.volumes[0]!;
    expect(v.footprint).toMatchObject({ kind: 'circle', a: 3 });
  });

  it('faults name the entry', () => {
    expect(() => parseCatalog(base([piece({ declarations: ['lava'] })]))).toThrow("Terrain 'x' declares 'lava', which is not a terrain declaration.");
    expect(() => parseCatalog(base([piece({ kind: 'gas' })]))).toThrow("Terrain 'x' has kind 'gas', not solid or area.");
    expect(() => parseCatalog(base([piece({ top: 0 })]))).toThrow("Terrain 'x' has top 0, not above 0 and up to 144\".");
    expect(() => parseCatalog(base([piece(), piece()]))).toThrow("Terrain 'x' is listed twice.");
    expect(() => parseCatalog(base([piece({ mesh: 'nope' })]))).toThrow("Terrain 'x' names mesh 'nope', which the catalog does not list.");
  });

  it('an entry of several volumes parses to the volumes C# reads (BuiltinTerrainTests)', () => {
    const c = parseCatalog(levels.catalog);
    const piece = c.terrain.get('two-floors')!;
    expect(piece.volumes).toEqual(levels.volumes.map((v) => ({ ...v, offset: { ...v.offset, length: Math.hypot(v.offset.x, v.offset.y) } })));
    expect(piece.group).toBe('Test village');
    expect([c.terrain.get('rail')!.volumes.length, c.terrain.get('rail')!.group]).toEqual([1, undefined]);
  });

  it('a faulty entry of several volumes says what C# says', () => {
    expect(levels.faults.length).toBeGreaterThan(0);
    for (const f of levels.faults) {
      let said = '';
      try { parseCatalog({ ...levels.catalog, terrain: [f.entry] }); } catch (e) { said = (e as Error).message; }
      expect(said).toBe(f.fault);
    }
  });

  it('placing and resetting a piece of several volumes copy them all, each under a new id', () => {
    const entry = parseCatalog(levels.catalog).terrain.get('two-floors')!;
    const lists = [placeBuiltin(entry, { x: 1, y: 2, z: 0 }, { degrees: 0 }).volumes, placeBuiltin(entry, { x: 1, y: 2, z: 0 }, { degrees: 0 }).volumes, volumesOfBuiltin(entry)];
    for (const l of lists) expect(l.map((v) => v.volume)).toEqual(entry.volumes);
    expect(new Set(lists.flat().map((v) => v.id)).size).toBe(6);
  });

  it('declarationsWire orders and joins', () => {
    expect(declarationsWire(['difficult', 'cover'])).toBe('cover, difficult');
    expect(declarationsWire([])).toBe('none');
  });

  it('placeBuiltin copies the volumes with fresh ids', () => {
    const entry = parseCatalog(packed).terrain.get('barricade')!;
    const a = placeBuiltin(entry, { x: 1, y: 2, z: 0 }, { degrees: 0 });
    const b = placeBuiltin(entry, { x: 1, y: 2, z: 0 }, { degrees: 0 });
    expect(a.id).not.toBe(b.id);
    expect(a.volumes[0]!.id).not.toBe(b.volumes[0]!.id);
    expect(a.mesh).toEqual({ builtin: 'barricade' });
    expect(a.scale).toBe(1);
    expect(a.volumes.map((v) => v.volume)).toEqual(entry.volumes);
  });

  it('placeAsset keeps the volumes with new ids at scale 1', () => {
    const entry = parseCatalog(packed).terrain.get('hill')!;
    const volumes = [{ id: 'old', volume: entry.volumes[0]! }];
    const p = placeAsset('asset', volumes, { x: 0, y: 0, z: 0 });
    expect(p.mesh).toEqual({ assetId: 'asset' });
    expect(p.scale).toBe(1);
    expect(p.volumes[0]!.id).not.toBe('old');
    expect(p.volumes[0]!.volume).toEqual(entry.volumes[0]);
  });

  it('names a piece by its built-in label, else Terrain', () => {
    const c = parseCatalog(packed);
    const p = placeBuiltin(c.terrain.get('barricade')!, { x: 0, y: 0, z: 0 }, { degrees: 0 });
    expect(nameOf(p, c)).toBe('Barricade');
    expect(nameOf({ ...p, mesh: { assetId: 'a' } }, c)).toBe('Terrain');
  });

  it('loadCatalog falls back to the packed file on 404', async () => {
    const none = { builtinCatalog: async () => null } as unknown as Api;
    expect((await loadCatalog(none)).terrain.size).toBe(parseCatalog(packed).terrain.size);
    const served = { builtinCatalog: async () => base([piece()]) } as unknown as Api;
    expect((await loadCatalog(served)).terrain.size).toBe(1);
  });
});

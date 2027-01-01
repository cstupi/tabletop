import { describe, expect, it } from 'vitest';
import packed from '@builtin-catalog';
import levels from '../../tests/Tabletop.Content.Tests/level-pieces.json';
import { parseCatalog } from '../src/lib/setup/catalog';
import { OPEN_GROUP, matches, terrainGroups, terrainSummary, terrainTiles, textureLabel, tileSections, wordsOfName, zoneStyleLabel } from '../src/lib/setup/terrainGroups';
import { ZONE_STYLES } from '../src/lib/setup/edits';

const catalog = parseCatalog(packed);

describe('the terrain list', () => {
  it('groups every piece once, in the order a table is balanced', () => {
    const groups = terrainGroups(catalog);
    expect(groups.map((g) => g.title)).toEqual(['Blocks line of sight', 'Impassable', 'Dangerous', 'Cover', 'Difficult', OPEN_GROUP, 'Fortifications', 'Hillside', 'Ork village']);
    expect(groups.flatMap((g) => g.entries).length).toBe([...catalog.terrain.values()].filter((t) => t.lookOf === undefined).length);
    const titleOf = (id: string) => groups.find((g) => g.entries.some((e) => e.id === id))!.title;
    expect(titleOf('large-forest')).toBe('Blocks line of sight');
    expect(titleOf('large-lake')).toBe('Impassable');
    expect(titleOf('mine-field')).toBe('Dangerous');
    expect(titleOf('quicksand')).toBe('Dangerous');
    expect(titleOf('barricade')).toBe('Cover');
    expect(titleOf('hill')).toBe('Blocks line of sight');
    expect(titleOf('shallow-river')).toBe('Difficult');
    expect(titleOf('hill-small')).toBe(OPEN_GROUP);
  });

  it('sorts each group by name', () => {
    for (const g of terrainGroups(catalog)) {
      const labels = g.entries.map((e) => e.label);
      expect(labels).toEqual([...labels].sort((a, b) => a.localeCompare(b)));
    }
  });

  it('searches names and declaration words by word start, leaving out empty groups', () => {
    const forest = terrainGroups(catalog, 'forest');
    expect(forest.flatMap((g) => g.entries.map((e) => e.label))).toEqual(['Forest', 'Large Forest']);
    expect(terrainGroups(catalog, 'LARGE for').flatMap((g) => g.entries.map((e) => e.id))).toEqual(['large-forest']);
    expect(terrainGroups(catalog, 'zzz')).toEqual([]);
    expect(matches(catalog.terrain.get('barricade')!, 'diff')).toBe(true);
    expect(matches(catalog.terrain.get('barricade')!, 'arricade')).toBe(false);
  });

  it('a named group is its own heading after the others, and the search finds its pieces', () => {
    const level = parseCatalog(levels.catalog);
    const both = { ...catalog, terrain: new Map([...level.terrain, ...catalog.terrain]) };
    const groups = terrainGroups(both);
    expect(groups.map((g) => g.title)).toEqual([...terrainGroups(catalog).map((g) => g.title), 'Test village']);
    expect(groups.at(-1)!.entries.map((e) => e.label)).toEqual(['Two Floors']);
    expect(terrainGroups(both, 'two fl').map((g) => g.title)).toEqual(['Test village']);
    expect(terrainGroups(both, 'test vil').flatMap((g) => g.entries.map((e) => e.id))).toEqual(['two-floors']);
    expect(terrainSummary(level.terrain.get('two-floors')!)).toBe('Cover, Impassable, Blocks line of sight');

    const tiles = terrainTiles(both);
    expect([tiles.at(-1)!.entry.id, tiles.at(-1)!.kind.key]).toEqual(['two-floors', 'blocks-sight']);
    expect(tileSections(tiles).map((s) => s.heading)).toEqual([null, 'Fortifications', 'Hillside', 'Ork village', 'Test village']);
    expect(tileSections(tiles).flatMap((s) => s.tiles)).toEqual(tiles);
    expect(tileSections(terrainTiles(catalog)).map((s) => s.heading)).toEqual([null, 'Fortifications', 'Hillside', 'Ork village']);
  });

  it('says what a piece does in words', () => {
    expect(terrainSummary(catalog.terrain.get('large-forest')!)).toBe('Cover, Difficult, Blocks line of sight, See in and out');
    const words = { see_in_and_out: 'Dense', blocks_line_of_sight: 'Sight blocking' };
    expect(terrainSummary(catalog.terrain.get('large-forest')!, words)).toBe('Cover, Difficult, Sight blocking, Dense');
    expect(matches(catalog.terrain.get('large-forest')!, 'dense', words)).toBe(true);
    expect(terrainGroups(catalog, '', words)[0]!.title).toBe('Sight blocking');
    expect(terrainSummary(catalog.terrain.get('hill-small')!)).toBe('Open');
  });

  it('names textures and zone styles in words', () => {
    expect(textureLabel('grass')).toBe('Grass');
    expect(wordsOfName('large-forest')).toBe('Large forest');
    expect(ZONE_STYLES.map(zoneStyleLabel)).toEqual(['Frontline', 'Ground War', 'Side Battle', 'Disordered', 'Spearhead', 'Opposing Forces', 'Free-for-all']);
  });
});

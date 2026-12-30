import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { floorAt } from '../src/lib/play/floorPick';
import type { TerrainPlacement, Volume } from '../src/lib/protocol/wire.generated';

const catalog = JSON.parse(readFileSync(new URL('../../client/content/builtin/catalog.json', import.meta.url), 'utf8')) as { terrain: { id: string; volumes: Record<string, unknown>[] }[] };
const piece = (id: string, x: number, y: number, yaw = 0): TerrainPlacement => ({
  id, mesh: { builtin: id }, position: { x, y, z: 0 }, yaw: { degrees: yaw }, scale: 1,
  volumes: catalog.terrain.find((t) => t.id === id)!.volumes.map((v, i) => ({
    id: String(i), volume: { offset: { x: 0, y: 0 }, bottom: 0, ...v, yaw: { degrees: (v['yaw'] as number | undefined) ?? 0 }, declarations: ((v['declarations'] as string[] | undefined) ?? []).join(', ') || 'none' } as unknown as Volume,
  })),
}) as unknown as TerrainPlacement;

describe('a click that places a unit', () => {
  it('is on the deck under it, the highest there', () => {
    expect(floorAt([piece('ork-platform', 20, 20)], { x: 22, y: 18 })).toBe(3);
    expect(floorAt([piece('ork-platform', 20, 20)], { x: 24, y: 20 })).toBe(0);
    expect(floorAt([piece('ork-watchtower', 20, 20)], { x: 20, y: 21 })).toBe(6);
    expect(floorAt([piece('ork-walkway', 20, 20, 90)], { x: 20, y: 23 })).toBe(3);
  });
  it('is on the table by a gate, whose bar is no floor', () => { expect(floorAt([piece('ork-gate', 20, 20)], { x: 20, y: 20 })).toBe(0); });
});

import { beforeAll, describe, expect, it } from 'vitest';
import type { Geometry, Placement } from '../src/lib/geometry';
import { Applier } from '../src/lib/live/apply';
import { sentence, words } from '../src/lib/play/contactCheck';
import { intentOf } from '../src/lib/play/keys';
import { ModelDrag } from '../src/lib/play/modelDrag';
import { measured } from '../src/lib/play/movePaths';
import { inlineMoveWork, routeAt } from '../src/lib/play/moveWork';
import { sceneOfPlay } from '../src/lib/play/scene';
import type { MoveRegion, TerrainPlacement } from '../src/lib/protocol/wire.generated';
import { P1, boardOf, emptyTable, gameOf, slotOf, unitOf } from './play';
import { loadTestGeometry } from './geometry';

// Terrain with levels in the browser (spec → On screen): a 7" deck, 2.75" to 3", at (20, 20).
const at = (x: number, y: number, z = 0): Placement => ({ position: { x, y, z }, yaw: { degrees: 0 } });
const deck = {
  id: '00000000-0000-0000-0000-0000000000d0', mesh: { builtin: 'ork-platform' }, position: { x: 20, y: 20, z: 0 }, yaw: { degrees: 0 }, scale: 1,
  volumes: [{ id: '00000000-0000-0000-0000-0000000000d1', volume: { kind: 'solid', footprint: { kind: 'rect', a: 7, b: 7 }, offset: { x: 0, y: 0 }, yaw: { degrees: 0 }, bottom: 2.75, top: 3, declarations: 'none' } }],
} as unknown as TerrainPlacement;
const none = new Map<string, Placement>();
const free = { shift: false, ctrl: false, alt: false };
let g: Geometry;
beforeAll(async () => { g = await loadTestGeometry(); });

function rig(...stand: Placement[]) {
  const squad = unitOf('Squad', stand.map((_, i) => slotOf({ name: `S${i}`, ordinal: i })));
  const applier = new Applier(boardOf([{ participantId: P1, units: [squad] }], { ...emptyTable(), terrain: [deck] }), gameOf());
  const ids = squad.models.map((m) => m.id);
  applier.apply({ seq: 1, actor: P1, payload: { kind: 'models_moved', moves: ids.map((id, i) => ({ modelId: id, from: { kind: 'shelf' }, to: { kind: 'table', placement: stand[i]! } })) } } as never);
  const region: MoveRegion = { kind: 'move_region', modelIds: ids, allowance: 12, impassableVolumeIds: [], difficultVolumeIds: [], stoppable: false, passesModels: false, ignoresTerrain: false, climb: 3 };
  return { p: applier.projection, ids, region };
}

describe('terrain with levels', () => {
  it('a drag ends on the deck the pointer is on, and on the ground beside it', () => {
    for (const [z, x] of [[0, 14], [3, 18]] as const) {
      const r = rig(at(x, 20, z)), id = r.ids[0]!, drag = new ModelDrag(g);
      drag.start(r.p, id, { x, y: 20 }, [id], new Set([id]), none);
      const to = (at: number, alt = false) => drag.move(r.p, { x: at, y: 20 }, alt, r.region, none)!.ends.get(id)!.lands;
      expect(to(21)).toEqual({ x: 21, y: 20, z: 3 });
      expect(to(21, true).z).toBe(3);
      expect(to(26)).toEqual({ x: 26, y: 20, z: 0 });
    }
  });

  it('PageDown puts a held model beneath the deck, where it stays as the pointer moves, and PageUp back on it', () => {
    expect([intentOf('PageUp', free), intentOf('PageDown', free)]).toEqual([{ kind: 'raise' }, { kind: 'lower' }]);
    const r = rig(at(14, 20)), id = r.ids[0]!, drag = new ModelDrag(g);
    drag.start(r.p, id, { x: 14, y: 20 }, [id], new Set([id]), none);
    drag.move(r.p, { x: 20, y: 20 }, false, r.region, none);
    const z = (up: boolean): number => drag.step(r.p, up, r.region, none)!.ends.get(id)!.lands.z;
    expect([z(true), z(false), z(false)]).toEqual([3, 0, 0]);
    expect(drag.move(r.p, { x: 21, y: 20 }, false, r.region, none)!.ends.get(id)!.lands.z).toBe(0);
    expect(z(true)).toBe(3);
  });

  it('a frame routes to the level the ghost is at, a climb where it stands too', () => {
    const r = rig(at(20, 20)), id = r.ids[0]!, work = inlineMoveWork(() => g);
    work.open('k', r.region, r.p);
    const up = work.frame('k', new Map([[id, at(20, 20, 3)]]))!;
    expect(routeAt(up, id, { x: 20, y: 20, z: 3 })!.distance).toBeGreaterThan(6);
    expect(routeAt(up, id, { x: 20, y: 20, z: 0 })).toBeUndefined();
    expect(work.frame('k', new Map([[id, at(20, 20)]]))!.routes.size).toBe(0);
    expect(work.frame('k', new Map([[id, at(22, 20)]]))!.routes.get(id)!.distance).toBeCloseTo(2, 6);
    const off = work.frame('k', new Map([[id, at(23.2, 20, 3)]]))!.contacts.get(id)!;
    expect(sentence(words(off, undefined, () => ''), 'S0')).toBe('S0 would end its move partly off a floor');
  });

  it('a made move is measured on the level it ended at', () => {
    const r = rig(at(14, 20)), id = r.ids[0]!;
    const path = (z: number) => measured(g, { legal: r.region, moves: [{ modelId: id, from: { kind: 'table', placement: at(14, 20) }, to: { kind: 'table', placement: at(20, 20, z) } }] },
      () => ({ base: r.p.models.get(id)!.slot.base, height: 1 }), [deck], { width: 72, length: 48 }, [])[0]!;
    expect(path(0).footprints.at(-1)!.height).toBe(0);
    expect(path(3).footprints.at(-1)!.height).toBe(3);
  });

  it('the board draws a model on a deck over one beneath it', () => {
    const r = rig(at(20, 20, 3), at(20, 20));
    expect(sceneOfPlay(r.p, gameOf(), () => [], () => '').models.map((m) => m.z)).toEqual([0, 3]);
  });
});

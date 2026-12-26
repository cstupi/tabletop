// A marker a unit carries (carriedMarkers.ts), case for case with tests/Tabletop.Client.Tests/CarriedMarkersTests.cs.
import { describe, expect, it } from 'vitest';
import { badgedModels, carriesText, placedAt } from '../src/lib/play/carriedMarkers';
import { headOf } from '../src/lib/play/decisionCard';
import { objectives } from '../src/lib/play/headerView';
import { roundChange } from '../src/lib/play/logText';
import { Names } from '../src/lib/play/names';
import { modeOf } from '../src/lib/play/askView';
import { sceneOfPlay } from '../src/lib/play/scene';
import { markersOnTable } from '../src/lib/live/apply';
import type { Ask, EventPayload, MarkerPlacement } from '../src/lib/protocol/wire.generated';
import { P1, P2, TEAM1, TEAM2, at, boardOf, emptyTable, gameOf, markerOf, newId, projectionOf, slotOf, unitOf } from './play';

const squad = unitOf('Squad', [slotOf({ name: 'S1' }), slotOf({ name: 'S2' })]);
const truck = unitOf('Truck', [slotOf({ name: 'T' })]);
const orcs = unitOf('Orcs', [slotOf({ name: 'Orc' })]);
const marker = { ...markerOf(undefined), position: { x: 36, y: 24, z: 0 } };
const game = gameOf();
const board = boardOf([{ participantId: P1, units: [squad, truck] }, { participantId: P2, units: [orcs] }], { ...emptyTable(), markers: [marker] });
const [s1, s2, t] = [squad.models[0]!.id, squad.models[1]!.id, truck.models[0]!.id];
const place = (id: string, x: number): EventPayload => ({ kind: 'models_moved', moves: [{ modelId: id, from: { kind: 'shelf' }, to: { kind: 'table', placement: at(x, 10) } }] });
const taken: EventPayload[] = [
  place(s1, 10), place(s2, 12), place(t, 20),
  { kind: 'objective_control_set', markerId: marker.id, teamId: TEAM1 }, { kind: 'objective_carried', markerId: marker.id, unitId: squad.id },
];
const after = (...more: EventPayload[]) => projectionOf(game, board, [...taken, ...more]).projection;

describe('carriedMarkers', () => {
  it('names the marker a unit carries, keeps its header chip and takes it off the table', () => {
    const p = after();
    expect(carriesText(p, squad.id)).toBe('Carries Objective 1');
    expect(carriesText(p, orcs.id)).toBeNull();
    expect(objectives(p)).toEqual([{ markerId: marker.id, teamId: TEAM1, carrierId: squad.id }]);
    expect(markersOnTable(p)).toEqual([]);
    const scene = sceneOfPlay(p, game, [] as never, () => '');
    expect(scene.markers).toEqual([]);
    expect(scene.models.filter((m) => m.carries).map((m) => m.id)).toEqual([s1]);
  });

  it('stands the badge on the transport a carrier is inside', () => {
    const inside = (id: string, x: number): EventPayload =>
      ({ kind: 'models_moved', moves: [{ modelId: id, from: { kind: 'table', placement: at(x, 10) }, to: { kind: 'inside', containerId: t } }] });
    expect([...badgedModels(after(inside(s1, 10), inside(s2, 12)))]).toEqual([t]);
  });

  it('puts a dropped marker where it was placed', () => {
    const p = after({ kind: 'objective_dropped', markerId: marker.id, position: { x: 5, y: 6, z: 0 } });
    expect(carriesText(p, squad.id)).toBeNull();
    expect(markersOnTable(p).map((m) => m.position)).toEqual([{ x: 5, y: 6, z: 0 }]);
  });

  it('answers a click inside the area and none outside; the card names the marker', () => {
    const legal: MarkerPlacement & { kind: 'marker_placement' } = { kind: 'marker_placement', markerId: marker.id, within: 1, near: [{ body: { base: { shape: 'circle', a: 1, b: 1 }, height: 1 }, placement: at(10, 10) }] };
    const edge = (_: unknown, q: { x: number; y: number }) => Math.hypot(q.x - 10, q.y - 10) - 0.5;
    expect(placedAt(legal, { x: 11.4, y: 10, z: 0 }, edge)).toEqual({ kind: 'marker_placed', position: { x: 11.4, y: 10, z: 0 } });
    expect(placedAt(legal, { x: 11.6, y: 10, z: 0 }, edge)).toBeNull();
    const p = after(), n = new Names(game, p);
    const ask = { id: newId(), question: 'drop_marker', prompt: 'Place it', teams: [TEAM2], legal, allowPass: false, sealed: false } as Ask;
    expect(headOf(ask, p, n)).toMatchObject({ icon: 'objective', title: 'Place Objective 1', prompt: 'Place it' });
    expect(modeOf(legal)).toBe('placeMarker');
    expect(roundChange({ kind: 'objective_carried', markerId: marker.id, unitId: squad.id }, n)).toBe('Squad picked up Objective 1');
    expect(roundChange({ kind: 'objective_dropped', markerId: marker.id, position: { x: 1, y: 1, z: 0 } }, n)).toBe('Objective 1 was dropped');
  });
});

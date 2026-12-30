// The objective standing spec's look and words (objectiveView.ts), case for case with tests/Tabletop.Client.Tests/ObjectiveViewTests.cs.
import { describe, expect, it } from 'vitest';
import {
  CAVEAT, PLAIN, looksOf, objectiveHoverOf, objectiveLines, previewsOf, sentence, type EdgeToPoint,
} from '../src/lib/play/objectiveView';
import { Names } from '../src/lib/play/names';
import { chipOf } from '../src/lib/board/frame';
import { pickAt } from '../src/lib/board/pick';
import type { PlacedModel } from '../src/lib/geometry/types';
import type { EventPayload, MoveRegion, ObjectiveIfMoved, ObjectiveOutcome, ObjectiveStanding, UnitReach } from '../src/lib/protocol/wire.generated';
import { P1, P2, TEAM1, TEAM2, boardOf, emptyTable, gameOf, markerOf, projectionOf, slotOf, unitOf } from './play';

const squad = unitOf('Squad', [slotOf({ name: 'S1' }), slotOf({ name: 'S2' }), slotOf({ name: 'S3' })]);
const orcs = unitOf('Orcs', [slotOf({ name: 'Orc' })]);
const marker = { ...markerOf(undefined), position: { x: 36, y: 24, z: 0 } };
const game = gameOf();
const board = boardOf([{ participantId: P1, units: [squad] }, { participantId: P2, units: [orcs] }], { ...emptyTable(), markers: [marker] });
const OBJ = marker.id;

const after = (...payloads: EventPayload[]) => projectionOf(game, board, payloads).projection;
const heldBy = (team: string) => after({ kind: 'objective_control_set', markerId: OBJ, teamId: team });
const neutral = after();
const standing = (outcome: ObjectiveOutcome, teamId: string | undefined, ...counting: UnitReach[]): ObjectiveStanding =>
  ({ markerId: OBJ, outcome, ...(teamId === undefined ? {} : { teamId }), counting, notCounting: [] });
const lookOf = (p: ReturnType<typeof after>, s: ObjectiveStanding) => looksOf(p, game, [s]).get(OBJ);

describe('ObjectiveView', () => {
  it('a marker another team will take rings in that team\'s colour and carries a chip saying so', () => {
    expect(lookOf(heldBy(TEAM1), standing('taken', TEAM2, { unitId: orcs.id, inches: 1.2 })))
      .toEqual({ ring: 'team', ringTeams: [2], chipTeams: [2], chipWords: 'Team 2 takes it at round end' });
  });

  it('a marker its holder keeps rings in its colour with no chip', () => {
    expect(lookOf(heldBy(TEAM1), standing('taken', TEAM1, { unitId: squad.id, inches: 2 }))).toEqual({ ring: 'team', ringTeams: [1], chipTeams: [], chipWords: null });
  });

  it('a contested held marker rings dashed in both colours and its chip says it goes neutral; a neutral one shows no chip', () => {
    const contest = standing('contested', undefined, { unitId: orcs.id, inches: 1 }, { unitId: squad.id, inches: 2 });
    expect(lookOf(heldBy(TEAM2), contest)).toEqual({ ring: 'contested', ringTeams: [1, 2], chipTeams: [1, 2], chipWords: 'Contested: goes neutral at round end' });
    expect(lookOf(neutral, contest)?.chipTeams).toEqual([]);
  });

  it('an unreached marker and one the server sent nothing for are plain; a preview wins over the standing', () => {
    expect(lookOf(heldBy(TEAM1), standing('unreached', undefined))).toEqual(PLAIN);
    expect(looksOf(neutral, game, []).get(OBJ)).toEqual(PLAIN);
    const preview = new Map([[OBJ, { outcome: 'taken' as const, teamId: TEAM1, contesting: [] }]]);
    expect(looksOf(neutral, game, [standing('unreached', undefined)], preview).get(OBJ)?.chipWords).toBe('Team 1 takes it at round end');
  });

  it('the hover names the holder, the forecast and each unit in range with its distance or its reason', () => {
    const s: ObjectiveStanding = { markerId: OBJ, outcome: 'taken', teamId: TEAM2, counting: [{ unitId: orcs.id, inches: 1.24 }], notCounting: [{ unitId: squad.id, reason: 'Shaken' }] };
    const hover = objectiveHoverOf(heldBy(TEAM1), game, OBJ, s)!;
    expect([hover.title, hover.titleOrdinal, hover.forecast, hover.note]).toEqual(['Objective 1 · Team 1', 1, 'Team 2 takes it at round end', CAVEAT]);
    expect(hover.counting).toEqual([{ text: 'Orcs · 1.2"', ordinal: 2 }]);
    expect(hover.notCounting).toEqual([{ text: "Squad · Shaken: can't seize or contest", ordinal: 1 }]);
    expect(objectiveHoverOf(neutral, game, OBJ, undefined)).toBeNull();
  });

  it('the forecast reads the same whoever holds the marker', () => {
    const names = new Names(game, neutral);
    expect(sentence(names, TEAM1, 'taken', TEAM1)).toBe('Team 1 keeps it at round end');
    expect(sentence(names, null, 'contested', null)).toBe('Contested: stays neutral at round end');
    expect(sentence(names, TEAM2, 'unreached', null)).toBe('Nobody in range: it stays with Team 2');
    expect(sentence(names, null, 'unreached', null)).toBe('Nobody in range: it stays neutral');
  });
});

describe('ObjectiveReach', () => {
  const circleEdge: EdgeToPoint = (m, x, y) => Math.hypot(m.placement.position.x - x, m.placement.position.y - y) - m.body.base.a / 2;
  const move = (o?: ObjectiveIfMoved, cannotHoldReason?: string): MoveRegion => ({
    kind: 'move_region', modelIds: squad.models.map((m) => m.id), allowance: 6, impassableVolumeIds: [], difficultVolumeIds: [], stoppable: false,
    passesModels: false, ignoresTerrain: false, ...(o === undefined ? {} : { objectives: [o] }), ...(cannotHoldReason === undefined ? {} : { cannotHoldReason }),
  } as MoveRegion);
  const takeOrLeave: ObjectiveIfMoved = { markerId: OBJ, reachedOutcome: 'taken', reachedTeamId: TEAM1, missedOutcome: 'unreached' };
  const squadAt = (x: number): PlacedModel[] => squad.models.map((m, i) => ({ body: { base: m.base, height: m.height }, placement: { position: { x: x + 2 * i, y: 24, z: 0 }, yaw: { degrees: 0 } } }));

  it.each([[39.5, true], [39.51, false]])('a ghost at %s reaching the ring picks the reached outcome, one short of it the missed', (x, reached) => {
    const [preview] = previewsOf(neutral, game, move(takeOrLeave), squadAt(x), 3, [], circleEdge);
    expect(preview!.reached).toBe(reached);
    expect(preview!.forecast.outcome).toBe(reached ? 'taken' : 'unreached');
  });

  it('a contest the move makes counts the mover\'s team beside the others', () => {
    const contest: ObjectiveIfMoved = { markerId: OBJ, reachedOutcome: 'contested', missedOutcome: 'taken', missedTeamId: TEAM2 };
    const [preview] = previewsOf(neutral, game, move(contest), squadAt(37), 3, [standing('taken', TEAM2, { unitId: orcs.id, inches: 1 })], circleEdge);
    expect([...preview!.forecast.contesting].sort()).toEqual([TEAM1, TEAM2].sort());
  });

  it('the decision box says only what the move changes', () => {
    const before = [standing('unreached', undefined)];
    const reached = previewsOf(neutral, game, move(takeOrLeave), squadAt(37), 3, before, circleEdge);
    expect(objectiveLines(neutral, game, move(takeOrLeave), reached, before, squadAt(37), 3, circleEdge))
      .toEqual(['Objective 1: Team 1 takes it at round end, if nothing else changes']);
    const missed = previewsOf(neutral, game, move(takeOrLeave), squadAt(50), 3, before, circleEdge);
    expect(objectiveLines(neutral, game, move(takeOrLeave), missed, before, squadAt(50), 3, circleEdge)).toEqual([]);
  });

  it('a unit that may not hold says why once it reaches a marker', () => {
    const shaken = move(undefined, 'Shaken');
    expect(previewsOf(neutral, game, shaken, squadAt(37), 3, [], circleEdge)).toEqual([]);
    expect(objectiveLines(neutral, game, shaken, [], [], squadAt(37), 3, circleEdge)).toEqual(["Squad can't seize or contest objectives this round: Shaken"]);
    expect(objectiveLines(neutral, game, shaken, [], [], squadAt(50), 3, circleEdge)).toEqual([]);
  });
});

describe('the chip on the board', () => {
  it('sits on the ring\'s top edge and picks its marker, a model under it first', () => {
    const m = { id: OBJ, kind: 'objective', label: '', centre: { x: 36, y: 24 }, radius: 1.5, reach: 3, look: { ring: 'team' as const, ringTeams: [2], chipTeams: [2] } };
    expect(chipOf(m)?.centre).toEqual({ x: 36, y: 27 });
    expect(chipOf({ ...m, look: { ...m.look, chipTeams: [] } })).toBeNull();
    const scene = { table: { width: 72, length: 48 }, terrain: [], zones: [], markers: [m], models: [], offTable: [] } as unknown as Parameters<typeof pickAt>[0];
    expect(pickAt(scene, { x: 36.5, y: 27.5 })).toEqual({ kind: 'marker', id: OBJ });
    // A model under the chip wins, a ghost or not: a target standing on the ring is clicked as any other.
    const circle = { kind: 'circle' as const, centre: { x: 36, y: 27 }, radius: 0.5 };
    const model = { id: 'm', shape: circle, circle, centre: circle.centre };
    const under = (ghost: boolean) => ({ ...scene, models: [{ ...model, ...(ghost ? { ghost: true as const } : {}) }] }) as unknown as typeof scene;
    expect(pickAt(under(false), { x: 36, y: 27 })).toEqual({ kind: 'model', id: 'm' });
    expect(pickAt(under(false), { x: 36.6, y: 27 }, 'bases', 0.3)).toEqual({ kind: 'marker', id: OBJ });
    expect(pickAt(under(true), { x: 36, y: 27 })).toEqual({ kind: 'model', id: 'm' });
  });
});

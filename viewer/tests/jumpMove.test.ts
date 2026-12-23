// A jump taken inside a move (spec 2026-12-22-teleport-in-one-drag-design.md) as the browser drags, draws, answers and logs it: tests/Tabletop.Client.Tests/
// JumpMoveTests.cs's cases through the ports. The rule's name is the Ask's: the client knows none.
import { beforeAll, describe, expect, it } from 'vitest';
import type { Geometry, RouteFound } from '../src/lib/geometry';
import type { Frame, Projection } from '../src/lib/live/apply';
import { build } from '../src/lib/play/combatLog';
import type { Control } from '../src/lib/play/decisionBox';
import { barJump, barOf, doing, fullTitle, headOf } from '../src/lib/play/decisionCard';
import { describe as describeEvent } from '../src/lib/play/logText';
import type { Held } from '../src/lib/play/modelDrag';
import { alone, aloneBar, MoveHand, spentReason } from '../src/lib/play/moveHand';
import { farthestOf, jumpOf, jumps, ownOf } from '../src/lib/play/moveJumps';
import { rulerLines } from '../src/lib/play/moveOverlays';
import { labelled } from '../src/lib/play/movePaths';
import { inlineMoveWork, type MoveWork } from '../src/lib/play/moveWork';
import { gate, readDistance, readMove, readoutText, usedInFrame, type RulerReadout } from '../src/lib/play/moveRuler';
import { Names } from '../src/lib/play/names';
import type { EventPayload, GameEvent, ModelsMoved, MoveRegion, TerrainPlacement } from '../src/lib/protocol/wire.generated';
import { loadTestGeometry } from './geometry';
import { at, moveRig, onTable, region } from './moveRig';
import { FRAME, askOf, projectionOf, sample } from './play';

const TELEPORT = 'Teleport', ETHEREAL = 'Ethereal';
const O = { x: 0, y: 0 };
const offer = (rule: string, within: number, less: number, modelIds: string[]) => ({ rule, within, less, modelIds });

let g: Geometry;
beforeAll(async () => { g = await loadTestGeometry(); });

describe('what a move lets a model do', () => {
  const legal = region({ modelIds: ['a', 'b', 'c'], allowance: 12, slowed: { c: 6 }, jumps: [offer(ETHEREAL, 6, 6, ['a']), offer(TELEPORT, 3, 0, ['a', 'c'])] });

  it('a model offered several jumps takes the one that carries it farthest, and a drag reaches walk and jump together', () => {
    expect([jumpOf(legal, 'a')!.rule, jumpOf(legal, 'b'), jumpOf(legal, 'c')!.rule]).toEqual([TELEPORT, undefined, TELEPORT]);
    expect(['a', 'b', 'c'].map((id) => farthestOf(legal, id))).toEqual([15, 12, 9]);
    expect(['a', 'b', 'c'].map((id) => ownOf(legal, id))).toEqual([12, 12, 6]);
    expect([jumps(legal, ['b']), jumps(legal, ['b', 'c'])]).toEqual([false, true]);
    expect(farthestOf(region({ modelIds: ['a'], allowance: 12, jumps: [offer(ETHEREAL, 6, 6, ['a'])] }), 'a')).toBe(12);   // 6" + 6", as far as it walks
  });
});

describe('the ruler', () => {
  const legal = region({ modelIds: ['a'], allowance: 12, jumps: [offer(ETHEREAL, 6, 6, ['a'])] });
  const route = (points: [number, number][], distance: number, jump?: number): RouteFound =>
    ({ id: 'a', points: points.map(([x, y]) => ({ x, y })), distance, entersDifficult: false, footprints: [], dangerous: [], stretches: [], ...(jump === undefined ? {} : { jump }) });

  it('reads the walk against what the model may walk, and the jump apart', () => {
    const jumped = readMove(legal, 'a', O, { x: 11, y: 0 }, route([[0, 0], [5, 0], [11, 0]], 5, 1), 12, null);
    expect(jumped).toMatchObject({ distance: 5, own: 6, remaining: 1, outOfRange: false, jump: { rule: ETHEREAL, length: 6 } });
    const walked = readMove(legal, 'a', O, { x: 11, y: 0 }, route([[0, 0], [11, 0]], 11), 12, null);
    expect(walked).toMatchObject({ distance: 11, remaining: 1, outOfRange: false });
    expect([walked.own, walked.jump]).toEqual([undefined, undefined]);
    expect(readMove(legal, 'a', O, { x: 13, y: 0 }, route([[0, 0], [7, 0], [13, 0]], 7, 1), 12, null)).toMatchObject({ overAllowance: true });
    expect(readMove(region({ modelIds: ['a'], allowance: 12, slowed: { a: 6 } }), 'a', O, { x: 7, y: 0 }, route([[0, 0], [7, 0]], 7), 12, null)).toMatchObject({ own: 6, overAllowance: true });
  });

  it('until its path lands reads the straight line, the jump taking what the walk does not reach', () => {
    const far = region({ modelIds: ['a'], allowance: 12, jumps: [offer(TELEPORT, 6, 0, ['a'])] });
    expect(readMove(far, 'a', O, { x: 12, y: 0 }, undefined, 12, null).jump).toBeUndefined();
    expect(readMove(far, 'a', O, { x: 16, y: 0 }, undefined, 12, null)).toMatchObject({ distance: 10, outOfRange: false, jump: { rule: TELEPORT, length: 6 } });
    expect(readMove(far, 'a', O, { x: 19, y: 0 }, undefined, 12, null)).toMatchObject({ distance: 13, outOfRange: true });
    expect(readMove(region({ modelIds: ['a'], allowance: 12 }), 'a', O, { x: 13, y: 0 }, undefined, 12, null)).toMatchObject({ distance: 13, outOfRange: true });
  });

  it('the distance a model has used leaves its jump out', () => {
    const go = (from: number, to: number, rule?: string): ModelsMoved => ({ kind: 'models_moved', moves: [{ modelId: 'a', from: onTable(from, 0), to: onTable(to, 0) }], ...(rule === undefined ? {} : { rule }) });
    const frame = { id: 'f', steps: [{ changes: [go(10, 13), go(13, 18, TELEPORT), go(18, 20)] }] } as unknown as Frame;
    expect(usedInFrame(frame, 'a')).toBeCloseTo(5, 9);
  });

  it('its line leaves the jump to its dashes and is read on the model past what it may walk', () => {
    const over = readDistance(8, 12, null, { rule: ETHEREAL, length: 4 }, 6);
    const lines = rulerLines([
      { from: O, to: { x: 11, y: 0 }, readout: readDistance(11, 12) },
      { from: O, to: { x: 12, y: 0 }, readout: over, path: [O, { x: 4, y: 0 }, { x: 8, y: 0 }, { x: 12, y: 0 }], jump: 1 },
      { from: O, to: { x: 4, y: 0 }, readout: readDistance(0, 12, null, { rule: ETHEREAL, length: 4 }, 6), path: [O, { x: 4, y: 0 }], jump: 0 },
    ]);
    expect(lines.map((l) => [l.text, l.jump, l.outOfRange])).toEqual([['', undefined, false], ['8.0"  (0.0" left)', 1, true], ['', 0, false]]);
    expect(lines[2]!.path).toHaveLength(2);                                                 // all of it a jump: kept, so nothing is drawn as a walk
    expect(gate([over], 'strict')).toEqual({ allowed: false, reason: '1 model past its allowance.' });
  });
});

describe('the card', () => {
  const s = sample();
  const [m, other] = [s.model.id, s.rival.id];
  const start: EventPayload = { kind: 'sequence_started', frameId: FRAME, sequence: 'rush', context: { actorUnitId: s.squad.id, targetUnitIds: [], weaponIds: [], action: 'Rush' } } as EventPayload;
  const p = projectionOf(s.game, s.board, [start]).projection;
  const head = (legal: MoveRegion) => headOf(askOf(legal, { question: 'move', prompt: 'Move', frameId: FRAME }), p, new Names(s.game, p));
  const legal = (rule: string, less: number, jumping: string[] = [m, other]): MoveRegion => region({ modelIds: [m, other], allowance: 12, jumps: [offer(rule, 6, less, jumping)] });

  it('is titled by the walk and the jump and never adds them up', () => {
    expect([fullTitle(head(legal(TELEPORT, 0))), head(legal(TELEPORT, 0)).prompt]).toEqual(['Rush 12" + Teleport 6"', null]);
    expect(fullTitle(head(legal(ETHEREAL, 6)))).toBe('Rush 6" + Ethereal 6"');
    expect([fullTitle(head(legal(ETHEREAL, 6, [m]))), head(legal(ETHEREAL, 6, [m])).prompt]).toEqual(['Rush', '1 of 2 models: 6" + Ethereal 6"']);
    expect(fullTitle(head(region({ modelIds: [m, other], allowance: 12 })))).toBe('Rush');
  });

  it('another team waits on the action alone', () => {
    expect(doing(askOf(legal(TELEPORT, 0), { question: 'move', prompt: 'Move', frameId: FRAME }), p, new Names(s.game, p))).toBe('Rush');
  });

  it('the bar shows walk and jump apart', () => {
    const teleport = offer(TELEPORT, 6, 0, [m]);
    expect(barOf([readDistance(0, 12)], 12, null, teleport)).toMatchObject({ text: '0" of 12"', jump: { text: '0" of 6"', fraction: 0 } });
    expect(barOf([readDistance(9, 12), readDistance(4, 12, null, { rule: TELEPORT, length: 3 })], 12, null, teleport))
      .toMatchObject({ text: '9" of 12"', fraction: 0.75, over: false, jump: { text: '3" of 6"', fraction: 0.5 } });
    expect(barOf([readDistance(5, 12, null, { rule: ETHEREAL, length: 6 }, 6)], 12, null, offer(ETHEREAL, 6, 6, [m]))).toMatchObject({ text: '5" of 6"', jump: { text: '6" of 6"' } });
    expect(barOf([readDistance(11, 12), readDistance(8, 12, null, undefined, 6)], 12, null, teleport).over).toBe(true);
    expect(barOf([readDistance(9, 12)], 12, null).jump).toBeUndefined();
  });

  // By hand (moveHand.ts): the C# tests' cases (JumpMoveTests).
  it('a drag spends the walk until the jump is picked, on that Ask or after a stop on the unit\'s next', () => {
    const hand = new MoveHand(), l = region({ modelIds: ['a', 'b'], jumps: [offer(TELEPORT, 6, 0, ['a'])] });
    expect(hand.jump('1', 'u', l)).toBe(false);
    hand.take('1', true);
    expect(hand.jump('1', 'u', l)).toBe(true);
    expect(hand.jump('1', 'u', region({ modelIds: ['a', 'b'] }))).toBe(false);
    hand.take('1', false);
    expect(hand.jump('1', 'u', l)).toBe(false);
    hand.stopped('1', 'u');
    expect(hand.jump('1', 'u', l)).toBe(false);                             // the stop is on its way
    expect([hand.jump('2', 'u', l), hand.jump('2', 'u', l)]).toEqual([true, true]);
    expect(hand.jump('1', 'u', l)).toBe(false);                             // an undo goes back to the walk
    hand.stopped('1', 'u');
    expect([hand.jump('3', 'other', l), hand.jump('4', 'u', l)]).toEqual([false, false]);
    hand.stopped('1', 'u'); hand.refused();
    expect(hand.jump('5', 'u', l)).toBe(false);
  });

  it('with the jump in hand a ghost goes as far as the jump alone, and the walk\'s bar keeps what is left', () => {
    const l = region({ modelIds: ['a', 'b'], allowance: 9.4, slowed: { b: 6 }, jumps: [offer(ETHEREAL, 6, 6, ['a'])] });
    expect(farthestOf(alone(l), 'a')).toBe(6);
    expect(farthestOf(alone(l), 'b')).toBe(0);
    const taken = readMove(alone(l), 'a', { x: 0, y: 0 }, { x: 5, y: 0 }, undefined, 0, null);
    expect(taken).toMatchObject({ distance: 0, outOfRange: false, jump: { length: 5 } });
    expect(readoutText(taken)).toBe('');
    expect(aloneBar(l, [readDistance(0, 0)], l.jumps![0]!)).toMatchObject({ text: '0" of 9.4"', jump: { text: '0" of 6"' } });
    expect(aloneBar(l, [readDistance(0, 0), taken], l.jumps![0]!)).toMatchObject({ text: '0" of 3.4"', over: false, jump: { text: '5" of 6"' } });
  });

  it('the jump cannot be picked once a drag has spent it', () => {
    const teleport = region({ modelIds: ['a', 'b'], allowance: 12, jumps: [offer(TELEPORT, 6, 0, ['a', 'b'])] }), ethereal = region({ modelIds: ['a', 'b'], allowance: 12, jumps: [offer(ETHEREAL, 6, 6, ['a', 'b'])] });
    const at = (a: RulerReadout, b: RulerReadout) => new Map([['a', a], ['b', b]]);
    const still = readDistance(0, 12), jumped = readDistance(3, 12, null, { rule: TELEPORT, length: 5 });
    expect(spentReason(teleport, at(readDistance(12, 12), still))).toBeNull();
    expect(spentReason(teleport, at(jumped, still))).toBeNull();
    expect(spentReason(teleport, at(jumped, jumped))).toBe('This drag already uses Teleport');
    expect(spentReason(ethereal, at(readDistance(6, 12), readDistance(7, 12)))).toBeNull();
    expect(spentReason(ethereal, at(readDistance(7, 12), readDistance(7, 12)))).toBe('Ethereal needs 6" of the move left');
  });

  it('the bar\'s jump is the one most models have', () => {
    expect(barJump(region({ modelIds: ['a', 'b', 'c'], jumps: [offer(ETHEREAL, 6, 6, ['c']), offer(TELEPORT, 6, 0, ['a', 'b'])] }))!.rule).toBe(TELEPORT);
    expect(barJump(region({ modelIds: ['a'] }))).toBeUndefined();
  });

  it('the log names walk and jump and never adds them up', () => {
    const go = (from: number, to: number, rule?: string): ModelsMoved => ({ kind: 'models_moved', moves: [{ modelId: m, from: onTable(from, 5), to: onTable(to, 5) }], ...(rule === undefined ? {} : { rule }) });
    const header = (...changes: ModelsMoved[]): string => {
      const payloads = [start, { kind: 'action_recorded', unitId: s.squad.id, action: 'Rush' }, { kind: 'step_completed', frameId: FRAME, step: 'move', rolls: [], changes }, { kind: 'sequence_finished', frameId: FRAME }] as EventPayload[];
      const log = payloads.map((payload, i) => ({ seq: i + 1, payload }) as unknown as GameEvent);
      const after = projectionOf(s.game, s.board, payloads).projection;
      const block = build(log, new Names(s.game, after)).find((e) => e.type === 'block');
      return block?.type === 'block' ? block.header : '';
    };
    expect(header(go(10, 18), go(18, 24, TELEPORT), go(24, 28))).toMatch(/· Rush · moved 12" · Teleport 6"$/);
    expect(header(go(10, 16, TELEPORT))).toMatch(/· Rush · Teleport 6"$/);
    expect(describeEvent({ seq: 1, payload: go(10, 16, TELEPORT) } as unknown as GameEvent, new Names(s.game, p))).toMatch(new RegExp(`moved ${s.squad.name} 6\\.0" by Teleport$`));
  });
});

it('one label a rule, on its longest jump', () => {
  const j = (rule: string, x: number) => ({ rule, from: O, to: { x, y: 0 } });
  expect(labelled([j(TELEPORT, 2), j(ETHEREAL, 1), j(TELEPORT, 5)])).toEqual([j(TELEPORT, 5), j(ETHEREAL, 1)]);
});

describe('the decision box', () => {
  const held = (ids: string[]) => ({ ids, origins: new Map(ids.map((id) => [id, at(10, 10)])), ends: new Map() }) as unknown as Held;

  it('shows the walk\'s bands until the area with the jumps in it is made, then that one area', () => {
    const r = moveRig();
    const [a, b] = r.ids as [string, string];
    r.openMove(region({ modelIds: [a, b], jumps: [offer(TELEPORT, 3, 0, [b])] }));
    r.hooks.picked([a]);
    expect(r.hooks.bands().map((x) => x.jump)).toEqual([undefined]);                       // nothing it holds may jump
    r.hooks.picked([b]);
    const bands = r.hooks.bands();
    expect(bands).toHaveLength(1);
    expect(bands[0]!.jump).toEqual([{ x: 5, y: 5 }, { x: 6, y: 5 }, { x: 5, y: 6 }]);
    expect(r.areaCalls.at(-1)!.ids!.sort()).toEqual([a, b].sort());
  });

  it('reads the walk and the jump apart on the bar and the ruler', () => {
    const r = moveRig();
    const [a] = r.ids as [string, string];
    r.setJump(1);
    r.openMove(region({ modelIds: [a], allowance: 12, jumps: [offer(TELEPORT, 6, 0, [a])] }));
    r.box.dragged(a, at(10, 14));
    const leg = Math.hypot(1, 2);
    expect((r.control('distances') as Extract<Control, { kind: 'distances' }>).items).toMatchObject([
      { fraction: expect.closeTo(leg / 12, 9), text: '2.2" of 12"' }, { fraction: expect.closeTo(leg / 6, 9), text: '2.2" of 6"' }]);
    const [readout] = r.hooks.readouts({ ...held([a]), ends: new Map([[a, { drawn: { x: 10, y: 14, z: 0 }, lands: { x: 10, y: 14, z: 0 } }]]) } as unknown as Held);
    expect([readout!.jump, readout!.path!.length]).toEqual([1, 3]);
  });

  it('answers with where each model jumps on the path its ghost shows', () => {
    const r = moveRig();
    const [a, b] = r.ids as [string, string];
    r.setJump(1);
    r.openMove(region({ modelIds: [a, b], allowance: 12, jumps: [offer(TELEPORT, 6, 0, [a])] }));
    r.box.dragged(a, { position: { x: 10, y: 14, z: 2 }, yaw: { degrees: 90 } });
    r.box.press('commit');
    const answer = (r.sent.at(-1) as unknown as { answer: { moves: unknown[]; jumps?: unknown[] } }).answer;
    expect(answer.moves).toHaveLength(2);
    // It leaves at the height it stands at and lands at its ghost's, facing as it started: the server rests either end.
    expect(answer.jumps).toEqual([{ modelId: a, rule: TELEPORT, from: at(11, 12), to: { position: { x: 10, y: 14, z: 2 }, yaw: { degrees: 0 } } }]);
  });

  it('answers with no jumps when no model takes one', () => {
    const r = moveRig();
    const [a] = r.ids as [string, string];
    r.openMove(region({ modelIds: [a], allowance: 12, jumps: [offer(TELEPORT, 6, 0, [a])] }));
    r.box.dragged(a, at(10, 14));
    r.box.press('commit');
    expect((r.sent.at(-1) as unknown as { answer: object }).answer).not.toHaveProperty('jumps');
  });

  it('a commit made before the workers have answered works its paths out at once', () => {
    const late: MoveWork = { open() {}, close() {}, area: () => null, jumpArea: () => null, frame: () => null, onChanged: () => () => {} };
    const r = moveRig({ work: late });
    const [a] = r.ids as [string, string];
    r.setJump(1);
    r.openMove(region({ modelIds: [a], allowance: 12, jumps: [offer(TELEPORT, 6, 0, [a])] }));
    r.box.dragged(a, at(10, 14));
    r.box.press('commit');
    expect((r.sent.at(-1) as unknown as { answer: { jumps?: { from: unknown }[] } }).answer.jumps!.map((j) => j.from)).toEqual([at(11, 12)]);
  });
});

// A wall 1" thick across the table at x = 14, over the real geometry.
it('a drag past a wall walks, jumps and walks on, and its answer says where', () => {
  const r = moveRig({ squad: 1 });
  const [a] = r.ids as [string];
  const wall = { id: 'aaaaaaaa-0000-7000-8000-000000000001', visual: { builtin: 'crater' }, position: { x: 14, y: 24, z: 0 }, yaw: { degrees: 0 }, scale: 1,
    volumes: [{ id: 'aaaaaaaa-0000-7000-8000-000000000002', volume: { kind: 'solid', footprint: { kind: 'rect', a: 1, b: 48 }, offset: { x: 0, y: 0 }, yaw: { degrees: 0 }, bottom: 0, top: 3, declarations: 'impassable' } }] } as unknown as TerrainPlacement;
  const p = { ...r.applier.projection, board: { ...r.applier.projection.board, table: { ...r.applier.projection.board.table, terrain: [wall] } } } as unknown as Projection;
  const legal = region({ modelIds: [a], allowance: 6, impassableVolumeIds: [wall.volumes[0]!.id], jumps: [offer(TELEPORT, 3, 0, [a])] });
  const work = inlineMoveWork(() => g);
  work.open('wall', legal, p);
  const to = at(17, 10), answer = work.frame('wall', new Map([[a, to]]))!;
  const route = answer.routes.get(a)!;
  expect(route.jump).toBeDefined();
  const read = readMove(legal, a, { x: 10, y: 10 }, { x: 17, y: 10 }, route, answer.allowance, null);
  expect(read.outOfRange).toBe(false);
  expect(read.jump!.length).toBeLessThanOrEqual(3 + 1e-6);
  expect(read.distance + read.jump!.length).toBeCloseTo(7, 3);
  const [from, land] = [route.points[route.jump!]!, route.points[route.jump! + 1]!];
  expect(from.x).toBeLessThan(13.5);
  expect(land.x).toBeGreaterThan(14.5);
  work.close('wall');
});

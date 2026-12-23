import { describe, expect, it } from 'vitest';
import type { Contact } from '../src/lib/geometry';
import type { Frame } from '../src/lib/live/apply';
import type { Control } from '../src/lib/play/decisionBox';
import type { Held } from '../src/lib/play/modelDrag';
import { at, moveRig, onTable, region, tick } from './moveRig';

const answerOf = (c: unknown) => (c as { answer: { kind: string; moves: { modelId: string; from: unknown; to: any }[]; continues: boolean } }).answer;
const contact = (modelId: string, kind: Contact['kind'] = 'on_base'): Contact => ({ modelId, kind });

describe('the move Ask', () => {
  it('a move from the table proposes each model where it stands and draws the allowance as a bar', () => {
    const r = moveRig();
    const [a, b] = r.ids as [string, string];
    r.applier.projection.stack.push({
      id: 'f1', sequence: 'activation', context: {} as never, outline: [],
      steps: [{ step: 'move', answer: undefined, rolls: [], values: undefined, applied: undefined,
        changes: [{ kind: 'models_moved', moves: [{ modelId: a, from: onTable(7, 6), to: onTable(10, 10) }] }] }],
    } as Frame);
    r.openMove(region({ modelIds: [a, b] }), { frameId: 'f1' });
    expect([...r.box.ghosts]).toEqual([[a, at(10, 10)], [b, at(12, 10)]]);
    expect([...r.box.proposing]).toEqual([a, b]);
    expect(r.panel.note).toBe('');
    expect(r.control('bar')).toMatchObject({ kind: 'bar', bar: { text: '0" of 6"', over: false, minimumFraction: null } });
    expect(r.hooks.allowance()).toEqual([{ centre: { x: 10, y: 10 }, radius: 6 }]);
    r.hooks.picked([b]);
    expect(r.hooks.allowance()).toEqual([{ centre: { x: 10, y: 10 }, radius: 6 }, { centre: { x: 12, y: 10 }, radius: 6 }]);
    expect(r.control('commit')).toMatchObject({ label: 'Commit', key: '1', primary: true });
  });

  it('each listed model\'s area is asked of the geometry once per Ask, with the Ask\'s dangerous and unstable volumes', () => {
    const r = moveRig();
    const [a, b] = r.ids as [string, string];
    r.openMove(region({ modelIds: [a, b], allowance: 12, difficultVolumeIds: ['w'], difficultCap: 6, dangerousVolumeIds: ['p'], unstableVolumeIds: ['u'], unstableOver: 6 }));
    expect(r.hooks.bands()).toHaveLength(1);
    expect(r.areaCalls).toHaveLength(1);
    expect(r.areaCalls[0]!.request).toMatchObject({ allowance: 12, difficult: ['w'], difficultCap: 6, dangerous: ['p'], unstable: ['u'], unstableOver: 6 });
    expect(r.areaCalls[0]!.request.stationary.length).toBeGreaterThan(0);   // the rival and the truck stand in the way
    r.hooks.bands();
    expect(r.areaCalls).toHaveLength(1);                                                            // kept for the Ask
    r.hooks.picked([b]);
    expect(r.hooks.bands()).toHaveLength(2);
    expect(r.areaCalls).toHaveLength(2);
  });

  it('each ghost reads the path the server measures, and the unit is held to the cap once any path goes in difficult ground', () => {
    const r = moveRig();
    const [a, b] = r.ids as [string, string];
    r.openMove(region({ modelIds: [a, b], allowance: 12, difficultVolumeIds: ['w'], difficultCap: 6, dangerousVolumeIds: ['p'] }));
    r.box.dragged(a, { position: { x: 10, y: 14, z: 0 }, yaw: { degrees: 0 } });                 // 4" north of where it stands
    const bent = 2 * Math.hypot(1, 2);
    expect((r.control('bar') as { bar: { used: number; allowance: number } }).bar).toMatchObject({ allowance: 12 });
    expect((r.control('bar') as { bar: { used: number } }).bar.used).toBeCloseTo(bent, 9);
    expect(r.routeCalls.at(-1)).toMatchObject({ models: [{ id: a, to: { x: 10, y: 14 } }], dangerous: ['p'] });
    expect(r.routeCalls.at(-1)!.capped).toBe(false);
    const held = { ids: [a], origins: new Map([[a, at(10, 10)]]), ends: new Map([[a, { drawn: { x: 10, y: 14, z: 0 }, lands: { x: 10, y: 14, z: 0 } }]]) } as unknown as Held;
    const [readout] = r.hooks.readouts(held);
    expect(readout!.path).toEqual([{ x: 10, y: 10 }, { x: 11, y: 12 }, { x: 10, y: 14 }]);
    expect(readout!.readout.distance).toBeCloseTo(bent, 9);
    // Into difficult ground (x > 30 in the rig): every model is held to 6" and measured by its shortest path within it.
    r.box.dragged(b, { position: { x: 32, y: 10, z: 0 }, yaw: { degrees: 0 } });
    expect(r.routeCalls.at(-1)!.capped).toBe(true);
    expect(r.control('bar')).toMatchObject({ bar: { allowance: 6 } });
  });

  it('a minimum distance marks the bar', () => {
    const r = moveRig();
    r.openMove(region({ modelIds: r.ids, allowance: 36, minDistance: 30 }));
    expect(r.control('bar')).toMatchObject({ bar: { text: '0" of 36"', minimumFraction: 30 / 36 } });
  });

  it('a shelf placement rings the anchor and carries the prompt', () => {
    const r = moveRig();
    r.openMove(region({ modelIds: r.reserveIds, allowance: 0, separation: 1, passesModels: true, containment: { enterable: [], exitingId: r.truck, exitWithin: 6 } }));
    expect(r.panel.head).toMatchObject({ icon: 'army', title: 'Place', prompt: 'Advance' });
    expect(r.box.ghosts.size).toBe(2);
    for (const g of r.box.ghosts.values()) expect(Math.hypot(g.position.x - 20, g.position.y - 10)).toBeCloseTo(2 + 1 + 0.5, 6);   // the anchor's half, the separation, the model's half
    expect(r.hooks.allowance()).toEqual([]);
  });

  it('a disembark rings the container and names it', () => {
    const r = moveRig();
    for (const id of r.ids) r.applier.projection.models.get(id)!.location = { kind: 'inside', containerId: r.truck };
    r.openMove(region({ modelIds: r.ids, allowance: 0, containment: { enterable: [], exitingId: r.truck, exitWithin: 6 } }));
    expect(r.panel.head).toMatchObject({ title: 'Disembark', prompt: 'Fully within 6" of Truck' });
    expect(r.box.ghosts.size).toBe(2);
    expect(r.control('stop')).toBeUndefined();
  });

  it('a disembark starts its ghosts beside the container where the exit allows, and holds the container still', () => {
    const r = moveRig();
    for (const id of r.ids) r.applier.projection.models.get(id)!.location = { kind: 'inside', containerId: r.truck };
    r.openMove(region({ modelIds: r.ids, allowance: 0, separation: 1, containment: { enterable: [], exitingId: r.truck, exitWithin: 6 } }));
    for (const g of r.box.ghosts.values()) expect(Math.hypot(g.position.x - 20, g.position.y - 10)).toBeCloseTo(2 + 1 + 0.5, 6);   // clear of it, never on it
    expect(r.exitCalls.length).toBeGreaterThanOrEqual(2);                                     // each spot asked of the exit
    expect([...r.box.pinned]).toEqual([r.truck]);
    r.box.enter();
    expect(answerOf(r.sent[0]).moves.map((m) => m.to.kind)).toEqual(['table', 'table']);
  });

  it('a disembark ghost the exit does not allow is marked with the reason', () => {
    const r = moveRig();
    for (const id of r.ids) r.applier.projection.models.get(id)!.location = { kind: 'inside', containerId: r.truck };
    r.openMove(region({ modelIds: r.ids, allowance: 0, containment: { enterable: [], exitingId: r.truck, exitWithin: 6 } }));
    r.setExit(null);
    r.box.dragged(r.ids[0]!, at(40, 40));
    expect(r.violations.marked.get(r.ids[0]!)).toBe('beyond 6" of Truck');
  });

  it('a disembark answers the exit yaw at the drop, not the ghost\'s', () => {
    const r = moveRig();
    for (const id of r.ids) r.applier.projection.models.get(id)!.location = { kind: 'inside', containerId: r.truck };
    const walls = ['11111111-0000-7000-8000-000000000001'];
    r.openMove(region({ modelIds: r.ids, allowance: 0, impassableVolumeIds: walls, containment: { enterable: [], exitingId: r.truck, exitWithin: 6 } }));
    r.setExit({ degrees: 45 });
    r.box.dragged(r.ids[0]!, at(14, 10, 135));                                // the player turned it to 135°
    r.box.enter();
    expect(answerOf(r.sent[0]).moves[0]!.to).toEqual({ kind: 'table', placement: { position: { x: 14, y: 10, z: 0 }, yaw: { degrees: 45 } } });
    const [body, container, within, drop, , impassable] = r.exitCalls.filter((c) => (c[3] as { x: number }).x === 14).at(-1)! as [any, any, number, any, unknown, string[]];
    expect([body.base.shape, container.placement.position, within, drop, impassable]).toEqual(['circle', { x: 20, y: 10, z: 0 }, 6, { x: 14, y: 10 }, walls]);
  });

  it('a disembark no facing fits answers the container\'s facing', () => {
    const r = moveRig();
    for (const id of r.ids) r.applier.projection.models.get(id)!.location = { kind: 'inside', containerId: r.truck };
    r.applier.projection.models.get(r.truck)!.location = { kind: 'table', placement: at(20, 10, 90) };
    r.openMove(region({ modelIds: r.ids, allowance: 0, containment: { enterable: [], exitingId: r.truck, exitWithin: 6 } }));
    r.setExit(null);
    r.box.dragged(r.ids[0]!, at(40, 40, 135));                                // out of reach: no facing fits
    r.box.enter();
    expect(answerOf(r.sent[0]).moves[0]!.to.placement.yaw).toEqual({ degrees: 90 });
  });

  it('a dragged ghost regates with contacts and readouts', () => {
    const r = moveRig();
    const [a] = r.ids as [string, string];
    r.openMove(region({ modelIds: r.ids, separation: 1 }));
    expect(r.reason()).toBe('');
    r.setFound(new Map([[a, contact(a, 'too_close')]]));
    r.box.dragged(a, at(18, 10));                                              // 8" from where it stood: past the allowance
    expect(r.reason()).toBe('1 model past its allowance · within 1" of another unit.');
    expect(r.contactCalls.length).toBeGreaterThan(1);
    expect([...(r.contactCalls.at(-1)![1] as Map<string, unknown>).keys()]).toEqual(r.ids);
    const held = { ids: [a], origins: new Map([[a, at(10, 10)]]), ends: new Map([[a, { id: a, drawn: { x: 18, y: 10, z: 0.5 }, lands: { x: 16, y: 10, z: 0 } }]]) } as unknown as Held;
    expect(r.hooks.readouts(held)).toMatchObject([{ modelId: a, from: { x: 10, y: 10 }, to: { x: 16, y: 10 }, readout: { distance: 6, overAllowance: false } }]);
    expect(r.hooks.readouts(null)).toEqual([]);
  });

  it('under strict a mark disables Commit and Stop', () => {
    const r = moveRig({ enforcement: 'strict' });
    const [a] = r.ids as [string, string];
    r.openMove(region({ modelIds: r.ids, stoppable: true }));
    expect(r.disabled('commit')).toBe(false);
    r.setFound(new Map([[a, contact(a)]]));
    r.box.dragged(a, at(11, 10));
    expect(r.disabled('commit')).toBe(true);
    expect(r.disabled('stop')).toBe(true);
    expect(r.reason()).toBe('overlaps a base.');
    r.box.press('commit'); r.box.enter(); r.box.stop();
    expect(r.sent).toHaveLength(0);
    r.setFound(new Map());
    r.box.dragged(a, at(12, 11));
    expect(r.disabled('commit')).toBe(false);
  });

  /** The two distances' buttons as the card has them. */
  const pair = (r: ReturnType<typeof moveRig>) => (r.control('distances') as Extract<Control, { kind: 'distances' }>).items;

  it('a move with a jump has its two distances as buttons: the walk lit, the jump alone once picked', () => {
    const r = moveRig({ enforcement: 'strict' });
    const [a, b] = r.ids as [string, string];
    r.openMove(region({ modelIds: r.ids, allowance: 12, jumps: [{ rule: 'Teleport', within: 6, less: 0, modelIds: r.ids }] }));
    expect(pair(r)).toMatchObject([{ id: 'walk', key: '2', text: '0" of 12"', lit: true, disabled: false }, { id: 'jump', label: 'Teleport', key: '3', text: '0" of 6"', lit: false, disabled: false }]);
    expect(r.box.actions.map((x) => x.id)).toEqual(['commit', 'walk', 'jump', 'pass']);
    r.box.press('walk');                                                    // lit already: nothing
    r.box.press('jump');
    expect(r.sent).toHaveLength(0);                                         // nothing dragged, so nothing to stop
    expect(pair(r)).toMatchObject([{ lit: false }, { lit: true }]);
    expect(r.hooks.region()).toMatchObject({ allowance: 0 });
    expect(r.box.ghosts.get(b)).toBeDefined();
    r.box.number(2);
    expect(pair(r)).toMatchObject([{ lit: true }, { lit: false }]);
    expect(r.hooks.region()).toMatchObject({ allowance: 12 });
    r.box.dragged(a, at(12, 11));
    r.box.press('jump');
    expect(answerOf(r.sent[0])).toMatchObject({ kind: 'destinations', continues: true });
  });

  it('the jump lights by itself when a drag takes it, and cannot be picked over again', () => {
    const r = moveRig({ enforcement: 'warn' });
    const [a] = r.ids as [string, string];
    r.openMove(region({ modelIds: [a], allowance: 12, jumps: [{ rule: 'Teleport', within: 6, less: 0, modelIds: [a] }] }));
    r.setJump(0);
    r.box.dragged(a, at(10, 14));
    expect(pair(r)).toMatchObject([{ lit: true }, { lit: true }]);
    r.box.press('jump');
    expect(r.sent).toHaveLength(0);
  });

  it('a path crossing dangerous ground warns, marks its model and never holds the commit, even under strict', () => {
    const r = moveRig({ enforcement: 'strict' });
    const [a] = r.ids as [string, string];
    r.openMove(region({ modelIds: r.ids, allowance: 100 }));
    r.box.dragged(a, at(45, 10));
    expect(r.disabled('commit')).toBe(false);
    expect(r.reason()).toMatch(/^.+ crosses terrain: Dangerous terrain test\.$/);
    expect(r.violations.warned.get(a)).toBe('Dangerous terrain test');
    expect(r.hooks.paths().find((p) => p.modelId === a)?.footprints.some((f) => f.dangerous)).toBe(true);
    r.box.dragged(a, at(12, 10));
    expect(r.reason()).toBe('');
    expect(r.violations.warned.size).toBe(0);
  });

  it('under warn the reason shows and Commit sends', () => {
    const r = moveRig({ enforcement: 'warn' });
    const [a] = r.ids as [string, string];
    r.openMove(region({ modelIds: r.ids }));
    r.setFound(new Map([[a, contact(a)]]));
    r.box.dragged(a, at(11, 10));
    expect(r.reason()).toBe('overlaps a base.');
    expect(r.disabled('commit')).toBe(false);
    r.box.enter();
    expect(r.sent).toHaveLength(1);
  });

  it('commit sends Destinations with each ghost\'s facing', () => {
    const r = moveRig();
    const [a, b] = r.ids as [string, string];
    const ask = r.openMove(region({ modelIds: r.ids }));
    r.box.dragged(a, at(13, 12, 90));
    r.box.enter();
    expect(r.sent[0]).toMatchObject({ kind: 'answer_ask', askId: ask.id });
    const answer = answerOf(r.sent[0]);
    expect(answer.kind).toBe('destinations');
    expect(answer.continues).toBe(false);
    expect(answer.moves).toEqual([
      { modelId: a, from: onTable(10, 10), to: { kind: 'table', placement: at(13, 12, 90) } },
      { modelId: b, from: onTable(12, 10), to: { kind: 'table', placement: at(12, 10) } },
    ]);
    expect(r.drops.holds(a)).toBe(true);                                       // drawn at its drop until the move's event
    expect(r.box.ghosts.size).toBe(0);
  });

  it('an accepted commit holds no drop past its settling, so a model the step did not move is drawn where the projection has it', async () => {
    const r = moveRig();
    const [a, b] = r.ids as [string, string];
    r.openMove(region({ modelIds: r.ids }));
    r.box.dragged(a, at(13, 12));
    r.box.enter();
    expect(r.drops.holds(a) && r.drops.holds(b)).toBe(true);
    r.accept(0);
    await tick();
    expect(r.drops.all.size).toBe(0);
  });

  it('the stop sends continues true', () => {
    const r = moveRig();
    r.openMove(region({ modelIds: r.ids, stoppable: true }));
    expect(r.control('stop')).toMatchObject({ label: 'Stop here', key: '2' });
    expect(r.box.stop()).toBe(true);
    expect(answerOf(r.sent[0]).continues).toBe(true);
  });

  it('a click on an enterable container answers Inside for every model', () => {
    const r = moveRig();
    r.openMove(region({ modelIds: r.ids, containment: { enterable: [r.truck] } }));
    expect(r.panel.note).toBe('Click to embark: Truck (Truck)');
    expect([...r.box.eligible]).toEqual([r.truck]);
    r.box.target(r.rival);
    expect(r.sent).toHaveLength(0);
    r.box.target(r.truck);
    expect(answerOf(r.sent[0]).moves.map((m) => [m.modelId, m.to])).toEqual(r.ids.map((id) => [id, { kind: 'inside', containerId: r.truck }]));
  });

  it('Esc puts the ghosts back and clears the marks', () => {
    const r = moveRig();
    const [a] = r.ids as [string, string];
    r.openMove(region({ modelIds: r.ids }));
    r.setFound(new Map([[a, contact(a)]]));
    r.box.dragged(a, at(15, 12));
    expect(r.violations.marked.size).toBe(1);
    r.setFound(new Map());
    expect(r.box.cancel()).toBe(true);
    expect(r.box.ghosts.get(a)).toEqual(at(10, 10));
    expect(r.violations.marked.size).toBe(0);
  });

  it('a refused commit returns its ghosts marked with the server\'s detail', async () => {
    const r = moveRig();
    const [a, b] = r.ids as [string, string];
    r.openMove(region({ modelIds: r.ids }));
    r.box.dragged(a, at(14, 12, 45));
    r.box.enter();
    expect(r.drops.holds(a)).toBe(true);
    r.refuse(0, 'Squad (S1) would move through another model');
    await tick();
    expect(r.panel.refusal).toBe('The server refused: Squad (S1) would move through another model');
    expect(r.box.ghosts.get(a)).toEqual(at(14, 12, 45));
    expect(r.box.ghosts.get(b)).toEqual(at(12, 10));
    expect(r.violations.marked.get(a)).toBe('Squad (S1) would move through another model');
    expect(r.violations.marked.has(b)).toBe(false);                            // only the model it moved
    expect(r.drops.holds(a)).toBe(false);
    expect(r.control('commit')).toBeDefined();
  });

  it('the marks lapse when a refused model is dragged', async () => {
    const r = moveRig();
    const [a] = r.ids as [string, string];
    r.openMove(region({ modelIds: r.ids }));
    r.box.dragged(a, at(14, 12));
    r.box.enter();
    r.refuse(0, 'no');
    await tick();
    expect(r.violations.marked.size).toBe(1);
    r.box.dragged(a, at(15, 12));
    expect(r.violations.marked.size).toBe(0);
  });

  it('a refusal shows its reason once, over the gate\'s line of the same words', async () => {
    const r = moveRig();
    const [a] = r.ids as [string, string];
    r.openMove(region({ modelIds: r.ids }));
    r.box.dragged(a, at(14, 12));
    r.box.enter();
    r.refuse(0, 'Squad (S1) would move through another model');
    await tick();
    expect(r.panel.refusal).toBe('The server refused: Squad (S1) would move through another model');
    expect(r.reason()).toBe('');
  });

  it('a refusal clears once a ghost is dragged again', async () => {
    const r = moveRig();
    const [a] = r.ids as [string, string];
    r.openMove(region({ modelIds: r.ids }));
    r.box.dragged(a, at(14, 12));
    r.box.enter();
    r.refuse(0, 'no');
    await tick();
    expect(r.panel.refusal).toBe('The server refused: no');
    r.box.dragged(a, at(15, 12));
    expect(r.panel.refusal).toBeNull();
    expect(r.panel.visible).toBe(true);
  });

  it('a failed send frees the drop and shows why', async () => {
    const r = moveRig();
    const [a] = r.ids as [string, string];
    r.openMove(region({ modelIds: r.ids }));
    r.box.dragged(a, at(14, 12));
    r.box.enter();
    r.fail(0, new Error('socket closed'));
    await tick();
    expect(r.drops.holds(a)).toBe(false);
    expect(r.panel.refusal).toBe('Could not send the answer: socket closed');
  });

  it('ghosts kept across a reconnect come back for the same Ask and not for another', () => {
    const r = moveRig();
    const [a] = r.ids as [string, string];
    const ask = r.openMove(region({ modelIds: r.ids }));
    r.box.dragged(a, at(14, 12, 30));
    r.reconnect(true); r.box.render();
    expect(r.box.ghosts.size).toBe(0);
    r.reconnect(false); r.box.render();
    expect(r.box.ghosts.get(a)).toEqual(at(14, 12, 30));
    // Another Ask after a reconnect gets the projection's positions.
    r.reconnect(true); r.box.render();
    r.apply({ kind: 'ask_closed', askId: ask.id, answers: [] });
    r.openMove(region({ modelIds: r.ids }));
    r.reconnect(false); r.box.render();
    expect(r.box.ghosts.get(a)).toEqual(at(10, 10));
  });

  it('a container gone from the table notes it and offers nothing', () => {
    const r = moveRig();
    r.applier.projection.models.get(r.truck)!.location = { kind: 'shelf' };
    r.openMove(region({ modelIds: r.ids, allowance: 0, containment: { enterable: [], exitingId: r.truck, exitWithin: 6 } }));
    expect(r.panel.note).toBe('The container is no longer on the table.');
    expect(r.control('commit')).toBeUndefined();
    expect(r.box.ghosts.size).toBe(0);
    expect(r.box.proposing.size).toBe(0);
  });
});

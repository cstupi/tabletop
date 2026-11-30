import { describe, expect, it } from 'vitest';
import { armyLabel, armyOptions, armySeats, endSetupText, pickArmy } from '../src/lib/lobby/lobbyView';
import { isCreator } from '../src/lib/lobby/seats';
import type { GameInfo, Participant, TableState } from '../src/lib/protocol/wire.generated';
import type { ArmySummary, PropertiesSummary } from '../src/lib/api/types';

const T1 = 't1', T2 = 't2';
const row = (id: string, account: string, name: string, extra: Partial<Participant> = {}): Participant => ({ id, accountId: account, name, ...extra });
const game = (participants: Participant[], status: GameInfo['status'] = 'lobby'): GameInfo => ({
  id: 'g', name: 'G', status, createdBy: 'a1', gameRules: 'r', propertiesHash: 'h', schedulerShape: 'alternating-activation',
  enforcement: 'warn', waitsBetweenSteps: false, teams: [{ id: T1, ordinal: 1 }, { id: T2, ordinal: 2 }], participants, optionalRules: {},
});

describe('LobbyView', () => {
  // LobbyViewTests.cs: the GET /v1/properties rows the pickers read, each system's served set, and GF 3.5 not served.
  const sets: PropertiesSummary[] = [
    { contentHash: 'sha256:a', name: 'Grimdark Future v3.5.1', gameRules: 'grimdark-future', default: false, gameSystem: 'grimdark-future', edition: '3.5', displayName: 'Grimdark Future 3.5', served: false },
    { contentHash: 'sha256:b', name: 'Grimdark Future v3.6.0', gameRules: 'grimdark-future-3.6', default: true, gameSystem: 'grimdark-future', edition: '3.6', displayName: 'Grimdark Future 3.6', served: true },
    { contentHash: 'sha256:c', name: 'Age of Fantasy v3.6.1', gameRules: 'age-of-fantasy-3.6', default: false, gameSystem: 'age-of-fantasy', edition: '3.6', displayName: 'Age of Fantasy 3.6', served: true },
  ];
  const gf36: GameInfo = { ...game([]), gameRules: 'grimdark-future-3.6', gameSystem: 'grimdark-future', edition: '3.6', displayName: 'Grimdark Future 3.6' };
  const army = (id: string, name: string, gameSystem: string, edition: string, displayName?: string): ArmySummary =>
    ({ id, name, gameSystem, source: 'x', units: 1, models: 1, edition, ...(displayName === undefined ? {} : { displayName }) });

  it('the army label is the name and the display name', () => {
    expect(armyLabel(army('a', 'Orcs', 'grimdark-future', '3.6', 'Grimdark Future 3.6'))).toBe('Orcs (Grimdark Future 3.6)');
    expect(armyLabel(army('a', 'Orcs', 'grimdark-future', '3.6'))).toBe('Orcs (grimdark-future 3.6)');
  });

  it('a matching army is selectable', () => {
    const options = armyOptions(gf36, [army('e', 'Elves', 'grimdark-future', '3.6', 'Grimdark Future 3.6')], sets);
    expect(options.map((o) => [o.disabledReason, o.text])).toEqual([[null, 'Elves (Grimdark Future 3.6)']]);
  });

  it('an army of another system is disabled with the reason, after the selectable ones', () => {
    const options = armyOptions(gf36, [army('d', 'Dwarves', 'age-of-fantasy', '3.6', 'Age of Fantasy 3.6'), army('e', 'Elves', 'grimdark-future', '3.6', 'Grimdark Future 3.6')], sets);
    expect(options.map((o) => [o.army.id, o.disabledReason])).toEqual([
      ['e', null], ['d', 'Age of Fantasy 3.6 list; this game plays Grimdark Future 3.6'],
    ]);
    expect(options[1]!.text).toBe('Dwarves (Age of Fantasy 3.6) · Age of Fantasy 3.6 list; this game plays Grimdark Future 3.6');
  });

  it("an edition not its system's served one adds the re-import", () => {
    expect(armyOptions(gf36, [army('o', 'Orcs', 'grimdark-future', '3.5', 'Grimdark Future 3.5')], sets)[0]!.disabledReason)
      .toBe('Grimdark Future 3.5 list; this game plays Grimdark Future 3.6; re-import it from Army Forge');
  });

  it('an unserved army of another system than the game adds no re-import', () => {
    const aof: GameInfo = { ...game([]), gameRules: 'age-of-fantasy-3.6', gameSystem: 'age-of-fantasy', edition: '3.6', displayName: 'Age of Fantasy 3.6' };
    expect(armyOptions(aof, [army('o', 'Orcs', 'grimdark-future', '3.5', 'Grimdark Future 3.5')], sets)[0]!.disabledReason)
      .toBe('Grimdark Future 3.5 list; this game plays Age of Fantasy 3.6');
  });

  it('a served army in an older edition game is disabled without the re-import', () => {
    const gf35: GameInfo = { ...game([]), gameSystem: 'grimdark-future', edition: '3.5', displayName: 'Grimdark Future 3.5' };
    expect(armyOptions(gf35, [army('e', 'Elves', 'grimdark-future', '3.6', 'Grimdark Future 3.6')], sets)[0]!.disabledReason)
      .toBe('Grimdark Future 3.6 list; this game plays Grimdark Future 3.5');
  });

  it('a game without rule-set facts disables nothing', () => {
    expect(armyOptions(game([]), [army('d', 'Dwarves', 'age-of-fantasy', '3.6', 'Age of Fantasy 3.6')], sets)[0]!.disabledReason).toBeNull();
  });

  it('the creator is the account that made the game', () => {
    const g = game([row('p1', 'a1', 'Ann'), row('p2', 'a2', 'Bo', { teamId: T2 })]);
    expect(isCreator(g, 'p1')).toBe(true);
    expect(isCreator(g, 'p2')).toBe(false);
  });

  it('one army picker per team I hold, labelled per team when several', () => {
    const one = game([row('p1', 'a1', 'Ann', { teamId: T1, armyId: 'x' })]);
    expect(armySeats(one, 'p1')).toEqual([{ teamId: T1, label: 'Your army', armyId: 'x' }]);
    const two = game([row('p1', 'a1', 'Ann', { teamId: T1 }), row('p2', 'a1', 'Ann', { teamId: T2 })]);
    expect(armySeats(two, 'p1').map((s) => s.label)).toEqual(['Your army for Team 1', 'Your army for Team 2']);
    expect(armySeats(game([row('p1', 'a1', 'Ann')]), 'p1')).toEqual([{ teamId: null, label: 'Your army', armyId: null }]);
    expect(pickArmy({ teamId: T1, label: '', armyId: null }, 'z')).toEqual({ kind: 'pick_army', armyId: 'z', teamId: T1 });
    expect(pickArmy({ teamId: null, label: '', armyId: 'x' }, null)).toEqual({ kind: 'pick_army' });
  });

  it('endSetupText counts pieces whose centre is off the slab', () => {
    const piece = (x: number, y: number) => ({ id: `${x}`, position: { x, y, z: 0 } });
    const draft = { size: { width: 72, length: 48 }, terrain: [piece(76, 4), piece(72, 48), piece(10, 10)] } as unknown as TableState;
    expect(endSetupText(draft)).toBe('End setup (1 piece off the table will be removed)');
    const three = { ...draft, terrain: [piece(76, 4), piece(-1, 4), piece(10, 49)] } as unknown as TableState;
    expect(endSetupText(three)).toBe('End setup (3 pieces off the table will be removed)');
    expect(endSetupText({ ...draft, terrain: [piece(10, 10)] } as unknown as TableState)).toBe('End setup');
    expect(endSetupText(null)).toBe('End setup');
  });
});

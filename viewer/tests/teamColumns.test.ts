import { describe, expect, it } from 'vitest';
import { armyOf } from '../src/lib/lobby/computers';
import { columnsOf, creatorName, moveTo, moves, stillToDo } from '../src/lib/lobby/teamColumns';
import type { GameInfo, Participant } from '../src/lib/protocol/wire.generated';

// TeamColumnsTests.cs, the same game: Ann (the creator) and Ben on Team 1, Ann with an army; Cid on Team 2 with one; Team 3 empty; Dee teamless.
const T1 = 't1', T2 = 't2', T3 = 't3';
const row = (id: string, account: string, name: string, extra: Partial<Participant> = {}): Participant => ({ id, accountId: account, name, ...extra });
const base: Participant[] = [
  row('ann', 'a-ann', 'Ann', { teamId: T1, armyId: 'x', armyName: 'Iron Legion' }), row('ben', 'a-ben', 'Ben', { teamId: T1 }),
  row('cid', 'a-cid', 'Cid', { teamId: T2, armyId: 'y', armyName: 'Orc Marauders' }), row('dee', 'a-dee', 'Dee'),
];
const game = (participants: Participant[] = base, status: GameInfo['status'] = 'lobby', teams = [{ id: T2, ordinal: 2 }, { id: T1, ordinal: 1 }, { id: T3, ordinal: 3 }]): GameInfo => ({
  id: 'g', name: 'G', status, createdBy: 'a-ann', gameRules: 'grimdark-future-3.6',
  ruleSetFacts: { id: 'grimdark-future-3.6', gameSystem: 'grimdark-future', edition: '3.6', displayName: 'Grimdark Future 3.6' }, propertiesHash: 'h', schedulerShape: 'alternating-activation',
  enforcement: 'warn', waitsBetweenSteps: false, teams, participants, optionalRules: {},
});

describe('the team columns', () => {
  it("the army line is the name alone when the game's display name is unknown", () => {
    const { ruleSetFacts: _, ...unknown } = game();
    expect(columnsOf(unknown, 'ann', true)[0]!.members[0]!.army).toBe('Iron Legion');
  });

  it('are the teams by ordinal then Watching, each with its state and members', () => {
    const columns = columnsOf(game(), 'ann', true);
    expect(columns.map((c) => c.title)).toEqual(['Team 1', 'Team 2', 'Team 3', 'Watching']);
    expect(columns.map((c) => c.stateText)).toEqual(['Ready', 'Ready', 'Needs a player', 'Watches once play starts']);
    expect(columns.map((c) => c.members.map((m) => m.name))).toEqual([['Ann', 'Ben'], ['Cid'], [], ['Dee']]);
    expect(columns[0]!.members[0]).toMatchObject({ army: 'Iron Legion · Grimdark Future 3.6', you: true, myArmy: { teamId: T1, label: 'Your army', armyId: 'x' } });
    expect(columns[0]!.members[1]).toMatchObject({ army: null, noArmyWarns: false, myArmy: null });
  });

  it('a team whose players have no army needs one, and its rows warn', () => {
    const g = game(base.map((p) => (p.id === 'ann' ? row('ann', 'a-ann', 'Ann', { teamId: T1 }) : p)));
    const team1 = columnsOf(g, 'ann', true)[0]!;
    expect(team1.stateText).toBe('Needs an army');
    expect(team1.members.every((m) => m.noArmyWarns)).toBe(true);
  });

  // The owner, 2026-11-07: "you removed my single player ability in the client where a user could be on two teams". Join adds a seat.
  it('holding a team, Join adds a seat and never moves mine', () => {
    const columns = columnsOf(game(), 'cid', false);
    expect(columns[2]!.join).toEqual({ text: 'Join', edit: { kind: 'pick_team', teamId: T3 }, why: null });
    expect(columns[1]!.join).toBeNull();
    expect(columnsOf(game(), 'cid', false, true)[2]!.join!.edit).toEqual({ kind: 'pick_team', teamId: T3 });
  });

  it('one account joins a second team and picks an army on each row', () => {
    const teams = [{ id: T1, ordinal: 1 }, { id: T2, ordinal: 2 }];
    const solo = [row('ann', 'a-ann', 'Ann', { teamId: T1 })];
    expect(columnsOf(game(solo, 'lobby', teams), 'ann', true)[1]!.join).toEqual({ text: 'Join', edit: { kind: 'pick_team', teamId: T2 }, why: null });
    const columns = columnsOf(game([...solo, row('ann2', 'a-ann', 'Ann', { teamId: T2 })], 'lobby', teams), 'ann', true);
    expect(columns[0]!.members[0]!.myArmy).toEqual({ teamId: T1, label: 'Your army for Team 1', armyId: null });
    expect(columns[1]!.members[0]!.myArmy).toEqual({ teamId: T2, label: 'Your army for Team 2', armyId: null });
    expect([columns[0]!.join, columns[1]!.join]).toEqual([null, null]);
  });

  it('my row menu moves the seat, and leaves a team while I hold several', () => {
    expect(moves(game(), 'cid', false, 'cid').map((m) => m.text)).toEqual(['Move to Team 1', 'Move to Team 3', 'Watch']);
    const g = game([...base.filter((p) => p.id !== 'cid'), row('ann2', 'a-ann', 'Ann', { teamId: T2 })]);
    const mine = moves(g, 'ann', true, 'ann2');
    expect(mine.map((m) => m.text)).toEqual(['Move to Team 3', 'Leave Team 2']);
    expect(mine[0]!.edit).toEqual({ kind: 'pick_team', teamId: T3, participantId: 'ann2' });
    expect(mine[1]!.edit).toEqual({ kind: 'leave_team', teamId: T2 });
    expect(moveTo(g, 'ann', true, 'ann', null)).toEqual({ kind: 'leave_team', teamId: T1 });
    expect(moves(g, 'ann', true, 'ben').map((m) => m.text)).toEqual(['Move to Team 2', 'Move to Team 3', 'Watch']);
  });

  it('a team other accounts hold is joined by anyone', () => {
    expect(columnsOf(game(), 'cid', false)[0]!.join).toEqual({ text: 'Join', edit: { kind: 'pick_team', teamId: T1 }, why: null });
    expect(columnsOf(game(), 'dee', false)[0]!.join).toEqual({ text: 'Join', edit: { kind: 'pick_team', teamId: T1 }, why: null });
    expect(columnsOf(game(), 'ann', true)[1]!.join!.edit).toEqual({ kind: 'pick_team', teamId: T2 });
    expect(moves(game(), 'cid', false, 'cid').map((m) => m.text)).toContain('Move to Team 1');
  });

  it('without a team Join takes it; Watching offers Watch to a player holding a team', () => {
    const columns = columnsOf(game(), 'dee', false);
    expect(columns[2]!.join).toEqual({ text: 'Join', edit: { kind: 'pick_team', teamId: T3 }, why: null });
    expect(columns[3]!.join).toBeNull();
    expect(columnsOf(game(), 'cid', false)[3]!.join).toEqual({ text: 'Watch', edit: { kind: 'pick_team' }, why: null });
  });

  it('the creator moves any row, a player only their own, never where the server refuses', () => {
    expect(moves(game(), 'ann', true, 'ben').map((m) => m.text)).toEqual(['Move to Team 2', 'Move to Team 3', 'Watch']);
    expect(moves(game(), 'ann', true, 'ben')[2]!.edit).toEqual({ kind: 'pick_team', participantId: 'ben' });
    expect(moves(game(), 'cid', false, 'ben')).toEqual([]);
    expect(moves(game(), 'ben', false, 'ben').map((m) => m.text)).toEqual(['Move to Team 2', 'Move to Team 3', 'Watch']);
    expect(moveTo(game(), 'ben', false, 'ben', T3)).toEqual({ kind: 'pick_team', teamId: T3, participantId: 'ben' });
    expect(moveTo(game(), 'ben', false, 'ben', T2)).toEqual({ kind: 'pick_team', teamId: T2, participantId: 'ben' });   // onto Cid's team
  });

  it('compact columns leave Watching out while no one watches', () => {
    const g = game(base.filter((p) => p.id !== 'dee'));
    expect(columnsOf(g, 'ann', true, true).some((c) => c.teamId === null)).toBe(false);
    expect(columnsOf(g, 'ann', true).some((c) => c.teamId === null)).toBe(true);
  });

  it('Still to do names each team that waits, then the phase step', () => {
    const g = game(base.map((p) => (p.id === 'cid' ? row('cid', 'a-cid', 'Cid', { teamId: T2 }) : p)));
    expect(stillToDo(g, true).map((l) => l.text)).toEqual(['Team 3 needs a player', 'Team 2 needs an army', 'You start setup']);
    expect(stillToDo(g, false).map((l) => l.text)).toEqual(['Team 3 needs a player', 'Team 2 needs an army', 'Ann starts setup']);
    expect(stillToDo({ ...g, status: 'setup' }, false).map((l) => l.text)).toEqual(['Team 3 needs a player', 'Team 2 needs an army', 'Anyone may edit the table', 'Ann ends setup']);
    expect(stillToDo(game(base, 'lobby', []), true).map((l) => l.text)).toEqual(['Add a team for each side', 'You start setup']);
    expect(stillToDo(g, true).map((l) => l.missing)).toEqual([true, true, false]);
    expect(stillToDo({ ...g, status: 'playing' }, true)).toEqual([]);
    expect(creatorName(game(base.filter((p) => p.id !== 'ann')))).toBe('the creator');
  });
});

// ComputerColumnsTests.cs: Ann, the creator, on Team 1; no one on Team 2; Ben watches.
describe("the AI's seat", () => {
  const offer = { levels: ['easy', 'medium'], gameRules: 'grimdark-future-3.6', ruleSet: 'Grimdark Future 3.6', armies: [{ name: 'Battle Brothers', style: 'Balanced', points: 1000 }] };
  const two = [{ id: T1, ordinal: 1 }, { id: T2, ordinal: 2 }];
  const ann = row('ann', 'a-ann', 'Ann', { teamId: T1, armyId: 'x', armyName: 'Orcs' }), ben = row('ben', 'a-ben', 'Ben');
  const AI = '019a0000-0000-7000-8000-000000000000';
  const ai: Participant = { id: AI, name: 'AI · Medium', teamId: T2, computer: 'medium' };
  const open = () => game([ann, ben], 'lobby', two), seated = () => game([ann, ben, ai], 'lobby', two);
  const second = (g: GameInfo, creator = true, me = 'ann', o: typeof offer | null = offer) => columnsOf(g, me, creator, false, o)[1]!;

  it('is offered beside Join, to the creator alone, on a team no one holds, where the server has one', () => {
    expect(second(open()).join).not.toBeNull();
    expect(second(open()).computer).toEqual({ teamId: T2, why: null, levels: [
      { text: 'Easy', edit: { kind: 'add_computer', teamId: T2, level: 'easy' } }, { text: 'Medium', edit: { kind: 'add_computer', teamId: T2, level: 'medium' } }] });
    expect(second(open(), false, 'ben').computer).toBeNull();
    expect(second(open(), true, 'ann', null).computer).toBeNull();
    expect(columnsOf(open(), 'ann', true, false, offer)[0]!.computer).toBeNull();
    expect(second(seated()).computer).toBeNull();
  });

  it('says why it may not sit down', () => {
    const why = (g: GameInfo) => second(g).computer!.why;
    expect(why({ ...open(), gameRules: 'grimdark-future' })).toBe('Needs Grimdark Future 3.6');
    expect(why({ ...open(), schedulerShape: 'player-turn' })).toBe('Needs alternating activation');
    expect(why({ ...open(), teams: [...two, { id: T3, ordinal: 3 }] })).toBe('Needs two teams');
    expect(why(game([row('ann', 'a-ann', 'Ann'), ben], 'lobby', two))).toBe('Take the other team first');
  });

  it("its row has its army, its level and Remove, and its team is ready", () => {
    const column = second(seated());
    expect([column.state, column.join]).toEqual(['ready', null]);
    expect(column.members[0]).toMatchObject({ name: 'AI · Medium', army: 'Battle Brothers · Balanced · 1,000 pts', you: false, moves: [],
      computer: { level: 'medium', remove: { kind: 'remove_computer', participantId: AI } } });
    expect(column.members[0]!.computer!.levels[0]).toEqual({ text: 'Easy', edit: { kind: 'set_computer_level', participantId: AI, level: 'easy' } });
    expect(second(seated(), false, 'ben').members[0]!.computer).toBeNull();
    expect(stillToDo(seated(), true).some((l) => l.missing)).toBe(false);
  });

  // ComputerColumnsTests.cs, Where_the_server_has_large_armies_each_level_comes_at_either_size_and_the_row_may_change_it.
  it('comes at either size where the server has large armies, and its row may change it until play starts', () => {
    const big = { ...offer, largePoints: 2000 };
    expect(second(open(), true, 'ann', big).computer!.levels).toEqual([
      { text: 'Easy · 1,000 pts', edit: { kind: 'add_computer', teamId: T2, level: 'easy' } }, { text: 'Medium · 1,000 pts', edit: { kind: 'add_computer', teamId: T2, level: 'medium' } },
      { text: 'Easy · 2,000 pts', edit: { kind: 'add_computer', teamId: T2, level: 'easy', large: true } }, { text: 'Medium · 2,000 pts', edit: { kind: 'add_computer', teamId: T2, level: 'medium', large: true } }]);
    const large = game([ann, ben, { ...ai, computerLarge: true }], 'lobby', two);
    const member = second(large, true, 'ann', big).members[0]!;
    expect([member.army, member.computer!.large]).toEqual(['Battle Brothers · Balanced · 2,000 pts', true]);
    expect(member.computer!.sizes).toEqual([
      { text: '1,000 pts', edit: { kind: 'set_computer_size', participantId: AI, large: false } }, { text: '2,000 pts', edit: { kind: 'set_computer_size', participantId: AI, large: true } }]);
    expect(second({ ...large, status: 'playing' }, true, 'ann', big).members[0]!.computer!.sizes).toEqual([]);
    expect(second(seated()).members[0]!.computer!.sizes).toEqual([]);
  });

  // GameTests.cs, A_seats_army_is_drawn_by_its_id: the same cases.
  it("its army is drawn by its seat's id", () => {
    const of = (...names: string[]) => ({ ...offer, armies: names.map((name) => ({ name, style: 'Balanced', points: 1000 })) });
    const drawn = (seat: string) => armyOf(of('A', 'B', 'C'), seat)?.name;
    expect(['019a0000-0000-7000-8000-000000000000', '019a0000-0000-7000-8000-000000000005', '019a0000-0000-7000-8000-0123ffffffff', '019a0000-0000-7000-8000-ffff80000000'].map(drawn))
      .toEqual(['A', 'C', 'A', 'C']);
    expect(armyOf(of(), AI)).toBeNull();
  });

  it('no one is moved onto its team', () => {
    expect([...moves(seated(), 'ann', true, 'ben'), ...moves(seated(), 'ann', true, 'ann')].some((m) => m.teamId === T2)).toBe(false);
  });
});

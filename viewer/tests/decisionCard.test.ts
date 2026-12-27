import { describe, expect, it } from 'vitest';
import { actionsOf } from '../src/lib/play/cardActions';
import { barOf, closestOf, doing, groupsOf, headOf, keyCap, quietOf, targetText, tokensLeft, unitPips, word } from '../src/lib/play/decisionCard';
import { decisionOf } from '../src/lib/play/decisionView';
import { read } from '../src/lib/play/moveRuler';
import { Names } from '../src/lib/play/names';
import { onCard, shownCondition } from '../src/lib/play/rosterReserve';
import type { Assignment, AskOption, MoveRegion, PieceSelection } from '../src/lib/protocol/wire.generated';
import { FRAME, TEAM1, TEAM2, askOf, option, projectionOf, sample, unitOf } from './play';

const s = sample();
const region: MoveRegion = { kind: 'move_region', modelIds: [s.model.id], allowance: 6, impassableVolumeIds: [], difficultVolumeIds: [], stoppable: false, passesModels: false, ignoresTerrain: false };
const at = (d: number) => read({ x: 0, y: 0 }, { x: d, y: 0 }, 12);

describe('DecisionCard', () => {
  it('a unit past twelve wounds reads left over max, so its pips leave the name room', () => {
    const p = projectionOf(s.game, s.board).projection;
    expect(unitPips(p, s.squad.id, new Map([[s.model.id, 3]]))).toBe('●●●');
    expect(unitPips(p, s.squad.id, new Map([[s.model.id, 20]]))).toBe('20/20');
  });

  it('a caster\'s tokens left are said in words', () => {
    const holding = (tokens: number) => projectionOf(s.game, s.board, [{ kind: 'spell_tokens_set', modelId: s.model.id, tokens }]).projection;
    expect(tokensLeft(holding(3), s.model.id, 2)).toBe('3 tokens left');   // what it holds, not the Ask's cap
    expect(tokensLeft(holding(1), s.model.id, 1)).toBe('1 token left');
    expect(tokensLeft(holding(1), 'not-a-model', 2)).toBe('2 tokens left');
  });

  it('activation options group by unit with the word after the colon and keys continuing', () => {
    const scouts = unitOf('Scouts');
    const board = { ...s.board, armies: [{ ...s.board.armies[0]!, snapshot: { ...s.board.armies[0]!.snapshot, units: [s.squad, scouts] } }, s.board.armies[1]!] };
    const choices: AskOption[] = [
      option('h1', 'Battle Brothers: Hold', [s.squad.id]), option('a1', 'Battle Brothers: Advance', [s.squad.id]),
      option('h2', 'Scouts: Hold', [scouts.id], 'Shaken: may only Hold'), option('x', 'Scouts: Dance', [scouts.id], 'Shaken: may only Hold'),
    ];
    const ask = askOf({ kind: 'options', choices }, { question: 'activate' });
    const p = projectionOf(s.game, board, [{ kind: 'ask_opened', ask }]).projection;
    const n = new Names(s.game, p);
    const numbered = decisionOf(p, s.game, n, TEAM1).numbered;
    const groups = groupsOf(ask, choices, numbered, p, s.game, n, new Map([[s.model.id, 3]]));
    expect(groups.length).toBe(2);
    expect([groups[0]!.unit, groups[0]!.teamOrdinal, groups[0]!.pips, groups[0]!.note]).toEqual(['Battle Brothers', 1, '●●●', null]);
    expect(groups[0]!.tiles.map((t) => [t.key, t.word, t.icon])).toEqual([[1, 'Hold', 'hold'], [2, 'Advance', 'advance']]);
    expect([groups[1]!.unit, groups[1]!.note]).toEqual(['Scouts', 'Shaken: may only Hold']);
    expect(groups[1]!.tiles.map((t) => [t.key, t.word, t.icon])).toEqual([[3, 'Hold', 'hold'], [4, 'Dance', 'activation']]);
  });

  it('other options are one group of whole labels', () => {
    const choices = [option('strike', 'Strike back: now', [s.squad.id]), option('pass', "Don't")];
    const ask = askOf({ kind: 'options', choices }, { question: 'strike_back', prompt: 'Strike back?' });
    const p = projectionOf(s.game, s.board, [{ kind: 'ask_opened', ask }]).projection;
    const g = groupsOf(ask, choices, [{ key: 1, label: '', optionId: 'strike' }, { key: 2, label: '', optionId: 'pass' }], p, s.game, new Names(s.game, p), new Map());
    expect(g.length).toBe(1);
    expect(g[0]!.unit).toBeNull();
    expect(g[0]!.tiles.map((t) => [t.word, t.icon])).toEqual([['Strike back: now', null], ["Don't", null]]);
  });

  it('the head names the ask\'s icon and a short title', () => {
    const p = projectionOf(s.game, s.board).projection;
    const n = new Names(s.game, p);
    const head = (question: string, prompt: string, legal = { kind: 'options', choices: [] } as never) => headOf(askOf(legal, { question, prompt }), p, n);
    expect(head('activate', 'Activate a unit')).toEqual({ icon: 'activation', title: 'Activate a unit', subject: null, prompt: null });
    expect(head('deploy', 'Deploy one unit').icon).toBe('army');
    expect(head('charge_target', 'Charge which unit?').icon).toBe('charge');
    const long = 'Spend extra tokens for or against the casting roll';
    expect(head('spend_tokens', long)).toEqual({ icon: 'cast', title: 'Spend extra tokens', subject: null, prompt: long });
    expect(head('game_over', '4 rounds')).toEqual({ icon: 'ready', title: 'End or continue?', subject: null, prompt: '4 rounds' });
  });

  it('a move\'s head is the activation\'s action and its unit', () => {
    const p = projectionOf(s.game, s.board, [
      { kind: 'round_started', round: 1, order: [TEAM1, TEAM2], changes: [] },
      { kind: 'sequence_started', frameId: FRAME, sequence: 'advance', context: { actorUnitId: s.squad.id, targetUnitIds: [], weaponIds: [], action: 'Advance' } },
    ]).projection;
    const n = new Names(s.game, p);
    const move = askOf(region, { question: 'move' });
    expect(headOf(move, p, n)).toEqual({ icon: 'advance', title: 'Advance', subject: 'Battle Brothers', prompt: null });
    expect(headOf(askOf({ kind: 'assignment', items: [], targets: [], maxDistinctTargets: 2 }, { question: 'declare_targets' }), p, n).title).toBe('Shoot');
    const bare = projectionOf(s.game, s.board).projection;
    expect(headOf(move, bare, new Names(s.game, bare))).toEqual({ icon: 'advance', title: 'Move', subject: 'Battle Brothers', prompt: null });
  });

  it('a rule\'s use is titled by the rule, its buttons named for it and its effects listed without it', () => {
    const p = projectionOf(s.game, s.board, [
      { kind: 'sequence_started', frameId: FRAME, sequence: 'activate', context: { actorUnitId: s.squad.id, targetUnitIds: [], weaponIds: [], action: 'Activate' } },
    ]).projection;
    const n = new Names(s.game, p);
    const move = { ...askOf(region, { question: 'move', prompt: 'Wave-Step: rolled 3, move up to 2"' }), rule: 'Wave-Step', allowPass: true };
    expect(headOf(move, p, n)).toEqual({ icon: 'advance', title: 'Wave-Step', subject: 'Battle Brothers', prompt: 'Rolled 3, move up to 2"' });
    expect(actionsOf(move, 'move', p).map((a) => a.word)).toEqual(['Wave-Step', 'Skip Wave-Step']);
    const choices = [option('a', 'Vinci Tech: AP(+1)', [s.squad.id]), option('b', 'Vinci Tech: +1 to hit', [s.squad.id])];
    const pick = { ...askOf({ kind: 'options', choices }, { question: 'choose_effect', prompt: 'Vinci Tech: pick one effect' }), rule: 'Vinci Tech' };
    expect(headOf(pick, p, n)).toEqual({ icon: 'activation', title: 'Vinci Tech', subject: 'Battle Brothers', prompt: 'Pick one effect' });
    expect(groupsOf(pick, choices, [], p, s.game, n, new Map())[0]!.tiles.map((t) => t.word)).toEqual(['AP(+1)', '+1 to hit']);
  });

  it('a charge whose target is gone says so and may be ended', () => {
    const p = projectionOf(s.game, s.board, [
      { kind: 'sequence_started', frameId: FRAME, sequence: 'charge', context: { actorUnitId: s.squad.id, targetUnitIds: [], weaponIds: [], action: 'Charge' } },
    ]).projection;
    const prompt = 'E is destroyed. Move up to 12" in any direction, or end the charge';
    const gone = { ...askOf(region, { question: 'move', prompt }), frameId: FRAME, allowPass: true };
    expect(headOf(gone, p, new Names(s.game, p))).toEqual({ icon: 'charge', title: 'Charge', subject: 'Battle Brothers', prompt });
    expect(actionsOf(gone, 'move', p).map((a) => a.word)).toEqual(['Commit', 'End charge']);
    const near = { ...gone, legal: { ...region, contactWith: [s.model.id] } };
    expect(actionsOf(near, 'move', p).map((a) => a.word)).toEqual(['Commit', 'Pass']);
  });

  it('a move of another unit or in a nested frame is titled by the frame\'s current step (p.9 the target moves, p.10 consolidation)', () => {
    const charge = 'f-charge', melee = 'f-melee';
    const ctx = { actorUnitId: s.squad.id, targetUnitIds: [s.rivals.id], weaponIds: [], action: 'Charge' };
    const chargeOutline = [{ step: 'charge-target', label: 'Pick target' }, { step: 'charge', label: 'Charge move' }, { step: 'defender-closes', label: 'Target moves' }, { step: 'fight', label: 'Melee' }];
    const done = (frameId: string, step: string) => ({ kind: 'step_completed', frameId, step, rolls: [], changes: [] }) as never;
    const start = [{ kind: 'round_started', round: 1, order: [TEAM1, TEAM2], changes: [] } as never,
      { kind: 'sequence_started', frameId: charge, sequence: 'charge', context: ctx, outline: chargeOutline } as never, done(charge, 'charge-target')];
    const moveOf = (modelId: string, frameId: string) => askOf({ ...region, modelIds: [modelId] }, { question: 'move', frameId } as never);
    const own = projectionOf(s.game, s.board, start).projection;
    expect(headOf(moveOf(s.model.id, charge), own, new Names(s.game, own)).title).toBe('Charge');
    const closing = projectionOf(s.game, s.board, [...start, done(charge, 'charge')]).projection;
    expect(headOf(moveOf(s.rival.id, charge), closing, new Names(s.game, closing))).toEqual({ icon: 'advance', title: 'Target moves', subject: s.rivals.name, prompt: null });
    const after = projectionOf(s.game, s.board, [...start,
      { kind: 'sequence_started', frameId: melee, sequence: 'melee', context: { ...ctx, action: undefined }, outline: [{ step: 'compare', label: 'Melee resolution' }, { step: 'consolidate', label: 'Consolidation' }] } as never,
      done(melee, 'compare')]).projection;
    for (const m of [s.model.id, s.rival.id]) expect(headOf(moveOf(m, melee), after, new Names(s.game, after)).title).toBe('Consolidation');
  });

  it('the bar reads the farthest model over the allowance', () => {
    const bar = barOf([at(3), at(7.5)], 12, null);
    expect([bar.text, bar.fraction, bar.over]).toEqual(['7.5" of 12"', 0.625, false]);
    const over = barOf([at(13)], 12, 9);
    expect([over.over, over.fraction, over.minimumFraction]).toEqual([true, 1, 0.75]);
    expect(barOf([], 6, null).text).toBe('0" of 6"');
  });

  it('an ask not mine is a quiet band per waiting team', () => {
    const theirs = askOf({ kind: 'allocation', targets: [], amount: 1 }, { question: 'remove_casualties', teams: [TEAM2], id: '00000000-0000-0000-0000-000000000001' });
    const mine = askOf({ kind: 'options', choices: [] }, { question: 'activate', id: '00000000-0000-0000-0000-000000000002' });
    const p = projectionOf(s.game, s.board, [{ kind: 'ask_opened', ask: theirs }, { kind: 'ask_opened', ask: mine }]).projection;
    expect(quietOf(p, s.game, new Names(s.game, p), [TEAM1])).toEqual([
      { teamId: TEAM1, ordinal: 1, team: 'Team 1', doing: 'activating', mine: true },
      { teamId: TEAM2, ordinal: 2, team: 'Team 2', doing: 'removing casualties', mine: false },
    ]);
    const n = new Names(s.game, p);
    expect(doing(askOf({ kind: 'options', choices: [] }, { question: 'strike_back', prompt: 'Strike back?', teams: [TEAM2] }), p, n)).toBe('Strike back?');
    expect(doing(askOf({ kind: 'options', choices: [] }, { question: 'charge_target', prompt: '', teams: [TEAM2] }), p, n)).toBe('Charge target');
  });

  it('key caps and words', () => {
    expect([keyCap(3), keyCap(10), keyCap(0)]).toEqual(['3', '0', '']);
    expect([word('Red unit 1: Hold'), word('Red unit 1')]).toEqual(['Hold', 'Red unit 1']);
  });

  const near = 'near-unit', far = 'far-unit';
  it('a target the ask lists as closest is tagged', () => {
    const legal: Assignment = { kind: 'assignment', items: [], targets: [near, far], maxDistinctTargets: 2, closest: [near] };
    const closest = closestOf(askOf(legal));
    expect(targetText('Near', near, closest)).toBe('Near · closest');
    expect(targetText('Far', far, closest)).toBe('Far');
  });

  it('a charge target is tagged the same way', () => {
    const legal: PieceSelection = { kind: 'pieces', eligible: [near, far], min: 1, max: 1, closest: [near] };
    const closest = closestOf(askOf(legal, { question: 'charge_target' }));
    expect([targetText('Near', near, closest), targetText('Far', far, closest)]).toEqual(['Near · closest', 'Far']);
  });

  it('an ask with no closest list tags nothing', () => {
    const none: PieceSelection = { kind: 'pieces', eligible: [near], min: 1, max: 1 };
    const empty: PieceSelection = { ...none, closest: [] };
    for (const l of [none, empty]) expect(targetText('Near', near, closestOf(askOf(l)))).toBe('Near');
  });

  it('activated and moved is bookkeeping', () => {
    expect(shownCondition('activated and moved this round')).toBe(false);
    expect(onCard(['activated and moved this round', 'shaken']).filter(shownCondition)).toEqual(['shaken']);
  });
});

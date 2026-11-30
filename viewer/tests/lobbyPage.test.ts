import { describe, expect, it } from 'vitest';
import { configChanged, ENFORCEMENT_HINT, foldTitle, ruleSetEdit, rulesSummary, settingsSummary } from '../src/lib/lobby/lobbyPage';
import { headerOf, WATCHER_ID } from '../src/lib/game/header';
import type { ConnectionState } from '../src/lib/connection/gameConnection';
import type { GameInfo, Participant, RulesOptionCatalog } from '../src/lib/protocol/wire.generated';

const T1 = 't1', T2 = 't2';
const row = (id: string, account: string, name: string, extra: Partial<Participant> = {}): Participant => ({ id, accountId: account, name, ...extra });
const game = (participants: Participant[], status: GameInfo['status'] = 'lobby'): GameInfo => ({
  id: 'g', name: 'Friday', status, createdBy: 'a1', gameRules: 'r', propertiesHash: 'h', schedulerShape: 'alternating-activation',
  enforcement: 'warn', waitsBetweenSteps: false, teams: [{ id: T2, ordinal: 2 }, { id: T1, ordinal: 1 }], participants, optionalRules: {},
});
const catalog: RulesOptionCatalog = {
  options: [{ key: 'sight', label: 'Unit sight blocking', default: 'each', values: [{ value: 'each', label: 'Each model blocks' }, { value: 'none', label: 'Nothing blocks' }] }],
  presets: [],
} as unknown as RulesOptionCatalog;

describe('the lobby page', () => {
  it('the settings in words, and whether the form changed them', () => {
    const g = game([]);
    expect(rulesSummary(g)).toEqual([
      { label: 'Rule set', value: 'r' }, { label: 'Activation', value: 'Alternating activation' }, { label: 'Enforcement', value: 'Warn' },
    ]);
    expect(settingsSummary(g, catalog)).toEqual([{ label: 'Unit sight blocking', value: 'Each model blocks' }]);
    expect(configChanged(g, catalog, ' Friday ', 'alternating-activation', 'warn', {})).toBe(false);
    expect(configChanged(g, catalog, 'Friday', 'player-turn', 'warn', {})).toBe(true);
    expect(configChanged(g, catalog, 'Friday', 'alternating-activation', 'warn', { sight: 'none' })).toBe(true);
    expect(configChanged(g, catalog, 'Friday', 'alternating-activation', 'warn', {}, `${g.propertiesHash}x`)).toBe(true);
    expect(configChanged(g, catalog, 'Saturday', 'alternating-activation', 'warn', {})).toBe(true);
  });

  it('the fold reads its three values on one line', () => {
    expect(foldTitle('Grimdark Future v3.6.0', 'alternating-activation', 'warn')).toBe('Grimdark Future v3.6.0 · Alternating · Warn');
    expect(foldTitle('Grimdark Future v3.6.0', 'player-turn', 'strict')).toBe('Grimdark Future v3.6.0 · Player turn · Strict');
  });

  it('a rule set applies alone with the game\'s other values', () => {
    const g = { ...game([]), optionalRules: { sight: 'none' } };
    expect(ruleSetEdit(g, catalog, 'other')).toEqual({
      kind: 'set_configuration', name: 'Friday', propertiesHash: 'other', schedulerShape: 'alternating-activation', enforcement: 'warn',
      waitsBetweenSteps: false, optionalRules: { sight: 'none' },
    });
  });
});

describe('the optional rules\' descriptions', () => {
  it('a player who may not change them reads each option\'s and its value\'s description as titles', () => {
    const described = {
      options: [{ key: 'sight', label: 'Unit sight blocking', default: 'each', description: 'How units in the way block sight.',
        values: [{ value: 'each', label: 'Each model blocks', description: 'Only models block.' }, { value: 'none', label: 'Nothing blocks', description: 'Nothing blocks.' }] }],
      presets: [],
    } as RulesOptionCatalog;
    expect(settingsSummary(game([]), described)[0]).toEqual(
      { label: 'Unit sight blocking', value: 'Each model blocks', labelTitle: 'How units in the way block sight.', valueTitle: 'Only models block.' });
  });
});

describe('the header strip', () => {
  const snap = (g: GameInfo | null, participantId: string | null, phase: ConnectionState['phase'] = 'connected') =>
    ({ phase, game: g, participantId, draft: null } as unknown as ConnectionState);

  it('lobby: name, status, Leave; Start setup is the panel\'s, not the strip\'s', () => {
    const h = headerOf(snap(game([row('p1', 'a1', 'Ann')]), 'p1'), true);
    expect(h).toMatchObject({ title: 'Friday', statusLabel: 'Lobby', connection: null, primary: null, waiting: null });
  });

  it('setup: End setup for the creator, the wait for everyone else', () => {
    const g = game([row('p1', 'a1', 'Ann'), row('p2', 'a2', 'Bo')], 'setup');
    expect(headerOf(snap(g, 'p1'), true).primary).toEqual({ label: 'End setup', edit: { kind: 'end_setup' } });
    expect(headerOf(snap(g, 'p2'), false)).toMatchObject({ primary: null, waiting: 'Ann ends setup' });
  });

  it('the connection shows until connected', () => {
    expect(headerOf(snap(game([]), WATCHER_ID), false)).toMatchObject({ waiting: null });
    expect(headerOf(null, false)).toMatchObject({ title: 'Game', connection: 'Connecting…', status: null });
    expect(headerOf(snap(game([]), 'p1', 'reconnecting'), false).connection).toBe('Reconnecting…');
    expect(headerOf(snap(game([], 'playing'), 'p1'), false)).toMatchObject({ statusLabel: 'Playing' });
  });
});

describe('ENFORCEMENT_HINT', () => {
  it('warn: the commit goes and the breach rides on the event as a warning, in Godot words', () => {
    expect(ENFORCEMENT_HINT.warn).toBe('A move that breaks a rule is marked and goes ahead with a warning.');
  });
});
